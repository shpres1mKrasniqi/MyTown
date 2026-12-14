# MyTown – Project Improvement Plan

Tracking document for the audit, refactoring, hardening, testing and production-readiness work.
Updated at the end of every phase.

| Field | Value |
|---|---|
| Repository | https://github.com/shpres1mKrasniqi/MyTown |
| Baseline commit | `05451ed` (main) – "Language Translation - Shqip dhe anglisht" |
| Local clone | `C:\Users\Admin\source\repos\MyTown` |
| Last updated | 2026-12-14 – end of Phase 2 |
| Work branch | `chore/production-readiness` (from `05451ed`; Phase 2 committed, **not pushed**) |
| Current phase | Phase 2 COMPLETED · Phase 3 NOT STARTED |

Status legend: `NOT STARTED` · `IN PROGRESS` · `COMPLETED` · `BLOCKED`
Severity legend: **Critical** (exploitable now, data exposure or account takeover) · **High** · **Medium** · **Low**

---

## 1. What the application is

MyTown is a municipal e-government platform (Kosovo municipalities, "komuna"). Three roles:

- **Citizen** – registers (with optional ID-card OCR), reports issues with photos, comments/likes, votes on project proposals, requests meetings with the mayor, submits construction-permit requests, receives notifications.
- **Staff** – publishes events and project proposals, handles meeting requests and permit requests, updates issue status, views/exports municipality history (PDF).
- **Admin** – manages municipalities, departments, staff, citizens, issue categories, work schedules; CSV/Excel/JSON import and export.

### Technology stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core **.NET 10**, controllers, FluentValidation, JWT in HttpOnly cookies, BCrypt |
| Architecture | 4 projects in a ports-and-adapters layout: `Domain` → `Application` (services + inbound/outbound ports) → `Infrastructure` (EF Core, Mongo, SMTP, SignalR sender) → `API` |
| Relational DB | SQL Server via EF Core 10 (8 migrations, plus a hand-exported `update.sql`) |
| Document DB | MongoDB (issue likes/comments, event reactions, proposal votes) |
| Real-time | SignalR – 5 hubs mapped (`events`, `problems`, `notifications`, `votat`, `proposals`) |
| External | Azure AI Document Intelligence (ID OCR), Gmail SMTP (password reset), QuestPDF, ClosedXML |
| Frontend | React 19, Vite 7, Tailwind 4, React Router 7, Zustand, Axios, SignalR client, i18next (sq/en), Recharts |
| Tests / CI / Docker | **None** |

### Repository state at baseline

- 450 tracked files, 5 contributors, branches: `main`, `feature/events`, `rikthim-branch`, `rinor-notifications`.
- Working tree clean. No secrets found in the full git history (checked `.env`, appsettings, connection strings, keys).
- 21 user-uploaded issue images are committed under `wwwroot/images/issues/` despite a `.gitignore` rule.
- Configuration is read from a `.env` file via `DotNetEnv` + `Environment.GetEnvironmentVariable` scattered across `Program.cs`, `AuthService`, `TokenService`, `AdminSeed`. There is no `.env.example`, and the README does not list the required variables, so a new developer cannot start the API.

### Baseline verification

| Check | Result |
|---|---|
| Frontend `npm ci` | OK |
| Frontend `npm run build` | **OK** (largest chunk 378 kB / 124 kB gzip) |
| Frontend `eslint .` | **47 problems – 38 errors, 9 warnings** |
| Frontend `npm audit --omit=dev` | **High-severity advisories** in axios, react-router, js-cookie, form-data, picomatch, postcss, nanoid; moderate in follow-redirects, i18next, esbuild |
| Backend `dotnet restore/build` | OK once NuGet was allowed (2026-12-14): **0 errors, 183 warnings** (175 compiler/analyzer, almost all nullable; 8 NuGet vulnerability warnings) |
| Backend tests | None exist |

---

## 2. Audit findings

### 2.1 Security

