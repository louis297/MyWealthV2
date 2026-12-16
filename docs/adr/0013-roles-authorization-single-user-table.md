---
title: "ADR 0013: Four roles, code-mapped policies, one table per layer"
status: accepted
language: en
date: 2026-09-01
updated: 2026-12-17
related:
  - 0005-shared-database-tenantid-isolation.md
  - 0006-email-password-jwt-authentication.md
  - 0012-user-activation-invite-deferred.md
  - 0014-openiddict-authorization-code-pkce.md
  - 0021-outside-parties-behind-ports.md
  - ../features/compliance-role.md
---

# ADR 0013: Four roles, code-mapped policies, one table per layer

Status: accepted

Locked 2026-09-01. Aligned 2026-09-12: Role does not live on Identity.

## Context

Jobs stay the four product-defined roles. Tenants cannot invent roles. The questions are: whether to add roles, how authorization is declared, and how many tables hold a person.

## Decision

1. **The Role enum has four values:** `SystemAdmin`, `TenantAdmin`, `Adviser`, `Customer`. Phase 1 does not add Operations / ReadOnly / Support.
2. **Endpoints use named policies.** Handlers do not scatter role names. `Role → permission` is code (`RolePermissions`). No permission table, no `AspNetRoles`, no permission claims in the JWT.
3. **Scope checks stay in the handler** (this tenant; an Adviser only touches assigned Customers).
4. **All four roles share one Domain `Users` table and one `ApplicationUser` type.** Credentials are one layer; the business person is another. Phase 1 does not split `CustomerProfiles`.
5. Role cannot change after create. A Customer who can obtain a token does not receive adviser-management or ledger policies.
6. **Phase 1 registers:** `tenants.manage`, `tenants.read`, `tenant-admins.manage`, `advisers.manage`, `customers.manage`, `customers.manage-own`, `users.me`. Ledger policy names are registered in Phase 2. Do not hang empty ledger names in Phase 1.

Amendment 2026-09-14: `tenants.read` is the shell / lookup read of a tenant. It is not tenant management. `tenants.manage` stays SystemAdmin-only.

### Two layers

| Layer | Table | Source of truth |
| --- | --- | --- |
| Credentials | `AspNetUsers` / `ApplicationUser` | Password, lockout, SecurityStamp. The only extra business column is nullable `TenantId` (projection, **no FK**). No Role / DisplayName / DomainUserId / Status |
| Business person | `Users` | Name, Email, Role, Status, TenantId, AdviserId, `IdentityUserId` |

Creating any login-capable role: same transaction, `AspNetUsers` first, then `Users` (`IdentityUserId` is a one-way FK). Email truth is Domain `Users`. Turn off Identity `RequireUniqueEmail`.

### `Users` CHECK (conceptual)

- `SystemAdmin` → `TenantId` null, `AdviserId` null
- `TenantAdmin` / `Adviser` → `TenantId` required, `AdviserId` null
- `Customer` → `TenantId` required, `AdviserId` required and a same-tenant Adviser
- All four roles require `IdentityUserId`

### Permissions

The role permission table lives in [api-design.md](../api-design.md) §3.1 (moved there 2026-11-15). This ADR keeps the decision: four roles, named policies, `Role → permission` in code (`RolePermissions`), scope checks in the handler. A spec that adds a permission or changes a grant updates that table in the change that accepts it.

Amendment 2026-11-15: the per-slice permission tables that were here (Phase 1, instruments, accounts, transactions) moved to that table. They had stopped at transactions: portfolios and reports were never added, and the Customer Portal grants of 2026-11-02 were missing. Scope notes that stay true:

- SystemAdmin has no `TenantId`. On Phase 2 resources, list and create take the target tenant's PublicId ([function-plan.md](../function-plan.md) §5.3).
- Adviser scope on accounts, transactions and holdings is the Adviser's assigned Customers, checked in the handler.
- Customer scope is the caller's own rows, checked in the handler.

The `/users` HTTP namespace (`/users/advisers` and so on) is an API convention. It is not this ADR’s authorization model.

### Amendment 2026-11-19: fifth role `SimulatorOperator`

Accepted with [ADR 0021](0021-outside-parties-behind-ports.md) rule 25 and [features/simulator.md](../features/simulator.md) R1–R10. Landed 2026-11-19. Do not rewrite decision 1 in place; this amendment replaces "four values" with five.

