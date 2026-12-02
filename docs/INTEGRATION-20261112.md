# Local integration — November 12, 2026

The latest source, README, workflow documentation, tests and examples from `Pika-work` were integrated into `/Users/igayeon/Documents/GitHub/Pika`. The original repository's `.github/` workflows, `yak/` metadata and example index were retained; both source trees now include them. Git history and the original `.venv` were preserved. No commit, push or package publication was performed.

## Rhino reference audit

`~/Library/Application Support/McNeel/Rhinoceros/8.0/Plug-ins/Grasshopper (b45a29b1-4343-4035-989e-044e8580d9cf)/Libraries/Pika.ghlink` points to:

```
/Users/igayeon/Documents/GitHub/Pika/build/pika-20261108-202733-acfde87d
```

Despite that folder's November 8 name, its `Pika.gha` is byte-for-byte identical to the November 12 production binary in `Pika-work/build/pika-20261112-091715-4cc1bb02/`. Both Python helpers also match. The binary SHA-256 is:

```
c306babf8de8e9b1f547804f866f8a3c656b25483f228007d2f30e3fb2865849
```

The link and referenced folder were preserved unchanged. No running Rhino application or connected MCP slot was found during this audit, so this verifies the configured next-load location and file contents, not a live loaded assembly or a fresh Grasshopper solve.

## Cleanup and recovery

Unreferenced older build directories were archived outside the repository before removal. The archive contents were checked against SHA-256 hashes before cleanup. The current linked build, the latest working-copy production/check builds and the latest distribution package were retained.

Backup and per-file audit manifest:

```
/Users/igayeon/Documents/ChatGPT/Building GH template/integration-20261112/original-before-integration.tar.gz
/Users/igayeon/Documents/ChatGPT/Building GH template/integration-20261112/manifest.json
```

To recover, extract the archive into a separate temporary folder and select the desired files; do not extract over an active installation. Archive paths are relative to the original Pika repository.

The sibling `Test_Package_Mac_2026-11-02/` and `Test_PackageMac_2026-11-02.zip` were preserved and their file hashes checked before and after integration.

The November 12 distribution ZIP remains the original artifact. Its INSTALL.txt describes the state when it was packaged (before this integration); this audit supersedes the statement that the original GitHub source has not been modified. Its binary already matches the configured Rhino reference.

## Validation scope

Source equality, backup hashes, protected-file hashes and diff whitespace checks were verified as part of integration. The existing November 12 record reports 137 layout/inverter and 43 geometry checks on .NET 10.0.8; those C# checks were not rerun during this filesystem integration. Use `scripts/run_layout_inverter_checks.py` inside Rhino to repeat them.
