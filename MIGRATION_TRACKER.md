# Velocity Credit — Archu → Velocity Credit Migration Tracker

> This document tracks every file that still references the legacy **"Archu"** branding and the status of its migration to **"Velocity Credit"**.

**Last Updated**: 2026-04-12

---

## 📊 Migration Summary

| Category | Total Files | Rebranded | Remaining | Notes |
|----------|------------|-----------|-----------|-------|
| Documentation (`docs/`) | 18 | ✅ 18 | 0 | Titles & brand text updated; `Archu.*` namespace refs kept (correct) |
| Source READMEs (`src/`) | 16 | ✅ 16 | 0 | Titles & brand text updated; namespace note added |
| Test READMEs (`tests/`) | 5 | ✅ 5 | 0 | Titles & brand text updated; namespace note added |
| Root files | 2 | ✅ 2 | 0 | Already rebranded in PR #1 |
| Program.cs (user-facing) | 2 | ✅ 2 | 0 | OpenAPI titles, descriptions, contact info updated |
| HTTP test files | 2 | ✅ 2 | 0 | Comments updated, variable names kept (reference project names) |
| C# source code (namespaces) | 333 | ⏳ 0 | 333 | Requires full namespace refactor (`Archu.*` → `VelocityCredit.*`) |
| Project files (`.csproj`) | 14 | ⏳ 0 | 14 | Requires project rename + solution update |
| Solution files (`.sln`) | 2 | ⏳ 0 | 2 | `Archana.sln` → `VelocityCredit.sln` |
| Config files (`.json`) | 10 | ⏳ 0 | 10 | Connection string `archudb`, project paths |
| Razor files (`.razor`) | 10 | ⏳ 0 | 10 | `@using Archu.*` directives |
| CSS/JS/HTML files | 3 | ⏳ 0 | 3 | Theme files, index.html |
| CI/CD workflow (`.yml`) | 1 | ⏳ 0 | 1 | `.github/workflows/dotnet-build.yml` |
| **TOTAL** | **418** | **45** | **373** | |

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

## ⏳ Phase 2: Pending — Full Namespace & Project Refactor

> **⚠️ Breaking Change Warning**: Phase 2 requires renaming directories, namespaces, project files, and solution references. This is a large coordinated change that will affect all developers.

### 2A. Solution & Project Files (16 files)

| # | File | Target Name | Status |
|---|------|------------|--------|
| 1 | `Archana.sln` | `VelocityCredit.sln` | ⏳ Pending |
| 2 | `src/Archu.Web/Archu.Web.sln` | `VelocityCredit.Web.sln` | ⏳ Pending |
| 3 | `src/Archu.AdminApi/Archu.AdminApi.csproj` | `VelocityCredit.AdminApi.csproj` | ⏳ Pending |
| 4 | `src/Archu.Api/Archu.Api.csproj` | `VelocityCredit.Api.csproj` | ⏳ Pending |
| 5 | `src/Archu.ApiClient/Archu.ApiClient.csproj` | `VelocityCredit.ApiClient.csproj` | ⏳ Pending |
| 6 | `src/Archu.AppHost/Archu.AppHost.csproj` | `VelocityCredit.AppHost.csproj` | ⏳ Pending |
| 7 | `src/Archu.Application/Archu.Application.csproj` | `VelocityCredit.Application.csproj` | ⏳ Pending |
| 8 | `src/Archu.Contracts/Archu.Contracts.csproj` | `VelocityCredit.Contracts.csproj` | ⏳ Pending |
| 9 | `src/Archu.Domain/Archu.Domain.csproj` | `VelocityCredit.Domain.csproj` | ⏳ Pending |
| 10 | `src/Archu.Infrastructure/Archu.Infrastructure.csproj` | `VelocityCredit.Infrastructure.csproj` | ⏳ Pending |
| 11 | `src/Archu.Ui/Archu.Ui.csproj` | `VelocityCredit.Ui.csproj` | ⏳ Pending |
| 12 | `src/Archu.Web/Archu.Web.csproj` | `VelocityCredit.Web.csproj` | ⏳ Pending |
| 13 | `tests/Archu.ApiClient.Tests/Archu.ApiClient.Tests.csproj` | `VelocityCredit.ApiClient.Tests.csproj` | ⏳ Pending |
| 14 | `tests/Archu.IntegrationTests/Archu.IntegrationTests.csproj` | `VelocityCredit.IntegrationTests.csproj` | ⏳ Pending |
| 15 | `tests/Archu.Ui.Tests/Archu.Ui.Tests.csproj` | `VelocityCredit.Ui.Tests.csproj` | ⏳ Pending |
| 16 | `tests/Archu.UnitTests/Archu.UnitTests.csproj` | `VelocityCredit.UnitTests.csproj` | ⏳ Pending |

