# Contributing to VWare

## Repository Structure

VWare uses a **monorepo** architecture. All source code, business logic, and functionality lives here in the main VWare repository.

### The VWare-User Repository

There is a separate repository called **VWare-User** which is a **distribution mirror** for end users.

**RULE: VWare is the source of truth. VWare-User is a distribution mirror only.**

This means:
- All new features, bug fixes, and improvements should be made in this repository (VWare)
- VWare-User should never contain unique functionality
- Changes flow from VWare -> VWare-User, never the reverse

### Exporting to VWare-User

To sync changes to VWare-User, use the export script:

```powershell
.\Scripts\export-user-tools.ps1
```

This script:
1. Copies shared scripts (like `diagnose.ps1`)
2. Optionally copies built executables
3. Validates that VWare-User has no drift

### What Goes Where

| Component | Location | Notes |
|-----------|----------|-------|
| Core services (Crawler, Calculator) | VWare/Client/ | Full-featured services |
| Shared libraries | VWare/Shared/ | Reusable code (e.g., VWare.Diagnostics) |
| Scripts (diagnose.ps1) | VWare/Scripts/ | Source of truth |
| Tests | VWare/tests/ | All tests live here |
| User distribution | VWare-User/ | Mirror only, synced via export script |

## Development Workflow

1. Make changes in the VWare monorepo
2. Run tests: `dotnet test`
3. Build: `dotnet build`
4. Export to VWare-User: `.\Scripts\export-user-tools.ps1`

## Key Directories

- `Client/` - Service applications (Crawler, Calculator, etc.)
- `Shared/` - Shared libraries (VWare.Diagnostics, etc.)
- `Scripts/` - PowerShell scripts for operations
- `tests/` - Unit and integration tests
- `docs/` - Documentation

## Diagnostics

Both Crawler and Calculator services support a `--health` flag for generating diagnostics:

```bash
VWare.Crawler.Service.exe --health
VWare.Calculator.Service.exe --health
```

Or run the unified diagnostics script:

```powershell
.\Scripts\diagnose.ps1
```

This generates:
- JSON health reports
- Text summaries
- Log tails
- Sample failures

All sensitive information (tokens, passwords, paths) is automatically redacted.
