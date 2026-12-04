"""Run separately on the host and Sandbox, with a control-only mapped directory."""

import argparse
import ctypes as c
from ctypes import wintypes as w
from datetime import datetime, timedelta
from hashlib import sha256
import json
import os
from pathlib import Path
import select
import socket
import struct
import subprocess
import threading
import time
from urllib.request import ProxyHandler, Request, build_opener
import xml.etree.ElementTree as xml
from zipfile import ZipFile
import zlib

from calendar_window import api, child, is_window, owned, process_windows, send, text
from portable_fixture import prepare_empty_layout
from settings_window import WIDGETS, select_page


FOLDER_ID = "deskkit-widget-test"
NOTE_TITLE = "Syncthing 双端便签"
GUEST_PORT = 43121
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)


def await_result(check, description, timeout=35):
    until = time.monotonic() + timeout
    while time.monotonic() < until:
        if value := check():
            return value
        time.sleep(.1)
    raise AssertionError(description)


def write_json(path, value):
    staged = path.with_suffix(".partial")
    staged.write_text(json.dumps(value, ensure_ascii=False), encoding="utf-8")
    staged.replace(path)


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8")) if path.exists() else None


def checksum(path):
    return sha256(path.read_bytes()).hexdigest()


class Provider:
    def __init__(self, executable, workspace):
        self.executable = executable
        self.home = workspace / "provider"
        self.file = self.home / "config.xml"
        self.process = None
        self.local_http = build_opener(ProxyHandler({}))
        subprocess.run([executable, "generate", "--home", self.home, "--no-port-probing"],
                       check=True, capture_output=True, timeout=15)
        self.config = xml.parse(self.file)
        self.identity = self.config.getroot().find("device").attrib["id"]
        self.api_key = self.config.getroot().findtext("gui/apikey")
        assert self.identity and self.api_key
        with socket.socket() as local:
            local.bind(("127.0.0.1", 0))
            self.port = local.getsockname()[1]

    def start(self, share, peer, listener, dial):
        config = self.config.getroot()
        for old in config.findall("folder"):
            config.remove(old)
        folder = xml.Element("folder", id=FOLDER_ID, label="DeskKit isolated snapshots",
                             path=str(share), type="sendreceive", filesystemType="basic",
                             rescanIntervalS="2", fsWatcherEnabled="true", fsWatcherDelayS="1",
                             ignorePerms="true", autoNormalize="true")
        for identity in (self.identity, peer):
            xml.SubElement(folder, "device", id=identity)
        config.insert(0, folder)
        device = xml.SubElement(config, "device", id=peer, name="DeskKit fixture peer")
        xml.SubElement(device, "address").text = dial
        config.find("gui/address").text = f"127.0.0.1:{self.port}"
        options = config.find("options")
        for name, value in {
            "listenAddress": listener, "globalAnnounceEnabled": "false", "localAnnounceEnabled": "false",
            "natEnabled": "false", "relaysEnabled": "false", "startBrowser": "false",
            "autoUpgradeIntervalH": "0", "urAccepted": "-1", "crashReportingEnabled": "false",
            "announceLANAddresses": "false", "reconnectionIntervalS": "5",
        }.items():
            for node in options.findall(name):
                options.remove(node)
            xml.SubElement(options, name).text = value
        self.config.write(self.file, encoding="utf-8")
        with (self.home / "session.log").open("wb") as log:
            self.process = subprocess.Popen([self.executable, "serve", "--home", self.home,
                                             "--no-browser", "--no-restart", "--no-upgrade", "--no-port-probing"],
                                            stdout=log, stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW)
        await_result(lambda: self.request("system/ping"), "Local provider API was not available", 20)

    def request(self, endpoint, method="GET"):
        request = Request(f"http://127.0.0.1:{self.port}/rest/{endpoint}",
                          headers={"X-API-Key": self.api_key}, method=method)
        try:
            with self.local_http.open(request, timeout=2) as response:
                content = response.read()
                return json.loads(content) if content else True
        except OSError:
            return None

    def connection(self, peer):
        response = self.request("system/connections")
        return response.get("connections", {}).get(peer, {}) if response else {}

    def disconnected(self, peer):
        return (self.process.poll() is None and self.request("system/ping") and
                not self.connection(peer).get("connected"))

    def close(self):
        if self.process is None:
            return
        if self.process.poll() is None:
            self.request("system/shutdown", "POST")
            try:
                self.process.wait(timeout=8)
            except subprocess.TimeoutExpired:
                self.process.kill()
                self.process.wait(timeout=5)


