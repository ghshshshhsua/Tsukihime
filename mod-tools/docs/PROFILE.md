# Conversion profiles

Installation and conversion are separate. Installation uses Python 3.11+ and its standard library. Conversion additionally requires a **trusted local adaptation project** providing `Tools/pack_product.py` with `load_keys(path)` and authenticated `write_pack(entries, target, keys)` APIs. Supply your own local keys with `--keys`. Neither that project, keys, fonts, translation, images nor SDK outputs are included here.

```
python mod_tool.py convert --profile PROFILE.json --patch PATCH_ROOT --derived DERIVED_ROOT --project LOCAL_PROJECT --keys LOCAL_KEYS.json --output NEW_MOD_DIRECTORY
```

`examples/profile.synthetic.json` is a template, **not a usable patch adapter**. Its hashes are placeholders. Tests generate two independently translated SCR fixtures and separate derived support bytes; they do not demonstrate compatibility with a second real-world patch or validate rendering.

## Schema 1

- `format`: `1`.
- `mode`: `mapped` or `scr-mrg`. Unknown formats are rejected.
- `mod`: `id`, `name`, `version`, `language`, `baseChapterSha256`. `format:1` and `enabled:true` are defaults. The id is a lowercase filesystem-safe identifier. This describes the PC Mod, not the emulator title id.
- `baseIdentity`: `{bytes, headerSha256}` from `inspect-game --game GAME`. This is a version fingerprint of the resource container header and length, **not a full-file authenticity claim**.
- `resources`: explicit `{key, root, path, sha256}` mappings. Root is `patch`, `derived` or `project`; path is relative to the corresponding CLI directory. Keys must start with `Content/` or `Support/`. Duplicate keys, including case-only duplicates, are rejected. Every source checksum is checked. All resulting packages must include `Content/chapter.json`.
- `requiredResources`: resource keys that this adapter considers mandatory.
- `derivedBindings`: optional additional `{root,path,sha256}` inputs to verify. Omitted root means `derived`.
- `notices`: optional `{root,path,sha256,name}` records. Name is a single `.txt`, `.md` or `.pdf` filename. Include original authorship and license notices required by your source patch.

`mapped` requires a complete, already adapted resource map. It is appropriate when another adapter has generated PC resources; it is not an automatic decoder for arbitrary emulator files.

## SCR text-table mode

`scr-mrg` directly reads the indexed `mrgd00` UTF-8/CRLF text table used by the supported CHS family. It validates offsets and UTF-8, requires coverage of every used base line id, and replaces only `lines[].ja`. Original scene commands, branches, resource identities and other chapter fields are preserved. It does not execute IPS code or decode arbitrary archives.

Add `chapter`:

- `source`: `{root,path,sha256}` for the actual new SCR file.
- `base`: `{root,path,sha256}` for the matching original PC chapter. Its hash must equal `mod.baseChapterSha256`.
- `outputKey`: defaults to `Content/chapter.json`; do not also map that key in `resources`.
- `outputSha256`: optional expected converted chapter hash.
- `repairs`: optional explicit `{id,before,after}` corrections. Each before-value must match exactly; no built-in translation correction or version-specific prose is applied.

Add `textSupport` with `forSourceSha256` equal to the actual SCR checksum, plus `files`, an explicit list of `{root,path,sha256}` for this version's generated font/layout support. These files must also appear in `resources`. This binds the supplied prepared data to the declared input version; **it cannot establish that arbitrary font or paragraph data was correctly generated**. The adapting agent must verify glyph coverage, ruby/line layout, required atlases/font bundles, translated UI dimensions and actual runtime rendering. No old version's derived data is selected automatically.

To adapt another emulator patch, identify its archive/text format and source version; regenerate its translated images, UI map, fonts and prepared paragraphs in the local project; record the resulting resources and input bindings; then run conversion and actual game checks. A different format needs a new reviewed decoder. A profile alone cannot make incompatible resources compatible.

## Receipts and legacy migration

Conversion emits `mod.pak`, `mod.json`, supplied notices and `conversion-receipt.json` (format 2). The receipt records immutable manifest fields, base identity, file checksums, resource checksums and profile hash. Only `mod.json.enabled` and JSON serialization may change during normal language switching. Receipts are integrity records, not publisher signatures.

Old format-1 receipts are accepted when their recorded manifest bytes still match. An unreceipted old Mod, or an old receipt whose manifest was reformatted/toggled, needs an explicit trusted `--legacy-profile` containing `{format:1,mod,baseIdentity,files}`. Here `mod` is the complete original manifest **without enabled**, and `files` maps every installed payload filename to its checksum. Do not create that profile from an unverified download merely to bypass validation.

Upgrades retain the existing directory for the same Mod id (including older directory names). Backups live outside `Mods`, alongside a receipt record used by rollback. Conflicting enabled Mods are refused rather than silently changed. A failed final rename restores the previous directory. Abrupt process/power termination is not an atomic filesystem transaction across both renames; the complete backup remains available under `ModBackups` for explicit rollback.
