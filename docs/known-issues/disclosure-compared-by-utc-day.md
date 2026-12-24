---
title: "Known issue — a disclosure version is compared by its UTC day"
status: open
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - ../features/advice-disclosure.md
  - ../features/advice-records.md
  - ../features/advice-document.md
---

# Known issue: a disclosure version is compared by its UTC day

**Status: open.** Found by a review of the advice work on 2026-12-24. The fix needs a time zone of the firm, which no Tenant has, so it is left to a change of its own.

## Problem

The state of the disclosure as of a day looks at the version with the highest number that was written on or before that day, by the UTC day of its write (advice-disclosure R29, `DisclosureDays.Of`). The day a person types — the `givenOn` of an advice record and of a disclosure line — is the day where that person is. In New Zealand the UTC day is one behind until noon (13:00 in summer), so a version that was written on Tuesday morning counts as one of Monday.

Example, with `adviceNeedsDisclosure` on:

1. An Adviser gives advice on Monday. The customer was given the disclosure before it.
2. The firm writes a new version on Tuesday at 09:00 with a material change of `Fees`. In UTC it is still Monday.
3. The Adviser records the advice of Monday, with `givenOn` Monday.

The give looks at the new version as of Monday and answers 400 `disclosure_required`. A line with the true day of the new version, Tuesday, counts as given after the advice. So advice-disclosure §11, "a version written on Tuesday does not refuse it", holds only when that Tuesday has begun in UTC.

## Symptoms

| Symptom | Cause |
| --- | --- |
| The give of a record of yesterday is refused after a new version was written this morning | The version counts as written yesterday |
| With the setting off, a given record keeps the disclosure state `Incomplete` for good, although the customer had the disclosure of that day | The same; the state is kept at the give and never worked out again (advice-disclosure R34) |

The advice document does not have the fault since 2026-12-24: it prints a version only when it was written before the moment of the give (advice-document R15).

What the pages show ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md); accepted 2026-12-24, not landed): the time of a version in the local time of the reader, and nothing of the UTC day. A give that is refused shows the server's sentence in the dialog, with a link to the page of the Customer's disclosure. The Back Office shows the time of a write in UTC, so its day is the day that counts, and says nothing more ([back-office-disclosure.md](../backoffice/back-office-disclosure.md)).

## Workaround

Record advice on the day it is given. Write a new version with a material change after the advice of the day before is recorded, or in the afternoon in New Zealand.

## Fix (not decided)

1. Keep a time zone for each Tenant and compare days in it. Every rule that uses the UTC day has the same question, so this is a decision for the platform and not for the disclosure alone.
2. Say what happens on one day: whether a version that is written on the day of the advice, before the give is recorded, is looked at.