class TestLink:
    """Forward the real peer's TLS connection, with a controllable TCP interruption."""

    def __init__(self, guest_ip):
        self.target = (guest_ip, GUEST_PORT)
        self.listener = socket.socket()
        self.listener.bind(("127.0.0.1", 0))
        self.listener.listen()
        self.listener.settimeout(.4)
        self.port = self.listener.getsockname()[1]
        self.enabled = True
        self.done = False
        self.live = set()
        self.lock = threading.Lock()
        self.worker = threading.Thread(target=self.accept, daemon=True)
        self.worker.start()

    def accept(self):
        while not self.done:
            try:
                incoming, _ = self.listener.accept()
            except TimeoutError:
                continue
            except OSError:
                break
            with self.lock:
                if not self.enabled:
                    incoming.close()
                    continue
            threading.Thread(target=self.forward, args=(incoming,), daemon=True).start()

    def forward(self, incoming):
        with incoming:
            try:
                with socket.create_connection(self.target, timeout=2) as remote:
                    pair = incoming, remote
                    with self.lock:
                        if not self.enabled:
                            return
                        self.live.add(pair)
                    try:
                        for endpoint in pair:
                            endpoint.settimeout(2)
                        while not self.done:
                            readers, _, _ = select.select(pair, [], [], 1)
                            for origin in readers:
                                data = origin.recv(65536)
                                if not data:
                                    return
                                (remote if origin is incoming else incoming).sendall(data)
                    finally:
                        with self.lock:
                            self.live.discard(pair)
            except OSError:
                return

    def switch(self, enabled):
        with self.lock:
            self.enabled = enabled
            if not enabled:
                for pair in self.live:
                    for endpoint in pair:
                        try:
                            endpoint.shutdown(socket.SHUT_RDWR)
                        except OSError:
                            pass

    def close(self):
        self.done = True
        self.switch(False)
        self.listener.close()
        self.worker.join(2)


def list_contains(control, expected):
    buffer = c.create_unicode_buffer(512)
    values = []
    for index in range(send(control, 0x18B, 0, 0)):
        if send(control, 0x189, index, c.addressof(buffer)) >= 0:
            values.append(buffer.value)
    return all(any(value in item for item in values) for value in expected)


def png():
    def chunk(name, data):
        return struct.pack(">I", len(data)) + name + data + struct.pack(">I", zlib.crc32(name + data))

    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 1, 1, 8, 6, 0, 0, 0)) +
            chunk(b"IDAT", zlib.compress(b"\x00\x00\x80\xff\xff")) + chunk(b"IEND", b""))


