# Roofing Claims API

ASP.NET Core API for the roofing claims portal. Contractors upload claims and our review team sends back the items that are missing or underpriced.

- **Required to submit:** the carrier estimate and at least one photo.
- **Optional:** an Eagle report, and web links to documents hosted elsewhere.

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

**How a request is handled.** Authentication runs first. `CurrentUserMiddleware` then calls `AppUserUpsert` (cached for 5 minutes) and attaches a `CurrentUser`, and endpoints take that `CurrentUser` as a parameter. Every repository call a user can reach gets `CurrentUser.Access`, an `AccessScope` built from the token and never from the request. The procs receive it as `@ContractorId` and `@TeamScopeUserId`, and anything outside it answers 404. Proc return codes map to 404 / 409 / 400 problem responses.

**Who sees what.** Each contractor company has an account manager (`Contractor.AccountManagerUserId`), a Reviewer or Admin.

| Role | Sees |
|---|---|
| Contractor | Their own company's claims |
| Reviewer | Only the companies they manage, and those companies' claims, files and findings |
| Admin | Everything, including unassigned companies (which only admins can see) |

`@TeamScopeUserId` has no default in the procs, so a call that leaves it out fails instead of showing everything. A claim can be assigned only to someone who can see it: an admin, or the company's account manager. New-claim emails go to the account manager, or to `Notifications:TeamEmail` when the company is unassigned.

| Area | Routes |
|---|---|
| Me | `GET /api/me`, `GET /api/team-users` (team) |
| Claims | `GET /api/claims` (contractor: own company; team: queue with `statusId`, `assignedToUserId`, `contractorId`, `search`), `GET /api/claims/{id}` |
| Contractor actions | `POST /api/claims`, `PUT/DELETE /api/claims/{id}`, `POST .../submit`, `POST .../provide-info` |
| Team actions | `POST .../assign`, `POST .../request-info`, `POST .../send-findings`, `POST/PUT/DELETE .../findings[/{findingId}]` |
| Files | `POST .../files` → SAS upload URL, browser PUTs to blob, `POST .../files/{fileId}/complete`, `GET .../files/{fileId}/download`, `DELETE .../files/{fileId}` |
| Links | `POST .../links { url, label }`, `DELETE .../links/{linkId}` (contractor; Draft or InfoRequested; http/https only; up to 50 per claim). Returned with the claim as `links`. The API stores the address and never fetches it. |
| Contractors | `GET /api/contractors[/{id}]` (team; reviewers see only their own), `POST/PUT` (admin; `POST` accepts `accountManagerUserId`), `PUT .../{id}/account-manager { accountManagerUserId }` (admin: reassigns the company and its claims) |

| Invites | `GET/POST /api/invites`, `POST .../{id}/resend`, `DELETE .../{id}` (team, scoped); `POST /api/invites/lookup` (anonymous), `POST /api/invites/redeem` (signed in, no role needed) |

## Signing up (invites)

Contractors can't sign up on their own. A team member invites them, and the invite decides their company and who manages it.

1. **A team member invites.** `POST /api/invites { email, name, contractorId | companyName }`:
   - `contractorId` adds the person to an existing company.
   - `companyName` creates a new company, managed by the reviewer who sent the invite. An admin can pick the manager with `accountManagerUserId`.
   - Reviewers can only invite into companies they manage. Admins can also invite team members with `role: "Reviewer"` or `"Admin"`.

   The API stores the invite (only a SHA-256 hash of the token) and emails `{Notifications:AppBaseUrl}/join?invite=<token>`. The response also includes the link (`inviteUrl`) and whether the email went out (`emailSent`), so the team member can send it another way. Links last `Invitations:LinkDays` (7) days. Each address can have only one open invite, and none if it already has an account. `resend` issues a new link (the old one stops working), and `DELETE` revokes the invite.
2. **The invitee opens the link.** The web app's `/join` page calls `POST /api/invites/lookup { token }` (anonymous) to show who invited them and to which company. It then sends them to Auth0's sign-up screen with their email filled in.
3. **The invitee signs up, then redeems the invite.** Their first token has no role, so `CurrentUserMiddleware` blocks every endpoint except `POST /api/invites/redeem { token }` (`[AllowUnprovisionedUser]`).
   - The API looks the user up in Auth0. They must have no role yet, and their email must match the invite.
   - It marks the invite as used, then writes `role` and `contractorId` into their Auth0 `app_metadata` and marks their email verified.
   - If the Auth0 call fails, the invite is released so the same link can be retried.
   - The web app then fetches a fresh access token, which carries the new claims.

Nothing is created in Auth0 until step 3. Someone who signs up without an invite only ever sees the "not set up" message.

### Auth0 setup for sign-up

1. **Post-login Action:** deploy [`Auth0/post-login-action.js`](Auth0/post-login-action.js). It copies `role`, `contractorId`, `email` and `name` into the access token. Setup steps are at the top of the file.
2. **Database connection:** turn sign-ups **on**. Invitees create their own account on the Auth0 sign-up screen.
3. **Machine-to-Machine app:** authorise it for the Management API with the scopes **`read:users`** and **`update:users`**. Put its credentials in `Auth0:Management:ClientId` and `ClientSecret` in `appsettings.Local.json`. Without them, redeem returns 503. The old invite flow's scopes (`create:users`, `create:user_tickets`) can be removed.

## Emails

Emails go out over SMTP when `Email:SmtpHost` is set: invites, new-claim notices to the account manager, info requests and findings. This works with any provider (SendGrid, Microsoft 365, Azure Communication Services and others). Keep `SmtpPassword` in `appsettings.Local.json` or a secret store. Without a host, emails are only written to the log. Notification emails are recorded as `TeamNotified`/`ContractorNotified` claim events, and a failed email never fails the request.

To see emails locally, start Mailpit and point the API at it in `appsettings.Local.json`. The inbox is at <http://localhost:8025>.

```bash
docker compose --profile mail up -d
```

```json
"Email": { "SmtpHost": "localhost", "SmtpPort": 1025, "SmtpSecurity": "None" }
```

## Tests (`RoofingCRM.Tests/`)

```bash
docker compose up -d     # the integration tests need the local SQL Server
dotnet test
```

The integration tests create a throwaway `RoofingClaims_Test_<guid>` database from the scripts in `SQL/`, then run the API in-process with test personas (dev sign-in). Auth0 and email are faked. The database is dropped at the end, and your `RoofingClaims` database is never touched. They connect with the server in `appsettings.Local.json`, or with the `ROOFING_TEST_SQL` environment variable if it's set (for CI).

- `TeamScopingTests` checks that every team action on another reviewer's claim returns 404 and changes nothing.
- `InviteTests` covers the whole sign-up flow and its rules.