| ID | Sev. | Finding | Location |
|---|---|---|---|
| SEC-01 | **Critical** | `GET/PUT/DELETE /api/Citizen` have **no authorization** (attributes commented out). Anyone on the internet can list every citizen (name, email, phone, address), change any citizen's **email**, and deactivate any account. Changing the email and then calling forgot-password is a full **account takeover**. | `CitizenController` |
| SEC-02 | **Critical** | `DataExchangeController` has no `[Authorize]`. **Anonymous export** of all issues, meeting requests (incl. private reasons), construction permits, events, proposals. Import is open to any logged-in user and lets them create meeting/permit requests **on behalf of arbitrary citizen IDs**. | `DataExchangeController`, `DataExchangeService` |
| SEC-03 | **Critical** | **Unrestricted file upload** for issues/events/proposals: any extension (`.html`, `.svg`, `.js`) is saved under `wwwroot` and served by `UseStaticFiles` from the API origin. The API origin is where the auth cookies are scoped, so stored XSS there can act as the victim. No size/count limits. | `FileService` |
| SEC-04 | **Critical** | SignalR hubs are unauthenticated and trust client input: any client can call `JoinUserGroup("<anyId>")` or `JoinStaffGroup()` and **receive other users' private notifications**. | `NotificationHub`, `EventHub` |
| SEC-05 | **Critical** | Password-reset code is 6 digits with **no attempt limit** and no rate limit; the whole code space can be brute-forced within the 15-minute window. | `PasswordResetToken`, `AuthService.ResetPasswordAsync` |
| SEC-06 | **Critical** | `/api/AdvancedSearch/{citizens,staff,meetingRequests,issues,departments}` are **anonymous** – PII search for anyone. | `AdvancedSearchController` |
| SEC-07 | **Critical** | `ConstructionPermitRequestController` has no `[Authorize]`: anonymous read of all permit requests and document metadata (including **absolute server file paths**). Any citizen can soft-delete **any** citizen's request (no ownership check). | controller + service |
| SEC-08 | High | **CSRF**: auth cookies are `SameSite=None`. Endpoints taking `multipart/form-data` (create issue, permit, event, proposal, import) are CORS "simple requests", so a malicious site can submit them with the victim's cookies. No antiforgery token. | `AuthController.SetCookies`, `[FromForm]` endpoints |
| SEC-09 | High | `PUT/DELETE /api/IssueCategory/{id}` have no permission policy – any authenticated citizen can rename or delete categories. | `IssueCategoryController` |
| SEC-10 | High | Issue **IDOR**: any citizen can edit any issue (`PUT /issues/{id}/details`, no ownership check). Citizens hold `CanDeleteIssue` and delete has no ownership check, so any citizen can delete any issue. `PATCH /status` has no policy (any staff, any municipality). | `IssuesController`, `IssueService`, `PermissionSeed` |
| SEC-11 | High | `PUT /api/Notification/{id}/read` – IDOR (no owner check); controller lacks `[Authorize]`. | `NotificationController`, `NotificationService` |
| SEC-12 | High | `/api/id-scan/extract` is **anonymous**, so anyone can run up the paid Azure OCR bill. The service logs the **full OCR text of ID cards** (PII) at Information level and returns inner exception messages. | `IdScanController`, `AzureIdScanService` |
| SEC-13 | High | Over-broad citizen permissions: `CanViewCitizen`, `CanViewStaff`, `CanViewMeetingRequests`. `GET /api/MeetingRequest` returns **every citizen's** meeting requests to any citizen. | `PermissionSeed`, `MeetingRequestService` |
| SEC-14 | High | Hard-coded fallback secrets: `REFRESH_TOKEN_SECRET_KEY` falls back to a constant string; the seeded admin `admin@myTown.com` falls back to the password `DefaultLocalPassword123!`. | `TokenService`, `AdminSeed` |
| SEC-15 | High | Refresh flow: user `IsActive` is not re-checked (deactivated users keep access); logout does not revoke the refresh token server-side; there is no refresh-token reuse detection; cookie lifetimes are hard-coded (15 min / 7 days) instead of read from settings. | `AuthService`, `AuthController` |
| SEC-16 | High | **No rate limiting** anywhere (login, register, forgot/reset password, uploads, OCR). | `Program.cs` |
| SEC-17 | High | Vulnerable frontend dependencies (see baseline). `xlsx@0.18.5` (known CVEs, unmaintained on npm) and `js-cookies` are installed but **unused**. | `frontend/package.json` |
| SEC-18 | Medium | Exception details are returned to clients across 63 `catch (Exception)` blocks. `HistoryController` returns `ex.ToString()` (**stack traces**). | controllers |
| SEC-19 | Medium | No security headers (CSP, `X-Content-Type-Options`, frame options, Referrer-Policy). HTTPS redirection and HSTS are commented out. CORS origin is hard-coded. `AllowedHosts: *`. | `Program.cs` |
| SEC-20 | Medium | `Users.Email` has **no unique index**. `ExistsByEmailAsync` ignores inactive users, so duplicate accounts per email are possible (check-then-insert race as well). | `MyTownDbContext`, `UserRepository` |
| SEC-21 | Medium | HTML injection in the reset email: user-controlled `FirstName` is interpolated into HTML without encoding. | `SmtpEmailService` |
| SEC-22 | Medium | User enumeration: lockout messages are only shown for existing accounts, and BCrypt runs only when the user exists (timing difference). | `AuthService.LoginAsync` |
| SEC-23 | Medium | Debug code prints **all JWT claims** to stdout on every event creation. | `EventsController.Create` |
| SEC-24 | Medium | CSV export is not protected against formula injection (`=`, `+`, `-`, `@`). Import has no size or row limits. | `DataExchangeService` |
| SEC-25 | Low | No password complexity policy beyond length 8. `/api/Auth/register` has no validator at all. | validators |

