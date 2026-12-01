# Changelog

## [1.0.0] - 2026-12-01

### Added
- Initial release of **GamePack** for Windows 10/11 x64 (.NET 10 WPF).
- Multi-part archive detection and grouping (`ZIP`, `Split ZIP`, `RAR`, `RAR Multi-volume`, `RAR Legacy`, `7z`, `Split 7z`, `TAR`, `GZIP`, `BZIP2`, `XZ`, `ISO`).
- Pre-extraction validation (existence, readability, sequence check, disk space, safety limits, `7z t` integrity test).
- Safe extraction workflow with temporary staging, Path Traversal protection, cancellation, and atomic commit to `GamePack Library`.
- SQLite persistence for Library, Extraction Jobs, Archive Groups, Settings, and Logs, plus crash recovery (`Interrupted` job marking).
- Sanitized diagnostic report export.
- Unit and integration test suites (`GamePack.Core.Tests`, `GamePack.Application.Tests`, `GamePack.IntegrationTests`).
