using System.Globalization;
using System.Text.Json;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>
/// Due-diligence-file-and-register R21 to R31: the content of the PDF of a due diligence file, from the items of R20. The
/// one place the words of the file are chosen. It adds nothing up and compares nothing; it works out the keep-until day and
/// whether the record is overdue, by the functions of R9 and R13. It has no field for a suspicion record (R19). No I/O.
/// </summary>
public static class DueDiligenceFile
{
    public const string Title = "Due diligence file";

    public const string NotProvided = "Not provided";

    public const string NoRecord = "No due diligence record";

    public const string None = "None.";

    public static DueDiligenceFileContent Build(
        DueDiligenceFileItems items, string madeBy, DateTimeOffset madeAt, string reason, FileArchiveCopies? copies)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new Builder(items, madeBy, madeAt, reason, copies).Build();
    }

    /// <summary>R16, R25: the copies of the documents of every party, numbered from 1 in the order of section 3.</summary>
    public static IReadOnlyList<FileCopy> CopiesOf(DueDiligenceFileItems items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var number = 0;
        return Builder.PartiesInOrder(items)
            .SelectMany(party => party.Documents)
            .SelectMany(document => document.Copies.Select(copy => new FileCopy(++number, document.Type, copy)))
            .ToList();
    }

    /// <summary>R21: an instant in UTC as <c>yyyy-MM-dd HH:mm UTC</c>.</summary>
    public static string Time(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

    /// <summary>R21: a day as <c>yyyy-MM-dd</c>.</summary>
    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Day(DateTimeOffset instant) => Day(DateOnly.FromDateTime(instant.UtcDateTime));

    private static string Text(string? text) => string.IsNullOrWhiteSpace(text) ? NotProvided : text;

    private static string Text(DateOnly? day) => day is { } value ? Day(value) : NotProvided;

    private static string Text(DateTimeOffset? instant) => instant is { } value ? Time(value) : NotProvided;

    private static string YesNo(bool value) => value ? "Yes" : "No";

    private static string List(IEnumerable<string>? values, string empty = "None")
    {
        var list = values?.ToList() ?? [];
        return list.Count == 0 ? empty : string.Join(", ", list);
    }

    private sealed class Builder(
        DueDiligenceFileItems items, string madeBy, DateTimeOffset madeAt, string reason, FileArchiveCopies? copies)
    {
        private readonly Dictionary<Guid, string> _partyNames = PartyNames(items);
        private readonly Dictionary<Guid, string> _verificationNumbers = new();
        private readonly Dictionary<Guid, string> _reasonNumbers = items.Reasons
            .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
            .Select((reason, index) => (reason.Id, Number: $"R{index + 1}"))
            .ToDictionary(row => row.Id, row => row.Number);
        private readonly Dictionary<Guid, string> _documentTypes = items.Evidence.Parties
            .SelectMany(party => party.Documents)
            .ToDictionary(document => document.Id, document => document.Type);

        private string FirmName => items.FirmDetails.Name ?? items.TenantName;

        public DueDiligenceFileContent Build()
        {
            NumberVerifications();
            var footer = $"Due diligence file, customer {items.Customer.Id:D}, made {Time(madeAt)}";
            return new DueDiligenceFileContent(
                Title,
                Header(),
                [
                    new FileSection(1, "Summary", Summary()),
                    new FileSection(2, "Submissions", OrNone(Submissions())),
                    new FileSection(3, "Parties and evidence", OrNone(PartiesAndEvidence())),
                    new FileSection(4, "Screening", Screening()),
                    new FileSection(5, "Review", Review()),
                    new FileSection(6, "Restrictions and the business relationship", RestrictionsAndRelationship()),
                    new FileSection(7, "Account monitoring", Monitoring()),
                    new FileSection(8, "Files made before", OrNone(FilesMadeBefore())),
                    new FileSection(9, "What to know about this file", WhatToKnow())
                ],
                FirmName,
                footer);
        }

        private static List<FileLine> OrNone(List<FileLine> lines) => lines.Count == 0 ? [FileLine.Sentence(None)] : lines;

        // R22.
        private List<string> Header()
        {
            var lines = new List<string>();
            var firm = items.FirmDetails;
            if (firm.IsEmpty)
            {
                lines.Add($"Tenant: {items.TenantName}");
            }
            else
            {
                lines.Add(firm.Name ?? items.TenantName);
                lines.AddRange(firm.AddressLines);
                if (firm.Contact is { } contact)
                {
                    lines.Add(contact);
                }

                if (firm.Note is { } note)
                {
                    lines.Add(note);
                }
            }

            lines.Add($"Customer: {items.Customer.Name}");
            lines.Add($"Customer id: {items.Customer.Id:D}");
            lines.Add($"Made: {Time(madeAt)} by {madeBy}");
            lines.Add($"Made for: {reason}");
            lines.Add(copies is null
                ? "Without copies"
                : $"With copies: {copies.Included.Count} in this archive, {copies.Missing} left out");
            lines.Add("This file holds what the firm has decided and noted about the customer. It is not for the customer.");
            lines.Add("Times are UTC. Document numbers are masked.");
            return lines;
        }

        // R23.
        private List<FileLine> Summary()
        {
            var record = items.Record;
            var has = items.HasRecord;
            string OfRecord(Func<string> value) => has ? value() : NoRecord;
            var approved = record.Approved;
            var firstApproved = items.Submissions
                .Where(submission => submission.Decision is { Outcome: "Approved" })
                .OrderBy(submission => submission.Number)
                .FirstOrDefault();
            var review = record.Review as DueDiligenceReviewStateWithNextDto;
            var restriction = items.Restrictions.FirstOrDefault(row => row.Lifted is null);
            var linkOpen = record.Parties.Where(party => party.LinkOpen).Select(party => NameOf(party.Id)).ToList();
            var relationship = items.Customer.Relationship;
            return
            [
                FileLine.Field("Kind of holder", OfRecord(() => Text(record.HolderKind))),
                FileLine.Field("Legal name", OfRecord(() => LegalName())),
                FileLine.Field("Login", Capitalised(items.Customer.Status)),
                FileLine.Field("Adviser", items.AdviserName),
                FileLine.Field("Record", OfRecord(() => RecordState(record.Status, record.Change, record.Since))),
                FileLine.Field("Approved", OfRecord(() => approved is null
                    ? "Never approved"
                    : $"Submission {approved.Number}, {Day(approved.Decision.At)}, {Text(approved.Decision.Level)}, {Rating(approved.Decision)}")),
                FileLine.Field("First approved", OfRecord(() => firstApproved?.Decision is { } first ? Day(first.At) : "Never approved")),
                FileLine.Field("Last reviewed", OfRecord(() => review is null ? NotProvided : Day(review.LastReviewedAt))),
                FileLine.Field("Next review", OfRecord(() => review?.NextReviewOn is { } next ? Day(next) : "None set")),
                FileLine.Field("Review", OfRecord(() => ReviewState(review?.Due == true ? review.DueSince : null))),
                FileLine.Field("Screening", OfRecord(() => ScreeningState(record.Screening))),
                FileLine.Field("Indicators", OfRecord(() => List(record.Indicators))),
                FileLine.Field("Link open", OfRecord(() => linkOpen.Count == 0 ? "No" : $"Yes: {string.Join(", ", linkOpen)}")),
                FileLine.Field("Restricted", restriction is null ? "No" : $"Yes, since {Day(restriction.SetAt)}"),
                FileLine.Field("Tax residency", Text(items.TaxResidency)),
                FileLine.Field("Business relationship", relationship is null
                    ? "Not ended"
                    : $"Ended {Day(relationship.EndedOn)}. Keep until {Day(relationship.KeepUntil)}")
            ];
        }

        private string LegalName()
        {
            // R38: the reference submission is the approved one while the record is approved, else the current one.
            var number = items.Record.Status == "Approved" && items.Record.Approved is { } approved
                ? approved.Number
                : items.Record.Submission?.Number;
            var submission = items.Submissions.FirstOrDefault(row => row.Number == number);
            var customer = submission?.Parties.FirstOrDefault(party => party.Role == "Customer");
            return customer is null ? NotProvided : Text(NameOf(customer.Person, customer.Entity));
        }

        private static string Capitalised(string value) =>
            string.IsNullOrEmpty(value) ? value : char.ToUpperInvariant(value[0]) + value[1..];

        private static string RecordState(string status, string? change, DateTimeOffset? since) =>
            status
            + (change is { } value ? $", change {value}" : string.Empty)
            + (since is { } at ? $", since {Time(at)}" : string.Empty);

        private string ReviewState(DateTimeOffset? dueSince)
        {
            if (dueSince is not { } since)
            {
                return "Not due";
            }

            return items.RecordKeeping.IsOverdue(since, items.Today)
                ? $"Overdue, due since {Day(since)}, {RecordKeepingSettings.DueDays(since, items.Today)} days"
                : $"Due since {Day(since)}";
        }

        private static string ScreeningState(DueDiligenceScreeningDto screening) => screening is DueDiligenceScreeningDetailDto detail
            ? $"{detail.State}; screened: {YesNo(detail.Screened)}; hits to decide: {detail.HitsToDecide}; matches: {List(detail.Matches)}"
            : screening.State;

        private static string Rating(DueDiligenceDecisionDto decision) =>
            decision is DueDiligenceRatedDecisionDto { RiskRating: { } rating } ? $"{rating.Name} ({rating.Band})" : NotProvided;

        // R24.
        private List<FileLine> Submissions()
        {
            var lines = new List<FileLine>();
            foreach (var submission in items.Submissions.OrderBy(row => row.Number))
            {
                lines.Add(FileLine.Heading($"Submission {submission.Number}, {submission.Status}"));
                if (submission is { SubmittedBy: { } by, SubmittedAt: { } at })
                {
                    lines.Add(FileLine.Field("Submitted", $"{Time(at)} by {by.Name}", 1));
                }

                if (submission.Returned is { } returned)
                {
                    lines.Add(FileLine.Field("Returned", $"{Time(returned.At)} by {returned.By.Name}: {returned.Note}", 1));
                }

                if (submission.Decision is { } decision)
                {
                    lines.AddRange(Decision(decision));
                }

                if (submission.Discarded is { } discarded)
                {
                    lines.Add(FileLine.Field("Discarded", $"{Time(discarded.At)} by {discarded.By.Name}", 1));
                    lines.Add(FileLine.Sentence("Discarded. Its content was cleared.", 1));
                    continue;
                }

                lines.Add(FileLine.Field("Prepared at the level", Text(submission.Level), 1));
                foreach (var party in submission.Parties)
                {
                    lines.AddRange(SubmissionParty(party));
                }

                lines.Add(FileLine.Heading("Relationship", 1));
                lines.AddRange(Relationship(submission.Relationship, 2));
                if (submission.Enhanced is { } enhanced)
                {
                    lines.Add(FileLine.Heading("Enhanced due diligence", 1));
                    lines.Add(FileLine.Field("Circumstances", List(enhanced.Circumstances), 2));
                    lines.Add(FileLine.Field("Reason", Text(enhanced.Reason), 2));
                    lines.Add(FileLine.Field("Examines", List(enhanced.Examines), 2));
                    lines.Add(FileLine.Field("Risk mitigated", Text(enhanced.RiskMitigated), 2));
                }
                else
                {
                    lines.Add(FileLine.Field("Enhanced due diligence", "None", 1));
                }

                lines.Add(FileLine.Field("Rests on", List(submission.RestsOn.Select(id => _verificationNumbers.GetValueOrDefault(id, id.ToString("D")))), 1));
                lines.Add(FileLine.Field("Answers", List(submission.Answers.Select(id => _reasonNumbers.GetValueOrDefault(id, id.ToString("D")))), 1));
                if (items.Record.Submission?.Number == submission.Number)
                {
                    lines.Add(FileLine.Field("Missing", List(items.Record.Missing), 1));
                    foreach (var party in items.Record.Parties)
                    {
                        lines.Add(FileLine.Field("Unverified", $"{NameOf(party.Id)}: {List(party.Unverified)}", 1));
                    }
                }
            }

            return lines;
        }

        private static IEnumerable<FileLine> Decision(DueDiligenceDecisionDto decision)
        {
            yield return FileLine.Field("Decision", decision.Outcome, 1);
            yield return FileLine.Field("Decided", $"{Time(decision.At)} by {decision.By.Name}", 1);
            yield return FileLine.Field("Adviser of the day", decision.Adviser.Name, 1);
            yield return FileLine.Field("Level", Text(decision.Level), 1);
            if (decision is DueDiligenceRatedDecisionDto rated)
            {
                if (rated.Outcome == "Approved")
                {
                    yield return FileLine.Field("Risk rating", Rating(rated), 1);
                    yield return FileLine.Field("Reason for the rating", Text(rated.RiskRatingReason), 1);
                }

                yield return FileLine.Field("Note", Text(rated.Note), 1);
            }
            else if (decision is DueDiligenceDeclineDto decline)
            {
                yield return FileLine.Field("Note", Text(decline.Note), 1);
            }

            yield return FileLine.Field("Indicators kept", List(decision.Indicators), 1);
            yield return FileLine.Field(
                "Screened at the decision", decision.Screened is { } screened ? YesNo(screened) : NotProvided, 1);
        }

        private IEnumerable<FileLine> SubmissionParty(DueDiligenceSubmissionPartyDto party)
        {
            yield return FileLine.Heading($"Party: {Text(NameOf(party.Person, party.Entity))}, {party.Kind}, {party.Role}", 1);
            foreach (var line in Particulars(party.Person, party.Entity, 2))
            {
                yield return line;
            }

            if (party is DueDiligenceSubmissionRelatedPartyDto related)
            {
                yield return FileLine.Field("Positions", List(related.Positions), 2);
                yield return FileLine.Field("Beneficial owner", List(related.BeneficialOwner, "No"), 2);
                yield return FileLine.Field("Acts on behalf", YesNo(related.ActsOnBehalf), 2);
                yield return FileLine.Field("Authority", Text(related.Authority), 2);
                yield return FileLine.Field("Holds the login", YesNo(related.HoldsLogin), 2);
                yield return FileLine.Field("Note", Text(related.Note), 2);
            }
        }

        private static IEnumerable<FileLine> Particulars(DueDiligencePersonDto? person, DueDiligenceEntityDto? entity, int indent)
        {
            if (person is not null)
            {
                yield return FileLine.Field("First name", Text(person.FirstName), indent);
                yield return FileLine.Field("Middle names", Text(person.MiddleNames), indent);
                yield return FileLine.Field("Family name", Text(person.FamilyName), indent);
                yield return FileLine.Field("Date of birth", Text(person.DateOfBirth), indent);
                yield return FileLine.Field("Address", Address(person.Address), indent);
            }

            if (entity is not null)
            {
                yield return FileLine.Field("Legal name", Text(entity.LegalName), indent);
                yield return FileLine.Field("Legal form", Text(entity.LegalForm), indent);
                yield return FileLine.Field("Country", Text(entity.CountryName ?? entity.Country), indent);
                yield return FileLine.Field("Registration number", Text(entity.RegistrationNumber), indent);
                yield return FileLine.Field("Formed on", Text(entity.FormedOn), indent);
                yield return FileLine.Field("Address", Address(entity.Address), indent);
                yield return FileLine.Field("Structure", Text(entity.Structure), indent);
                if (entity is DueDiligenceTrustEntityDto trust)
                {
                    yield return FileLine.Field("Beneficiary classes", Text(trust.BeneficiaryClasses), indent);
                    yield return FileLine.Field("Charitable objects", Text(trust.CharitableObjects), indent);
                }
            }
        }

        private static string Address(DueDiligenceAddressDto? address) =>
            address is null ? NotProvided : string.Join(", ", address.Lines.Append(address.CountryName));

        private IEnumerable<FileLine> Relationship(DueDiligenceRelationshipDto relationship, int indent)
        {
            yield return FileLine.Field("Purpose", Text(relationship.Purpose), indent);
            yield return FileLine.Field("Source of funds", Text(relationship.SourceOfFunds), indent);
            yield return FileLine.Field("Expected deposits", relationship.ExpectedDeposits is { } amount ? Amount(amount) : NotProvided, indent);
            yield return FileLine.Field("Expected activity", Text(relationship.ExpectedActivity), indent);
            yield return FileLine.Field("Source of wealth", Text(relationship.SourceOfWealth), indent);
        }

        private string Amount(DueDiligenceAmountDto amount)
        {
            var places = items.CurrencyDecimals.GetValueOrDefault(amount.Currency, 2);
            return amount.Amount.ToString("N" + places.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)
                   + " " + amount.Currency;
        }

        // R25.
        internal static IReadOnlyList<EvidencePartyDto> PartiesInOrder(DueDiligenceFileItems items)
        {
            var current = items.Record.Parties.Select(party => party.Id).ToList();
            return items.Evidence.Parties
                .OrderBy(party => party.Role == "Customer" ? 0 : party.Former ? 2 : 1)
                .ThenBy(party => current.IndexOf(party.Id) is var index and >= 0 ? index : int.MaxValue)
                .ToList();
        }

        private void NumberVerifications()
        {
            var number = 0;
            foreach (var verification in PartiesInOrder(items).SelectMany(party => party.Verifications))
            {
                _verificationNumbers[verification.Id] = $"V{++number}";
            }
        }

        private List<FileLine> PartiesAndEvidence()
        {
            var lines = new List<FileLine>();
            var copyNumbers = CopiesOf(items).ToDictionary(copy => copy.Copy.Id);
            foreach (var party in PartiesInOrder(items))
            {
                lines.Add(FileLine.Heading($"{NameOf(party.Id)}, {party.Kind}" + (party.Former ? ", Former party" : string.Empty)));
                lines.Add(FileLine.Heading("Documents", 1));
                if (party.Documents.Count == 0)
                {
                    lines.Add(FileLine.Sentence(None, 2));
                }

                foreach (var document in party.Documents)
                {
                    lines.Add(FileLine.Heading(document.Type, 2));
                    lines.Add(FileLine.Field("Group", document.Group, 3));
                    lines.Add(FileLine.Field("Description", Text(document.Description), 3));
                    lines.Add(FileLine.Field("Issuing country", Text(document.IssuingCountryName ?? document.IssuingCountry), 3));
                    lines.Add(FileLine.Field("Number", Text(document.Number), 3));
                    lines.Add(FileLine.Field("Issued", Text(document.IssueDate), 3));
                    lines.Add(FileLine.Field(
                        "Expires", Text(document.ExpiryDate) + (document.Expired == true ? " (expired)" : string.Empty), 3));
                    lines.Add(FileLine.Field("Certification", document.Certification is { } certification
                        ? $"{certification.CertifierName}, {certification.Capacity}, {Day(certification.CertifiedOn)}"
                        : NotProvided, 3));
                    lines.Add(FileLine.Field("Recorded", $"{Time(document.RecordedAt)} by {document.RecordedBy.Name}", 3));
                    lines.Add(FileLine.Field("A verification rests on it", YesNo(document.InEvidence), 3));
                    if (document.SameNumber.Customers.Count > 0 || document.SameNumber.Elsewhere)
                    {
                        // R19: that another Customer has the number, and not whose.
                        lines.Add(FileLine.Sentence("The same number is recorded for another customer of the firm", 3));
                    }

                    foreach (var copy in document.Copies)
                    {
                        var number = copyNumbers[copy.Id];
                        var line = $"{copy.ContentType}, {copy.SizeBytes.ToString(CultureInfo.InvariantCulture)} bytes, SHA-256 {copy.Sha256}, uploaded {Time(copy.UploadedAt)} by {copy.UploadedBy.Name}";
                        if (copies is not null)
                        {
                            line += copies.Included.Contains(copy.Id)
                                ? $"; in the archive as {number.ArchiveName}"
                                : "; Not in this archive: the stored copy could not be read";
                        }

                        lines.Add(FileLine.Field($"Copy {number.Number:00}", line, 3));
                    }
                }

                lines.Add(FileLine.Heading("Verifications", 1));
                if (party.Verifications.Count == 0)
                {
                    lines.Add(FileLine.Sentence(None, 2));
                }

                foreach (var verification in party.Verifications)
                {
                    lines.AddRange(Verification(verification));
                }

                lines.Add(FileLine.Heading("Identity checks", 1));
                if (party.IdentityChecks.Count == 0)
                {
                    lines.Add(FileLine.Sentence(None, 2));
                }

                foreach (var check in party.IdentityChecks)
                {
                    lines.AddRange(IdentityCheck(check));
                }
            }

            return lines;
        }

        private IEnumerable<FileLine> Verification(IdentityVerificationDto verification)
        {
            yield return FileLine.Heading($"{_verificationNumbers[verification.Id]}, {verification.Method}", 2);
            yield return FileLine.Field("Verifies", List(verification.Verifies), 3);
            yield return FileLine.Field("Verified values", Verified(verification.Verified), 3);
            yield return FileLine.Field("Still matches the particulars", YesNo(verification.MatchesParticulars), 3);
            yield return FileLine.Field("Documents", List(verification.Documents.Select(id => _documentTypes.GetValueOrDefault(id, "A removed document"))), 3);
            yield return FileLine.Field("Identity checks", verification.IdentityChecks.Count == 0 ? "None" : $"{verification.IdentityChecks.Count}", 3);
            yield return FileLine.Field("Verified on", Day(verification.VerifiedOn), 3);
            yield return FileLine.Field("Source", Text(verification.Source), 3);
            yield return FileLine.Field("Source reference", Text(verification.SourceReference), 3);
            yield return FileLine.Field("Note", Text(verification.Note), 3);
            yield return FileLine.Field("Verified by", $"{verification.VerifiedBy.Name}, recorded {Time(verification.RecordedAt)}", 3);
            if (verification.Withdrawn is { } withdrawn)
            {
                yield return FileLine.Field("Withdrawn", $"{Time(withdrawn.At)} by {withdrawn.By.Name}: {withdrawn.Reason}", 3);
            }

            // Due-diligence-reliance R30: the firm it kept, the basis and the end of the arrangement, and the records.
            if (verification.Reliance is { } reliance)
            {
                yield return FileLine.Field(
                    "By reliance on",
                    $"{reliance.Arrangement.FirmName}, {reliance.Arrangement.Basis}"
                    + (reliance.Arrangement.Ended is { } ended ? $", the arrangement ended on {Day(ended)}" : string.Empty),
                    3);
                if (reliance.Records is { } records)
                {
                    yield return FileLine.Field("Verification records", records.State, 3);
                    if (records is { RequestedOn: { } requestedOn, RequestedBy: { } requestedBy })
                    {
                        yield return FileLine.Field("Records requested", $"{Day(requestedOn)}, recorded by {requestedBy.Name}", 3);
                    }

                    if (records is { ReceivedOn: { } receivedOn, ReceivedBy: { } receivedBy })
                    {
                        yield return FileLine.Field(
                            "Records received",
                            $"{Day(receivedOn)}, recorded by {receivedBy.Name}" + (records.Note is { } recordsNote ? $": {recordsNote}" : string.Empty),
                            3);
                        yield return FileLine.Field(
                            "Came with the records",
                            List(records.Documents.Select(id => _documentTypes.GetValueOrDefault(id, "A removed document"))),
                            3);
                    }
                }
            }

            if (verification.Link is { } link)
            {
                yield return FileLine.Field(
                    "Link", $"{link.Mechanism}, {(link.Open ? "open" : "complete")}" + (link.Note is { } note ? $": {note}" : string.Empty), 3);
                if (link.Completed is { } completed)
                {
                    var receipt = completed.Receipt is { } paid
                        ? $"; first payment of {Day(paid.ValueDate)} from {Text(paid.PayerName)}, account {Text(paid.PayerAccount)}"
                        : string.Empty;
                    yield return FileLine.Field(
                        "Link completed",
                        $"{Day(completed.On)}, by {completed.By.Name} at {Time(completed.At)}" + (completed.Note is { } note2 ? $": {note2}" : string.Empty) + receipt,
                        3);
                }
            }
        }

        private static string Verified(VerifiedParticularsDto verified)
        {
            var parts = new List<string>();
            void Add(string label, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    parts.Add($"{label} {value}");
                }
            }

            Add("First name", verified.FirstName);
            Add("Middle names", verified.MiddleNames);
            Add("Family name", verified.FamilyName);
            Add("Date of birth", verified.DateOfBirth is { } dob ? Day(dob) : null);
            Add("Address", verified.Address is { } address ? Address(address) : null);
            Add("Source of wealth", verified.SourceOfWealth);
            Add("Source of funds", verified.SourceOfFunds);
            Add("Legal name", verified.LegalName);
            Add("Registration number", verified.RegistrationNumber);
            Add("Legal form", verified.LegalForm);
            Add("Country", verified.CountryName ?? verified.Country);
            Add("Formed on", verified.FormedOn is { } formed ? Day(formed) : null);
            Add("Structure", verified.Structure);
            Add("Authority", verified.Authority);
            return parts.Count == 0 ? NotProvided : string.Join("; ", parts);
        }

        private IEnumerable<FileLine> IdentityCheck(IdentityCheckDto check)
        {
            yield return FileLine.Heading($"Identity check, {check.Status}", 2);
            var name = string.Join(' ', new[] { check.Checked.FirstName, check.Checked.MiddleNames, check.Checked.FamilyName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            yield return FileLine.Field("Checked", $"{name}, born {Day(check.Checked.DateOfBirth)}", 3);
            yield return FileLine.Field("Document", check.Document is { } document
                ? $"{document.Type}" + (document.IssuingCountry is { } country ? $", {country}" : string.Empty) + (document.Removed ? ", removed" : string.Empty)
                : "None", 3);
            yield return FileLine.Field("Consent", $"{Day(check.Consent.GivenOn)}, {check.Consent.How}", 3);
            yield return FileLine.Field("Connection", $"{check.Connection} ({check.CountryName ?? check.Country})", 3);
            yield return FileLine.Field("Asked", $"{Time(check.RequestedAt)} by {check.RequestedBy.Name}", 3);
            yield return FileLine.Field("Attempts", check.Attempts.ToString(CultureInfo.InvariantCulture), 3);
            if (check.LastFailure is { } failure)
            {
                yield return FileLine.Field("Last failure", failure, 3);
            }

            yield return FileLine.Field("Answered", Text(check.AnsweredAt), 3);
            yield return FileLine.Field("Reference", Text(check.Reference), 3);
            foreach (var result in check.Results)
            {
                yield return FileLine.Field(
                    $"Result of {result.Source}",
                    $"name {result.Name}, date of birth {result.DateOfBirth}, document {result.Document}" + (result.Detail is { } detail ? $", {detail}" : string.Empty),
                    3);
            }

            if (check.Cancelled is { } cancelled)
            {
                yield return FileLine.Field("Cancelled", $"{Time(cancelled.At)} by {cancelled.By.Name}", 3);
            }
        }

        // R26.
        private List<FileLine> Screening()
        {
            var screening = items.Screening;
            var lines = new List<FileLine>
            {
                FileLine.Field("Provider", screening.Provider is { } provider
                    ? provider.Connection + ((provider.CountryName ?? provider.Country) is { } country ? $" ({country})" : string.Empty)
                    : "None"),
                FileLine.Field("Approval waits for an answer", YesNo(screening.ApprovalWaits)),
                FileLine.Field("Screened again", screening.RepeatDays is { } days ? $"Every {days} days" : "Not screened again"),
                FileLine.Field("Record screened", YesNo(screening.Screened)),
                FileLine.Heading("Screenings")
            };
            var screenings = items.Screenings.OrderBy(row => row.RequestedAt).ThenBy(row => row.Id).ToList();
            if (screenings.Count == 0)
            {
                lines.Add(FileLine.Sentence(None, 1));
            }

            foreach (var row in screenings)
            {
                lines.Add(FileLine.Heading($"Screening of {NameOf(row.Party)}, {row.Kind}, {row.Status}", 1));
                lines.Add(FileLine.Field("Trigger", Text(row.Trigger), 2));
                var name = string.Join(' ', new[] { row.Screened.FirstName, row.Screened.MiddleNames, row.Screened.FamilyName }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));
                lines.Add(FileLine.Field("Screened", $"{name}, born {Day(row.Screened.DateOfBirth)}, from submission {row.Submission}", 2));
                lines.Add(FileLine.Field("Connection", Text(row.Connection), 2));
                lines.Add(FileLine.Field("Asked", Time(row.RequestedAt) + (row.RequestedBy is { } by ? $" by {by.Name}" : string.Empty), 2));
                lines.Add(FileLine.Field("Answered", Text(row.AnsweredAt), 2));
                lines.Add(FileLine.Field("Reference", Text(row.Reference), 2));
                if (row.MoreHits)
                {
                    lines.Add(FileLine.Sentence("The provider had more hits than it returned", 2));
                }

                if (row.SearchedBy is { } searchedBy)
                {
                    lines.Add(FileLine.Field(
                        "Own search", $"{Text(row.Searched)} on {Text(row.SearchedOn)} by {searchedBy.Name}", 2));
                }

                foreach (var result in row.Results ?? [])
                {
                    lines.Add(FileLine.Field(
                        "Result",
                        $"{result.Kind}, {result.Name}, born {Text(result.DateOfBirth)}, {Text(result.Country)}, {result.ListName}"
                        + (result.Detail is { } detail ? $", {detail}" : string.Empty)
                        + (result.Score is { } score ? $", score {score}" : string.Empty),
                        2));
                }
            }

            lines.Add(FileLine.Heading("Hits"));
            var hits = items.Screening.Parties.SelectMany(party => party.Hits)
                .OrderBy(hit => hit.FirstSeenAt).ThenBy(hit => hit.Id).ToList();
            if (hits.Count == 0)
            {
                lines.Add(FileLine.Sentence(None, 1));
            }

            foreach (var hit in hits)
            {
                lines.Add(FileLine.Heading($"{hit.Kind} hit of {NameOf(hit.Party)}, {hit.Status}", 1));
                lines.Add(FileLine.Field("Source", hit.Source, 2));
                lines.Add(FileLine.Field(
                    "Content",
                    $"{hit.Name}, born {Text(hit.DateOfBirth)}, {Text(hit.CountryName ?? hit.Country)}, {hit.ListName}"
                    + (hit.Detail is { } detail ? $", {detail}" : string.Empty)
                    + (hit.Score is { } score ? $", score {score}" : string.Empty),
                    2));
                lines.Add(FileLine.Field("First seen", Time(hit.FirstSeenAt), 2));
                lines.Add(FileLine.Field("Last seen", Time(hit.LastSeenAt), 2));
                lines.Add(FileLine.Field("In the latest answer", hit.InLatestAnswer is { } latest ? YesNo(latest) : NotProvided, 2));
                lines.Add(FileLine.Field("Set a restriction", YesNo(hit.Restriction is not null), 2));
                foreach (var action in hit.Actions ?? [])
                {
                    lines.Add(FileLine.Field(
                        "Action",
                        $"{action.Action}, {Time(action.At)}" + (action.By is { } by ? $" by {by.Name}" : string.Empty)
                        + (action.Note is { } note ? $": {note}" : string.Empty),
                        2));
                }
            }

            return lines;
        }

        // R27.
        private List<FileLine> Review()
        {
            var review = items.Review;
            var overdue = review.Due && review.DueSince is { } since && items.RecordKeeping.IsOverdue(since, items.Today);
            var lines = new List<FileLine>
            {
                FileLine.Field("Approved submission", review.Approved is { } approved ? approved.ToString(CultureInfo.InvariantCulture) : "None"),
                FileLine.Field("Due", YesNo(review.Due)),
                FileLine.Field("Due since", Text(review.DueSince)),
                FileLine.Field("Overdue", overdue
                    ? $"Yes, due for {RecordKeepingSettings.DueDays(review.DueSince!.Value, items.Today)} days"
                    : "No"),
                FileLine.Field("Last reviewed", Text(review.LastReviewedAt)),
                FileLine.Field("Next review", review.NextReviewOn is { } next ? Day(next) : "None set"),
                FileLine.Field("Last checked by the platform", Text(review.CheckedAt)),
                FileLine.Heading("Review reasons")
            };
            var reasons = items.Reasons.OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id).ToList();
            if (reasons.Count == 0)
            {
                lines.Add(FileLine.Sentence(None, 1));
            }

            foreach (var reason in reasons)
            {
                lines.Add(FileLine.Heading($"{_reasonNumbers[reason.Id]}, {reason.Kind}, {reason.Status}", 1));
                lines.Add(FileLine.Field("Detail", ReasonDetail(reason.Detail), 2));
                lines.Add(FileLine.Field(
                    "Raised",
                    $"{Time(reason.RaisedAt)} by " + (reason.RaisedBy is { } by ? by.Name : "the platform")
                    + (reason.Note is { } note ? $": {note}" : string.Empty),
                    2));
                lines.Add(FileLine.Field("Raised against submission", reason.Submission.ToString(CultureInfo.InvariantCulture), 2));
                lines.Add(FileLine.Field(
                    "Answered by submission", reason.AnsweredBy is { } answeredBy ? answeredBy.ToString(CultureInfo.InvariantCulture) : NotProvided, 2));
                lines.Add(FileLine.Field(
                    "Closed", reason.Closed is { } closed ? $"{closed.How}, {Time(closed.At)} by {closed.By.Name}" : "Open", 2));
            }

            lines.Add(FileLine.Heading("No-update decisions"));
            var decisions = items.NoUpdateDecisions.OrderBy(decision => decision.At).ToList();
            if (decisions.Count == 0)
            {
                lines.Add(FileLine.Sentence(None, 1));
            }

            foreach (var decision in decisions)
            {
                lines.Add(FileLine.Heading($"No-update decision, {Time(decision.At)} by {decision.By.Name}", 1));
                lines.Add(FileLine.Field("Approved submission", decision.Submission.ToString(CultureInfo.InvariantCulture), 2));
                lines.Add(FileLine.Field("Reasons it closed", List(decision.Reasons.Select(id => _reasonNumbers.GetValueOrDefault(id, id.ToString("D")))), 2));
                lines.Add(FileLine.Field("Note", Text(decision.Note), 2));
            }

            lines.Add(FileLine.Sentence("Expired documents. An expired document is information and raises no reason."));
            if (review.ExpiredDocuments.Count == 0)
            {
                lines.Add(FileLine.Sentence(None, 1));
            }

            foreach (var expired in review.ExpiredDocuments)
            {
                lines.Add(FileLine.Field(expired.Type, $"of {NameOf(expired.Party)}, expired {Day(expired.ExpiryDate)}", 1));
            }

            return lines;
        }

        private string ReasonDetail(object? detail) => detail switch
        {
            ScheduledReviewDetailDto scheduled => $"The review day {Day(scheduled.DueOn)} came",
            TaxResidencyDetailDto residency => $"The tax residency changed from {residency.From} to {residency.To}",
            BankAccountNameDetailDto bank => $"Nominated bank account {bank.NominatedBankAccount:D} in another name",
            ScreeningMatchDetailDto match => $"A hit of the kind {match.HitKind} was marked as a match ({match.Hit:D})",
            EvidenceWithdrawnDetailDto withdrawn => $"Verification {_verificationNumbers.GetValueOrDefault(withdrawn.Verification, withdrawn.Verification.ToString("D"))} was withdrawn",
            RiskRatingNotOnListDetailDto rating => $"The rating {rating.RiskRating} left the list",
            MonitoringAlertDetailDto alert => $"Alert {alert.Alert:D} of the rule {alert.Rule} was closed as Unexplained",
            RelianceEndedDetailDto ended => $"The arrangement of verification {_verificationNumbers.GetValueOrDefault(ended.Verification, ended.Verification.ToString("D"))} ended and its records never came",
            null => NotProvided,
            _ => JsonSerializer.Serialize(detail)
        };

        // R28.
        private List<FileLine> RestrictionsAndRelationship()
        {
            var lines = new List<FileLine> { FileLine.Heading("Restrictions") };
            if (items.Restrictions.Count == 0)
            {
                lines.Add(FileLine.Sentence(None, 1));
            }

            foreach (var restriction in items.Restrictions.OrderByDescending(row => row.SetAt))
            {
                lines.Add(FileLine.Heading($"Restriction of {Day(restriction.SetAt)}", 1));
                lines.Add(FileLine.Field("Reason", restriction.Reason, 2));
                lines.Add(FileLine.Field("Set", $"{Time(restriction.SetAt)} by {restriction.SetBy.Name}", 2));
                lines.Add(FileLine.Field(
                    "Lifted",
                    restriction.Lifted is { } lifted ? $"{Time(lifted.At)} by {lifted.By.Name}: {lifted.Note}" : "In force",
                    2));
            }

            lines.Add(FileLine.Heading("Ends of the business relationship"));
            if (items.Ends.Count == 0)
            {
                lines.Add(FileLine.Sentence(None, 1));
            }

            foreach (var end in items.Ends.OrderByDescending(row => row.RecordedAt))
            {
                lines.Add(FileLine.Heading($"End of {Day(end.EndedOn)}", 1));
                lines.Add(FileLine.Field("Ended on", Day(end.EndedOn), 2));
                lines.Add(FileLine.Field("Note", end.Note, 2));
                lines.Add(FileLine.Field("Stated", $"{Time(end.RecordedAt)} by {end.RecordedBy.Name}", 2));
                lines.Add(FileLine.Field(
                    "Withdrawn",
                    end.Withdrawn is { } withdrawn ? $"{Time(withdrawn.At)} by {withdrawn.By.Name}: {withdrawn.Note}" : "Not withdrawn",
                    2));
            }

            if (items.Customer.Relationship is { } relationship)
            {
                lines.Add(FileLine.Field("Keep until", Day(relationship.KeepUntil)));
                lines.Add(FileLine.Sentence(KeepUntilSentence));
            }
            else
            {
                lines.Add(FileLine.Sentence("The business relationship has not been recorded as ended."));
            }

            return lines;
        }

        private const string KeepUntilSentence =
            "Keep until is the day through which the firm keeps these records under its own setting, counted from the day it recorded that the relationship ended. The platform removes nothing on that day.";

        // R29. No line names a suspicion record (R19).
        private List<FileLine> Monitoring()
        {
            var lines = new List<FileLine>();
            var alerts = items.Alerts.OrderBy(alert => alert.RaisedAt).ThenBy(alert => alert.Id).ToList();
            if (alerts.Count == 0)
            {
                lines.Add(FileLine.Sentence(None));
            }

            foreach (var alert in alerts)
            {
                lines.AddRange(Alert(alert));
            }

            lines.Add(FileLine.Sentence(
                "An alert says that two things the platform holds differ, or that a person wrote a note. It is not a finding about the customer."));
            return lines;
        }

        private static IEnumerable<FileLine> Alert(MonitoringAlertDto alert)
        {
            yield return FileLine.Heading($"{alert.Rule}, raised {Time(alert.RaisedAt)}");
            if (alert.RaisedBy is { } by)
            {
                yield return FileLine.Field("Raised by", by.Name + (alert.Note is { } note ? $": {note}" : string.Empty), 1);
            }

            if (alert.Subject is { } subject)
            {
                yield return FileLine.Field("Subject", $"{subject.Kind} {subject.Id:D}", 1);
            }

            if (alert.AccountId is { } account)
            {
                yield return FileLine.Field("Account", account.ToString("D"), 1);
            }

            if (alert.Band is { } band)
            {
                yield return FileLine.Field("Band", band, 1);
            }

            if (alert.Detail is { } detail)
            {
                yield return FileLine.Field("Detail", detail.GetRawText(), 1);
            }

            yield return FileLine.Field(
                "Closed",
                alert.Closed is { } closed ? $"{closed.Outcome}, {Time(closed.At)} by {closed.By.Name}: {closed.Note}" : "Open",
                1);
        }

        // R30.
        private List<FileLine> FilesMadeBefore()
        {
            var lines = new List<FileLine>();
            foreach (var export in items.Exports.OrderByDescending(row => row.MadeAt))
            {
                lines.Add(FileLine.Heading($"Made {Time(export.MadeAt)} by {export.MadeBy.Name}"));
                lines.Add(FileLine.Field("Made for", export.Reason, 1));

                // Due-diligence-reliance R30: the form, and for a reliance file the firm and the day it asked.
                lines.Add(FileLine.Field(
                    "Form",
                    export.Arrangement is { } arrangement
                        ? $"Reliance file for {arrangement.FirmName}" + (export.RequestedOn is { } asked ? $", asked on {Day(asked)}" : string.Empty)
                        : export.Form,
                    1));
                lines.Add(FileLine.Field(
                    "Copies",
                    export.Copies ? $"Yes, {export.CopiesIncluded} in the archive, {export.CopiesMissing} left out" : "No",
                    1));
            }

            return lines;
        }

        // R31.
        private List<FileLine> WhatToKnow()
        {
            var lines = new List<FileLine>
            {
                FileLine.Sentence($"This file prints what the platform held about this customer on {Time(madeAt)}. It was made for {reason.TrimEnd('.')}. The platform keeps no copy of it."),
                FileLine.Sentence("A submission that was decided is printed as it was on the day of the decision. Parties and evidence are printed as they are today."),
                FileLine.Sentence("A verification is the statement of the person who made it. The platform judged no document and compared no name."),
                FileLine.Sentence("A hit is a possible match that a list returned. A match is the decision of a person of the firm, and a decision that a hit is not a match was confirmed by a second person."),
                FileLine.Sentence("Not in this file: the transactions of the customer, which the Customer Transactions Report and the Customer Statement print; the customer's bank accounts and tax details; and the copies of the documents, unless this file is in an archive.")
            };
            if (items.Customer.Relationship is not null)
            {
                lines.Add(FileLine.Sentence(KeepUntilSentence));
            }

            lines.Add(FileLine.Sentence("This file is the firm's own record. It does not say that the firm has met a requirement of the law, and the platform does not check it against one."));
            return lines;
        }

        private string NameOf(Guid partyId) => _partyNames.GetValueOrDefault(partyId, NotProvided);

        private static string? NameOf(DueDiligencePersonDto? person, DueDiligenceEntityDto? entity)
        {
            if (person is not null)
            {
                var name = string.Join(' ', new[] { person.FirstName, person.MiddleNames, person.FamilyName }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));
                return name.Length == 0 ? null : name;
            }

            return entity?.LegalName;
        }

        /// <summary>The name of each party: from the staff read for a party of today, else from the latest submission that
        /// holds it, for a former party.</summary>
        private static Dictionary<Guid, string> PartyNames(DueDiligenceFileItems items)
        {
            var names = new Dictionary<Guid, string>();
            foreach (var party in items.Submissions.OrderBy(row => row.Number).SelectMany(row => row.Parties))
            {
                if (NameOf(party.Person, party.Entity) is { } name)
                {
                    names[party.Id] = name;
                }
            }

            foreach (var party in items.Record.Parties)
            {
                if (NameOf(party.Person, party.Entity) is { } name)
                {
                    names[party.Id] = name;
                }
            }

            return names;
        }
    }
}
