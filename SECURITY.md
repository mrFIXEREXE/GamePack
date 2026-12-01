# Security Policy

## Security Commitments

1. **Path Traversal Prevention:** All archive entry paths are normalized and validated against the destination root before extraction (`PathSanitizer.TryResolveSafeEntryPath`). Rooted paths, UNC paths, drive-letter paths, and `..` segments are rejected.
2. **Archive Bomb Protection:** Configurable limits on maximum extracted file count, maximum total extracted bytes, and suspicious compression ratio warnings.
3. **No Automatic Execution:** GamePack never executes extracted binaries, scripts, or installers.
4. **Password Hygiene:** Archive passwords are requested via a masked `PasswordBox`, passed only in memory to the archive engine, and never saved to SQLite, settings, or diagnostic logs.
5. **Non-Destructive Defaults:** Source archives are never deleted or modified, and existing destination folders are never overwritten automatically.

## Reporting a Vulnerability

Please open a private security advisory on GitHub or contact the maintainers directly with reproduction steps.
