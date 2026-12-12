# Changelog

## Unreleased · 2026-12-12

### Security (P0)
- Hardened `Backups.java` restore scope & archive validation:
  - Enforced strict world directory & metadata allowlisting (`{base, base_nether, base_the_end}`) even when `.zip.json` metadata is present, blocking tampered metadata attempts to overwrite `plugins/`, `mods/`, `config/`, or other non-world directories.
  - Added full pre-extraction validation (all path, metadata, scope, and target checks complete before any extraction or disk mutation).
  - Blocked absolute paths, directory traversal, Windows UNC/device paths, illegal filename characters, Windows reserved device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`), duplicate/case-insensitive path collisions, and abnormal compression ratios (ZIP bombs).
  - Added symlink and Windows NTFS junction/reparse-point detection (`Data.isLinkOrReparsePoint`) across backup, restore, and `Data.discardStage`.
  - Validated `restore-journal.json` temp/world paths on crash recovery, added interrupt cancellation support, and ensured partial rollback failures still restore remaining held dimensions.
- Hardened `Modpack.safeResolve` against Windows reserved device names and illegal filename characters.

### Fixes & Reliability (P1)
- Fixed Forge and NeoForge CLI/RPC installation timeout (`Main.rpcTimeoutMs` and `LocalRpcClient.DefaultTimeoutMs`) to use unified 20-minute timeouts for all server install, import, version-switch, backup/restore, and resource install commands, and distinguished RPC timeout from user cancellation.
- Hardened `Modded.prepare` process cleanup to terminate descendant installer processes cleanly on timeout or cancellation.
- Added deduplication (`TaskManager.submitUnique`) for async install, version-switch, import, modpack, resource-install, backup, and restore commands in `Daemon.java`, plus `supervisor.lock` contention checks (`OverlappingFileLockException`) across `Daemon`, `Backups`, and `Resources`.
- Upgraded `.github/workflows/build.yml` to run full Linux + Windows CI (including Gradle Wrapper LF/exec check, legacy UI class check, WPF Release publish, Chinese/space path CLI/Daemon smoke test, and WPF `--selftest` / `--acceptance`).
- Updated `.github/workflows/release.yml`, `packaging/windows/MSL.nsi`, and `packaging/windows/build.sh` to support dynamic `APP_VERSION`, clean stale `runtime/` on upgrade while preserving user data, reserve a non-blocking Authenticode code-signing hook (explicitly marking unsigned builds as `UNSIGNED`), and set executable bit on `msl.sh`.

### Documentation & Tests (P2)
- Added 6 new P0/P1/P2 JUnit regression tests covering positive world-directory authorization (`trusted-worlds.json`), journal validation, content SHA-256 restore fingerprints, TOCTOU staging, directory-entry zip limits, high-compression world round-trips, `TaskManager` cancelling deduplication, graceful shutdown & rollback waiting, `AssertionError` terminal state, and RFC 6890 documentation IPv4/IPv6 ranges (total Java JUnit: `:core:test` 28 passed, `:app:test` 41 passed / 2 skipped on Windows).
- Fixed `windows-ui/SelfTest.cs` to aggregate assertions, log backend shutdown failures, and return non-zero exit code (`1`) on any failure; updated `.github/workflows/build.yml` and `.github/workflows/release.yml` to run WPF CI verification and archive test reports.
- Synchronized `AGENTS.md`, `README.md`, `docs/ARCHITECTURE.md`, `docs/KNOWN-ISSUES.md`, `docs/MODPACK.md`, `docs/SECURITY.md`, `docs/TEST-REPORT.md`, and `packaging/windows/README.md` with actual verified code and test results.
