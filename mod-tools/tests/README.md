# Synthetic integration tests

Run from the repository root:

```text
python -m unittest discover -s tests -v
```

Tests generate their data inside automatically cleaned temporary directories. No
game assets, real translations, fonts, private project files, or encryption keys
are included. The `synthetic-keys.json` fixture contains only `{"synthetic": true}`.

The local pack-writer test double records synthetic payloads and hashes. It does
**not** implement or validate the game's encryption format. These tests exercise
conversion orchestration, SCR table decoding, version bindings, manifests and
filesystem transactions; a real adapter still needs its own local validation.

Coverage includes:

- two genuinely different SCR text versions and bound derived resources, while
  preserving scene commands;
- different Mod IDs, resource counts, versions and base identities;
- install, upgrade, uninstall and rollback, including an explicitly trusted
  pre-receipt installation in its original directory;
- legal `enabled` changes and JSON reformatting, corrupt input and invalid
  metadata, required-resource and source-hash checks;
- conflicting enabled Mods, duplicate IDs, preservation of disabled Mods and
  author notices, and restoration after an injected final rename failure;
- traversal/case collisions, rejection of nested links and support for an
  explicitly selected Windows junction game root.

Windows junction checks use small temporary fixtures. On systems where link
creation is unavailable, the relevant test is reported as skipped rather than
silently treated as passed. No game, GPU process or distribution package is
launched or built by this suite.
