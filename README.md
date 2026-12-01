# GamePack

**GamePack** is a Windows desktop application that detects, validates, extracts, and organizes single and multi-part game archives into a clean local library.

> **Core Principle:** Inspect first, explain to the user, then execute.

GamePack is **not** a game store, downloader, launcher, or DRM bypass tool. It focuses strictly on safe, transparent local archive management.

## Features (v1.0.0)

- **Easy Import:** Drag & drop files/folders, or use **Import Files** / **Import Folder** pickers. Source files are never moved, renamed, or deleted.
- **Multi-Part Archive Scanner:** Groups split archives (`.part1.rar`, `.rar`/`.r00`, `.7z.001`, `.z01`/`.zip`) and detects missing parts (`MissingConfirmed` vs `MissingSuspected`) and ambiguous groupings.
- **Pre-Extraction Validation:** Checks file existence, readability, part sequence, destination free space, archive integrity (`7z t`), and safety limits before extracting.
- **Safe Extraction Engine:** Extracts to a temporary directory first, prevents Path Traversal (`../`, rooted paths), enforces file count & size caps, supports cancellation, and commits atomically to `GamePack Library/Games/<Game>/Extracted Files/`.
- **Local Library & History:** Backed by SQLite (`Microsoft.Data.Sqlite`) with search, filtering, sorting, Explorer integration, and sanitized diagnostic report export.
- **Modern UI:** Built with WPF (.NET 10) featuring Dark, Light, and System themes.

## Supported Formats

| Format | Examples | Notes |
| --- | --- | --- |
| ZIP / Split ZIP | `Game.zip`, `Game.z01` + `Game.zip` | Built-in .NET fallback for `.zip`; 7-Zip for split |
| RAR / Multi-volume | `Game.rar`, `Game.part1.rar`, `Game.r00` | Requires 7-Zip CLI (`7z.exe`) |
| 7z / Split 7z | `Game.7z`, `Game.7z.001` | Requires 7-Zip CLI (`7z.exe`) |
| TAR / Compressed | `.tar`, `.tar.gz`, `.tar.bz2`, `.tar.xz` | Requires 7-Zip CLI (`7z.exe`) |
| ISO | `Game.iso` | Disc image extraction via 7-Zip CLI |

## Building & Running

### Prerequisites
- Windows 10 / 11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional (for RAR, 7Z, ISO, and split archives): [7-Zip](https://www.7-zip.org/) installed in `C:\Program Files\7-Zip\7z.exe` (or configured in Settings)

### Commands
```powershell
dotnet restore GamePack.slnx
dotnet build GamePack.slnx
dotnet test GamePack.slnx
dotnet run --project src/GamePack.App/GamePack.App.csproj
```

## Security & Privacy

- 100% local processing; no telemetry, accounts, or network uploads.
- Passwords are kept in memory only during extraction and are never stored in SQLite or logs.
- Extracted files are never executed automatically.
- See [SECURITY.md](SECURITY.md) for details.
