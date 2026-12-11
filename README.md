# Collab Workspace API

HTTP API for a collaborative workspace app. It handles user accounts, JWT sessions, workspace membership, and email invitations. An Angular client on `http://localhost:4200` is the expected frontend.

The API targets **.NET 10** and stores data in **PostgreSQL** with Entity Framework Core.

## What you can do today

- Register an account and log in.
- Receive a short-lived JWT access token, with a rotating refresh token stored in an HttpOnly cookie.
- Create a workspace (the creator becomes the owner), rename it, list the workspaces you belong to, and soft-delete one you own.
- Invite someone by email. Only the workspace owner can send an invitation. The invitee gets a link that expires after 7 days.

`Document` and `DocumentBlock` exist in the domain model and database. There are no document endpoints yet.

## Stack

| Piece | Choice |
| --- | --- |
| Runtime | .NET 10 |
| API | ASP.NET Core controllers |
| Application flow | MediatR commands and queries, FluentValidation |
| Identity | ASP.NET Core Identity (`ApplicationUser`, GUID keys) |
| Auth | JWT Bearer access tokens, hashed refresh tokens |
| Database | PostgreSQL via EF Core and Npgsql |
| Email | MailKit SMTP |
| API docs | Swagger UI in Development |

## Project layout

```
src/
  CollabWorkspace.Api/              Controllers, HTTP request models, exception handling
  CollabWorkspace.Application/      Commands, queries, validators, application interfaces
  CollabWorkspace.Domain/           Entities and enums, with no EF Core dependency
  CollabWorkspace.Infrastructure/   DbContext, migrations, Identity, JWT, SMTP
CollabWorkspace.slnx
```

The API project is the startup project. Domain types stay free of persistence details. Infrastructure implements the interfaces the application layer depends on.

Table shapes, foreign keys, and the entity diagram are in [docs/database.md](docs/database.md).

Workspace roles live on the membership, so the same user can be an owner in one workspace and an editor or member in another.

| Role | Meaning |
| --- | --- |
| `Owner` | Created the workspace, or was invited as owner. Can rename, delete, and invite. |
| `Editor` | Membership role. No extra API behavior yet. |
| `Member` | Membership role. No extra API behavior yet. |

Enums are serialized as strings (`"Owner"`, `"Editor"`, `"Member"`).

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- PostgreSQL 15 or later, running locally
- [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet) if it is not already installed:

```bash
dotnet tool install --global dotnet-ef
```

An SMTP account is required to start the API, because email settings are validated on startup. Use a real mailbox or a local catcher such as [Mailpit](https://mailpit.axllent.org/) or [smtp4dev](https://github.com/rnwood/smtp4dev).

## Configure secrets

Connection strings, the JWT signing key, and SMTP credentials stay in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets). They are not stored in `appsettings.json`.

From the repository root:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=collabworkspace;Username=postgres;Password=postgres" --project src/CollabWorkspace.Api

dotnet user-secrets set "Authentication:Jwt:Secret" "replace-with-a-random-string-at-least-32-chars" --project src/CollabWorkspace.Api
dotnet user-secrets set "Authentication:Jwt:Issuer" "collab-workspace-api" --project src/CollabWorkspace.Api
dotnet user-secrets set "Authentication:Jwt:Audience" "collab-workspace-client" --project src/CollabWorkspace.Api
dotnet user-secrets set "Authentication:Jwt:ExpirationMinutes" "15" --project src/CollabWorkspace.Api

dotnet user-secrets set "EmailSettings:SmtpHost" "smtp.gmail.com" --project src/CollabWorkspace.Api
dotnet user-secrets set "EmailSettings:SmtpPort" "587" --project src/CollabWorkspace.Api
dotnet user-secrets set "EmailSettings:SmtpUsername" "" --project src/CollabWorkspace.Api
dotnet user-secrets set "EmailSettings:SmtpPassword" "" --project src/CollabWorkspace.Api
dotnet user-secrets set "EmailSettings:FromEmail" "noreply@localhost" --project src/CollabWorkspace.Api
dotnet user-secrets set "EmailSettings:FromName" "Collab Workspace" --project src/CollabWorkspace.Api
dotnet user-secrets set "EmailSettings:EnableSsl" "true" --project src/CollabWorkspace.Api
dotnet user-secrets set "EmailSettings:FrontendBaseUrl" "http://localhost:4200" --project src/CollabWorkspace.Api
```

`Authentication:Jwt:Secret` must be at least 32 characters. `EmailSettings:SmtpHost` and `EmailSettings:FrontendBaseUrl` must be non-empty or the process exits during startup.

Invitation links are built as:

```text
{FrontendBaseUrl}/invite/accept?invId={invitationId}&token={rawToken}
```

The raw token is emailed once. The database stores only its hash.

## Database

Apply the migrations in `src/CollabWorkspace.Infrastructure/Migrations`:

```bash
dotnet ef database update --project src/CollabWorkspace.Infrastructure --startup-project src/CollabWorkspace.Api
```

To start PostgreSQL with Docker instead of a local install:

```bash
docker run --name collab-db -e POSTGRES_DB=collabworkspace -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=postgres -p 5432:5432 -d postgres:15
```

Match `ConnectionStrings:DefaultConnection` to the user, password, and database you chose.

## Run

```bash
dotnet run --project src/CollabWorkspace.Api --launch-profile https
```

| Profile | URLs |
| --- | --- |
| `https` | `https://localhost:7180` and `http://localhost:5072` |
| `http` | `http://localhost:5072` |

In Development, Swagger UI is at `/swagger` (for example `https://localhost:7180/swagger`).

CORS allows `http://localhost:4200` with credentials, so the browser can send the refresh cookie.

## Authentication