class DeskKit:
    def __init__(self, archive, workspace):
        self.portable = workspace / "portable"
        self.share = workspace / "shared"
        self.outbox = self.share / "DeskKit-Widgets"
        self.outbox.mkdir(parents=True)
        self.data = self.portable / "data"
        self.portable.mkdir()
        with ZipFile(archive) as payload:
            assert set(payload.namelist()) == {"DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll", "portable.flag"}
            payload.extractall(self.portable)
        prepare_empty_layout(self.portable)
        write_json(self.data / "settings.json", {"widgets": {"sync_directory": str(self.share)}})
        self.process = None
        self.tray = None

    def command(self, kind, *arguments):
        return subprocess.check_output([self.portable / "deskkit-cli.exe", kind, self.data, *arguments],
                                       encoding="utf-8", timeout=10).strip()

    def seed(self, workspace):
        identity = self.command("--note", "add", NOTE_TITLE, "host initial note")
        self.command("--todo", "add", "default", "host initial todo")
        self.add_event("host initial event")
        picture = workspace / "fixture.png"
        picture.write_bytes(png())
        self.command("--note", "attach", identity, picture)
        return identity, checksum(picture)

    def add_event(self, title):
        start = int((datetime.now() + timedelta(days=2)).timestamp())
        self.command("--event", "add", title, str(start), str(start + 600))

    def start(self):
        self.process = subprocess.Popen([self.portable / "DeskKit.exe"], cwd=self.portable)
        self.tray = owned(self.process, "DeskKit.Tray")
        assert post(self.tray, 0x111, 7, 0)
        self.todo = owned(self.process, "#32770", "待办", descendants=True)
        assert post(self.tray, 0x111, 10, 0)
        self.calendar = owned(self.process, "#32770", "桌面月历", descendants=True)
        control = child(self.calendar, 8)
        assert control and post(self.calendar, 0x111, 8, control)
        info = json.loads(subprocess.check_output([self.portable / "deskkit-cli.exe", "--ping-host"],
                                                 encoding="utf-8", timeout=5))
        assert info["isWindow"] and info["bottomLayer"]

    def publish(self):
        before = set(self.outbox.glob("snapshot-*.zip"))
        assert post(self.tray, 0x111, 12, 0)
        settings = owned(self.process, "#32770", "设置中心")
        select_page(settings, WIDGETS)
        send(settings, 0x111, 203, 0)
        published = text(child(settings, 204))
        assert published == "已发布本机快照。", published
        send(settings, 0x111, 2, 0)
        await_result(lambda: not is_window(settings), "Settings did not close")
        new_files = set(self.outbox.glob("snapshot-*.zip")) - before
        assert len(new_files) == 1
        archive = new_files.pop()
        return dict(name=archive.name, sha256=checksum(archive))

    def observe(self, expected):
        def widgets():
            notes = process_windows(self.process.pid, "DeskKit.Note", NOTE_TITLE)
            if not notes:
                return False
            body = c.create_unicode_buffer(512)
            send(child(notes[0], 302), 0x0D, len(body), c.addressof(body))
            if body.value != expected["body"]:
                return False
            return (list_contains(child(self.todo, 104), expected["todos"]) and
                    list_contains(child(self.calendar, 10), expected["events"]))

        incoming = self.outbox / expected["archive"]["name"]
        await_result(incoming.is_file, "Syncthing did not deliver the expected snapshot")
        assert checksum(incoming) == expected["archive"]["sha256"], "Snapshot bytes differ across peers"
        await_result(widgets, f"Running widgets did not apply {expected['body']}")
        images = list((self.data / "images").glob("*.png"))
        assert any(checksum(image) == expected["picture"] for image in images), "Original picture differs"
        assert self.process.poll() is None and is_window(self.todo) and is_window(self.calendar)
        assert not (self.data / ".widget-sync-pending.json").exists()

    def close(self):
        if self.process is None or self.process.poll() is not None:
            return
        try:
            assert self.tray and post(self.tray, 0x111, 2, 0)
            assert self.process.wait(timeout=6) == 0
        finally:
            if self.process.poll() is None:
                self.process.kill()
                self.process.wait(timeout=5)


def next_revision(previous, archive, body, todo, event):
    return dict(previous, archive=archive, body=body, todos=[*previous["todos"], todo],
                events=[*previous["events"], event])


def guest(args, provider, app):
    control = args.control
    host = await_result(lambda: read_json(control / "host.json"), "Host test identity was missing", 65)
    provider.start(app.share, host["id"], f"tcp://{args.listen_ip}:{GUEST_PORT}", "tcp://127.0.0.1:1")
    app.start()
    write_json(control / "guest.json", dict(id=provider.identity, ip=args.listen_ip, pid=app.process.pid))

    def receive(sequence):
        path = control / f"request-{sequence}.json"
        return await_result(lambda: read_json(path), f"Host phase {sequence} was missing", 65)

    def reply(sequence, **result):
        write_json(control / f"reply-{sequence}.json", dict(pid=app.process.pid, **result))

    first = receive(1)
    app.observe(first)
    connection = provider.connection(host["id"])
    assert connection.get("connected") and connection.get("type") == "tcp-server", connection
    app.command("--note", "edit", first["note"], NOTE_TITLE, "guest return note")
    app.command("--todo", "add", "default", "guest return todo")
    app.add_event("guest return event")
    second = next_revision(first, app.publish(), "guest return note", "guest return todo", "guest return event")
    displayed_note = c.create_unicode_buffer(128)
    windows = process_windows(app.process.pid, "DeskKit.Note", NOTE_TITLE)
    assert len(windows) == 1
    send(child(windows[0], 302), 0x0D, len(displayed_note), c.addressof(displayed_note))
    assert displayed_note.value
    reply(1, incoming=first["archive"], outgoing=second, direct_connection=connection["type"])

    offline = receive(2)
    await_result(lambda: provider.disconnected(host["id"]), "Guest provider stayed connected or failed")
    assert not (app.outbox / offline["archive"]["name"]).exists(), "Snapshot unexpectedly arrived offline"
    windows = process_windows(app.process.pid, "DeskKit.Note", NOTE_TITLE)
    assert len(windows) == 1
    current = c.create_unicode_buffer(128)
    send(child(windows[0], 302), 0x0D, len(current), c.addressof(current))
    assert current.value == displayed_note.value and current.value != offline["body"]
    assert not list_contains(child(app.todo, 104), offline["todos"][-1:])
    reply(2, disconnected=True, unpublished_snapshot_absent=True, note_unchanged=True)

    online = receive(3)
    await_result(lambda: provider.connection(host["id"]).get("connected"), "Guest did not reconnect")
    app.observe(online)
    reply(3, automatic_import=True, incoming=online["archive"], direct_connection=provider.connection(host["id"])["type"])


