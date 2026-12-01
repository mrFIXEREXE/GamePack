# Contributing to GamePack

1. Fork the repository and create a feature branch (`feature/...` or `fix/...`).
2. Follow the existing Clean Architecture boundaries:
   - `GamePack.Core`: Domain models, enums, interfaces, and pure parsing/security logic.
   - `GamePack.Application`: Use-case workflows (import, scan, validate, extract).
   - `GamePack.Infrastructure`: SQLite repositories, Windows file system, and `7z.exe` adapter.
   - `GamePack.App`: WPF views and MVVM viewmodels.
3. Add or update unit/integration tests in `tests/`.
4. Ensure `dotnet build GamePack.slnx` and `dotnet test GamePack.slnx` pass with zero errors before opening a pull request.