1. `POST /api/auth/register` creates the user. Passwords follow the ASP.NET Identity defaults: at least 6 characters, with an uppercase letter, a lowercase letter, a digit, and a non-alphanumeric character. Email addresses must be unique.
2. `POST /api/auth/login` checks the email and password. The response body contains `accessToken`. A refresh token is set as an HttpOnly, `Secure`, `SameSite=Lax` cookie named `refreshToken`, scoped to `/api/auth/refresh`.
3. Send the access token as `Authorization: Bearer {accessToken}` on workspace routes and `GET /api/auth/me`.
4. `POST /api/auth/refresh` reads the cookie, rotates the refresh token, and returns a new access token. Reusing a rotated token invalidates that session. Each refresh token lasts up to 7 days, and a session ends 30 days after login.

Because the cookie is `Secure`, call refresh over HTTPS. Swagger and `curl` do not store the cookie for you. Use a client that keeps cookies, or pass the `refreshToken` cookie yourself.

The access token carries `sub` (user id), `unique_name`, and `email`. The API reads the user id from `sub`. It does not trust a user id sent in the request body.

## API

### Auth

| Method | Path | Auth | Body | Success |
| --- | --- | --- | --- | --- |
| `POST` | `/api/auth/register` | No | `{ "username", "email", "password" }` | `200` `{ "message" }` |
| `POST` | `/api/auth/login` | No | `{ "email", "password" }` | `200` `{ "accessToken" }` and refresh cookie |
| `POST` | `/api/auth/refresh` | Refresh cookie | None | `200` `{ "accessToken" }` and a new refresh cookie |
| `GET` | `/api/auth/me` | Bearer | None | `200` `{ "username", "isAuthenticated" }` |

Failed login or refresh returns `401`. Identity validation failures on register return `400` with the Identity error list.

### Workspaces

All workspace routes require a Bearer token. The current user comes from the token.

| Method | Path | Who | Success |
| --- | --- | --- | --- |
| `POST` | `/api/workspaces` | Any user | `201` workspace |
| `GET` | `/api/workspaces/my-workspaces` | Any user | `200` list of workspaces the caller belongs to |
| `GET` | `/api/workspaces/{workspaceId}` | A member | `200` workspace |
| `PUT` | `/api/workspaces/{workspaceId}` | Owner | `200` updated workspace |
| `DELETE` | `/api/workspaces/{workspaceId}` | Owner | `204` |
| `POST` | `/api/workspaces/{workspaceId}/invitations` | Owner | `200` `{ "invitationId", "message" }` |

Create and update body:

```json
{ "name": "Product docs" }
```

`name` is required, between 3 and 100 characters.

Invitation body:

```json
{
  "invitedUserEmail": "ada@example.com",
  "role": "Editor"
}
```

`role` is `Owner`, `Editor`, or `Member`.

A workspace response looks like this:

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "Product docs",
  "ownerId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "currentUserRole": "Owner",
  "members": [
    { "userId": "7c9e6679-7425-40de-944b-e07fc1f90ae7", "nickname": "ada" }
  ],
  "totalMembers": 1,
  "createdAt": "2026-12-11T17:00:00Z",
  "updatedAt": "2026-12-11T17:00:00Z"
}
```

Delete sets `DeletedAt`. Deleted workspaces disappear from get and list. The row stays in the database.

Rename and delete look the workspace up by owner. A caller who is not the owner gets `404`, the same response as a missing workspace. Sending an invitation as a non-owner returns `403`.

Invitation rules:

- The caller must own the workspace.
- You cannot invite your own email address.
- An email that already belongs to a member is rejected.
- A second pending, unexpired invitation for the same email and workspace is rejected.
- The invited person does not need an account yet. The API looks up an existing user when deciding membership, and still stores the invitation for an unknown address.
- There is no accept or decline endpoint yet. The email link is for the frontend.

## Errors

Unexpected failures and the handled domain cases return [problem details](https://datatracker.ietf.org/doc/html/rfc9457).

| Situation | Status |
| --- | --- |
| FluentValidation failure | `400`, with an `errors` map of property name to messages |
| Business rule (self-invite, already a member, duplicate pending invite) | `400` |
| Missing workspace, or a workspace the caller cannot see | `404` |
| Authenticated user lacks permission (for example a non-owner sending an invite) | `403` |
| Missing or invalid token | `401` |
| Anything else | `500` |

Model validation on request bodies (empty workspace name, invalid email) is returned by ASP.NET Core before the handler runs, also as `400`.

## Configuration reference

| Key | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | Npgsql connection string |
| `Authentication:Jwt:Secret` | HMAC-SHA256 signing key, minimum 32 characters |
| `Authentication:Jwt:Issuer` | Expected `iss` claim |
| `Authentication:Jwt:Audience` | Expected `aud` claim |
| `Authentication:Jwt:ExpirationMinutes` | Access-token lifetime |
| `EmailSettings:SmtpHost` | SMTP server |
| `EmailSettings:SmtpPort` | SMTP port, default `587` |
| `EmailSettings:SmtpUsername` | SMTP user. Leave empty to skip authentication |
| `EmailSettings:SmtpPassword` | SMTP password |
| `EmailSettings:FromEmail` | From address |
| `EmailSettings:FromName` | From display name |
| `EmailSettings:EnableSsl` | `true` uses MailKit secure-socket auto. `false` connects in the clear, which fits a local SMTP catcher |
| `EmailSettings:FrontendBaseUrl` | Origin used to build invitation links |

`docker-compose.yml` maps the same values from `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`, `JWT_SECRET`, `JWT_ISSUER`, `JWT_AUDIENCE`, and `JWT_EXPIRATION_MINUTES` when you run the API in a container. Local development uses user secrets and `dotnet run`, which is the path above.
