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

1. **Validates** tag doesn't already exist in VWare-User (collision guard)
2. **Validates** GitHub authentication before any release operations
3. **Syncs** content from VWare to VWare-User using `export-user-tools.ps1`
4. **Builds** Crawler Lite and Calculator Lite (win-x64 self-contained executables)
5. **Packages** artifacts with SHA256 checksums and size verification (>1MB threshold)
6. **Pushes** changes to VWare-User main branch
7. **Creates tags** in VWare-User: `crawler-lite-vX.Y.Z`, `calculator-lite-vX.Y.Z`
8. **Creates releases** in VWare-User with zip artifacts and checksums.txt
9. **Validates** releases exist with correct asset sizes

### Security Controls

The publishing pipeline includes 4 hardening controls:

| Control | Description |
|---------|-------------|
| **Tag Collision Guard** | Fails if `crawler-lite-vX.Y.Z` or `calculator-lite-vX.Y.Z` tags already exist |
| **Auth Validation** | Verifies `VWARE_USER_PUSH_TOKEN` has proper access before release operations |
| **Export Determinism** | Fails fast on export script errors with documented exit codes |
| **SHA256 Checksums** | Generates checksums, verifies asset sizes exceed 1MB threshold |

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

Due to the tag collision guard, you **cannot** re-publish the same version. Options:

**Option A: Use a new version (recommended)**
```bash
# Increment the patch version
git tag vware-user-v1.0.1
git push origin vware-user-v1.0.1
```

**Option B: Delete existing tags first (manual)**
```bash
# In VWare-User repository, delete the tags
git tag -d crawler-lite-v1.0.0 calculator-lite-v1.0.0
git push origin :refs/tags/crawler-lite-v1.0.0 :refs/tags/calculator-lite-v1.0.0

# Then re-run in VWare
git tag -f vware-user-v1.0.0
git push origin vware-user-v1.0.0 --force
```

### Export Script Exit Codes

The `export-user-tools.ps1` script returns specific exit codes:

| Code | Meaning |
|------|---------|
| 0 | Success |
| 10 | Prerequisite missing (source/target paths not found) |
| 20 | Copy/export failure |
| 30 | Validation failure (unexpected files in target) |

### Troubleshooting

**Auth validation fails:**
- Verify `VWARE_USER_PUSH_TOKEN` secret exists in repository settings
- Ensure the PAT has `contents: write` permission on VWare-User

**Tag collision detected:**
- Use a new version number, or manually delete existing tags in VWare-User

**Asset size below threshold:**
- Build may have failed silently; check the build logs
- Minimum asset size is 1MB to catch corrupted builds

**Export script fails:**
- Check exit code to identify the issue (10/20/30)
- Run locally to debug: `.\Scripts\export-user-tools.ps1 -VWareUserPath ..\VWare-User`
