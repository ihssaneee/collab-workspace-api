# Database

PostgreSQL schema for Collab Workspace, mapped by EF Core in `CollabWorkspaceDbContext`. Entity configuration lives in `src/CollabWorkspace.Infrastructure/Configurations`. The current model is `src/CollabWorkspace.Infrastructure/Migrations/CollabWorkspaceDbContextModelSnapshot.cs`.

Primary keys are `uuid`. Timestamps are `timestamp with time zone` and the application writes them in UTC.

## Entity diagram

Application tables. `AspNetUsers` is the account table from ASP.NET Core Identity.

```mermaid
erDiagram
    AspNetUsers ||--o{ Workspaces : "OwnerId"
    AspNetUsers ||--o{ WorkspaceMembers : "UserId"
    AspNetUsers ||--o{ Documents : "OwnerId"
    AspNetUsers ||--o{ WorkspaceInvitations : "InvitedById"
    AspNetUsers ||--o{ RefreshTokens : "UserId"

    Workspaces ||--o{ WorkspaceMembers : "WorkspaceId"
    Workspaces ||--o{ Documents : "WorkspaceId"
    Workspaces ||--o{ WorkspaceInvitations : "WorkspaceId"

    Documents ||--o{ DocumentBlocks : "DocumentId"

    AspNetUsers {
        uuid Id PK
        varchar UserName
        varchar NormalizedUserName UK
        varchar Email
        varchar NormalizedEmail UK
        text PasswordHash
        timestamptz CreatedAt
        timestamptz UpdatedAt
    }

    Workspaces {
        uuid Id PK
        text Name
        uuid OwnerId FK
        timestamptz CreatedAt
        timestamptz UpdatedAt
        timestamptz DeletedAt
    }

    WorkspaceMembers {
        uuid Id PK
        uuid WorkspaceId FK
        uuid UserId FK
        int Role
        timestamptz JoinedAt
    }

    Documents {
        uuid Id PK
        text Title
        uuid WorkspaceId FK
        uuid OwnerId FK
        int Version
        timestamptz CreatedAt
        timestamptz UpdatedAt
        timestamptz DeletedAt
    }

    DocumentBlocks {
        uuid Id PK
        uuid DocumentId FK
        int Position
        text Type
        jsonb Content
    }

    WorkspaceInvitations {
        uuid Id PK
        uuid WorkspaceId FK
        uuid InvitedById FK
        varchar InvitedEmail
        varchar Role
        varchar Status
        varchar TokenHash UK
        timestamptz CreatedAt
        timestamptz ExpiresAt
        timestamptz RespondedAt
    }

    RefreshTokens {
        uuid Id PK
        uuid UserId FK
        varchar TokenHash UK
        uuid FamilyId
        timestamptz ExpiresAtUtc
        timestamptz AbsoluteExpiresAtUtc
        timestamptz RevokedAtUtc
        varchar ReplacedByTokenHash
    }
```

