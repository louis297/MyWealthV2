---
title: "Known issue — the request log prints the values of a request declared as a record"
status: open
language: en
created: 2026-12-12
updated: 2026-12-24
related:
  - ../features/account-monitoring.md
  - ../features/due-diligence-file-and-register.md
  - ../architecture.md
  - ../features/customers.md
  - ../features/due-diligence-records.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-decision.md
  - ../features/due-diligence-screening.md
  - ../features/due-diligence-review.md
  - ../features/due-diligence-identity-checks.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/compliance-role.md
  - ../features/due-diligence-reliance.md
  - ../features/fact-finds.md
  - ../features/risk-profiles.md
  - ../features/advice-records.md
  - ../features/advice-disclosure.md
---

# Known issue: the request log prints the values of a request declared as a record

**Status: open.** Found on 2026-12-12 while writing [due-diligence-records.md](../features/due-diligence-records.md). No fix is decided. No password and no bank account number is logged today; a search text is.

## Problem

Three pipeline behaviours of `src/Application/Common/Behaviours/` put the request object in a log line with the placeholder `{@Request}`:

| Behaviour | When it logs | Level |
| --- | --- | --- |
| `LoggingBehaviour` | Every command and query, before it runs | Information |
| `UnhandledExceptionBehaviour` | A request that throws | Error |
| `PerformanceBehaviour` | A request that takes longer than 500 ms | Warning |

The hosts log through `Microsoft.Extensions.Logging` (console, and OpenTelemetry with `IncludeFormattedMessage` in `src/ServiceDefaults/Extensions.cs`). That logger does not take an object apart: it writes `ToString()` of the argument. What `ToString()` gives depends on how the request type is declared:

| Declared as | The log line holds |
| --- | --- |
| `class` | The type name only |
| `record` | The type name and every property with its value |

Checked on 2026-12-12 with a console program outside the repository, same logger, same placeholder:

```text
Request: RecordQuery RecordQuery { Search = jordan@north.example, Page = 1 }
Request: ClassCommand ClassCommand
```

Of the 246 commands and queries in `src/Application/`, 121 are records and 125 are classes. Nothing says which a request should be, and nothing checks what a request prints.

## What is logged today

- **A search text.** `GetCustomersQuery`, `GetAdvisersQuery` and `GetTenantAdminsQuery` are records with `Search`. A name or an email address typed into the search of a people list is in the log of every such read.
- **Ids, dates, filters and amounts** of the other record requests. Most carry ids and paging only.
- **Not logged:** a password (`CreateCustomerCommand`, `ChangeCurrentUserPasswordCommand` and the other create commands are classes) and the number of a nominated bank account (`AddNominatedBankAccountCommand` is a class). This is so by chance of how each was written, not by a rule.

## Symptoms

| Symptom | Cause |
| --- | --- |
| A Customer's name or email address is in the logs of `webapi` after someone searched for them | The three list queries are records |
| A new command that carries personal information is written as a record, and its values are in the log from its first call | No rule, no test |

## Why it matters now

