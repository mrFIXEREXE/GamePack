<div align="center">

# 📦 GamePack

### **Inspect first. Explain clearly. Extract safely.**

A modern, privacy-first Windows desktop application that detects, validates, extracts, and organizes single and multi-part game archives into a clean local library.

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D4?style=for-the-badge&logo=windows)](https://github.com)
[![.NET](https://img.shields.io/badge/.NET-10.0%20LTS-512BD4?style=for-the-badge&logo=dotnet)](https://dotnet.microsoft.com/)
[![UI](https://img.shields.io/badge/UI-WPF%20Dark%20%26%20Light-7C5CFC?style=for-the-badge)](https://github.com)
[![License](https://img.shields.io/badge/License-MIT-2FBF71?style=for-the-badge)](LICENSE)
[![CI](https://img.shields.io/github/actions/workflow/status/mrFIXEREXE/GamePack/ci.yml?branch=main&style=for-the-badge&label=CI%20Build%20%26%20Tests)](.github/workflows/ci.yml)

---

**GamePack** is **not** a game store, downloader, launcher, or DRM bypass tool.  
It is a dedicated local archive manager built for reliability, transparency, and safety.

[Features](#-features) • [Supported Formats](#-supported-formats) • [Architecture](#-architecture) • [Installation](#-installation) • [Security](#-security--privacy)

</div>

---

## ✨ Features

| Feature | Description |
| :--- | :--- |
| 🎯 **Smart Import** | Drag & drop files/folders or use **Import Files** / **Import Folder**. Source archives are never moved, renamed, or deleted. |
| 🧩 **Multi-Part Grouping** | Automatically groups split archives (`.part1.rar`, `.rar`/`.r00`, `.7z.001`, `.z01`/`.zip`) with confidence scoring and manual split controls. |
| 🔍 **Pre-Extraction Validation** | Verifies existence, readability, part sequence, destination free space, safety limits, and runs `7z t` integrity tests before extracting. |
| 🛡️ **Safe Staging & Commit** | Extracts into an isolated temporary folder first, enforces Path Traversal & Archive Bomb limits, supports cancellation, and commits atomically. |
| 📚 **Local SQLite Library** | Organizes extracted games into `GamePack Library/Games/<Game>/Extracted Files/` with search, filter, sort, and Explorer integration. |
| 📋 **History & Diagnostics** | Full operation log with crash recovery (`Interrupted` state) and sanitized JSON diagnostic report export. |
| 🎨 **Modern Windows UI** | Clean Dark, Light, and System themes with accessible contrast and non-blocking async workflows. |

---

## 📂 Supported Formats

| Format | Example Patterns | Engine Support |
| :--- | :--- | :--- |
| **ZIP** | `Game.zip` | Built-in .NET `ZipArchive` + 7-Zip CLI |
| **Split ZIP** | `Game.z01`, `Game.z02`, `Game.zip` | 7-Zip CLI (`7z.exe`) |
| **RAR / RAR5** | `Game.rar` | 7-Zip CLI (`7z.exe`) |
| **RAR Multi-Volume** | `Game.part1.rar`, `Game.part2.rar` | 7-Zip CLI (`7z.exe`) |
| **RAR Legacy** | `Game.rar`, `Game.r00`, `Game.r01` | 7-Zip CLI (`7z.exe`) |
| **7z & Split 7z** | `Game.7z`, `Game.7z.001`, `Game.7z.002` | 7-Zip CLI (`7z.exe`) |
| **TAR & Compressed** | `.tar`, `.tar.gz`, `.tar.bz2`, `.tar.xz` | 7-Zip CLI (`7z.exe`) |
| **ISO** | `Game.iso` | 7-Zip CLI (`7z.exe`) |

---

## 🏗️ Architecture

GamePack is structured using **Clean Architecture** and **MVVM**:

```mermaid
flowchart LR
    UI["GamePack.App<br/>(WPF + CommunityToolkit.Mvvm)"] --> App["GamePack.Application<br/>(Import, Scan, Validate, Extract)"]
    App --> Core["GamePack.Core<br/>(Domain Models, Parsers, Security)"]
    Infra["GamePack.Infrastructure<br/>(SQLite, 7-Zip CLI, FileSystem)"] --> App
    Infra --> Core
    UI --> Infra
```

```text
GamePack/
├── src/
│   ├── GamePack.Core/            # Domain models, enums, interfaces, ArchiveNameParser, PathSanitizer
│   ├── GamePack.Application/     # Import, Scanner, Validator, ExtractionWorkflow, DiagnosticExport
│   ├── GamePack.Infrastructure/  # SQLite repositories, 7-Zip CLI adapter, WindowsFileSystemService
│   └── GamePack.App/             # WPF views, ViewModels, Dark/Light/System themes
├── tests/
│   ├── GamePack.Core.Tests/      # Parser & PathSanitizer security unit tests
│   ├── GamePack.Application.Tests/
│   └── GamePack.IntegrationTests/
├── installer/                    # Single-file Windows Setup script (Inno Setup)
└── .github/workflows/ci.yml      # Automated Windows build & test CI
```

---

## 🚀 Installation

### Option 1: Windows Installer (Recommended)
Download **`GamePack-Setup-v1.0.0.exe`** from the [Releases](../../releases) page, run it, and optionally create a **Desktop** and **Start Menu** shortcut.

### Option 2: Portable Single-File Executable
Download **`GamePack.App.exe`** from [Releases](../../releases) — no installation required.

### Option 3: Build from Source
**Prerequisites:**
- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional: [7-Zip](https://www.7-zip.org/) for RAR, 7Z, ISO, and split archives

```powershell
git clone https://github.com/mrFIXEREXE/GamePack.git
cd GamePack
dotnet restore GamePack.slnx
dotnet build GamePack.slnx -c Release
dotnet test GamePack.slnx
dotnet run --project src/GamePack.App/GamePack.App.csproj
```

---

## 🔒 Security & Privacy

- **100% Local:** No accounts, no cloud sync, no telemetry, and no file paths leave your machine.
- **Path Traversal Protection:** Every archive entry is normalized and verified against the destination root before extraction (`PathSanitizer.TryResolveSafeEntryPath`).
- **Archive Bomb Limits:** Configurable caps on maximum extracted file count and total extracted bytes.
- **Password Hygiene:** Passwords are entered in a masked `PasswordBox`, held only in memory, and never saved to SQLite or logs.
- **Zero Auto-Execution:** Extracted binaries and scripts are never executed automatically.

See [SECURITY.md](SECURITY.md) for full details.

---

## 📄 License

Distributed under the **MIT License**. See [LICENSE](LICENSE) for more information.