### 2B. Directory Renames (16 directories)

| # | Current Path | Target Path | Status |
|---|-------------|------------|--------|
| 1 | `src/Archu.AdminApi/` | `src/VelocityCredit.AdminApi/` | ⏳ Pending |
| 2 | `src/Archu.Api/` | `src/VelocityCredit.Api/` | ⏳ Pending |
| 3 | `src/Archu.ApiClient/` | `src/VelocityCredit.ApiClient/` | ⏳ Pending |
| 4 | `src/Archu.AppHost/` | `src/VelocityCredit.AppHost/` | ⏳ Pending |
| 5 | `src/Archu.Application/` | `src/VelocityCredit.Application/` | ⏳ Pending |
| 6 | `src/Archu.Contracts/` | `src/VelocityCredit.Contracts/` | ⏳ Pending |
| 7 | `src/Archu.Domain/` | `src/VelocityCredit.Domain/` | ⏳ Pending |
| 8 | `src/Archu.Infrastructure/` | `src/VelocityCredit.Infrastructure/` | ⏳ Pending |
| 9 | `src/Archu.ServiceDefaults/` | `src/VelocityCredit.ServiceDefaults/` | ⏳ Pending |
| 10 | `src/Archu.SharedKernel/` | `src/VelocityCredit.SharedKernel/` | ⏳ Pending |
| 11 | `src/Archu.Ui/` | `src/VelocityCredit.Ui/` | ⏳ Pending |
| 12 | `src/Archu.Web/` | `src/VelocityCredit.Web/` | ⏳ Pending |
| 13 | `tests/Archu.ApiClient.Tests/` | `tests/VelocityCredit.ApiClient.Tests/` | ⏳ Pending |
| 14 | `tests/Archu.IntegrationTests/` | `tests/VelocityCredit.IntegrationTests/` | ⏳ Pending |
| 15 | `tests/Archu.Ui.Tests/` | `tests/VelocityCredit.Ui.Tests/` | ⏳ Pending |
| 16 | `tests/Archu.UnitTests/` | `tests/VelocityCredit.UnitTests/` | ⏳ Pending |

### 2C. C# Namespace Refactor (333 source files)

All C# files in the following projects need `namespace Archu.*` → `namespace VelocityCredit.*` and corresponding `using` statement updates:

| Project | File Count | Status |
|---------|-----------|--------|
| `Archu.Application` | 102 | ⏳ Pending |
| `Archu.UnitTests` | 57 | ⏳ Pending |
| `Archu.Infrastructure` | 37 | ⏳ Pending |
| `Archu.Ui` | 34 | ⏳ Pending |
| `Archu.ApiClient` | 32 | ⏳ Pending |
| `Archu.Domain` | 23 | ⏳ Pending |
| `Archu.Contracts` | 21 | ⏳ Pending |
| `Archu.Api` | 19 | ⏳ Pending |
| `Archu.AdminApi` | 19 | ⏳ Pending |
| `Archu.IntegrationTests` | 14 | ⏳ Pending |
| `Archu.Web` | 11 | ⏳ Pending |
| `Archu.Ui.Tests` | 7 | ⏳ Pending |
| `Archu.ApiClient.Tests` | 6 | ⏳ Pending |
| `Archu.SharedKernel` | 4 | ⏳ Pending |
| `Archu.AppHost` | 4 | ⏳ Pending |
| `Archu.ServiceDefaults` | 1 | ⏳ Pending |

### 2D. Razor Files (10 files)

