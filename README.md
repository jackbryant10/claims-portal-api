# Roofing Claims API

ASP.NET Core API for the roofing claims portal. Contractors upload claims (an Eagle report, the carrier estimate and photos), and our review team sends back the items that are missing or underpriced.

## Local development (no cloud cost)

You need Docker Desktop.

```bash
cp .env.example .env        # then set MSSQL_SA_PASSWORD
docker compose up -d        # starts SQL Server and Azurite, then creates the DB and loads sample data
```

| Service | Address | Credentials |
|---|---|---|
| SQL Server 2022 | `localhost,1433`, database `RoofingClaims` | `sa` / the password in `.env` |
| Azurite blob | `http://127.0.0.1:10000/devstoreaccount1` | `UseDevelopmentStorage=true` |

Connection strings for `appsettings.Local.json` (this file is gitignored):

```json
"ConnectionStrings": {
  "SqlServer": "Server=localhost,1433;Database=RoofingClaims;User Id=sa;Password=<from .env>;TrustServerCertificate=True"
},
"AzureStorage": { "ConnectionString": "UseDevelopmentStorage=true", "Container": "claim-files" }
```

Useful commands:

- `docker compose run --rm db-init` re-applies the SQL scripts after you change them. It's safe to re-run: tables are created only if they're missing, procs use `CREATE OR ALTER`, and the sample data loads only into an empty database.
- `docker compose down -v` wipes all local data, both SQL and blobs.

## Database (`SQL/`)

- `Tables/dbo.RoofingClaims_Schema.sql` holds the schema. **Read its header comment first.** It covers tenancy, scoping rules, the status flow and the proc return codes.
- `Seed/` holds the lookup values (run every time) and the sample data (local only).
- `Procs/` holds the stored procedures, grouped by area.

Status flow: `Draft → Submitted ("New") → InReview ⇄ InfoRequested → FindingsSent`.

Procs return `0` OK, `1` NotFound/not yours, `2` InvalidState or `3` ValidationFailed. Read these through a `ReturnValue` parameter. Procs manage their own transactions, so call them without an outer transaction.

## API (`RoofingCRM/`)

```bash
cd RoofingCRM && dotnet run --launch-profile http    # http://localhost:5111, OpenAPI at /openapi/v1.json
```

**Signing in locally.** You don't need Auth0 yet. In Development, send the header `X-Dev-User: contractor` (or `contractor2`, `reviewer`, `admin`) to act as a seeded sample user. The personas live under `DevAuth` in `appsettings.Development.json`. `RoofingCRM.http` has ready-made requests. Outside Development, only Auth0 JWTs are accepted (`Auth0:Domain`, `Auth0:Audience`, `Auth0:ClaimNamespace`).

**How a request is handled.** Authentication runs first. `CurrentUserMiddleware` then calls `AppUserUpsert` (cached for 5 minutes) and attaches a `CurrentUser`, and endpoints take that `CurrentUser` as a parameter. Contractor-reachable procs get `user.Scope` (the company id from the token, or NULL for the team). They never get an id from the request. Proc return codes map to 404 / 409 / 400 problem responses.

| Area | Routes |
|---|---|
| Me | `GET /api/me`, `GET /api/team-users` (team) |
| Claims | `GET /api/claims` (contractor: own company; team: queue with `statusId`, `assignedToUserId`, `contractorId`, `search`), `GET /api/claims/{id}` |
| Contractor actions | `POST /api/claims`, `PUT/DELETE /api/claims/{id}`, `POST .../submit`, `POST .../provide-info` |
| Team actions | `POST .../assign`, `POST .../request-info`, `POST .../send-findings`, `POST/PUT/DELETE .../findings[/{findingId}]` |
| Files | `POST .../files` → SAS upload URL, browser PUTs to blob, `POST .../files/{fileId}/complete`, `GET .../files/{fileId}/download`, `DELETE .../files/{fileId}` |
| Contractors | `GET /api/contractors[/{id}]` (team), `POST/PUT` (admin) |

**Emails** are only written to the log for now (`LoggingEmailSender`). Each one is still recorded as a `TeamNotified`/`ContractorNotified` claim event.

**Inviting users** (Admin only). `POST /api/invites { email, name, role, contractorId }` creates the Auth0 user with `role`/`contractorId` already in `app_metadata` and gets the user a link to set their own password. With `Auth0:Management:SendInvitesVia` = `Auth0` (the default for now), Auth0 sends its standard change-password email through its built-in provider. That provider is for testing only, so set up a real provider before onboarding real users, and it needs `Auth0:ClientId` (the SPA app). With `App`, the API creates a 7-day link and sends its own invite email. `POST /api/invites/resend { email }` sends a fresh link. The feature needs a Machine-to-Machine app in Auth0 with the Management API scopes `create:users`, `read:users` and `create:user_tickets`, configured as `Auth0:Management:ClientId` and `ClientSecret` in `appsettings.Local.json`. Without them the endpoint returns 503.
