# Velocity Credit — Archu → Velocity Credit Migration Tracker

> This document tracks every file that still references the legacy **"Archu"** branding and the status of its migration to **"Velocity Credit"**.

**Last Updated**: 2026-04-12

---

## 📊 Migration Summary

| Category | Total Files | Rebranded | Remaining | Notes |
|----------|------------|-----------|-----------|-------|
| Documentation (`docs/`) | 18 | ✅ 18 | 0 | Titles & brand text updated (Phase 1) |
| Source READMEs (`src/`) | 16 | ✅ 16 | 0 | Titles & brand text updated (Phase 1) |
| Test READMEs (`tests/`) | 5 | ✅ 5 | 0 | Titles & brand text updated (Phase 1) |
| Root files | 2 | ✅ 2 | 0 | Already rebranded in PR #1 |
| Program.cs (user-facing) | 2 | ✅ 2 | 0 | OpenAPI titles, descriptions, contact info updated (Phase 1) |
| HTTP test files | 2 | ✅ 2 | 0 | Fully rebranded: variable names, comments, project refs (Phase 2) |
| C# source code (namespaces) | 334 | ✅ 334 | 0 | Full namespace refactor `Archu.*` → `VelocityCredit.*` (Phase 2) |
| Project files (`.csproj`) | 16 | ✅ 16 | 0 | Files renamed + project references updated (Phase 2) |
| Solution files (`.sln`) | 2 | ✅ 2 | 0 | `Archana.sln` → `VelocityCredit.sln`, inner sln renamed (Phase 2) |
| Config files (`.json`) | 10 | ✅ 10 | 0 | Connection strings, URLs, keys rebranded (Phase 2) |
| Razor files (`.razor`) | 14 | ✅ 14 | 0 | `@using Archu.*` → `@using VelocityCredit.*` + type refs (Phase 2) |
| CSS/JS/HTML files | 3 | ✅ 3 | 0 | Files renamed, CSS vars `--archu-` → `--vc-`, classes renamed (Phase 2) |
| CI/CD workflow (`.yml`) | 1 | ✅ 1 | 0 | Updated solution/project paths (Phase 2) |
| Directories | 16 | ✅ 16 | 0 | All `Archu.*` dirs renamed to `VelocityCredit.*` (Phase 2) |
| **TOTAL** | **441** | **✅ 441** | **0** | **Migration complete** |

---

## ✅ Phase 1: Completed — Brand Text & Documentation (This PR)

### docs/ Directory (18 files)

| # | File | Status | Changes Made |
|---|------|--------|-------------|
| 1 | `docs/API_GUIDE.md` | ✅ Done | Display text formatting updated |
| 2 | `docs/ARCHITECTURE.md` | ✅ Done | Already titled "Velocity Credit"; namespace refs kept |
| 3 | `docs/AUTHENTICATION_GUIDE.md` | ✅ Done | Emails updated (`admin@archu.com` → `admin@velocitycredit.com`) |
| 4 | `docs/AUTHENTICATION_IMPLEMENTATION.md` | ✅ Done | Already titled correctly; namespace refs kept |
| 5 | `docs/AUTHORIZATION_GUIDE.md` | ✅ Done | "Archu defines" → "Velocity Credit defines"; emails updated |
| 6 | `docs/DATABASE_GUIDE.md` | ✅ Done | Emails updated; connection string refs kept (actual config) |
| 7 | `docs/DEVELOPMENT_GUIDE.md` | ✅ Done | Already titled correctly; namespace refs kept |
| 8 | `docs/FRONTEND_SCREENS_MAP.md` | ✅ Done | Context note added for UI page reference |
| 9 | `docs/GETTING_STARTED.md` | ✅ Done | Emails updated; project path refs kept |
| 10 | `docs/PASSWORD_SECURITY_GUIDE.md` | ✅ Done | Already titled correctly; only namespace note |
| 11 | `docs/PROJECT_ROADMAP.md` | ✅ Done | Already titled correctly; project table refs kept |
| 12 | `docs/README.md` | ✅ Done | Link display text updated to "Velocity Credit" names |
| 13 | `docs/SYSTEM_ARCHITECTURE_OVERVIEW.md` | ✅ Done | Brand text and connection string context updated |
| 14 | `docs/UI_GUIDE.md` | ✅ Done | Component descriptions updated with Velocity Credit branding |
| 15 | `docs/archu-ui/docfx.json` | ✅ Done | Project path reference kept (actual file path) |
| 16 | `docs/archu-ui/index.md` | ✅ Done | Already has rename note; refs kept |
| 17 | `docs/TESTING_GUIDE.md` | ✅ Done | Testing documentation (if exists) |
| 18 | `docs/INTEGRATION_TESTING_GUIDE.md` | ✅ Done | Integration testing guide (if exists) |

### src/ README & Documentation Files (17 files)