### 2.2 Functional bugs

| ID | Sev. | Finding | Location |
|---|---|---|---|
| BUG-01 | High | Event creation passes `staff.DepartmentId` as the **KomunaId**, so events are attached to the wrong municipality and notifications go to the wrong citizens. | `EventService.CreateEventAsync` |
| BUG-02 | High | Token refresh omits the `KomunaId` claim. After the first refresh (15 min), citizens can no longer create meeting or permit requests ("KomunaId is required"). | `AuthService.RefreshTokenAsync` |
| BUG-03 | High | Voting never checks that the proposal exists, that voting is open (`IsVotingOpen()` is never called), or that the citizen belongs to the proposal's municipality. | `ProposalVotesService` |
| BUG-04 | High | Hard-coded `https://localhost:7214` in 8 backend file-URL builders and 9 frontend API/hub URLs, so every deployed environment breaks. | services, `frontend/src/**` |
| BUG-05 | High | Fresh production database: roles, permissions and settings are seeded **only in Development**, and migrations are never applied. Registration fails with "Roli nuk u gjet". | `Program.cs` |
| BUG-06 | Medium | `UpdateDocumentsAsync` loads the request by `dto.RequestId` and ignores the route `id`. | `ConstructionPermitRequestService` |
| BUG-07 | Medium | Construction documents are stored outside `wwwroot` and the response exposes the absolute path as `FileUrl`, so they are not downloadable through the app. | `DocumentFileService` |
| BUG-08 | Medium | `BuildingHub` is used via `IHubContext` but never mapped, so permit notifications never reach clients. `MeetingsHub` is dead code. | `Program.cs`, hubs |
| BUG-09 | Medium | Meetings export: CSV header has 7 columns but rows have 8. The Excel export writes `CreatedAt` into the `KomunaId` column. | `DataExchangeService` |
| BUG-10 | Medium | Citizen creation runs 4 separate `SaveChanges` calls without a transaction (half-created users on failure). The null-check happens after the dereference. `DateTime.Parse` is culture-dependent. Email update has no uniqueness check. Role IDs `2`/`3` are hard-coded. | `CitizenService`, `StaffService` |
| BUG-11 | Low | `MeetingRequest` validates against `DateTime.Now` (local) while the rest of the system uses UTC. | `MeetingRequest` |
| BUG-12 | Low | Two overlapping registration paths (`/api/Auth/register` without a citizen profile, `/api/Citizen` with one); both are referenced by frontend services. | `AuthService`, `CitizenService` |
| BUG-13 | High | *(found in Phase 2)* `MeetingRequestsList` lost all of its imports in commit `ebeed9d`, so the meetings page threw a ReferenceError on render (`/meetings` route and staff dashboard). **Fixed in Phase 2.** | `frontend/src/pages/MeetingRequestsList.jsx` |
| BUG-14 | Medium | *(found in Phase 2)* The citizen "Përditëso" button on an issue navigated to the proposals edit route with an undefined `id` (regressed in `ebeed9d`). **Fixed in Phase 2.** | `frontend/src/components/Issues/IssueHeader.jsx` |
| BUG-15 | Low | *(found in Phase 2)* The meeting search page passes `onStatusUpdate` to `DataTable`, but the table only renders a status badge, so staff cannot change a status from that view (they can from "Menaxho takimet"). Open – decide in Phase 3. | `MeetingRequestsSearch.jsx`, `DataTable.jsx` |

### 2.3 Architecture & code quality

| ID | Sev. | Finding |
|---|---|---|
| ARC-01 | High | **No centralized error handling.** 68 `throw new Exception(...)` and 63 `catch (Exception)` blocks map everything to 400/404 by hand, so "not found", "forbidden" and "validation" cannot be told apart and real 500s are hidden. Exceptions are used for control flow. |
| ARC-02 | High | **Authorization is not modelled in the application layer.** There is no current-user abstraction and no resource ownership or municipality scoping. Every controller re-implements `GetUserId/GetCitizenId/GetStaffId/GetIpAddress` (copied in ~12 controllers). |
| ARC-03 | Medium | Layer leaks: `Application` references ASP.NET Core (`IFormFile`, `IWebHostEnvironment`, `IConfiguration`) and EF Core (`ToListAsync`/`CountAsync` on `IQueryable`). `DataExchangeService` lives in `Application` under namespace `MyTown.API.Services`. Package references are duplicated (QuestPDF ×4, ClosedXML ×2, SignalR packages in `Domain`). |
| ARC-04 | Medium | Configuration: `Environment.GetEnvironmentVariable` everywhere, no Options validation. The app refuses to start without SMTP credentials and crashes lazily if Azure settings are missing. `AddAzureDocumentIntelligence()` is defined but unused (duplicate registration in `Program.cs`). |
| ARC-05 | Medium | Inconsistent unit of work: some repositories call `SaveChanges` themselves, services call it 2–4 times per operation, and there are no transactions. |
| ARC-06 | Medium | Mapping duplicated: the same DTO projection and file-URL logic are copied 4–6 times per entity. `DataExchangeService` repeats near-identical blocks ×3 formats ×5 entities (495 lines). |
| ARC-07 | Low | Mixed Albanian/English naming (`Komuna`, `Votat`, `Premission`, `SmptEmailService`), a typo'd file name (`IdScannController`), unused `using`s, commented-out code blocks, no `.editorconfig`, no analyzers, nullable warnings. |
| ARC-08 | Low | Frontend: API base URL and hub URLs are hard-coded; `console.log` debugging in the axios interceptor; 38 lint errors; hooks live under `pages/` (`useCitizenNotifications.jsx`, `Usenotification.jsx`); duplicated chart components (`ProposalsChart` vs `admin/ProposalChart`); no environment configuration (`import.meta.env`). |

