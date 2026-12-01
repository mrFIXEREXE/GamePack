# GamePack Architecture

GamePack follows a layered Clean Architecture structure:

- **`GamePack.Core`**: Platform-independent domain models (`ArchiveFile`, `ArchiveGroup`, `ExtractionJob`, `LibraryEntry`, `AppSettings`), enums, repository/service interfaces, `ArchiveNameParser`, and `PathSanitizer`.
- **`GamePack.Application`**: Application services orchestrating `ImportService`, `ArchiveScannerService`, `ArchiveValidatorService`, `ExtractionWorkflowService`, and `DiagnosticExportService`.
- **`GamePack.Infrastructure`**:
  - `SevenZipArchiveEngine`: Wraps `7z.exe` via `ProcessStartInfo.ArgumentList` (`UseShellExecute = false`), with a built-in `System.IO.Compression.ZipFile` fallback for `.zip`.
  - `SqliteDatabaseInitializer` & Repositories: SQLite persistence with `PRAGMA foreign_keys = ON`, WAL mode, indexes, and schema migrations.
  - `WindowsFileSystemService`: Safe file inspection, disk space queries, directory moves, and Explorer integration.
- **`GamePack.App`**: WPF desktop UI using `CommunityToolkit.Mvvm` and `Microsoft.Extensions.Hosting`.