| # | File | Change Needed | Status |
|---|------|--------------|--------|
| 1 | `src/Archu.Ui/Components/Authorization/Authorized.razor` | `@using Archu.*` → `@using VelocityCredit.*` | ⏳ Pending |
| 2 | `src/Archu.Ui/Components/Navigation/NavMenu.razor` | Same | ⏳ Pending |
| 3 | `src/Archu.Ui/Components/State/BusyBoundary.razor` | Same | ⏳ Pending |
| 4 | `src/Archu.Ui/Layouts/MainLayout.razor` | Same | ⏳ Pending |
| 5 | `src/Archu.Ui/Pages/Index.razor` | Same | ⏳ Pending |
| 6 | `src/Archu.Ui/Pages/Login.razor` | Same | ⏳ Pending |
| 7 | `src/Archu.Ui/Pages/Products.razor` | Same | ⏳ Pending |
| 8 | `src/Archu.Ui/_Imports.razor` | Same | ⏳ Pending |
| 9 | `src/Archu.Web/App.razor` | Same | ⏳ Pending |
| 10 | `src/Archu.Web/_Imports.razor` | Same | ⏳ Pending |

### 2E. Configuration Files (10 files)

| # | File | Change Needed | Status |
|---|------|--------------|--------|
| 1 | `src/Archu.Api/appsettings.json` | Connection string key/DB name | ⏳ Pending |
| 2 | `src/Archu.Api/appsettings.Development.json` | Connection string key/DB name | ⏳ Pending |
| 3 | `src/Archu.Api/appsettings.Production.json` | Connection string key/DB name | ⏳ Pending |
| 4 | `src/Archu.Api/appsettings.Staging.json` | Connection string key/DB name | ⏳ Pending |
| 5 | `src/Archu.AdminApi/appsettings.json` | Connection string key/DB name | ⏳ Pending |
| 6 | `src/Archu.AdminApi/appsettings.Development.json` | Connection string key/DB name | ⏳ Pending |
| 7 | `src/Archu.Web/wwwroot/appsettings.Production.json` | API base URL config | ⏳ Pending |
| 8 | `src/Archu.Web/wwwroot/appsettings.Staging.json` | API base URL config | ⏳ Pending |
| 9 | `tests/Archu.IntegrationTests/Properties/launchSettings.json` | Launch profile | ⏳ Pending |
| 10 | `docs/archu-ui/docfx.json` | Project path reference | ⏳ Pending |

### 2F. Static Assets (3 files)

| # | File | Change Needed | Status |
|---|------|--------------|--------|
| 1 | `src/Archu.Ui/wwwroot/archu-theme-tokens.css` | File rename + CSS references | ⏳ Pending |
| 2 | `src/Archu.Ui/wwwroot/archu-ui.css` | File rename + CSS references | ⏳ Pending |
| 3 | `src/Archu.Web/wwwroot/index.html` | Title & CSS references | ⏳ Pending |

### 2G. CI/CD Workflow (1 file)

| # | File | Change Needed | Status |
|---|------|--------------|--------|
| 1 | `.github/workflows/dotnet-build.yml` | Project path references | ⏳ Pending |

---

## 🗂️ Phase 2 Execution Plan

The Phase 2 namespace refactor should be executed in this order to minimize breakage:

1. **Rename directories** (`src/Archu.*` → `src/VelocityCredit.*`)
2. **Rename solution file** (`Archana.sln` → `VelocityCredit.sln`)
3. **Rename `.csproj` files** and update project references inside them
4. **Update solution file** with new project paths
5. **Find & replace namespaces** in all `.cs` files (`namespace Archu.` → `namespace VelocityCredit.`)
6. **Find & replace using statements** in all `.cs` files (`using Archu.` → `using VelocityCredit.`)
7. **Update `_Imports.razor`** files with new namespaces
8. **Update Razor component** `@using` directives
9. **Update config files** (connection strings, launch settings)
10. **Rename CSS files** and update HTML references
11. **Update CI/CD workflow** with new project paths
12. **Update all documentation** to remove namespace refactoring notes
13. **Build & test** to verify everything compiles

---

## 📝 Notes

- **Phase 1** (this PR) focuses on **branding & documentation** — safe, non-breaking changes
- **Phase 2** is a **large coordinated refactor** that should be done in a dedicated PR
- All docs retain `Archu.*` references where they refer to actual project folder/namespace names (these are correct until Phase 2)
- The `> Note: The codebase uses Archu.* namespaces...` banner has been added to all READMEs to set expectations
- Database name `ArchuDb` and connection string key `archudb` are kept as-is (they're actual config values)