- `UserRole.SimulatorOperator = 4`. Platform-level like SystemAdmin: `TenantId` null, `AdviserId` null, `IdentityUserId` required. Its email shares the platform-level unique index with SystemAdmin.
- It signs in only on client `simulator` (client × role allow-list). No other client allows it, and it is on no other client's row.
- `RolePermissions` grants it nothing. `webapi` answers 401 to its token on every route, so it is never a resource-API caller and holds no row in the [api-design.md](../api-design.md) §3.1 table.
- It is created by the `webapi` bootstrap from configuration and by the Development seed, not by a route.
- Still true: tenants cannot invent roles; no Operations / ReadOnly / Support role inside a tenant. Operations work inside a tenant stays a set of permissions mapped to TenantAdmin first ([custodial-roadmap.md](../roadmaps/custodial-roadmap.md) D5).

`CK_Users_RoleShape` (conceptual, after `0036`): `SystemAdmin` and `SimulatorOperator` → `TenantId` null, `AdviserId` null.

### Amendment 2026-12-17: sixth role `ComplianceOfficer`, and a setting of the Tenant in the role → permission map

Accepted with [features/compliance-role.md](../features/compliance-role.md) R2 to R18 (item KY15 of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md)). Landed 2026-12-17. Do not rewrite the decision in place; this amendment replaces "five values" with six, and adds one input to decision 2.

- `UserRole.ComplianceOfficer = 5`. Tenant-level like TenantAdmin and Adviser: `TenantId` required, `AdviserId` null, `IdentityUserId` required. Its email is unique inside the Tenant, as every tenant person's is.
- It is created by a SystemAdmin, on `/users/compliance-officers` under `compliance-officers.manage`, and by no person of the firm: the creator of an account chooses its first password ([ADR 0012](0012-user-activation-invite-deferred.md)), so a role that a TenantAdmin could create would be a second sign-in of that TenantAdmin.
- It signs in on client `adviser-portal`, which now allows TenantAdmin, Adviser and ComplianceOfficer. No other client allows it.
- `RolePermissions` grants it a fixed set: the eight **compliance permissions** (`due-diligence.approve`, `due-diligence.approve-enhanced`, `due-diligence.screen`, `customers.restrict`, `monitoring-alerts.manage`, `suspicion-records.manage`, `due-diligence.file`, `due-diligence.register`), `due-diligence.manage`, `tenants.read`, `users.me` and five reads of accounts and of what moves on them. A role holds all eight compliance permissions or none.
- **Decision 2 gains one input.** `Role → permission` is still code, with no permission table, no `AspNetRoles` and no permission claims in the JWT. The function is now `RolePermissions.Has(role, policy, complianceReserved)`: a TenantAdmin of a Tenant whose `compliance.reserved` is `true` holds none of the eight compliance permissions, and every other grant is a function of the role alone. A request asks through its caller, `ICurrentUser.Holds(policy)`, with the Tenant that the status gate of each request already loads; no place asks with a role alone.
- Still true: tenants cannot invent roles; no permission is granted to a person; a person with two roles has two accounts; scope checks stay in the handler. A ComplianceOfficer reads the Customers of the whole Tenant, as a holder of `customers.manage` does, by one scope function.
- Not this amendment: an operations role for the money side. Operations work inside a tenant stays a set of permissions mapped to TenantAdmin ([custodial-roadmap.md](../roadmaps/custodial-roadmap.md) D5).

`CK_Users_RoleShape` (conceptual, after `0092`): `TenantAdmin`, `Adviser` and `ComplianceOfficer` → `TenantId` required, `AdviserId` null.

## Alternatives considered

| Option | Why not |
| --- | --- |
| `RequireRole` on each endpoint | Repackaging a permission means touching every endpoint |
| Permission table / tenant-defined roles | No admin UI; two sources of truth |
| Expand permissions into the JWT | Mapping changes force every session to re-login |
| Split Staff / Customer business tables | Phase-1 Customer fields are essentially Name + Email + AdviserId |
| Mirror Role onto Identity | Login already loads `Users`; dual-write would drift |

## Consequences

New slices: endpoints call `.RequireAuthorization("…")`; handlers still enforce tenant and assignment. If Customer profile fields explode later, grow `CustomerProfiles` from `Users`. Do not invent a second login table.