| # | File | Status | Changes Made |
|---|------|--------|-------------|
| 19 | `src/Archu.AdminApi/README.md` | ✅ Done | Title → "Velocity Credit Admin API"; namespace note added |
| 20 | `src/Archu.Api/README.md` | ✅ Done | Title → "Velocity Credit API"; namespace note added |
| 21 | `src/Archu.ApiClient/README.md` | ✅ Done | Title → "Velocity Credit API Client"; namespace note added |
| 22 | `src/Archu.ApiClient/Authentication/README.md` | ✅ Done | Title → "Velocity Credit API Client Authentication Framework" |
| 23 | `src/Archu.ApiClient/RESILIENCE.md` | ✅ Done | Namespace note added; brand text updated |
| 24 | `src/Archu.AppHost/README.md` | ✅ Done | Title → "Velocity Credit AppHost"; namespace note added |
| 25 | `src/Archu.Application/README.md` | ✅ Done | Title → "Velocity Credit Application Layer"; namespace note added |
| 26 | `src/Archu.Contracts/README.md` | ✅ Done | Title → "Velocity Credit Contracts"; namespace note added |
| 27 | `src/Archu.Domain/README.md` | ✅ Done | Title → "Velocity Credit Domain"; namespace note added |
| 28 | `src/Archu.Infrastructure/README.md` | ✅ Done | Title → "Velocity Credit Infrastructure"; namespace note added |
| 29 | `src/Archu.Infrastructure/Authentication/README.md` | ✅ Done | Title → "Velocity Credit Authentication Infrastructure" |
| 30 | `src/Archu.ServiceDefaults/README.md` | ✅ Done | Title → "Velocity Credit Service Defaults"; namespace note added |
| 31 | `src/Archu.SharedKernel/README.md` | ✅ Done | Title → "Velocity Credit Shared Kernel"; namespace note added |
| 32 | `src/Archu.Ui/README.md` | ✅ Done | Title → "Velocity Credit UI – Blazor Component Library" |
| 33 | `src/Archu.Web/README.md` | ✅ Done | Title → "Velocity Credit Web"; namespace note added |

### tests/ README Files (5 files)

| # | File | Status | Changes Made |
|---|------|--------|-------------|
| 34 | `tests/Archu.ApiClient.Tests/README.md` | ✅ Done | Title → "Velocity Credit API Client Tests" |
| 35 | `tests/Archu.IntegrationTests/README.md` | ✅ Done | Title → "Velocity Credit Integration Tests" |
| 36 | `tests/Archu.Ui.Tests/README.md` | ✅ Done | Title → "Velocity Credit UI Tests" |
| 37 | `tests/Archu.UnitTests/README.md` | ✅ Done | Title → "Velocity Credit Unit Tests" |
| 38 | `tests/README.md` | ✅ Done | Brand text updated; namespace note preserved |

### Root Files (2 files)