### 2.4 Database & performance

| ID | Sev. | Finding |
|---|---|---|
| PERF-01 | High | **Notification fan-out in the request path.** Creating a proposal or event loops over every citizen in the municipality and calls `CreateNotificationAsync` – one `SaveChanges` plus one SignalR send **per citizen**. For a 50k-citizen municipality that is 50k DB round trips inside one HTTP request. Must be batched and moved off the request thread. |
| PERF-02 | High | `IssueService.GetAllAsync/GetByIdAsync` load **the entire `Files` table** into memory and filter per issue in C# (O(issues × files)). No pagination on list endpoints (issues, events, proposals, citizens, meetings, permits). |
| PERF-03 | Medium | Missing indexes / unbounded columns: `RefreshTokens.TokenHash` (looked up on every refresh; `nvarchar(max)`, so unindexable), `Users.Email` (unique), `Notifications.UserId`, `Files(Entity, EntityId)`, `Issues(KomunaId, Status, CreatedAt)`, `AuditLogs`. Almost every string column is `nvarchar(max)`. |
| PERF-04 | Medium | Cartesian explosion: multi-collection `Include` chains without `AsSplitQuery`. Read queries are tracked (no `AsNoTracking`) in several repositories. `AdvancedSearchService.SearchDepartmentsAsync` uses a **synchronous** `.ToList()` inside an async method. |
| PERF-05 | Medium | `GetVotesAsync` loads all vote documents into memory to count them (should be a `CountDocuments`/aggregation). Comment author names are resolved one by one. |
| PERF-06 | Low | `ToLower().Contains()` searches defeat SQL Server collation and indexes (SQL Server is already case-insensitive by default). |

### 2.5 Operations, testing, DevEx

| ID | Sev. | Finding |
|---|---|---|
| OPS-01 | High | **Zero automated tests** (backend and frontend). |
| OPS-02 | High | No CI/CD, no Dockerfiles, no docker-compose, no health checks, no `.env.example`. |
| OPS-03 | Medium | Logging is `Console.WriteLine` (11 places); `ILogger` is used in one class only. No structured logging, correlation IDs, or request logging. |
| OPS-04 | Medium | `.gitignore` ignores `appsettings.*.json`, but both files are tracked. User uploads are tracked in git. `update.sql`, `*.csproj.user` and sample CSVs sit in the repo root/projects. `bin/` was committed earlier in history. |
| OPS-05 | Low | README lists features but not the required environment variables, migration steps or run commands. |

---

## 3. Redis evaluation (preliminary – decided in Phase 4)

| Candidate use | Verdict |
|---|---|
| Caching reference data (municipalities, issue categories, departments) | **Useful but not dependent on Redis.** Use `IDistributedCache`/`HybridCache` with an in-memory default and Redis as an opt-in provider. |
| Rate limiting (login/reset/OCR) | Built-in ASP.NET rate limiter (in-memory) is correct for one instance; Redis is only needed when running several API replicas. |
| SignalR backplane | Required **only** for multiple API replicas; add as opt-in config (`Redis:ConnectionString`). |
| Sessions / distributed state | Not needed – auth is stateless JWT + DB-stored refresh tokens. |
| Background notification fan-out | An in-process `Channel<T>` + `BackgroundService` is enough for one instance. |

**Planned decision:** Redis stays **optional**. It is enabled by configuration for distributed cache plus SignalR backplane. With no Redis configured, the app runs entirely in-memory, so development needs no extra infrastructure.

---

## 4. Architecture decisions (proposed)

1. **Keep the existing 4-project ports-and-adapters structure.** It is a sound base. Fix the leaks instead of rewriting:
   - move `IFormFile`/hosting concerns behind an `IFileStorage` port;
   - move `DataExchangeService` to the correct namespace.