Identity also creates the standard role and claim tables. The API does not assign roles today. Workspace permissions use `WorkspaceMembers.Role`, not `AspNetRoles`.

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserClaims : "UserId"
    AspNetUsers ||--o{ AspNetUserLogins : "UserId"
    AspNetUsers ||--o{ AspNetUserTokens : "UserId"
    AspNetUsers ||--o{ AspNetUserRoles : "UserId"
    AspNetRoles ||--o{ AspNetUserRoles : "RoleId"
    AspNetRoles ||--o{ AspNetRoleClaims : "RoleId"
```

## Relationships

Every foreign key is required. Delete behavior is what PostgreSQL does on a physical `DELETE` of the parent row. The API soft-deletes workspaces by setting `DeletedAt`. It does not issue that `DELETE`.

| Child | Column | Parent | On parent delete |
| --- | --- | --- | --- |
| `Workspaces` | `OwnerId` | `AspNetUsers` | Restrict |
| `WorkspaceMembers` | `UserId` | `AspNetUsers` | Restrict |
| `WorkspaceMembers` | `WorkspaceId` | `Workspaces` | Cascade |
| `Documents` | `OwnerId` | `AspNetUsers` | Restrict |
| `Documents` | `WorkspaceId` | `Workspaces` | Cascade |
| `DocumentBlocks` | `DocumentId` | `Documents` | Cascade |
| `WorkspaceInvitations` | `InvitedById` | `AspNetUsers` | Restrict |
| `WorkspaceInvitations` | `WorkspaceId` | `Workspaces` | Cascade |
| `RefreshTokens` | `UserId` | `AspNetUsers` | Cascade |
| `AspNetUserClaims` | `UserId` | `AspNetUsers` | Cascade |
| `AspNetUserLogins` | `UserId` | `AspNetUsers` | Cascade |
| `AspNetUserRoles` | `UserId` | `AspNetUsers` | Cascade |
| `AspNetUserRoles` | `RoleId` | `AspNetRoles` | Cascade |
| `AspNetUserTokens` | `UserId` | `AspNetUsers` | Cascade |
| `AspNetRoleClaims` | `RoleId` | `AspNetRoles` | Cascade |

Restrict means the parent row cannot be deleted while the child row exists. A user who owns a workspace, owns a document, belongs to a workspace, or has sent an invitation cannot be deleted until those rows are gone.

Cascade from `Workspaces` removes that workspace's members, invitations, and documents. Cascading the document also removes its blocks.

`WorkspaceInvitations.InvitedEmail` is not a foreign key. An invitation can be stored before that address has an account.

## Tables

### AspNetUsers

Identity user, extended with `CreatedAt` and `UpdatedAt`. One row per account.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | `uuid` | No | Primary key |
| `UserName` | `varchar(256)` | Yes | Display name used at registration |
| `NormalizedUserName` | `varchar(256)` | Yes | Unique (`UserNameIndex`) |
| `Email` | `varchar(256)` | Yes | |
| `NormalizedEmail` | `varchar(256)` | Yes | Unique (`EmailIndex`) |
| `EmailConfirmed` | `boolean` | No | |
| `PasswordHash` | `text` | Yes | Identity hash. The plaintext password is not stored |
| `SecurityStamp` | `text` | Yes | |
| `ConcurrencyStamp` | `text` | Yes | Identity concurrency token |
| `PhoneNumber` | `text` | Yes | |
| `PhoneNumberConfirmed` | `boolean` | No | |
| `TwoFactorEnabled` | `boolean` | No | |
| `LockoutEnd` | `timestamptz` | Yes | |
| `LockoutEnabled` | `boolean` | No | |
| `AccessFailedCount` | `integer` | No | |
| `CreatedAt` | `timestamptz` | No | Set by the API on register |
| `UpdatedAt` | `timestamptz` | No | Set by the API on register |

### Workspaces

A named space. `OwnerId` is the account that created it. Membership, including the owner's `Owner` role, is a separate `WorkspaceMembers` row.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | `uuid` | No | Primary key |
| `Name` | `text` | No | |
| `OwnerId` | `uuid` | No | FK to `AspNetUsers`. Indexed (`IX_Workspaces_OwnerId`) |
| `CreatedAt` | `timestamptz` | No | |
| `UpdatedAt` | `timestamptz` | No | |
| `DeletedAt` | `timestamptz` | Yes | Null while the workspace is active |

The API treats a non-null `DeletedAt` as deleted and hides the workspace from queries. PostgreSQL does not enforce that filter.

### WorkspaceMembers

One row is one user's role in one workspace. The same user can hold different roles in different workspaces.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | `uuid` | No | Primary key |
| `WorkspaceId` | `uuid` | No | FK to `Workspaces`. Indexed (`IX_WorkspaceMembers_WorkspaceId`) |
| `UserId` | `uuid` | No | FK to `AspNetUsers`. Indexed (`IX_WorkspaceMembers_UserId`) |
| `Role` | `integer` | No | `WorkspaceRole` stored as its numeric value |
| `JoinedAt` | `timestamptz` | No | |

`Role` values:

| Value | Role |
| --- | --- |
| `0` | `Owner` |
| `1` | `Editor` |
| `2` | `Member` |

There is no unique index on `(WorkspaceId, UserId)`. The API checks membership before inviting an existing user. The database itself allows two membership rows for the same pair.

### Documents

A document belongs to one workspace and has an owning user. There is no document API yet. The table is created by migrations and is not written by the current endpoints.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | `uuid` | No | Primary key |
| `Title` | `text` | No | |
| `WorkspaceId` | `uuid` | No | FK to `Workspaces`. Indexed (`IX_Documents_WorkspaceId`) |
| `OwnerId` | `uuid` | No | FK to `AspNetUsers`. Indexed (`IX_Documents_OwnerId`) |
| `Version` | `integer` | No | Application initializes this to `1`. It is not an EF concurrency token |
| `CreatedAt` | `timestamptz` | No | |
| `UpdatedAt` | `timestamptz` | No | |
| `DeletedAt` | `timestamptz` | Yes | Same soft-delete shape as `Workspaces` |

`Documents` has no navigation collection of blocks. The link is only `DocumentBlocks.DocumentId`.

### DocumentBlocks

Ordered pieces of a document. `Content` is PostgreSQL `jsonb`.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | `uuid` | No | Primary key |
| `DocumentId` | `uuid` | No | FK to `Documents`. Indexed (`IX_DocumentBlocks_DocumentId`) |
| `Position` | `integer` | No | Order within the document. Not unique in the database |
| `Type` | `text` | No | Block kind, stored as text |
| `Content` | `jsonb` | No | Structured block payload. The entity default is `{}` |

### WorkspaceInvitations

An email invitation to a workspace. The raw token is emailed once. This table stores `TokenHash` only.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | `uuid` | No | Primary key |
| `WorkspaceId` | `uuid` | No | FK to `Workspaces` |
| `InvitedById` | `uuid` | No | FK to `AspNetUsers`. Indexed (`IX_WorkspaceInvitations_InvitedById`) |
| `InvitedEmail` | `varchar(256)` | No | The API stores the trimmed address in uppercase |
| `Role` | `varchar(20)` | No | `Owner`, `Editor`, or `Member` |
| `Status` | `varchar(20)` | No | `Pending`, `Accepted`, `Declined`, or `Cancelled` |
| `TokenHash` | `varchar(256)` | No | Unique (`IX_Invitations_TokenHash`) |
| `CreatedAt` | `timestamptz` | No | |
| `ExpiresAt` | `timestamptz` | No | The API sets this to 7 days after `CreatedAt` |
| `RespondedAt` | `timestamptz` | Yes | |

`IsExpired` on the C# type is computed (`Pending` and `ExpiresAt` in the past). It is not a column.

Indexes:

| Name | Columns | Unique |
| --- | --- | --- |
| `IX_Invitations_TokenHash` | `TokenHash` | Yes |
| `IX_Invitations_Workspace_Email_Status` | `WorkspaceId`, `InvitedEmail`, `Status` | No |
| `IX_WorkspaceInvitations_InvitedById` | `InvitedById` | No |

The composite index supports the pending-invite check. Uniqueness of an active invite is enforced in the application (same workspace, same email, `Pending`, and `ExpiresAt` still in the future), not by a partial unique index.

`Role` and `Status` are strings here. `WorkspaceMembers.Role` is an integer. They represent the same `WorkspaceRole` names, stored differently.

### RefreshTokens

Rotated refresh sessions. The cookie holds the raw token. The row holds its hash.

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | `uuid` | No | Primary key |
| `UserId` | `uuid` | No | FK to `AspNetUsers` |
| `TokenHash` | `varchar(64)` | No | Unique (`IX_RefreshTokens_TokenHash`) |
| `FamilyId` | `uuid` | No | Shared by every token in one login session |
| `CreatedAtUtc` | `timestamptz` | No | |
| `ExpiresAtUtc` | `timestamptz` | No | Earlier of 7 days or `AbsoluteExpiresAtUtc` |
| `AbsoluteExpiresAtUtc` | `timestamptz` | No | 30 days after the session started |
| `RevokedAtUtc` | `timestamptz` | Yes | Set when the token is rotated or rejected |
| `ReplacedByTokenHash` | `varchar(64)` | Yes | Hash of the token that replaced this one |

`IX_RefreshTokens_UserId_FamilyId` indexes `(UserId, FamilyId)`.

### Identity satellite tables

These tables come from `IdentityDbContext`. Keys are `uuid` except where noted.

| Table | Primary key | Points at |
| --- | --- | --- |
| `AspNetRoles` | `Id` | Role name. `NormalizedName` is unique (`RoleNameIndex`) |
| `AspNetRoleClaims` | `Id` (`integer`, identity) | `RoleId` → `AspNetRoles` |
| `AspNetUserClaims` | `Id` (`integer`, identity) | `UserId` → `AspNetUsers` |
| `AspNetUserLogins` | `LoginProvider`, `ProviderKey` | `UserId` → `AspNetUsers` |
| `AspNetUserRoles` | `UserId`, `RoleId` | Both parents |
| `AspNetUserTokens` | `UserId`, `LoginProvider`, `Name` | `UserId` → `AspNetUsers` |

`AspNetRoles` columns are `Id`, `Name`, `NormalizedName`, and `ConcurrencyStamp`. Claim rows store `ClaimType` and `ClaimValue` as `text`. Login rows store `LoginProvider`, `ProviderKey`, and `ProviderDisplayName`. Token rows store `LoginProvider`, `Name`, and `Value`.

## How the API uses the data

- Register inserts `AspNetUsers`. Login inserts a `RefreshTokens` row and later rotates it inside the same `FamilyId`.
- Creating a workspace inserts `Workspaces` and a `WorkspaceMembers` row with `Role = 0` (`Owner`) for the caller.
- Listing and opening a workspace require a `WorkspaceMembers` row for the caller and `Workspaces.DeletedAt` null.
- Rename and delete require `Workspaces.OwnerId` to be the caller. Delete sets `DeletedAt` and leaves members, invitations, and documents in place.
- Sending an invitation inserts `WorkspaceInvitations` with `Status = 'Pending'` after SMTP send succeeds. There is no accept or decline write path yet, so `RespondedAt` stays null and status stays `Pending`.
