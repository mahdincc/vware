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

## Publishing Releases

Releases are published automatically via GitHub Actions when you push a release tag.

### How to Publish

```bash
# 1. Ensure all changes are committed and pushed
git status

# 2. Create a release tag (semantic versioning)
git tag vware-user-v1.0.0

# 3. Push the tag to trigger the workflow
git push origin vware-user-v1.0.0
```

### What Happens

When you push a `vware-user-v*` tag, the workflow:

1. **Builds** Crawler Lite and Calculator Lite (win-x64 self-contained executables)
2. **Syncs** content from VWare to VWare-User using `export-user-tools.ps1`
3. **Pushes** changes to VWare-User main branch
4. **Creates tags** in VWare-User: `crawler-lite-vX.Y.Z`, `calculator-lite-vX.Y.Z`
5. **Creates releases** in VWare-User with the built zip artifacts

### Version Format

Use semantic versioning: `vware-user-vX.Y.Z`

Examples:
- `vware-user-v1.0.0` - First stable release
- `vware-user-v1.1.0` - Feature release
- `vware-user-v1.1.1` - Patch release
- `vware-user-v2.0.0-beta.1` - Pre-release

### Required Setup

The workflow requires a `VWARE_USER_PUSH_TOKEN` secret with:
- `contents: write` permission on VWare-User repository
- Ability to push commits, tags, and create releases

### Re-running a Release

The workflow is idempotent. If you need to re-publish:

```bash
# Force push the same tag
git tag -f vware-user-v1.0.0
git push origin vware-user-v1.0.0 --force
```

This will update the existing releases with new assets.