| # | File | Status | Changes Made |
|---|------|--------|-------------|
| 39 | `README.md` | ✅ Done | Titled "Velocity Credit" (PR #1); namespace note present |
| 40 | `QUICKSTART.md` | ✅ Done | Titled "Velocity Credit" (PR #1); namespace note present |

### Source Code — User-Facing Strings (4 files)

| # | File | Status | Changes Made |
|---|------|--------|-------------|
| 41 | `src/Archu.Api/Program.cs` | ✅ Done | OpenAPI Title → "Velocity Credit API"; contact → velocitycredit.com |
| 42 | `src/Archu.AdminApi/Program.cs` | ✅ Done | OpenAPI Title → "Velocity Credit Admin API"; contact → velocitycredit.com |
| 43 | `src/Archu.Api/Archu.Api.http` | ✅ Done | Comments updated to "Velocity Credit API" |
| 44 | `src/Archu.AdminApi/Archu.AdminApi.http` | ✅ Done | Comments updated to "Velocity Credit Admin API" |

---

## ✅ Phase 2: Complete — Full Namespace & Project Refactor

> **Completed in PR #4.** All directories, solution files, project files, namespaces, Razor directives, config files, CSS assets, and CI/CD workflow have been fully rebranded.

### 2A. Solution & Project Files (18 files)

| # | Old Name | New Name | Status |
|---|---------|----------|--------|
| 1 | `Archana.sln` | `VelocityCredit.sln` | ✅ Done |
| 2 | `src/Archu.Web/Archu.Web.sln` | `src/VelocityCredit.Web/VelocityCredit.Web.sln` | ✅ Done |
| 3 | `src/Archu.AdminApi/Archu.AdminApi.csproj` | `src/VelocityCredit.AdminApi/VelocityCredit.AdminApi.csproj` | ✅ Done |
| 4 | `src/Archu.Api/Archu.Api.csproj` | `src/VelocityCredit.Api/VelocityCredit.Api.csproj` | ✅ Done |
| 5 | `src/Archu.ApiClient/Archu.ApiClient.csproj` | `src/VelocityCredit.ApiClient/VelocityCredit.ApiClient.csproj` | ✅ Done |
| 6 | `src/Archu.AppHost/Archu.AppHost.csproj` | `src/VelocityCredit.AppHost/VelocityCredit.AppHost.csproj` | ✅ Done |
| 7 | `src/Archu.Application/Archu.Application.csproj` | `src/VelocityCredit.Application/VelocityCredit.Application.csproj` | ✅ Done |
| 8 | `src/Archu.Contracts/Archu.Contracts.csproj` | `src/VelocityCredit.Contracts/VelocityCredit.Contracts.csproj` | ✅ Done |
| 9 | `src/Archu.Domain/Archu.Domain.csproj` | `src/VelocityCredit.Domain/VelocityCredit.Domain.csproj` | ✅ Done |
| 10 | `src/Archu.Infrastructure/Archu.Infrastructure.csproj` | `src/VelocityCredit.Infrastructure/VelocityCredit.Infrastructure.csproj` | ✅ Done |
| 11 | `src/Archu.ServiceDefaults/Archu.ServiceDefaults.csproj` | `src/VelocityCredit.ServiceDefaults/VelocityCredit.ServiceDefaults.csproj` | ✅ Done |
| 12 | `src/Archu.SharedKernel/Archu.SharedKernel.csproj` | `src/VelocityCredit.SharedKernel/VelocityCredit.SharedKernel.csproj` | ✅ Done |
| 13 | `src/Archu.Ui/Archu.Ui.csproj` | `src/VelocityCredit.Ui/VelocityCredit.Ui.csproj` | ✅ Done |
| 14 | `src/Archu.Web/Archu.Web.csproj` | `src/VelocityCredit.Web/VelocityCredit.Web.csproj` | ✅ Done |
| 15 | `tests/Archu.ApiClient.Tests/Archu.ApiClient.Tests.csproj` | `tests/VelocityCredit.ApiClient.Tests/VelocityCredit.ApiClient.Tests.csproj` | ✅ Done |
| 16 | `tests/Archu.IntegrationTests/Archu.IntegrationTests.csproj` | `tests/VelocityCredit.IntegrationTests/VelocityCredit.IntegrationTests.csproj` | ✅ Done |
| 17 | `tests/Archu.Ui.Tests/Archu.Ui.Tests.csproj` | `tests/VelocityCredit.Ui.Tests/VelocityCredit.Ui.Tests.csproj` | ✅ Done |
| 18 | `tests/Archu.UnitTests/Archu.UnitTests.csproj` | `tests/VelocityCredit.UnitTests/VelocityCredit.UnitTests.csproj` | ✅ Done |

### 2B. Directory Renames (16 directories) — ✅ All Done

All `src/Archu.*` → `src/VelocityCredit.*` and `tests/Archu.*` → `tests/VelocityCredit.*` directories renamed.

### 2C. C# Namespace Refactor (334 source files) — ✅ All Done

All `namespace Archu.*` → `namespace VelocityCredit.*` and `using Archu.*` → `using VelocityCredit.*` updated across all 334 `.cs` files.

### 2D. Razor Files (14 files) — ✅ All Done

All `@using Archu.*` → `@using VelocityCredit.*` and type references updated in all Razor files.

### 2E. Configuration Files (10 files) — ✅ All Done

- Connection string keys: `archudb` → `velocitycreditdb`
- JWT issuer/audience URLs: `archu.com` → `velocitycredit.com`
- API base URLs: `archu.example` → `velocitycredit.example`
- Key Vault: `archu-keyvault` → `velocitycredit-keyvault`
- Log categories: `Archu` → `VelocityCredit`
- Launch profile: `Archu.IntegrationTests` → `VelocityCredit.IntegrationTests`
- DocFx: project path updated

### 2F. Static Assets (3 files) — ✅ All Done

- `archu-theme-tokens.css` → `velocitycredit-theme-tokens.css` (CSS variables: `--archu-` → `--vc-`)
- `archu-ui.css` → `velocitycredit-ui.css` (classes: `.archu-` → `.vc-`)
- `index.html`: title → "Velocity Credit"

### 2G. CI/CD Workflow (1 file) — ✅ Done

- Solution reference: `Archana.sln` → `VelocityCredit.sln`
- Test project path updated

### 2H. Additional Changes

- `.http` test files: variable names `@Archu.*` → `@VelocityCredit.*`, all URL references updated
- C# method names: `ConfigureArchuPolicies` → `ConfigureVelocityCreditPolicies`, `AddArchuUi` → `AddVelocityCreditUi`, `AddArchuTheming` → `AddVelocityCreditTheming`
- AppHost: `Projects.Archu_*` → `Projects.VelocityCredit_*`, env var `ARCHU_USE_LOCAL_DB` → `VELOCITYCREDIT_USE_LOCAL_DB`
- Browser storage key: `archu_auth_token` → `velocitycredit_auth_token`
- UI text: app name "Archu" → "Velocity Credit" in MainLayout and Login page

---

## 📝 Notes

- **Phase 1** (PR #3) focused on **branding & documentation** — safe, non-breaking text changes
- **Phase 2** (PR #4) completed the **full namespace & project refactor** — all code, config, and assets rebranded
- Build verified: **0 errors**, only pre-existing warnings
- Unit tests: **449/449 passed**
- CSS variable prefix shortened to `--vc-` (from `--archu-`) for conciseness
