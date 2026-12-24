---
title: "Known issue — advice of a former adviser meets the disclosure of the new one"
status: open
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - ../features/advice-disclosure.md
  - ../features/advice-records.md
---

# Known issue: advice of a former adviser meets the disclosure of the new one

**Status: open.** Found by a review of the advice work on 2026-12-24. The fix needs a history of a customer's advisers, which the platform does not keep, so it is left to a change of its own.

## Problem

The state of the adviser statement is that of the Adviser to whom the Customer is assigned at the moment it is worked out, also when it is worked out as of an earlier day (advice-disclosure R26, R29; `DisclosureMoment.ReadAsync`). So advice that is recorded after the Customer moved to another Adviser is measured against a person who did not give it.

Example, with `adviceNeedsDisclosure` on:

1. Alex gives advice to a customer on the 10th. The customer was given Alex's statement before it.
2. The customer is assigned to Bob on the 11th.
3. The advice of the 10th is recorded on the 12th, with `givenOn` the 10th.

The give asks for a line that names Bob on or before the 10th. There is none, and no true day can make one, so the answer is 400 `disclosure_required`.

The record also keeps Bob as the customer's Adviser (advice-records R27), and the advice document names Bob.

## Symptoms

| Symptom | Cause |
| --- | --- |
| The advice of a former Adviser cannot be recorded with its true day | The gate reads the statement of the Adviser of today |
| With the setting off, the record keeps the disclosure state `Incomplete` for good | The same; the state is kept at the give and never worked out again (advice-disclosure R34) |

What the pages show ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md); accepted 2026-12-24, not landed): the page of a Customer's disclosure says that the statement is that of the Adviser of today, and the form of a line offers that statement and no other. A give that is refused shows the server's sentence. No page offers a way round it.

## Workaround

Record all advice before a customer is assigned to another Adviser. When that was missed, assign the customer back, record the advice, and assign them again.

## Fix (not decided)

1. The give names the Adviser who gave the advice, when that is not the Adviser of today. The state and the names on the record are those of that person.
2. Keep a history of a Customer's Advisers, and take the Adviser of `givenOn`.
3. Accept a line of any Adviser of the Tenant whose statement held on `givenOn`. The smallest change, and the weakest check.
