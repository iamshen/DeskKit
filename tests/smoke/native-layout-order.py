"""Map an ILC reachability bitmap through compiler-emitted COFF relocations."""
import argparse
from bisect import bisect_right
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
import struct
from uuid import UUID
from xml.etree import ElementTree


MARKER = re.compile(r"__tokenuse_[0-9a-f]{32}_06[0-9A-F]{6}\Z")


def read_method_sizes(path):
    return {entry.attrib["Name"]: int(entry.attrib["Length"])
            for entry in ElementTree.parse(path).getroot() if entry.tag == "MethodCode"}


def hit_markers(path):
    blob = path.read_bytes()
    assert struct.unpack_from("<I", blob)[0] == len(blob)
    position = 4
    while position < len(blob):
        mvid = UUID(bytes_le=blob[position:position + 16]).hex
        count = struct.unpack_from("<I", blob, position + 16)[0]
        start = position + 20
        bits = blob[start:start + count]
        assert len(bits) == count and set(bits) <= {0, 1}
        for index, bit in enumerate(bits):
            if bit:
                assert index > 0
                yield f"__tokenuse_{mvid}_{0x06000000 + index:08X}"
        position = start + count


def method_markers(path, method_sizes):
    obj = path.read_bytes()
    machine, sections, _, symbols_start, symbol_count, optional_size, _ = struct.unpack_from("<HHIIIHH", obj)
    assert machine == 0x8664 and optional_size == 0, "Expected an ordinary MSVC x64 COFF file"
    strings = symbols_start + 18 * symbol_count
    marker_by_symbol = {}
    methods = defaultdict(list)
    symbol = 0
    while symbol < symbol_count:
        address = symbols_start + 18 * symbol
        offset, section, _, _, auxiliary = struct.unpack_from("<IHHBB", obj, address + 8)
        if obj[address:address + 4] == bytes(4):
            string_offset = strings + struct.unpack_from("<I", obj, address + 4)[0]
            name = obj[string_offset:obj.index(0, string_offset)].decode("utf-8")
        else:
            name = obj[address:address + 8].rstrip(b"\0").decode("ascii")
        if MARKER.fullmatch(name):
            marker_by_symbol[symbol] = name
        elif size := method_sizes.get(name):
            if 1 <= section <= sections:
                methods[section].append((offset, offset + size, name))
        symbol += auxiliary + 1
    assert marker_by_symbol and methods

    mapping = defaultdict(set)
    opcode_counts = Counter()
    for section, group in methods.items():
        group.sort()
        starts = [method[0] for method in group]
        section_header = 20 + (section - 1) * 40
        size, raw, relocations = struct.unpack_from("<III", obj, section_header + 16)
        count, _, flags = struct.unpack_from("<HHI", obj, section_header + 32)
        index = 0
        if flags & 0x01000000:
            assert count == 0xffff
            count = struct.unpack_from("<I", obj, relocations)[0]
            index = 1
        for position in range(index, count):
            offset, symbol_index, rel_type = struct.unpack_from("<IIH", obj, relocations + 10 * position)
            if not (marker := marker_by_symbol.get(symbol_index)):
                continue
            before = obj[raw + offset - 2:raw + offset]
            after = obj[raw + offset + 4:raw + offset + 5]
            addend = struct.unpack_from("<i", obj, raw + offset)[0]
            opcode_counts[(f"{rel_type:x}", str(addend), before.hex(), after.hex())] += 1
            # The one-byte immediate after the displacement can be accounted for
            # by REL32 with addend -1 or REL32_1 with addend 0.
            if (not 2 <= offset < size - 4 or (rel_type, addend) not in ((4, -1), (5, 0)) or
                    before != b"\xc6\x05" or after != b"\x01"):
                continue
            candidate = bisect_right(starts, offset) - 1
            if candidate < 0:
                continue
            start, end, name = group[candidate]
            if start <= offset - 2 and offset + 5 <= end:
                mapping[marker].add(name)
    return mapping, {"coff_marker_symbols": len(marker_by_symbol),
                     "coff_sections_with_methods": len(methods),
                     "marker_store_encodings": dict(("/".join(key), value) for key, value in opcode_counts.items())}


def verify_order(baseline, order_path, candidate_path):
    order = order_path.read_text(encoding="utf-8").splitlines()
    if not order or len(order) != len(set(order)):
        raise SystemExit("The native method order is empty or contains duplicate symbols")
    missing = set(order) - baseline.keys()
    if missing:
        raise SystemExit(f"{len(missing)} order symbols do not exist in the new baseline; retrain the method order")
    result = {"ordered_methods": len(order), "baseline_methods": len(baseline)}
    if candidate_path:
        candidate = read_method_sizes(candidate_path)
        if candidate.keys() != baseline.keys() or list(candidate)[:len(order)] != order:
            raise SystemExit("The paired candidate method set or applied order differs from the expected map")
        result["candidate_order_verified"] = True
    print(json.dumps(result))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("object", "trainer-map", "startup", "full", "candidate-map"):
        parser.add_argument(f"--{name}", type=Path)
    for name in ("baseline-map", "order"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--check", action="store_true", help="Check an existing order against the new build maps")
    args = parser.parse_args()
    baseline = read_method_sizes(args.baseline_map)
    if args.check:
        verify_order(baseline, args.order, args.candidate_map)
        return
    if not all((args.object, args.trainer_map, args.startup, args.full)):
        parser.error("training requires --object, --trainer-map, --startup and --full")
    mapping, stats = method_markers(args.object, read_method_sizes(args.trainer_map))
    matching = []
    for scope, profile in (("startup", args.startup), ("full", args.full)):
        executed = set(hit_markers(profile))
        # On this compiler we intentionally reject one token mapping to multiple
        # native bodies to avoid multiplying an observed hit across aliases.
        observed = {next(iter(mapping[hit])) for hit in executed if len(mapping.get(hit, ())) == 1}
        known = observed & baseline.keys()
        stats[scope] = dict(bitmap_hits=len(executed), unambiguous_native=len(observed),
                            mapped_to_baseline=len(known),
                            native_at_most_64_bytes=sum(baseline[name] <= 64 for name in known),
                            ambiguous_bitmap_hits=sum(len(mapping.get(hit, ())) > 1 for hit in executed))
        matching.append(known)
    startup, full = matching
    stats["method_count"] = len(baseline)
    stats["gui_only_mapped"] = len(full - startup)
    stats["gui_only_at_most_64_bytes"] = sum(baseline[name] <= 64 for name in full - startup)
    stats["mapped_union"] = len(startup | full)
    stats["gui_examples"] = sorted(
        name for name in full - startup if name.startswith("DeskKit_DeskKit_App_") and any(
            fragment in name for fragment in ("CalendarPanel__DialogProc", "QuickSearchWindow__DialogProc",
                                               "TodoPanel__DialogProc", "SettingsCenter__DialogProc")))

    print(json.dumps(stats, ensure_ascii=False))
    with args.order.open("x", encoding="utf-8", newline="\n") as output:
        for group in (startup, full - startup):
            for name in baseline:
                if name in group:
                    print(name, file=output)


if __name__ == "__main__":
    main()
