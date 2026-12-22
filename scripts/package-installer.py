"""Build the per-user win-x64 DeskKit MSI with WiX 4 and MSVC x64."""
import argparse
import os
import re
from pathlib import Path
from shutil import copyfile
import subprocess
import sys
import tempfile
from zipfile import ZipFile
import xml.etree.ElementTree as ET
from uuid import UUID

ROOT = Path(__file__).resolve().parents[1]
PAYLOAD = {"DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll"}
IDENTITY_NAMESPACE = "http://schemas.microsoft.com/appx/manifest/foundation/windows10"
COM_NAMESPACE = "http://schemas.microsoft.com/appx/manifest/com/windows10"
DESKTOP_NAMESPACE = "http://schemas.microsoft.com/appx/manifest/desktop/windows10/10"
EXTERNAL_NAMESPACE = "http://schemas.microsoft.com/appx/manifest/uap/windows10/10"
VIRTUALIZATION_NAMESPACE = "http://schemas.microsoft.com/appx/manifest/virtualization/windows10"
MENU_CLSID = "ba603162-dd2f-4e86-9940-f899065390ad"
MENU_ASSETS = ("StoreLogo.png", "Square150x150Logo.png", "Square44x44Logo.png")


def stage_identity(msix, dll, assets, directory, version):
    with ZipFile(msix) as package:
        if "AppxSignature.p7x" not in package.namelist() or not package.read("AppxSignature.p7x").startswith(b"PKCX"):
            raise ValueError("Desktop menu identity MSIX must have an external code signature")
        manifest = ET.fromstring(package.read("AppxManifest.xml"))
    identity = manifest.find(f"{{{IDENTITY_NAMESPACE}}}Identity")
    handler = manifest.find(f".//{{{COM_NAMESPACE}}}SurrogateServer/{{{COM_NAMESPACE}}}Class")
    item = manifest.find(f".//{{{DESKTOP_NAMESPACE}}}ItemType")
    verb = None if item is None else item.find(f"{{{DESKTOP_NAMESPACE}}}Verb")
    external = manifest.find(f".//{{{EXTERNAL_NAMESPACE}}}AllowExternalContent")
    item_types = [element for element in manifest.iter() if element.tag.rsplit("}", 1)[-1] == "ItemType"]
    handlers = list(manifest.iter(f"{{{COM_NAMESPACE}}}Class"))
    extensions = [element.get("Category") for element in manifest.iter() if element.tag.rsplit("}", 1)[-1] == "Extension"]
    excluded_keys = {element.text for element in manifest.iter(f"{{{VIRTUALIZATION_NAMESPACE}}}ExcludedKey")}
    excluded_directories = {element.text for element in manifest.iter(f"{{{VIRTUALIZATION_NAMESPACE}}}ExcludedDirectory")}
    expected = version + ".0" if version.count(".") == 2 else version
    if identity is not None and identity.get("Version") != expected:
        raise ValueError("Desktop menu MSIX version must match MSI product version")
    if (identity is None or identity.get("Name") != "DeskKit.PrimaryMenu" or
        identity.get("ProcessorArchitecture") != "x64" or
        handler is None or handler.get("Id", "").lower() != MENU_CLSID or
        handler.get("Path") != "DeskKit.DesktopPrimaryMenu.dll" or
        item is None or item.get("Type") != "DesktopBackground" or
        verb is None or verb.get("Clsid", "").lower() != MENU_CLSID or
        external is None or external.text != "true" or len(item_types) != 1 or len(handlers) != 1 or
        sorted(extensions) != ["windows.comServer", "windows.fileExplorerContextMenus"] or
        excluded_keys != {r"HKEY_CURRENT_USER\Software\DeskKit",
                          r"HKEY_CURRENT_USER\Software\Classes\DesktopBackground\Shell\DeskKit.DesktopMenu"} or
        excluded_directories != {r"$(KnownFolder:LocalAppData)\DeskKit", r"$(KnownFolder:RoamingAppData)\DeskKit"}):
        raise ValueError("Desktop menu identity manifest does not match DeskKit's desktop-only surrogate contract")
    # Add-AppxPackage verifies the signature and the publisher's trust in the target user's environment.
    dll_bytes = dll.read_bytes()
    pe_offset = int.from_bytes(dll_bytes[60:64], "little")
    if (dll_bytes[:2] != b"MZ" or dll_bytes[pe_offset:pe_offset + 6] != b"PE\0\0\x64\x86" or
        UUID(MENU_CLSID).bytes_le not in dll_bytes or b"DllGetClassObject" not in dll_bytes or
        "ModernEnabled".encode("utf-16-le") not in dll_bytes):
        raise ValueError("Desktop menu handler must be the matching win-x64 COM DLL with the enable-state contract")
    copyfile(msix, directory / "DeskKit.PrimaryMenu.msix")
    copyfile(dll, directory / "DeskKit.DesktopPrimaryMenu.dll")
    (directory / "Assets").mkdir()
    for name in MENU_ASSETS:
        copyfile(assets / name, directory / "Assets" / name)



