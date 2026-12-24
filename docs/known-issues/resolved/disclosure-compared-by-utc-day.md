---
title: "Known issue — a disclosure version is compared by its UTC day"
status: resolved
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - ../../features/advice-disclosure.md
  - ../../features/advice-records.md
  - ../../features/advice-document.md
  - ../../features/fif-report.md
---

# Known issue: a disclosure version is compared by its UTC day

**Status: resolved.** Found by a review of the advice work on 2026-12-24, and fixed on the same day: the day on which a version was written is the day in New Zealand (advice-disclosure R18, R29). The sections up to "Workaround" say how it was before the fix.

## Problem

The state of the disclosure as of a day looks at the version with the highest number that was written on or before that day, by the UTC day of its write (advice-disclosure R29, `DisclosureDays.Of`). The day a person types — the `givenOn` of an advice record and of a disclosure line — is the day where that person is. In New Zealand the UTC day is one behind until noon (13:00 in summer), so a version that was written on Tuesday morning counts as one of Monday.

Example, with `adviceNeedsDisclosure` on:

1. An Adviser gives advice on Monday. The customer was given the disclosure before it.
2. The firm writes a new version on Tuesday at 09:00 with a material change of `Fees`. In UTC it is still Monday.
3. The Adviser records the advice of Monday, with `givenOn` Monday.

The give looks at the new version as of Monday and answers 400 `disclosure_required`. A line with the true day of the new version, Tuesday, counts as given after the advice. So advice-disclosure §11, "a version written on Tuesday does not refuse it", holds only when that Tuesday has begun in UTC.

## Symptoms (before the fix)

| Symptom | Cause |
| --- | --- |
| The give of a record of yesterday is refused after a new version was written this morning | The version counts as written yesterday |
| With the setting off, a given record keeps the disclosure state `Incomplete` for good, although the customer had the disclosure of that day | The same; the state is kept at the give and never worked out again (advice-disclosure R34) |

The advice document had the fault only when the give was recorded after the new version was written: it prints a version only when that was written before the moment of the give (advice-document R15). In the example, with the setting off, the document of the advice of Monday printed the version of Tuesday.

What the pages show ([adviser-portal-disclosure.md](../../adviser-portal/adviser-portal-disclosure.md); accepted and landed 2026-12-24): the time of a version in the local time of the reader, and nothing of the UTC day. A give that is refused shows the server's sentence in the dialog, with a link to the page of the Customer's disclosure. The Back Office shows the time of a write in UTC, so its day was the day that counted, and says nothing more ([back-office-disclosure.md](../../backoffice/back-office-disclosure.md)).

## Workaround

None is needed now. Before the fix: record advice on the day it is given. Write a new version with a material change after the advice of the day before is recorded, or in the afternoon in New Zealand.

## Fix

Two things were open, and both were decided on 2026-12-24.

1. **The day is the day in New Zealand.** `DisclosureDays.Of` takes it from New Zealand time ([fif-report](../../features/fif-report.md) R13), a rule in Domain that needs no setting and no time zone data of the host. The state as of a day, the check of a disclosure line and the choice of the version that the advice document prints all take the day from there, so they never disagree. A time zone for each Tenant was not chosen: it needs a column, a setting and time zone data on the hosts, and the law that the disclosure rules read is New Zealand's. A firm outside New Zealand has its versions compared by the New Zealand day.
2. **A version that is written on the day of the advice is looked at**, as before. The platform knows the day of the advice and not the time. So advice of the morning that is recorded after a material change of the same day is still refused, or keeps `Incomplete`, unless the Customer was given the changed text on that day.

What the fix does not change:

- A record that was given before the fix keeps the state it kept (advice-disclosure R34), a wrong `Incomplete` too.
- A disclosure line that is stored stays as it is. A new line can no longer name a version on the day before its New Zealand day, which was taken before.
- The latest day a person may type is still the day after the current UTC day. It is never before the day in New Zealand.
- The rules of [utc-instants](../../fixes/utc-instants.md), Decision 4, such as those for rates, prices and reports, keep the UTC day.

The tests are `DisclosureStateTests` and `DisclosureLineTests` (unit), and `AdviceRecordDisclosureTests` and `AdviceDocumentGenerationTests` (functional), each with a version written at 20:00 UTC.