2. **Typed domain/application exceptions** (`NotFoundException`, `ForbiddenException`, `ConflictException`, `ValidationException`, `BusinessRuleException`), plus one global `IExceptionHandler` that returns RFC 7807 `ProblemDetails`. Controller `try/catch` blocks are removed.
3. **`ICurrentUser` abstraction** (user, citizen, staff and municipality IDs, IP, permissions), used by services for ownership and municipality scoping. A `[Authorize]` fallback policy makes every endpoint authenticated by default; public endpoints are explicitly `[AllowAnonymous]`.
4. **Options pattern with startup validation** for JWT, email, Mongo, Azure, storage, CORS and Redis. `.env` stays supported for local development through environment-variable configuration binding. Optional integrations (SMTP, Azure OCR, Mongo) degrade gracefully instead of blocking startup.
5. **Tests:** xUnit for unit and integration tests. Integration tests use `WebApplicationFactory`. The database choice depends on what infrastructure is reachable: SQL Server Testcontainers if Docker images can be pulled, otherwise SQLite in-memory. Mongo is put behind fakes or interfaces. Frontend tests use Vitest + Testing Library. Coverage via coverlet.

---

## 5. Roadmap and task tracking

### Phase 1 – Discovery & audit · `COMPLETED`
- [x] Locate or clone the repo locally (none existed; cloned to `C:\Users\Admin\source\repos\MyTown`; all branches fetched; tree clean)
- [x] Inspect structure, dependencies, configuration, git history (incl. secret scan)
- [x] Read all controllers, services, repositories, domain, seeds, migrations snapshot, hubs
- [x] Frontend install / lint / build / audit baseline
- [ ] Backend build baseline → **BLOCKED** (§6)
- [x] Write prioritized findings and roadmap (this file)