def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", required=True, help="MSI product version, e.g. 1.0.0")
    parser.add_argument("--portable", type=Path, help="Use an existing portable ZIP instead of publishing")
    parser.add_argument("--wix", default="wix", help="WiX 4 executable")
    parser.add_argument("--identity-msix", type=Path, help="Externally signed DeskKit.PrimaryMenu MSIX")
    parser.add_argument("--identity-dll", type=Path, help="Matching x64 menu handler DLL")
    parser.add_argument("--identity-assets", type=Path, help="External location manifest logo directory")
    parser.add_argument("--cleanup-dll", type=Path, help="Use the prebuilt DeskKit installer cleanup DLL unchanged")
    parser.add_argument("--output", type=Path, default=ROOT / "publish/DeskKit-win-x64.msi")
    args = parser.parse_args()
    if (not re.fullmatch(r"[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,5}(?:\.[0-9]{1,5})?", args.version) or
            any(int(part) > limit for part, limit in zip(args.version.split("."), (255, 255, 65535, 65535)))):
        parser.error("Expected a numeric MSI version within 255.255.65535[.65535]")
    identity = (args.identity_msix, args.identity_dll, args.identity_assets)
    if any(identity) and not all(identity):
        parser.error("Provide all three identity inputs together")
    target = args.output.resolve()
    target.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
        directory = Path(tmp)
        archive = args.portable
        if archive is None:
            archive = directory / "portable.zip"
            subprocess.run([sys.executable, ROOT / "scripts/package-portable.py", "--output", archive],
                           env={**os.environ, "Version": args.version}, check=True)
        with ZipFile(archive) as bundle:
            if sorted(bundle.namelist()) != sorted(PAYLOAD | {"portable.flag"}):
                raise ValueError("Unexpected portable payload; check installer file list")
            app = bundle.read("DeskKit.exe")
            if any(switch.encode("utf-16-le") not in app for switch in ("--install-desktop-menu", "--upgrade-desktop-menu")):
                raise ValueError("DeskKit.exe predates the install desktop menu entry point; rebuild the portable package")
            for name in PAYLOAD:
                bundle.extract(name, directory)
        if all(identity):
            stage_identity(*identity, directory, args.version)
        cleanup = directory / "DeskKit.InstallerCleanup.dll"
        if args.cleanup_dll:
            copyfile(args.cleanup_dll, cleanup)
        else:
            for source in ("build-installer-cleanup.cmd", "InstallerShellCleanup.c"):
                copyfile(ROOT / "scripts" / source, directory / source)
            subprocess.run(["cmd.exe", "/d", "/c", "build-installer-cleanup.cmd"], cwd=directory, check=True)
        msi = directory / "DeskKit.msi"
        subprocess.run([args.wix, "build", ROOT / "scripts/DeskKit.wxs", "-arch", "x64", "-d",
                        f"ProductVersion={args.version}", "-d", f"Payload={directory}", "-d", f"ShellCleanup={cleanup}",
                        "-d", f"DesktopMenuIdentity={1 if all(identity) else 0}",
                        "-intermediateFolder", directory / "obj", "-o", msi], check=True)
        msi.replace(target)
    print(target)


if __name__ == "__main__":
    main()
