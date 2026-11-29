"""Synthetic installer/conversion integration tests; no game data or real keys.

The fake pack writer checks conversion orchestration, not TSUKIPK2 cryptography.
Run: python -m unittest discover -s tests -v
"""
import hashlib
import importlib.util
import json
import os
import shutil
from pathlib import Path
import subprocess
import struct
import sys
import tempfile
import unittest
from unittest import mock

ROOT = Path(__file__).resolve().parents[1]


def digest(data):
    return hashlib.sha256(data).hexdigest()


def put_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False), encoding="utf-8")


def get_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def snapshot(root):
    return {p.relative_to(root).as_posix(): digest(p.read_bytes())
            for p in root.rglob("*") if p.is_file()}


FAKE_PACK_WRITER = '''"""Synthetic test double: contains no game format implementation or secrets."""
from pathlib import Path
import hashlib,json
def load_keys(path):
    return json.loads(Path(path).read_text('utf-8'))
def write_pack(resources,output,keys):
    assert keys == {"synthetic": True}, "Only synthetic keys allowed"
    rows = [{"path": key, "sha256": hashlib.sha256(Path(path).read_bytes()).hexdigest(),
             "syntheticPayloadHex": Path(path).read_bytes().hex()}
            for key,path in resources]
    Path(output).write_bytes(b'TSUKIPK2' + bytes(68) + json.dumps(rows).encode('utf-8'))
    return rows
'''


class InstallerTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="tsukihime-mod-synthetic-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.project = self.root / "project"
        writer = self.project / "Tools" / "pack_product.py"
        writer.parent.mkdir(parents=True)
        writer.write_text(FAKE_PACK_WRITER, encoding="utf-8")
        self.keys = self.root / "synthetic-keys.json"
        put_json(self.keys, {"synthetic": True})
        self.game_a = self.make_game("base-a", b"synthetic-base-a")
        self.game_b = self.make_game("base-b", b"synthetic-base-b-longer")

    def make_game(self, name, content):
        game = self.root / name
        pak = game / "Runtime/Tsukihime_Data/StreamingAssets/game.pak"
        pak.parent.mkdir(parents=True)
        pak.write_bytes(b"TSUKIPK2" + content.ljust(68, b"_") + content)
        put_json(game / "player-save-marker.json", {"keep": "player-owned"})
        return game

    def profile(self, tag="v1", mod_id="test.chinese", game=None, count=2):
        game = game or self.game_a
        source = self.root / (tag + "-input")
        patch, derived = source / "patch", source / "derived"
        patch.mkdir(parents=True)
        derived.mkdir()
        resources = []
        for index in range(count):
            key = "Content/chapter.json" if index == 0 else "Support/test-%d.bin" % index
            data = (tag + " synthetic resource " + str(index)).encode("utf-8")
            path = "resource-%d.bin" % index
            folder = patch if index == 0 else derived
            (folder / path).write_bytes(data)
            resources.append({"key": key, "root": "patch" if index == 0 else "derived",
                              "path": path, "sha256": digest(data)})
        pak = game / "Runtime/Tsukihime_Data/StreamingAssets/game.pak"
        profile = {
            "format": 1,
            "mode": "mapped",
            "mod": {"format": 1, "id": mod_id, "name": "Synthetic " + tag, "version": tag,
                    "language": "zh-Hans", "baseChapterSha256": digest(game.name.encode())},
            "baseIdentity": {"bytes": pak.stat().st_size,
                             "headerSha256": digest(pak.read_bytes()[:76])},
            "resources": resources,
            "requiredResources": [r["key"] for r in resources],
            "derivedBindings": [],
        }
        profile_path = source / "profile.json"
        put_json(profile_path, profile)
        return profile_path, patch, derived

    def cli(self, *args, success=True):
        proc = subprocess.run([sys.executable, str(ROOT / "mod_tool.py"), *map(str, args)],
                              capture_output=True, text=True, encoding="utf-8")
        if success:
            self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)
            return json.loads(proc.stdout)
        self.assertNotEqual(proc.returncode, 0, proc.stdout + proc.stderr)
        return proc

    def convert(self, tag="v1", mod_id="test.chinese", game=None, count=2):
        profile, patch, derived = self.profile(tag, mod_id, game, count)
        output = self.root / (tag + "-converted")
        self.cli("convert", "--profile", profile, "--patch", patch, "--derived", derived,
                 "--project", self.project, "--keys", self.keys, "--output", output)
        return output

    def install(self, source, game=None):
        return self.cli("install", "--game", game or self.game_a, "--mod", source)

    def test_multi_version_upgrade_uninstall_and_rollback(self):
        before = (self.game_a / "player-save-marker.json").read_bytes()
        v1 = self.convert("v1", count=2)
        v2 = self.convert("v2", count=3)
        first = self.install(v1)
        target = Path(first["directory"])
        second = self.install(v2)
        self.assertEqual(get_json(target / "mod.json")["version"], "v2")
        self.assertEqual(get_json(Path(second["backup"]) / "mod.json")["version"], "v1")
        self.cli("rollback", "--game", self.game_a, "--backup", second["backup"])
        self.assertEqual(get_json(target / "mod.json")["version"], "v1")
        removed = self.cli("uninstall", "--game", self.game_a, "--id", "test.chinese")
        self.assertFalse(target.exists())
        self.cli("rollback", "--game", self.game_a, "--backup", removed["backup"])
        self.assertEqual(get_json(target / "mod.json")["version"], "v1")
        self.assertEqual((self.game_a / "player-save-marker.json").read_bytes(), before)

    def test_second_id_resource_count_and_base_are_real_inputs(self):
        mod = self.convert("alternate", "another.translation", self.game_b, count=1)
        receipt = get_json(mod / "conversion-receipt.json")
        self.assertEqual(len(receipt["resources"]), 1)
        untouched = snapshot(self.game_a)
        self.cli("install", "--game", self.game_a, "--mod", mod, success=False)
        self.assertEqual(snapshot(self.game_a), untouched)
        result = self.install(mod, self.game_b)
        self.assertEqual(get_json(Path(result["directory"]) / "mod.json")["id"], "another.translation")

    def test_corrupt_input_refused_before_replacing_existing_mod(self):
        source = self.convert()
        self.install(source)
        before = snapshot(self.game_a)
        (source / "mod.pak").write_bytes(b"damaged")
        self.cli("install", "--game", self.game_a, "--mod", source, success=False)
        self.assertEqual(snapshot(self.game_a), before)

    def test_legal_language_toggle_survives_backup_and_rollback(self):
        target = Path(self.install(self.convert())["directory"])
        manifest = get_json(target / "mod.json")
        manifest["enabled"] = False
        # The real launcher reserializes this file when switching to Japanese.
        (target / "mod.json").write_text(json.dumps(manifest, indent=4, sort_keys=True), encoding="utf-8")
        removed = self.cli("uninstall", "--game", self.game_a, "--id", "test.chinese")
        self.cli("rollback", "--game", self.game_a, "--backup", removed["backup"])
        self.assertIs(get_json(target / "mod.json")["enabled"], False)

    def test_manifest_semantics_and_enabled_type_cannot_be_tampered(self):
        source = self.convert()
        manifest = get_json(source / "mod.json")
        for field, value in [("enabled", "false"), ("id", "wrong.id"),
                             ("baseChapterSha256", "0" * 64)]:
            with self.subTest(field=field):
                altered = dict(manifest, **{field: value})
                put_json(source / "mod.json", altered)
                before = snapshot(self.game_a)
                self.cli("install", "--game", self.game_a, "--mod", source, success=False)
                self.assertEqual(snapshot(self.game_a), before)

    def test_metadata_must_fit_game_loader_and_windows_directory_rules(self):
        profile_path, patch, derived = self.profile()
        original = get_json(profile_path)
        invalid = [("id", "a" * 65), ("name", "n" * 201), ("version", "v" * 65),
                   ("language", "x" * 36), ("language", "zh Hans"),
                   ("id", "con"), ("id", "nul.txt"), ("id", "lpt1"),
                   ("id", "valid.")]
        for number, (field, value) in enumerate(invalid):
            with self.subTest(field=field, value=value):
                profile = json.loads(json.dumps(original))
                profile["mod"][field] = value
                put_json(profile_path, profile)
                output = self.root / ("invalid-metadata-%d" % number)
                self.convert_profile(profile_path, patch, derived, output, success=False)
                self.assertFalse(output.exists())

    def test_disabled_unrelated_mod_is_preserved(self):
        installed = self.install(self.convert("disabled"))
        target = Path(installed["directory"])
        manifest = get_json(target / "mod.json")
        manifest["enabled"] = False
        put_json(target / "mod.json", manifest)
        before = snapshot(target)
        other = self.convert("active", "other.translation", count=1)
        result = self.install(other)
        self.assertNotEqual(Path(result["directory"]), target)
        self.assertEqual(snapshot(target), before)
        self.cli("uninstall", "--game", self.game_a, "--id", "other.translation")
        self.assertEqual(snapshot(target), before)

    def test_enabled_conflict_refused_without_touching_existing_mod(self):
        self.install(self.convert())
        other = self.convert("other", "other.translation", count=1)
        before = snapshot(self.game_a)
        self.cli("install", "--game", self.game_a, "--mod", other, success=False)
        self.assertEqual(snapshot(self.game_a), before)

    def test_duplicate_id_in_two_installed_folders_is_refused(self):
        source = self.convert()
        target = Path(self.install(source)["directory"])
        shutil.copytree(target, target.parent / "old-copy")
        before = snapshot(self.game_a)
        self.cli("install", "--game", self.game_a, "--mod", source, success=False)
        self.assertEqual(snapshot(self.game_a), before)

    def test_rollback_from_unrelated_folder_is_refused(self):
        source = self.convert()
        before = snapshot(self.game_a)
        self.cli("rollback", "--game", self.game_a, "--backup", source, success=False)
        self.assertEqual(snapshot(self.game_a), before)

    def test_legacy_without_receipt_needs_profile_then_can_be_rolled_back(self):
        old = self.convert("legacy", count=1)
        receipt = get_json(old / "conversion-receipt.json")
        (old / "conversion-receipt.json").unlink()
        manifest = get_json(old / "mod.json")
        manifest["enabled"] = False
        put_json(old / "mod.json", manifest)
        legacy_profile = self.root / "legacy-trust.json"
        put_json(legacy_profile, {
            "format": 1, "mod": {k: v for k, v in manifest.items() if k != "enabled"},
            "baseIdentity": receipt["baseIdentity"], "files": snapshot(old)})
        # Simulate an already installed old release, retaining its original folder.
        target = self.game_a / "Mods/LegacyChinese"
        shutil.copytree(old, target)
        newer = self.convert("upgrade", count=3)
        before = snapshot(self.game_a)
        self.cli("install", "--game", self.game_a, "--mod", newer, success=False)
        self.assertEqual(snapshot(self.game_a), before)
        upgraded = self.cli("install", "--game", self.game_a, "--mod", newer,
                            "--legacy-profile", legacy_profile)
        self.assertEqual(Path(upgraded["directory"]), target)
        self.cli("rollback", "--game", self.game_a, "--backup", upgraded["backup"])
        restored = target
        self.assertEqual(get_json(restored / "mod.json")["version"], "legacy")
        self.assertIs(get_json(restored / "mod.json")["enabled"], False)
        self.assertEqual((restored / "mod.pak").read_bytes(), (old / "mod.pak").read_bytes())

    def test_final_rename_failure_restores_previous_install(self):
        installed = self.install(self.convert("old"))
        new = self.convert("new", count=3)
        target = Path(installed["directory"])
        before = snapshot(self.game_a)
        spec = importlib.util.spec_from_file_location("synthetic_mod_tool", ROOT / "mod_tool.py")
        tool = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(tool)
        real_replace = os.replace
        rejected = []

        def fail_once(source, destination):
            if Path(destination) == target and not rejected:
                rejected.append(True)
                raise PermissionError("synthetic final install rename failure")
            return real_replace(source, destination)

        with mock.patch.object(tool.os, "replace", side_effect=fail_once):
            with self.assertRaises(PermissionError):
                tool.install(new, self.game_a)
        self.assertTrue(rejected)
        self.assertEqual(snapshot(self.game_a), before)

    def test_nested_link_is_refused_without_following_it(self):
        source = self.convert()
        outside = self.root / "outside"
        outside.mkdir()
        marker = outside / "keep.txt"
        marker.write_bytes(b"must remain unchanged")
        link = source / "linked-directory"
        if os.name == "nt":
            result = subprocess.run(["cmd", "/c", "mklink", "/J", str(link), str(outside)],
                                    capture_output=True)
            if result.returncode:
                self.skipTest("Windows junction creation not available")
            self.addCleanup(lambda: link.rmdir() if link.exists() else None)
        else:
            link.symlink_to(outside, target_is_directory=True)
        before = snapshot(self.game_a)
        self.cli("install", "--game", self.game_a, "--mod", source, success=False)
        self.assertEqual(snapshot(self.game_a), before)
        self.assertEqual(marker.read_bytes(), b"must remain unchanged")

    @unittest.skipUnless(os.name == "nt", "Windows junction entry-point check")
    def test_explicit_game_root_junction_is_supported(self):
        entry = self.root / "game-entry"
        proc = subprocess.run(["cmd", "/c", "mklink", "/J", str(entry), str(self.game_a)],
                              capture_output=True)
        if proc.returncode:
            self.skipTest("Windows junction creation not available")
        self.addCleanup(lambda: entry.rmdir() if entry.exists() else None)
        source = self.convert()
        installed = self.install(source, entry)
        self.assertTrue(Path(installed["directory"]).is_relative_to(self.game_a))
        self.assertEqual(get_json(Path(installed["directory"]) / "mod.json")["id"], "test.chinese")

    def test_conversion_source_hash_failure_has_no_partial_output(self):
        profile, patch, derived = self.profile()
        (patch / "resource-0.bin").write_bytes(b"unexpected input")
        output = self.root / "bad-output"
        self.cli("convert", "--profile", profile, "--patch", patch, "--derived", derived,
                 "--project", self.project, "--keys", self.keys, "--output", output, success=False)
        self.assertFalse(output.exists())

    def test_resource_paths_cannot_escape_or_collide(self):
        profile_path, patch, derived = self.profile()
        original = get_json(profile_path)
        for kind in ["source traversal", "key traversal", "case collision"]:
            with self.subTest(kind=kind):
                value = json.loads(json.dumps(original))
                if kind == "source traversal":
                    value["resources"][0]["path"] = "../outside.bin"
                    (patch.parent / "outside.bin").write_bytes((patch / "resource-0.bin").read_bytes())
                elif kind == "key traversal":
                    value["resources"][0]["key"] = "Content/../outside.bin"
                else:
                    duplicate = dict(value["resources"][0])
                    duplicate["key"] = duplicate["key"].upper()
                    value["resources"].append(duplicate)
                put_json(profile_path, value)
                output = self.root / (kind.replace(" ", "-") + "-output")
                self.cli("convert", "--profile", profile_path, "--patch", patch, "--derived", derived,
                         "--project", self.project, "--keys", self.keys, "--output", output, success=False)
                self.assertFalse(output.exists())

    def test_author_notice_is_copied_unchanged_and_verified(self):
        profile_path, patch, derived = self.profile()
        notice = b"Synthetic author notice. This is test data, not a third-party license.\n"
        (patch / "notice.txt").write_bytes(notice)
        profile = get_json(profile_path)
        profile["notices"] = [{"root": "patch", "path": "notice.txt", "sha256": digest(notice),
                               "name": "AUTHORS.txt"}]
        put_json(profile_path, profile)
        output = self.root / "with-notice"
        self.convert_profile(profile_path, patch, derived, output)
        target = Path(self.install(output)["directory"])
        self.assertEqual((target / "AUTHORS.txt").read_bytes(), notice)
        before = snapshot(self.game_a)
        (output / "AUTHORS.txt").write_bytes(b"damaged notice")
        self.cli("install", "--game", self.game_a, "--mod", output, success=False)
        self.assertEqual(snapshot(self.game_a), before)

    def scr_profile(self, tag, lines):
        profile_path, patch, derived = self.profile(tag, count=2)
        encoded = [line.encode("utf-8") + b"\r\n" for line in lines]
        offsets = []
        position = 0
        for row in encoded:
            offsets.append(position)
            position += len(row)
        table = b"".join(struct.pack(">I", off) for off in offsets + [0xffffffff])
        strings = b"".join(encoded)
        # A minimal synthetic mrgd00 file: two sections with inline small offsets.
        source = (b"mrgd00" + struct.pack("<H", 2)
                  + struct.pack("<4H", 0, 0, 1, len(table))
                  + struct.pack("<4H", 0, len(table), 1, len(strings)) + table + strings)
        (patch / "SCR.mrg").write_bytes(source)
        base = self.project / "fixture-base.json"
        put_json(base, {"lines": [{"id": i, "ja": "Synthetic original " + str(i)}
                                 for i in range(len(lines))],
                        "scenes": [{"id": 1, "commands": [{"op": "DO_NOT_CHANGE", "args": [7]}]}]})
        profile = get_json(profile_path)
        profile["mode"] = "scr-mrg"
        profile["mod"]["baseChapterSha256"] = digest(base.read_bytes())
        profile["resources"] = profile["resources"][1:]
        profile["chapter"] = {
            "source": {"root": "patch", "path": "SCR.mrg", "sha256": digest(source)},
            "base": {"root": "project", "path": "fixture-base.json", "sha256": digest(base.read_bytes())},
            "outputKey": "Content/chapter.json", "repairs": []}
        profile["textSupport"] = {
            "forSourceSha256": digest(source),
            "files": [{k: v for k, v in profile["resources"][0].items() if k != "key"}]}
        put_json(profile_path, profile)
        return profile_path, patch, derived

    def convert_profile(self, profile, patch, derived, output, success=True):
        return self.cli("convert", "--profile", profile, "--patch", patch, "--derived", derived,
                        "--project", self.project, "--keys", self.keys, "--output", output,
                        success=success)

    def test_two_scr_versions_change_actual_text_and_preserve_commands(self):
        versions = [["合成示例甲", "合成示例乙"], ["新版合成示例一", "新版合成示例二"]]
        results = []
        for number, lines in enumerate(versions):
            profile, patch, derived = self.scr_profile("scr-%d" % number, lines)
            output = self.root / ("scr-output-%d" % number)
            self.convert_profile(profile, patch, derived, output)
            rows = get_json_from_fake_pack(output / "mod.pak")
            chapter = json.loads(bytes.fromhex(next(r["syntheticPayloadHex"] for r in rows
                                                   if r["path"] == "Content/chapter.json")))
            self.assertEqual([r["ja"] for r in chapter["lines"]], lines)
            self.assertEqual(chapter["scenes"], get_json(self.project / "fixture-base.json")["scenes"])
            results.append({r["path"]: r["sha256"] for r in rows})
        self.assertNotEqual(results[0]["Content/chapter.json"], results[1]["Content/chapter.json"])
        self.assertNotEqual(results[0]["Support/test-1.bin"], results[1]["Support/test-1.bin"])

    def test_scr_cache_binding_and_missing_required_resources_rejected(self):
        profile_path, patch, derived = self.scr_profile("scr-invalid", ["Synthetic one", "Synthetic two"])
        original = get_json(profile_path)
        for kind in ["wrong cache source", "missing output"]:
            with self.subTest(kind=kind):
                profile = json.loads(json.dumps(original))
                if kind == "wrong cache source":
                    profile["textSupport"]["forSourceSha256"] = "0" * 64
                else:
                    profile["requiredResources"].append("Support/missing.bin")
                put_json(profile_path, profile)
                output = self.root / kind.replace(" ", "-")
                self.convert_profile(profile_path, patch, derived, output, success=False)
                self.assertFalse(output.exists())


def get_json_from_fake_pack(path):
    return json.loads(path.read_bytes()[76:])


if __name__ == "__main__":
    unittest.main()
