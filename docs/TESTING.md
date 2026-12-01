# Testing Guide

## Test Projects

- `tests/GamePack.Core.Tests`: Unit tests for `ArchiveNameParser` and `PathSanitizer` (reserved Windows names, path traversal rejection).
- `tests/GamePack.Application.Tests`: Unit tests for `ImportService` (deduplication, categorization) and `ArchiveScannerService` (multi-part grouping, missing part detection, manual split).
- `tests/GamePack.IntegrationTests`: End-to-end extraction tests using real temporary ZIP archives, SQLite persistence, and security validation checks.

## Running Tests

```powershell
dotnet test GamePack.slnx --verbosity normal
```
