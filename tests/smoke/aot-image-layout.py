"""Train and measure Native AOT image layout with the isolated mounted-host fixture."""
import argparse
from collections import Counter
from contextlib import contextmanager
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import struct
import subprocess
import threading
from types import SimpleNamespace

mounted = import_module("mounted-host-performance")
pages = import_module("minimal-fence-residency")
processes = import_module("search-process-residency-sandbox")

kernel = c.WinDLL("kernel32", use_last_error=True)
dbghelp = c.WinDLL("dbghelp", use_last_error=True)
native = mounted.probe["native"]
snapshot = native(kernel, "CreateToolhelp32Snapshot", w.HANDLE, w.DWORD, w.DWORD)
open_thread = native(kernel, "OpenThread", w.HANDLE, w.DWORD, w.BOOL, w.DWORD)
suspend = native(kernel, "SuspendThread", w.DWORD, w.HANDLE)
resume = native(kernel, "ResumeThread", w.DWORD, w.HANDLE)
context = native(kernel, "GetThreadContext", w.BOOL, w.HANDLE, c.c_void_p)
module_of = native(kernel, "K32EnumProcessModules", w.BOOL, w.HANDLE, c.POINTER(w.HMODULE), w.DWORD,
                   c.POINTER(w.DWORD))
read_process = native(kernel, "ReadProcessMemory", w.BOOL, w.HANDLE, c.c_void_p, c.c_void_p,
                      c.c_size_t, c.POINTER(c.c_size_t))


class ThreadEntry(c.Structure):
    _fields_ = [(name, w.DWORD) for name in ("size", "uses", "thread", "process",
                                            "base", "delta", "flags")]


first = native(kernel, "Thread32First", w.BOOL, w.HANDLE, c.POINTER(ThreadEntry))
next_thread = native(kernel, "Thread32Next", w.BOOL, w.HANDLE, c.POINTER(ThreadEntry))


def module_base(process):
    module = w.HMODULE()
    needed = w.DWORD()
    if module_of(int(process._handle), c.byref(module), c.sizeof(module), c.byref(needed)):
        return module.value
    return None


def sections(path, include_raw=False):
    image = path.read_bytes()
    coff = struct.unpack_from("<I", image, 0x3c)[0] + 4
    count = struct.unpack_from("<H", image, coff + 2)[0]
    header_size = struct.unpack_from("<H", image, coff + 16)[0]
    result = {}
    for n in range(count):
        offset = coff + 20 + header_size + 40 * n
        name = image[offset:offset + 8].rstrip(b"\0").decode("ascii")
        size, address, raw_size, raw_offset = struct.unpack_from("<IIII", image, offset + 8)
        span = (address, address + size)
        result[name] = (*span, image[raw_offset:raw_offset + raw_size]) if include_raw else span
    return result