The due diligence record ([due-diligence-records.md](../features/due-diligence-records.md), accepted 2026-12-12, landed 2026-12-12) is the first request that carries a date of birth and an address, and the later items of the [KYC roadmap](../roadmaps/kyc-roadmap.md) carry document numbers and screening results. Its rule R28 asks that its own command prints no value and that a test proves it. It landed so: `SaveCustomerDueDiligenceCommand` is a class whose `ToString()` names the command and the Customer's PublicId and nothing of the body, and `DueDiligence/DueDiligencePrivacyTests` reads every line the functional web host logged (`CapturedWebApiLogs`) after a write that succeeds and three that fail. That covers one command. The evidence of identity ([due-diligence-evidence.md](../features/due-diligence-evidence.md), accepted 2026-12-13, landed 2026-12-14) adds six more that carry a document number, a certifier's name, a note or the bytes of a file; its rule R38 asks the same of each. It landed so: the four that carry a body or a file are classes whose `ToString()` names the command, the Customer and the ids of the path, the two removals are records that carry the ids of the path only, and `DueDiligencePrivacyTests` reads the logs after writes of the evidence that succeed and that fail. That covers seven commands. The due diligence decision ([due-diligence-decision.md](../features/due-diligence-decision.md), accepted 2026-12-14, landed 2026-12-14) adds commands that carry a note, a reason or the name of a risk rating; its rule R46 asks the same of each. It landed so: the eight commands of a record's actions and of a restriction are classes whose `ToString()` names the command, the Customer and the ids of the path, and `DueDiligencePrivacyTests` reads the logs after actions and restrictions that succeed and that fail. That covers fifteen commands. Screening ([due-diligence-screening.md](../features/due-diligence-screening.md), accepted 2026-12-14, landed 2026-12-15) adds six commands that carry a text, the own search and its hits, the request and the four actions on a hit; its rule R57 asks the same of each, and also that the adapter of the screening provider logs no body. The review reasons ([due-diligence-review.md](../features/due-diligence-review.md), accepted 2026-12-15, landed 2026-12-15) add two commands that carry a note, a reason a person raises and a no-update decision; its rule R44 asks the same of each. With companies, trusts and related parties ([due-diligence-entities.md](../features/due-diligence-entities.md), accepted 2026-12-15, landed 2026-12-15) the write of a record carries the particulars of up to 30 people and entities in one request; it is the command of the first slice, and that spec's rule R46 asks for the same test with the new fields. The identity checks ([due-diligence-identity-checks.md](../features/due-diligence-identity-checks.md), accepted 2026-12-16, landed 2026-12-16) add two commands that carry a text, the asking of a check with its consent and the completion of a link with its note, and the verification command gains the note of a link; its rule R46 asks the same of each, and also that the adapter of the identity check provider logs no body, since a body holds a document number. Account monitoring ([account-monitoring.md](../features/account-monitoring.md), accepted 2026-12-16, landed 2026-12-16) adds four commands that carry a text: an alert by hand with its note, the closing of alerts with its note, and the opening and the decision of a suspicion record with the grounds, the reference and the note; its rule R40 asks the same of each, and that the job of the monitoring check logs no payer name and no amount. The file and the register ([due-diligence-file-and-register.md](../features/due-diligence-file-and-register.md), accepted 2026-12-16, landed 2026-12-17) add three commands that carry a text: the statement and the withdrawal of an end of a business relationship, with their notes, and the making of a due diligence file, with its reason; its rule R55 asks the same of each, and that no log line holds a name or a value that a file or a register prints. The roadmap's principle P5, "nothing of a file appears in a log", needs a rule for every request. The compliance role ([compliance-role.md](../features/compliance-role.md), accepted 2026-12-17, landed 2026-12-17) adds people commands with a name, an email address and a password, and a people list with a search: its rule R29 asks that each is a class that prints its type only, the list query among them, and that a test proves it. The lists of TenantAdmins, Advisers and Customers stay records with a search text. Due diligence done by someone else ([due-diligence-reliance.md](../features/due-diligence-reliance.md), accepted and landed 2026-12-17) adds commands that carry a firm name, a registration, a note, a reference of another firm and the reason of a reliance file: its rule R37 asks that each is a class that prints its type and the ids of the path, and that a test proves it. The fact find ([fact-finds.md](../features/fact-finds.md), accepted and landed 2026-12-22) adds one command that carries what a Customer earns, owns and owes and what they want: its rule R30 asks that the command is a class that names the command and the Customer and none of its values, and that a test proves it. It landed so: `FactFinds/FactFindPrivacyTests` reads the logs after a write that succeeds and four that fail. The risk profile ([risk-profiles.md](../features/risk-profiles.md), accepted and landed 2026-12-22) adds three requests that carry the answers of a Customer, a profile, a reason or a note: the record and the withdrawal of an assessment, and the preview of what answers give. Its rule R35 asks that each is a class that names the request and, where there is one, the Customer, and none of its values, and that a test proves it. It landed so: `RiskProfiles/RiskProfilePrivacyTests` reads the logs after a record, a withdrawal and a preview that succeed, and after seven requests that fail. The advice record ([advice-records.md](../features/advice-records.md), accepted and landed 2026-12-23) added six commands that carry the texts of a piece of advice, a decision of a Customer or a note of a withdrawal: the opening, the save, the discard, the give, the decision and the withdrawal. Its rule R46 asks that each is a class that names the command, the Customer and the record and none of its values, and that a test proves it. Disclosure for advice ([advice-disclosure.md](../features/advice-disclosure.md), accepted and landed 2026-12-23) adds five commands, of which four carry the reliability events of an Adviser or a note: the write of an adviser statement, and the record, the acknowledgement and the withdrawal of a disclosure line. Its rule R40 asks that each is a class that names the command and the ids and none of its texts, and that a test proves it. The review of advice ([advice-review.md](../features/advice-review.md), accepted 2026-12-24, not landed) adds two commands that carry a note, the reason a person raises and the no-new-advice decision. Its rule R51 asks that each is a class that prints the Customer and none of its text, and that a test proves it.

## Workaround

Declare a request that carries personal information, a secret or an account number as a `class`, and do not override `ToString()`, or override it to print ids only, as the due diligence command does. Treat the logs of `webapi` and `worker` as holding names and email addresses.

## Fix (not decided)

One of:

- The three behaviours log the name of the request and the caller, and no longer the request itself.
- They keep the request, and a test over every `IRequest` type of the Application assembly fails when a type that is marked as sensitive, or that is a record with a string property, would print a value.
- A marker on a property, and a formatter that leaves marked values out.

The first is the smallest and loses the ids that the log shows today for a failed request.
