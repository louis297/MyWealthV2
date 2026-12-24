---
title: "Known issue — advice of a former adviser meets the disclosure of the new one"
status: resolved
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - ../../features/advice-disclosure.md
  - ../../features/advice-records.md
  - ../../features/advice-document.md
  - ../../adviser-portal/adviser-portal-advice-records.md
  - ../../adviser-portal/adviser-portal-disclosure.md
---

# Known issue: advice of a former adviser meets the disclosure of the new one

**Status: resolved** (2026-12-24). The give of an advice record may name the Adviser who gave the advice. Found by a review of the advice work on 2026-12-24.

## Problem (before the fix)

The state of the adviser statement is that of the Adviser to whom the Customer is assigned at the moment it is worked out, also when it is worked out as of an earlier day (advice-disclosure R26, R29). So advice that was recorded after the Customer moved to another Adviser was measured against a person who did not give it.

Example, with `adviceNeedsDisclosure` on:

1. Alex gives advice to a customer on the 10th. The customer was given Alex's statement before it.
2. The customer is assigned to Bob on the 11th.
3. The advice of the 10th is recorded on the 12th, with `givenOn` the 10th.

The give asked for a line that names Bob on or before the 10th. There was none, and no true day could make one, so the answer was 400 `disclosure_required`.

The record also kept Bob as the customer's Adviser (advice-records R27), and the advice document named Bob.

## Symptoms (before the fix)

| Symptom | Cause |
| --- | --- |
| The advice of a former Adviser could not be recorded with its true day | The gate read the statement of the Adviser of the moment |
| With the setting off, the record kept the disclosure state `Incomplete` for good | The same; the state is kept at the give and never worked out again (advice-disclosure R34) |

## Workaround

None is needed now. Before the fix: record all advice before a customer is assigned to another Adviser, or assign the customer back, record the advice, and assign them again.

## Fix

Three ways were open, and the first was decided on 2026-12-24.

1. **The give names the Adviser who gave the advice.** `POST …/advice-records/{adviceRecordId}/give` takes an optional `adviserId` (advice-records R25). The gate, the state that the record keeps, the Adviser on the record and the statement that the advice document prints are then those of that person. Without it nothing changes. In the example a TenantAdmin gives the record with the day of the 10th and names Alex. No table changed: a record had the columns for its Adviser already.
2. A history of a Customer's Advisers, from which the Adviser of `givenOn` is taken. Not chosen: it needs a table, a back-fill of what was never kept and a rule for the day of the change, and a colleague who stood in for a day is in no history.
3. A line of any Adviser of the Tenant whose statement held on `givenOn`. Not chosen: the check is weaker, and the record would still name Bob.

Who names whom: a TenantAdmin any Adviser of the Tenant, a disabled one too; an Adviser only themself, as on a disclosure line (advice-disclosure R18). So Bob asks a TenantAdmin to give the record of Alex's advice, and the dialog "Give" of the Adviser Portal says so (adviser-portal-advice-records AR41).

What the fix does not change:

- The platform does not check that the Customer was assigned to the named person on the day of the advice. It takes the name as it takes the day.
- The reads look at the Adviser of the moment (R26). So a record in preparation with advice of Alex still shows `Disclosure` in `missing` after the Customer moved to Bob. The give is open all the same.
- A record that was given before the fix keeps the Adviser and the state it kept (advice-records R31; advice-disclosure R34). A wrong one is withdrawn and recorded again.
- The form of a disclosure line in the Adviser Portal offers the statement of the Adviser of today and no other. A line for Alex's statement that nobody recorded before the Customer moved is recorded by a TenantAdmin over the API, which takes any Adviser of the Tenant (advice-disclosure R18).

The tests are `AdviceRecordDisclosureTests`, `GiveAdviceRecordTests` and `AdviceDocumentGenerationTests` (functional), and `AdviceRecordActions.test.tsx` (Adviser Portal).
