"""Build a signed, direct-install APK from the new player and verified story pack."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory
import zipfile


MANIFEST_ENTRY = "assets/moonlit/content-manifest.json"
PACK_ENTRY = "assets/moonlit/game.pak"
RELEASE_ID = "name='local.moonlit.full' versionCode='214' versionName='0.2.14'"


def command(*args):
    result = subprocess.run([str(arg) for arg in args], capture_output=True, encoding="utf-8", errors="replace")
    if result.returncode:
        raise RuntimeError(f"{Path(args[0]).name} exited with {result.returncode}: {result.stderr[-3000:]}")
    return result.stdout


def signing_certificate(report):
    match = re.search(r"certificate SHA-256 digest: ([0-9a-fA-F]{64})", report)
    if not match:
        raise ValueError("Could not identify the APK signing certificate")
    return match[1].lower()


def embed_resources(player, previous, unsigned, manifest_file):
    zipfile.ZIP64_LIMIT = 0xFFFFFFFF
    with (zipfile.ZipFile(player) as source,
          zipfile.ZipFile(previous) as prior,
          zipfile.ZipFile(unsigned, "w", allowZip64=False) as target):
        manifest = json.loads(prior.read(MANIFEST_ENTRY))
        expected = json.loads(manifest_file.read_text("utf-8-sig"))
        if manifest != expected or prior.getinfo(PACK_ENTRY).file_size != manifest["bytes"]:
            raise ValueError("The previous APK does not contain the verified story pack")

        for entry in source.infolist():
            name = entry.filename
            old_signature = name.startswith("META-INF/") and name.upper().endswith(
                (".RSA", ".DSA", ".EC", ".SF", "/MANIFEST.MF"))
            if name.startswith("assets/moonlit/") or old_signature:
                continue
            entry.extra = b""
            target.writestr(entry, source.read(name))

        target.writestr(MANIFEST_ENTRY, prior.read(MANIFEST_ENTRY), compress_type=zipfile.ZIP_STORED)
        payload = zipfile.ZipInfo(PACK_ENTRY)
        # zipfile infers ZIP64 if a declared size grows by its 5% estimate.
        # The entry is stored and its exact streamed size is within ZIP32.
        digest = hashlib.sha256()
        with prior.open(PACK_ENTRY) as source_pack, target.open(payload, "w") as target_pack:
            for block in iter(lambda: source_pack.read(8 << 20), b""):
                target_pack.write(block)
                digest.update(block)
        if digest.hexdigest() != manifest["sha256"]:
            raise ValueError("The previous APK story pack failed its SHA-256 check")

    if unsigned.stat().st_size >= 0xFFFFFFFF - (1024 * 1024):
        raise ValueError("Insufficient ZIP32 signing headroom")
    return manifest


def package(args):
    credential = args.keystore
    if not credential.is_file() or "MOONLIT_SIGN_PASS" not in os.environ:
        raise RuntimeError("The existing signing credential is unavailable")
    if args.output.exists():
        raise FileExistsError(args.output)

    release_id = ("name='local.moonlit.bilingual' versionCode='215' versionName='0.2.15'"
                  if args.bilingual else RELEASE_ID)
    tools = args.build_tools
    if release_id not in command(tools / "aapt2.exe", "dump", "badging", args.player):
        raise ValueError("The player does not have the expected application ID and release version")
    signer = [args.java, "-Xmx2048m", "-jar", tools / "lib/apksigner.jar"]
    previous_report = command(*signer, "verify", "--print-certs", args.previous)
    previous_certificate = signing_certificate(previous_report)
    with TemporaryDirectory(prefix="android-sign-", dir=args.output.parent) as directory:
        work = Path(directory)
        unsigned = work / "unsigned.apk"
        aligned = work / "aligned.apk"
        signed = work / "signed.apk"
        manifest = embed_resources(args.player, args.previous, unsigned, args.manifest)
        print("Embedded the complete, verified story pack.", flush=True)
        command(tools / "zipalign.exe", "-P", "16", "-f", "4", unsigned, aligned)
        unsigned.unlink()
        command(*signer, "sign", "--ks", credential, "--ks-key-alias", args.alias,
                "--ks-pass", "env:MOONLIT_SIGN_PASS", "--v1-signing-enabled", "false",
                "--v2-signing-enabled", "true", "--v3-signing-enabled", "true",
                "--v4-signing-enabled", "false", "--out", signed, aligned)
        aligned.unlink()
        verified = command(*signer, "verify", "--verbose", "--print-certs", signed)
        if signing_certificate(verified) != previous_certificate:
            raise ValueError("The new APK certificate differs from the installed release")
        for version in (2, 3):
            if not re.search(fr"Verified using v{version} scheme.*: true", verified):
                raise ValueError(f"Missing v{version} APK signature")
        command(tools / "zipalign.exe", "-c", "-P", "16", "4", signed)
        badging = command(tools / "aapt2.exe", "dump", "badging", signed)
        if release_id not in badging or "native-code: 'arm64-v8a' 'x86_64'" not in badging:
            raise ValueError("Unexpected application ID, version or Android architecture")
        if "application-debuggable" in badging:
            raise ValueError("The new APK is marked debuggable")

        with zipfile.ZipFile(signed) as apk:
            info = apk.getinfo(PACK_ENTRY)
            if info.compress_type != zipfile.ZIP_STORED or info.file_size != manifest["bytes"]:
                raise ValueError("The game pack cannot be directly mounted")
            with apk.open(info) as stream:
                if hashlib.file_digest(stream, "sha256").hexdigest() != manifest["sha256"]:
                    raise ValueError("The final APK story pack failed its SHA-256 check")
            for entry in apk.infolist():
                if entry != info:
                    apk.read(entry)
        with signed.open("rb") as stream:
            sha256 = hashlib.file_digest(stream, "sha256").hexdigest()
        signed.rename(args.output)
        # A rename on the same volume preserves the signing directory's private ACL.
        command("icacls.exe", args.output, "/reset")

    args.output.with_suffix(".apk.sha256").write_text(sha256 + "  " + args.output.name + "\n", encoding="utf-8")
    args.output.with_suffix(".apk.verified.txt").write_text(
        badging.splitlines()[0] + "\n" + verified, encoding="utf-8")
    print(json.dumps({"bytes": args.output.stat().st_size, "sha256": sha256, "file": str(args.output)},
                     ensure_ascii=False), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("build-tools", "java", "player", "previous", "manifest", "output", "keystore"):
        parser.add_argument("--" + option, type=Path, required=True)
    parser.add_argument("--alias", required=True)
    parser.add_argument("--bilingual", action="store_true")
    package(parser.parse_args())
