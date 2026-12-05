---
title: Frontend conventions
status: review
language: en
created: 2026-09-12
updated: 2026-12-05
related:
  - README.md
  - adviser-portal.md
  - adviser-portal-visual-language.md
  - adviser-portal-control-widths.md
  - ../features/bff-adviser-portal.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - ../adr/0016-bff-for-first-party-portals.md
  - adviser-portal-page-structure.md
---

# Frontend conventions

Adviser Portal only. Page inventory lives in [adviser-portal.md](adviser-portal.md).

## Stack

ADR 0003: React + Redux Toolkit + TypeScript + Vite + Tailwind + React Router.

## Layout

```text
src/
├── app/          store, hooks, router, providers
├── features/     session, profile, customers, advisers
├── shared/       api, components, hooks, types, utils
├── layouts/
├── App.tsx
└── main.tsx
```

Feature code lives under `features/<name>/` (`session`, then `profile`, `customers`, `advisers`). Do not introduce a global `pages/` tree.

## Naming

- Components PascalCase; file name matches the component.
- One async style for the repo: RTK Query for REST; a small session slice for the current user. Do not store tokens in that slice.

## Session

- The browser holds the BFF session cookie only. Access and refresh tokens must not live in Redux, `sessionStorage`, or `localStorage`.
- After `me`, if `tenantCode` is set, load `GET /api/tenants/by-code/{tenantCode}` into the store for the shell Name. Do not expect `tenantName` on `/users/me`. SystemAdmin has no tenantCode; do not call that route.
- Resource ids in the UI are PublicId values only.
- No PublicId as the text of a page: not as the text of a link, of a cell, of a field or of a sentence. An id stays in an address, in a key and in the body of a request. One exception: the detail page of a record may show the record's own id, labelled "Id". No list shows an id ([names-not-ids](../fixes/names-not-ids.md) Decision 1).
- A shown id is followed by a button that copies it (`RecordId`): an icon with the accessible name "Copy id", which reads "Id copied" for two seconds after a copy that worked. A person quotes an id by pasting it, not by typing it. The detail pages of an account, a Customer, a Transaction and an Adviser show their id, and so does Profile.
- A name that is not known: while its read is in flight the page writes nothing in its place; when the read failed, or the name is not on the item, it writes the kind of the record in words ("Account", "Customer", "Instrument", "Report"), as a link where the name would have been one. `name ?? id` is not written in feature code. A list does not read a name per row: the read sends it beside the id (Decision 2, 3).
- Do not put a password field on this app that **issues tokens**. Create-person and profile-change password fields are allowed.

## API

- One client in `shared/api`. Base URL `/api` on the BFF origin. `credentials: 'include'`.
- Do not set `Authorization`. Every `POST`, `PUT`, `PATCH` or `DELETE` call sends `X-MyWealth-Request: 1`. Decide by HTTP method, not by RTK endpoint type: a query that POSTs (the FX quote) needs the header too. Without it the BFF answers 400 with an empty body and does not forward the call.
- On 401, do not call `identity`. The BFF already refreshed once. Clear local user state and send the browser to `/bff/login` unless sign-out is already in progress.
- No SPA `/callback`. Keep React StrictMode.
- Sign out is `POST /bff/logout` with `X-MyWealth-Request: 1`. No portal `/auth/logout`. No SPA call to `/connect/revocation`.
- Do not treat a cross-tenant 404 as 403.
- Instants ([fixes/utc-instants.md](../fixes/utc-instants.md)): send every `datetime-local` value through `toUtcIso` (`shared/time/instant.ts`), which converts browser local time to a UTC ISO string. Show every instant from the API with `formatInstant` (browser local `yyyy-MM-dd HH:mm`). Date-only values (`rateAsOfDate`, report `from` / `to`, `created` dates) stay strings; never pass them to `new Date`. Tests pin `TZ=Pacific/Auckland` in `vite.config.ts`.

## Style

Tailwind utilities only. No second CSS-in-JS stack.

Colours, type sizes and the measures of the shared components are the [visual language](adviser-portal-visual-language.md) (accepted). Feature code names a theme token, never a colour: no Tailwind palette colour (`text-amber-600`) and no colour literal (`#…`, `rgb(…)`) outside `src/components/ui` and `src/index.css` ("No colour in feature code"). A status is a `StatusBadge` with a status tone; a column of amounts or quantities is a numeric cell.

This section is the Adviser Portal's. The Customer Portal has the same stack and the same rule of no colour in feature code, and its own tokens, measures and tones: [customer-portal-look.md](../customer-portal/customer-portal-look.md).

Feature code names no fixed width ([adviser-portal-control-widths.md](adviser-portal-control-widths.md), accepted): a field has its control width through `width` of `TextField`, `SelectField` or `Field`, fields side by side are a `FieldRow`, the actions of a form are a `FormActions`, and a `Button` carries no width class.

## Pages

The portal has two levels of navigation: the nav, in nav groups ([adviser-portal-nav-groups.md](adviser-portal-nav-groups.md)), and the secondary navigation, the page tabs of one subject ([adviser-portal-page-structure.md](adviser-portal-page-structure.md), accepted). A spec that adds a view to a subject adds a tab, drawn by the shared page tabs, with a route of its own; it does not add a section under the last one of a page, a button in a heading that opens a sibling page, or tabs kept in the state of a page. A block goes on the tab of its job, or on a new tab when it is a job of its own (PS8). A form that writes stays a page of its own and returns to the tab it was opened from. Feature code draws no tab row of its own.

## Agent discipline

Implementation plans list suggested commits. One feature folder per commit series. The repo must build after each commit.