class TrainingRun:
    def __init__(self, app):
        self.text_start, self.text_end, self.text_bytes = sections(app, include_raw=True)[".text"]
        self.samples = Counter()
        self.calls = Counter()
        self.stop = threading.Event()
        self.thread = None

    def launch(self, *args, **kwargs):
        assert self.thread is None
        process = subprocess.Popen(*args, **kwargs)
        self.thread = threading.Thread(target=self.sample, args=(process,))
        self.thread.start()
        return process

    def sample(self, process):
        base = None
        # amd64 CONTEXT requires 16-byte alignment. ContextFlags and RIP are at the
        # offsets given by winnt.h. CONTEXT_CONTROL requests the control registers.
        storage = c.create_string_buffer(1248)
        ctx = (c.addressof(storage) + 15) & ~15
        c.c_uint32.from_address(ctx + 48).value = 0x00100001
        rip = c.c_uint64.from_address(ctx + 248)
        rsp = c.c_uint64.from_address(ctx + 152)
        stack = c.create_string_buffer(1024)
        while not self.stop.is_set() and process.poll() is None:
            base = base or module_base(process)
            if base:
                self.calls["process"] += 1
                state = snapshot(4, 0)
                if state != w.HANDLE(-1).value:
                    try:
                        entry = ThreadEntry(size=c.sizeof(ThreadEntry))
                        more = first(state, c.byref(entry))
                        while more and not self.stop.is_set():
                            if entry.process == process.pid:
                                self.capture(entry.thread, ctx, rip, rsp, base, int(process._handle), stack)
                            more = next_thread(state, c.byref(entry))
                    finally:
                        mounted.close_handle(state)
            self.stop.wait(.001)

    def capture(self, tid, ctx, rip, rsp, base, process_handle, stack):
        handle = open_thread(0x000A, False, tid)
        if not handle:
            self.calls[f"thread_error_{c.get_last_error()}"] += 1
            return
        try:
            if suspend(handle) == 0xffffffff:
                return
            try:
                if not context(handle, ctx):
                    self.calls[f"context_error_{c.get_last_error()}"] += 1
                    return
                offset = rip.value - base
                stack_address = rsp.value
                length = min(c.sizeof(stack), 4096 - (stack_address & 4095))
                copied = read_process(process_handle, stack_address, stack, length, None)
                self.calls["context"] += 1
            finally:
                resume(handle)
            if self.text_start <= offset < self.text_end:
                self.calls["image_pc"] += 1
                self.samples[offset] += 1
            if copied:
                callers = set()
                for (address,) in struct.iter_unpack("<Q", stack.raw[:length // 8 * 8]):
                    if not self.text_start + 6 <= address - base < self.text_end:
                        continue
                    near = address - base - self.text_start
                    if near > len(self.text_bytes):
                        continue
                    # Plausible return addresses immediately following an x64 CALL.
                    if (self.text_bytes[near - 5] == 0xe8 or
                            self.text_bytes[near - 6:near - 4] == b"\xff\x15" or
                            self.text_bytes[near - 2] == 0xff and 0xd0 <= self.text_bytes[near - 1] <= 0xd7):
                        callers.add(address - base - 1)
                self.samples.update(callers)
        finally:
            mounted.close_handle(handle)

    def close(self):
        self.stop.set()
        if self.thread:
            self.thread.join()


class Symbol(c.Structure):
    _fields_ = [("size_struct", w.ULONG), ("type_index", w.ULONG), ("reserved", c.c_uint64 * 2),
                ("index", w.ULONG), ("size", w.ULONG), ("module_base", c.c_uint64),
                ("flags", w.ULONG), ("value", c.c_uint64), ("address", c.c_uint64),
                ("register", w.ULONG), ("scope", w.ULONG), ("tag", w.ULONG),
                ("length", w.ULONG), ("capacity", w.ULONG), ("name", c.c_char * 1)]


@contextmanager
def load_symbols(app):
    token = native(kernel, "GetCurrentProcess", w.HANDLE)()
    initialize = native(dbghelp, "SymInitializeW", w.BOOL, w.HANDLE, w.LPCWSTR, w.BOOL)
    cleanup = native(dbghelp, "SymCleanup", w.BOOL, w.HANDLE)
    options = native(dbghelp, "SymSetOptions", w.DWORD, w.DWORD)
    load = native(dbghelp, "SymLoadModuleExW", c.c_uint64, w.HANDLE, w.HANDLE, w.LPCWSTR, w.LPCWSTR,
                  c.c_uint64, w.DWORD, c.c_void_p, w.DWORD)
    # Exact symbols, no undecoration, and no symbol download.
    options(0x400 | 0x200 | 0x80000)
    if not initialize(token, str(app.parent), False):
        raise c.WinError(c.get_last_error())
    try:
        base = load(token, None, str(app), None, 0x180000000, 0, None, 0)
        if not base:
            raise c.WinError(c.get_last_error())
        buf = c.create_string_buffer(c.sizeof(Symbol) + 4096)
        symbol = Symbol.from_buffer(buf)
        symbol.size_struct = c.sizeof(Symbol)
        symbol.capacity = 4096
        yield token, base, symbol
    finally:
        cleanup(token)


def symbol_order(app, samples):
    resolve = native(dbghelp, "SymFromAddr", w.BOOL, w.HANDLE, c.c_uint64, c.POINTER(c.c_uint64),
                     c.POINTER(Symbol))
    found = {}
    with load_symbols(app) as (token, base, symbol):
        score = Counter()
        for rva, hits in samples.items():
            delta = c.c_uint64()
            if resolve(token, base + rva, c.byref(delta), c.byref(symbol)):
                name = c.string_at(c.addressof(symbol) + Symbol.name.offset, symbol.length).decode()
                score[name] += hits
                found[name] = symbol.address - base
        return [dict(name=name, score=hits, rva=found[name])
                for name, hits in sorted(score.items(), key=lambda entry: (-entry[1], found[entry[0]]))]


def symbol_addresses(app, names):
    resolve = native(dbghelp, "SymFromName", w.BOOL, w.HANDLE, c.c_char_p, c.POINTER(Symbol))
    with load_symbols(app) as (token, base, symbol):
        return {name: symbol.address - base for name in names
                if resolve(token, name.encode(), c.byref(symbol))}


def observe(app, cli, settle, train):
    sampler = TrainingRun(app) if train else None
    image = sections(app)
    measure_memory = mounted.memory
    measure_subprocess = mounted.subprocess

    def measured(process, guard):
        memory = measure_memory(process, guard)
        handle = int(process._handle)
        base = module_base(process)
        assert base
        raw = (c.c_size_t * 65536)()
        if not pages.query_ws(handle, raw, c.sizeof(raw)):
            raise c.WinError(c.get_last_error())
        counts = Counter()
        for value in raw[1:raw[0] + 1]:
            rva = (value & ~4095) - base
            if rva == 0:
                counts["headers"] += 4096
            for name, (first_byte, last_byte) in image.items():
                if first_byte <= rva < last_byte:
                    counts[name] += 4096
                    break
        descendant = processes.total_working_set(process.pid)
        modules = pages.pages(handle)["images"]
        return dict(memory, image_pages=counts, image_total=sum(counts.values()),
                    images=dict(modules.most_common(12)), descendant_total=descendant["total"],
                    descendants=descendant["processes"])

    try:
        mounted.memory = measured
        with mounted.fixture(app, cli) as (home, files):
            if sampler:
                mounted.subprocess = SimpleNamespace(Popen=sampler.launch, check_output=subprocess.check_output,
                                                     PIPE=subprocess.PIPE)
            observed = mounted.measure(home, files, cli, settle, terminate=False)
    finally:
        mounted.memory = measure_memory
        mounted.subprocess = measure_subprocess
        if sampler:
            sampler.close()
    if sampler:
        print(json.dumps(dict(calls=sampler.calls, captured=sum(sampler.samples.values()))), flush=True)
    return observed, sampler.samples if sampler else None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("baseline", "cli", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    modes = parser.add_mutually_exclusive_group(required=True)
    modes.add_argument("--train", type=Path, help="Write the ILC symbol order file")
    modes.add_argument("--candidate", type=Path)
    parser.add_argument("--verify-order", type=Path, help="Report before/after PDB RVAs for an ILC order")
    parser.add_argument("--rounds", type=int, default=2)
    args = parser.parse_args()
    if args.verify_order:
        if not args.candidate:
            parser.error("--verify-order needs --candidate")
        names = args.verify_order.read_text(encoding="utf-8").splitlines()
        old = symbol_addresses(args.baseline.resolve(), names)
        new = symbol_addresses(args.candidate.resolve(), names)
        rows = [dict(name=name, original_rva=old[name], ordered_rva=new[name])
                for name in names if name in old and name in new]
        with args.output.open("x", encoding="utf-8") as log:
            for row in rows:
                print(json.dumps(row), file=log)
        print(json.dumps(dict(matched=len(rows), moved=sum(row["original_rva"] != row["ordered_rva"] for row in rows))))
        return
    prior_dpi = mounted.probe["set_dpi"](w.HANDLE(-4))
    assert prior_dpi and args.rounds > 0 and not args.output.exists()
    samples = Counter()
    try:
        with args.output.open("x", encoding="utf-8") as log:
            for trial in range(args.rounds):
                variants = [("baseline", args.baseline)]
                if args.candidate:
                    variants.append(("candidate", args.candidate))
                    if trial % 2:
                        variants.reverse()
                for mode, app in variants:
                    observed, trace = observe(app.resolve(), args.cli.resolve(), 3, bool(args.train))
                    if trace is not None:
                        samples.update(trace)
                    row = dict(trial=trial + 1, variant=mode, **observed)
                    print(json.dumps(row, ensure_ascii=False), file=log, flush=True)
        if args.train:
            symbols = symbol_order(args.baseline.resolve(), samples)
            assert len(symbols) >= 10, f"Insufficient profile: {sum(samples.values())} samples, {len(symbols)} symbols"
            args.train.write_bytes("".join(row["name"] + "\n" for row in symbols).encode())
            print(json.dumps(dict(samples=sum(samples.values()), unique_addresses=len(samples), symbols=len(symbols))))
    finally:
        mounted.probe["set_dpi"](prior_dpi)


if __name__ == "__main__":
    main()