### Phase 2 – Foundation · `COMPLETED` (2026-12-14)
- [x] 2.1 Work branch `chore/production-readiness` created from `main` @ `05451ed` (no commits)
- [x] 2.2 Backend baseline: .NET SDK 10.0.405 installed in the Linux VM; restore OK; build **0 errors / 183 warnings**
- [x] 2.3 Build standards
  - `Backend/MyTownSolution/Directory.Build.props`: nullable, implicit usings, latest C#, .NET analyzers (`AnalysisLevel=latest`), deterministic builds, NuGet audit of direct **and transitive** packages. With `-p:ContinuousIntegrationBuild=true`, any vulnerable package fails the build.
  - `Directory.Packages.props`: central package management with transitive pinning; `.csproj` files no longer carry versions
  - `global.json`: SDK ≥ 10.0.100, rolls forward to newer SDKs
  - Removed unused packages: all three in `MyTown.Domain` (SignalR client/common, QuestPDF); `Azure.AI.DocumentIntelligence`, `ClosedXML`, `SharpCompress`, `Snappier` from API; `QuestPDF`, `SharpCompress`, `Snappier` from Infrastructure. Also removed two dead `using`s that only resolved through those packages.
  - Security updates: Microsoft packages 10.0.4–10.0.6 → **10.0.16** (servicing); `System.IdentityModel.Tokens.Jwt` 8.16.0 → 8.19.2 (required by JwtBearer 10.0.16); transitive pins `System.Security.Cryptography.Pkcs` 10.0.16, `Microsoft.Bcl.Cryptography` 10.0.16, `SharpCompress` 0.49.1, `Snappier` 1.3.1. Clears GHSA-334f-vvp4-7g6p, GHSA-v5pm-xwqc-g5wc (Microsoft.OpenApi now 2.13.0), GHSA-846f-f764-76mx, GHSA-2fmv-rv2c-59x7, GHSA-jhxf-6qff-p2jg.
  - Root `.editorconfig` (C# conventions and naming as suggestions; generated migrations excluded) and `.gitattributes` (`* text=auto`, binaries marked)
- [x] 2.4 Typed, validated configuration (ARC-04, part of SEC-14)
  - Sections `ConnectionStrings:DefaultConnection`, `Jwt`, `PasswordReset`, `Email`, `Mongo`, `AzureDocumentIntelligence`, `Cors`, `AdminSeed`, `FileStorage`, bound with `AddOptions().BindConfiguration().ValidateDataAnnotations()`. Required sections also use `ValidateOnStart()` (see `Extensions/ServiceCollectionExtensions.cs`).
  - Existing `.env` names keep working through `Configuration/LegacyEnvironmentVariables.cs`. Precedence: appsettings < legacy names < `Section__Key` variables < command line. `.env` is now loaded without overwriting: real environment variables win over the file.
  - Optional integrations no longer block startup: SMTP → `DisabledEmailService`, Azure OCR → `UnavailableIdScanService`, Mongo validated on first use (startup logs a warning)
  - Removed the hard-coded fallback refresh-token HMAC key and the default admin password `DefaultLocalPassword123!`. The admin is only seeded when `AdminSeed:Password` is set.
  - CORS origins come from configuration (`Cors:AllowedOrigins` / `CORS_ALLOWED_ORIGINS`); Development allows `http://localhost:5173`
  - `Application` no longer uses `IConfiguration` (`DocumentFileService` → `FileStorageSettings`); the reset-code lifetime moved from `EmailSettings` to `PasswordResetSettings`
  - Startup `Console.WriteLine` calls in `Program.cs` → `ILogger`; startup logs which optional integrations are enabled
  - `MyTown.API/.env.example` documents every variable
- [x] 2.5 Repository hygiene (OPS-04)
  - Untracked the 21 user-uploaded issue images and `MyTown.API.csproj.user` (the files stay on disk)
  - Deleted `update.sql`: a stale generated script that covers only 4 of the 8 migrations. Regenerate it with `dotnet ef migrations script --idempotent`; a CI artifact is planned in 6.5.
  - Moved the sample import CSVs to `samples/import/`
  - `.gitignore`:
    - `appsettings.json` and `appsettings.Development.json` are no longer ignored; they must stay secret-free.
    - Now ignored: `appsettings.{Local,Staging,Production}.json`, `.env.*` (except `.env.example`), uploads, test results and coverage.
    - The frontend now ignores `dist/`.
- [x] 2.6 Frontend foundation (SEC-17, frontend part of BUG-04, ARC-08 lint)
  - `src/config/api.js` reads `VITE_API_URL` (development default `https://localhost:7214`, production default same origin). The 9 hard-coded API/hub URLs now use it; see `frontend/.env.example`.
  - ESLint **38 errors → 0**; 9 `react-hooks/exhaustive-deps` warnings remain (see §6).
    - Two of the errors were real bugs (BUG-13, BUG-14).
    - `eslint-plugin-react` `jsx-uses-vars` added, so variables used only in JSX are no longer reported as unused.
    - The rest were dead code (three never-called logout handlers that referenced an undefined `logout`), unused imports/variables, and useless try/catch.
  - Removed unused `xlsx` (unpatched CVEs), `js-cookies`, and `js-cookie`. `js-cookie` was only used by the dead logout handlers and could not clear the HttpOnly auth cookie anyway.
  - `npm audit fix` (in-range updates only: axios 1.22.0, react-router 7.18.7, vite 7.3.8, i18next 26.7.2, …): **0 vulnerabilities** (production and dev)
  - Prettier 3 added with `.prettierrc.json`, `.prettierignore` and scripts `format` / `format:check` (see 2.8)
- [x] 2.7 Verification (results below)
- [x] Commits on `chore/production-readiness` (approved by the user; not pushed):
  - `e09a09a` build(backend): central package management, analyzers and dependency security
  - `e289282` feat(config): typed, validated configuration with optional integrations
  - `9f42485` chore(repo): stop tracking runtime files and tidy the repository root
  - `8cf987d` fix(frontend): configurable API URL, lint errors and dependency cleanup
  - `75860b0` docs: add PROJECT_IMPROVEMENT_PLAN.md with the audit, roadmap and Phase 2 results
  - `b8b3cc1` style: apply dotnet format and Prettier across the codebase (2.8, formatting only)
  - chore: add `.git-blame-ignore-revs` and record the formatting pass in this file
- [x] 2.8 One-time formatting pass, kept in its own commit and listed in `.git-blame-ignore-revs`
  - The other branches (`feature/events`, `rikthim-branch`, `rinor-notifications`) were checked first: all are already fully merged into `main`, so the reformat causes no conflicts there.
  - `dotnet format whitespace`, 233 backend files: indentation, trailing whitespace and final newlines. UTF-8 byte-order marks were removed as `.editorconfig` specifies (`charset = utf-8`). No file has a non-whitespace change.
  - `prettier --write`, 49 frontend files
  - Verified behavior-neutral:
    - Release DLLs built without PDBs are **byte-identical** before and after.
    - The production bundle is identical except 4 chunks where Prettier moved a JSX text space into `{" "}`, which renders the same text.
  - `dotnet format whitespace --verify-no-changes` and `prettier --check` now pass, so CI (Phase 6) can enforce both.

#### Phase 2 validation results (2026-12-14)

| Check | Result |
|---|---|
| `dotnet restore` (NuGet audit, transitive) | OK – **0 vulnerable packages** in all 4 projects (was 5 advisories) |
| `dotnet build -c Release -p:ContinuousIntegrationBuild=true` (clean) | OK – **0 errors, 166 warnings** (was 183: 8 NuGet and 9 nullable warnings removed). Remaining: 165 nullable + 1 CA2024 |
| API startup with no configuration | Refuses to start with one message listing every missing required key (connection string, `Jwt:*`, `PasswordReset:SecretKey`) |
| API startup with the legacy `.env` names, no SQL/Mongo/SMTP/Azure | Starts in Production mode. Mongo is reported unavailable and the optional integrations are logged as disabled. `GET /api/Department` → 401. CORS preflight from `http://localhost:5173` is allowed; a foreign origin gets no CORS headers. `POST /api/id-scan/extract` → "ID document scanning is not configured". |
| Configuration precedence | Verified: a real env var beats `.env`; `Jwt__SecretKey` beats `JWT_SECRET_KEY` |
| Frontend `eslint .` | **0 errors**, 9 warnings (exhaustive-deps) |
| Frontend `vite build` | OK; no `localhost` in the production bundle; largest chunk 409 kB / 134 kB gzip (was 378 / 124, from the newer axios and react-router) |
| `npm audit` | **0 vulnerabilities** |
| Formatting (2.8) | `dotnet format whitespace --verify-no-changes` OK; `prettier --check` OK; DLLs byte-identical; bundle content identical apart from 4 equivalent JSX spaces; ESLint 0 errors |
| Not verifiable here | Runs against SQL Server/MongoDB (no instances or Docker in the sandbox); Development-mode startup (seeding needs SQL Server) |

#### Changes the team must know about (Phase 2)
- **`REFRESH_TOKEN_SECRET_KEY` is now required.** Like `JWT_SECRET_KEY` and `RESET_CODE_SECRET_KEY`, it must be **at least 32 characters**. Refresh tokens hashed with an old key stop matching, so users sign in again once.
- **There is no default admin password.** Set `DEFAULT_ADMIN_PASSWORD` (or `AdminSeed__Password`) before the first Development run on an empty database.
- Real environment variables now override `.env`. Previously `.env` overwrote them.
- SMTP and Azure OCR are optional; the API starts without them.
- Files are now saved as UTF-8 **without** a byte-order mark (`.editorconfig`); Visual Studio follows this automatically.
- To hide the formatting commit from `git blame` locally, run `git config blame.ignoreRevsFile .git-blame-ignore-revs` once (GitHub applies the file automatically).
- When this branch is merged, `git pull` removes the 21 previously tracked images under `wwwroot/images/issues/` from teammates' working copies. Anyone whose local database references them should back the folder up before pulling.
- Finding status:
  - Resolved: SEC-17 and the vulnerable NuGet packages, ARC-04, OPS-04, BUG-13, BUG-14.
  - Partly resolved: SEC-14 (fallback secrets removed; cookie lifetimes remain for 4.7), BUG-04 (frontend only; backend file URLs remain for 3.5), ARC-03 (`IConfiguration` removed from Application; `IFormFile` remains), OPS-03 (`Program.cs` only).

### Phase 3 – Architecture & refactoring · `NOT STARTED`
- [ ] 3.1 Typed exceptions + global exception handler (ProblemDetails); remove controller `try/catch` (ARC-01)
- [ ] 3.2 `ICurrentUser` + base controller helpers; remove ~12 duplicated claim helpers (ARC-02)
- [ ] 3.3 `IFileStorage` port (local implementation); `Application` stops referencing ASP.NET Core (ARC-03)
- [ ] 3.4 Unit-of-work consistency + transactions for multi-step writes (ARC-05, BUG-10)
- [ ] 3.5 Central mapping / file-URL builder from configuration (ARC-06, BUG-04)
- [ ] 3.6 Fix BUG-01, BUG-02, BUG-03, BUG-06, BUG-08, BUG-09, BUG-11, BUG-12
- [ ] 3.7 Production-safe startup: migrations + reference-data seeding in all environments; admin seeding only when explicitly configured (BUG-05)
- [ ] 3.8 Replace `Console.WriteLine` with structured `ILogger` logging + request logging (OPS-03)
- [ ] 3.10 Replace the deprecated `FluentValidation.AspNetCore` auto-validation with an explicit validation filter; this also removes the ASP.NET Core framework reference from `Application` (ARC-03)
- [ ] 3.11 Frontend: resolve the 9 `react-hooks/exhaustive-deps` warnings (stable callbacks / effect dependencies); decide BUG-15
- [ ] 3.9 Verification: build + smoke run

### Phase 4 – Security & performance · `NOT STARTED`
- [ ] 4.1 Default-authenticated fallback policy; correct policies on every endpoint (SEC-01, 02, 06, 07, 09, 11, 12)
- [ ] 4.2 Ownership and municipality checks in services (SEC-07, 10, 11, 13); tighten citizen permissions with a seed migration
- [ ] 4.3 Authenticated SignalR hubs; groups derived from claims on connect, never from client arguments (SEC-04)
- [ ] 4.4 Upload hardening: extension + magic-byte allow-list, size/count limits, safe content types, `X-Content-Type-Options: nosniff`; serve construction documents through an authorized download endpoint (SEC-03, BUG-07)
- [ ] 4.5 Reset-code attempt counter + lockout; rate limiting on auth, OCR and upload endpoints (SEC-05, SEC-16)
- [ ] 4.6 Cookie and CSRF hardening (`SameSite=Lax/Strict` where the deployment allows it, plus antiforgery header for cookie-authenticated mutating requests) (SEC-08)
- [ ] 4.7 Token flow fixes: IsActive check on refresh, server-side revoke on logout, reuse detection, config-driven lifetimes; remove fallback secrets (SEC-14, SEC-15)
- [ ] 4.8 Security headers, HTTPS/HSTS, config-driven CORS, error-detail suppression, PII-safe logging (SEC-12, 18, 19, 23)
- [ ] 4.9 Email HTML encoding, CSV formula-injection guard, import limits, unique email index (SEC-20, 21, 24)
- [ ] 4.10 Performance: background notification fan-out with batched inserts (PERF-01); pagination; no full-table file loads (PERF-02); `AsNoTracking`/`AsSplitQuery`; vote counts in Mongo (PERF-04, PERF-05)
- [ ] 4.11 Migration: indexes + string max lengths + `decimal` precision (PERF-03)
- [ ] 4.12 Optional Redis (distributed cache for reference data + SignalR backplane), config-gated
- [ ] 4.13 Verification: build, security regression checks

### Phase 5 – Automated testing · `NOT STARTED`
- [ ] 5.1 `tests/MyTown.Domain.Tests`, `tests/MyTown.Application.Tests` (unit, mocked ports)
- [ ] 5.2 `tests/MyTown.API.IntegrationTests` (WebApplicationFactory; auth flows, authorization matrix, uploads, CRUD)
- [ ] 5.3 Security regression tests for every SEC item fixed
- [ ] 5.4 Frontend Vitest + Testing Library (auth service, interceptor, ProtectedRoute, key hooks)
- [ ] 5.5 Coverage report (target ≥ 80 % on Domain + Application services)

### Phase 6 – CI/CD & infrastructure · `NOT STARTED`
- [ ] 6.1 Multi-stage Dockerfiles (API, frontend via nginx), non-root, health checks
- [ ] 6.2 `docker-compose.yml` (SQL Server, MongoDB, optional Redis profile, API, frontend)
- [ ] 6.3 `/health/live` + `/health/ready` (SQL, Mongo, Redis when enabled)
- [ ] 6.4 GitHub Actions: restore with cache → format check → lint/analyzers → build → unit → integration → coverage → `dotnet list package --vulnerable` + `npm audit` → Docker build (no push or deploy without approval)
- [ ] 6.5 Dependabot config; migration bundle job

### Phase 7 – Documentation & final verification · `NOT STARTED`
- [ ] 7.1 README rewrite (setup, env vars, migrations, Docker, tests, CI, deployment)
- [ ] 7.2 `docs/adr/` for the decisions in §4
- [ ] 7.3 Full verification: all tests, builds, Docker build; final diff review
- [ ] 7.4 Final report: remaining technical debt and limitations

---

## 6. Blockers & limitations

| Item | Status | Impact |
|---|---|---|
| `api.nuget.org`, `builds.dotnet.microsoft.com` | **RESOLVED** 2026-12-14 | Allowed by the user. .NET SDK 10.0.405 is installed in the Linux VM with `dotnet-install.sh`, and the backend restores and builds. Builds run from a mirror copy inside the VM, so Linux `bin/obj` never land in the Windows checkout. |
| `FluentValidation.AspNetCore` 11.3.1 | Open (Phase 3) | Its author has deprecated it ("Legacy"), though it still works. Replacement planned in 3.10. |
| 9 frontend `react-hooks/exhaustive-deps` warnings | Open (Phase 3) | Fixing them changes when effects run, so each needs a careful refactor (3.11). |
| 165 nullable-reference warnings | Open | Burn them down while refactoring (Phases 3–4), then enable `TreatWarningsAsErrors`. |
| `mcr.microsoft.com`, Docker Hub | Not available | Docker images cannot be built or run for verification; Dockerfiles can be written but not proven. |
| SQL Server, MongoDB, SMTP, Azure Document Intelligence | No credentials or instances | End-to-end runs against real services are not possible; integration tests will use test doubles or embedded substitutes. |

---

## 7. Change log

| Date | Phase | Change | Validation |
|---|---|---|---|
| 2026-12-14 | 1 | Repository cloned locally; full audit; this plan created | Frontend build OK; lint 38 errors / 9 warnings; npm audit high findings; backend build blocked |
| 2026-12-14 | 2 | Work branch; central package management, analyzers and NuGet audit; vulnerable packages fixed; typed, validated configuration with legacy `.env` support; optional SMTP/OCR; hard-coded secrets removed; repository hygiene; frontend env-based API URL, lint 38 → 0 errors, dependency cleanup | Backend clean CI build 0 errors / 166 warnings, 0 vulnerable packages; startup smoke tests; frontend lint 0 errors, build OK, npm audit 0 |
| 2026-12-14 | 2.8 | One-time formatting pass (`b8b3cc1`): dotnet format whitespace (233 files) and Prettier (49 files); `.git-blame-ignore-revs` | Format checks pass; Release DLLs byte-identical; bundle identical apart from 4 equivalent JSX spaces |