def host(args, provider, app):
    control = args.control
    write_json(control / "host.json", dict(id=provider.identity))
    guest_info = await_result(lambda: read_json(control / "guest.json"), "Sandbox peer was not ready", 80)
    with_test_link = TestLink(guest_info["ip"])
    try:
        provider.start(app.share, guest_info["id"], "tcp://127.0.0.1:0", f"tcp://127.0.0.1:{with_test_link.port}")
        peer = guest_info["id"]
        connected = await_result(lambda: (record if (record := provider.connection(peer)).get("connected") else None),
                                 "Peer-to-peer TCP/TLS connection was not established", 40)
        assert connected["type"] == "tcp-client"
        note, picture = app.seed(args.workspace)
        app.start()
        first = dict(note=note, picture=picture, archive=app.publish(), body="host initial note",
                     todos=["host initial todo"], events=["host initial event"])

        def exchange(sequence, payload):
            write_json(control / f"request-{sequence}.json", payload)
            result = await_result(lambda: read_json(control / f"reply-{sequence}.json"),
                                  f"Sandbox phase {sequence} did not finish", 65)
            assert result["pid"] == guest_info["pid"]
            return result

        received = exchange(1, first)
        assert received["incoming"] == first["archive"]
        app.observe(received["outgoing"])

        disconnected_at = time.monotonic()
        with_test_link.switch(False)
        await_result(lambda: provider.disconnected(peer), "Host provider stayed connected or failed")
        app.command("--note", "edit", note, NOTE_TITLE, "host offline revision")
        app.command("--todo", "add", "default", "host offline todo")
        app.add_event("host offline event")
        third = next_revision(received["outgoing"], app.publish(), "host offline revision", "host offline todo", "host offline event")
        time.sleep(4)
        offline = exchange(2, third)
        assert offline["disconnected"] and offline["unpublished_snapshot_absent"] and offline["note_unchanged"]
        assert provider.disconnected(peer)
        restored_at = time.monotonic()
        with_test_link.switch(True)
        await_result(lambda: provider.connection(peer).get("connected"), "Host did not reconnect", 40)
        restored = exchange(3, third)
        assert restored["automatic_import"] and restored["incoming"] == third["archive"]
        out = dict(transport=[connected["type"], received["direct_connection"], restored["direct_connection"]],
                   pids=[app.process.pid, guest_info["pid"]], immutable_snapshots=[first["archive"], received["outgoing"]["archive"], third["archive"]],
                   original_picture_sha256=picture, disconnected_seconds=round(restored_at - disconnected_at, 2),
                   reconnected_and_applied_seconds=round(time.monotonic() - restored_at, 2),
                   offline=offline, running_host=True, running_guest=True)
        write_json(control / "evidence.json", out)
        print(json.dumps(out, ensure_ascii=False))
    finally:
        with_test_link.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("role", choices=("host", "guest"))
    parser.add_argument("--provider", type=Path, required=True)
    parser.add_argument("--bundle", type=Path, required=True)
    parser.add_argument("--workspace", type=Path, required=True)
    parser.add_argument("--control", type=Path, required=True)
    parser.add_argument("--listen-ip")
    args = parser.parse_args()
    if args.role == "guest" and (not args.listen_ip or os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount"):
        parser.error("Guest requires the Windows Sandbox account and its private listen address")
    assert not args.workspace.exists() and args.control.is_dir()
    args.workspace.mkdir()
    provider = Provider(args.provider, args.workspace)
    app = DeskKit(args.bundle, args.workspace)
    try:
        (guest if args.role == "guest" else host)(args, provider, app)
    finally:
        try:
            app.close()
        finally:
            provider.close()


if __name__ == "__main__":
    main()
