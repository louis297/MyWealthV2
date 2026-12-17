using System.Globalization;
using MyWealthV2.Application.DueDiligence.File;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>
/// Due-diligence-reliance R25: the words of a reliance file, from its content alone. The one place they are chosen; the
/// renderer of a due diligence file lays them out, with its page, fonts and footer. It prints the content and nothing
/// else (R26). No I/O.
/// </summary>
public static class RelianceFile
{
    public const string Title = "Reliance file";

    private const string NotProvided = DueDiligenceFile.NotProvided;

    /// <summary>R25: the content of the PDF of a reliance file made for <paramref name="firmName"/> at
    /// <paramref name="madeAt"/>; <paramref name="copies"/> is null for a file without copies.</summary>
    public static DueDiligenceFileContent Build(
        RelianceFileContent content, string firmName, DateTimeOffset madeAt, FileArchiveCopies? copies)
    {
        ArgumentNullException.ThrowIfNull(content);
        var tenantFirm = content.FirmDetails.Name ?? content.TenantName;
        return new DueDiligenceFileContent(
            Title,
            Header(content, firmName, madeAt, copies),
            [
                new FileSection(1, "The customer", Customer(content)),
                new FileSection(2, "Identity information", IdentityInformation(content)),
                new FileSection(3, "Verification", Verification(content, copies)),
                new FileSection(4, "What to know about this file", WhatToKnow(content, firmName, madeAt))
            ],
            tenantFirm,
            $"Reliance file, customer {content.CustomerId:D}, made {Time(madeAt)}");
    }

    private static string Time(DateTimeOffset instant) => DueDiligenceFile.Time(instant);

    private static string Day(DateOnly day) => DueDiligenceFile.Day(day);

    private static string Text(string? text) => string.IsNullOrWhiteSpace(text) ? NotProvided : text;

    private static string Text(DateOnly? day) => day is { } value ? Day(value) : NotProvided;

    private static string List(IEnumerable<string>? values, string empty = "None")
    {
        var list = values?.ToList() ?? [];
        return list.Count == 0 ? empty : string.Join(", ", list);
    }

    private static string Address(DueDiligenceAddressDto? address) =>
        address is null ? NotProvided : string.Join(", ", address.Lines.Append(address.CountryName));

    // R25: the header.
    private static List<string> Header(
        RelianceFileContent content, string firmName, DateTimeOffset madeAt, FileArchiveCopies? copies)
    {
        var lines = new List<string>();
        var firm = content.FirmDetails;
        if (firm.IsEmpty)
        {
            lines.Add($"Tenant: {content.TenantName}");
        }
        else
        {
            lines.Add(firm.Name ?? content.TenantName);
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

        lines.Add($"For: {firmName}");
        lines.Add($"Customer id: {content.CustomerId:D}");
        lines.Add($"Made: {Time(madeAt)}");
        lines.Add(copies is null
            ? "Without copies"
            : $"With copies: {copies.Included.Count} in this archive, {copies.Missing} left out");
        lines.Add("Times are UTC. Document numbers are masked.");
        return lines;
    }

    // R25 section 1.
    private static List<FileLine> Customer(RelianceFileContent content) =>
    [
        FileLine.Field("Kind of holder", content.HolderKind),
        FileLine.Field("Customer", content.CustomerName),
        FileLine.Field("Approved", $"{Day(content.ApprovedOn)}, at the level {content.Level}"),
        FileLine.Field("First approved", Day(content.FirstApprovedOn))
    ];

    // R25 section 2.
    private static List<FileLine> IdentityInformation(RelianceFileContent content)
    {
        var lines = new List<FileLine>();
        foreach (var party in content.Parties)
        {
            lines.Add(FileLine.Heading($"{party.Name}, {party.Kind}, {party.Role}"));
            lines.AddRange(Particulars(party.Person, party.Entity));
            if (party.Standing is { } standing)
            {
                lines.Add(FileLine.Field("Positions", List(standing.Positions), 1));
                lines.Add(FileLine.Field("Beneficial owner", List(standing.BeneficialOwner, "No"), 1));
                lines.Add(FileLine.Field(
                    "Acts on behalf",
                    standing.ActsOnBehalf ? $"Yes, on the authority: {Text(standing.Authority)}" : "No",
                    1));
            }
        }

        foreach (var source in content.Sources)
        {
            var label = source.Name == "SourceOfWealth" ? "Source of wealth" : "Source of funds";
            lines.Add(FileLine.Field($"{label}, as the firm examines it", Text(source.Statement)));
        }

        return lines;
    }

    private static IEnumerable<FileLine> Particulars(DueDiligencePersonDto? person, DueDiligenceEntityDto? entity)
    {
        if (person is not null)
        {
            yield return FileLine.Field("First name", Text(person.FirstName), 1);
            yield return FileLine.Field("Middle names", Text(person.MiddleNames), 1);
            yield return FileLine.Field("Family name", Text(person.FamilyName), 1);
            yield return FileLine.Field("Date of birth", Text(person.DateOfBirth), 1);
            yield return FileLine.Field("Address", Address(person.Address), 1);
        }

        if (entity is not null)
        {
            yield return FileLine.Field("Legal name", Text(entity.LegalName), 1);
            yield return FileLine.Field("Legal form", Text(entity.LegalForm), 1);
            yield return FileLine.Field("Country", Text(entity.CountryName ?? entity.Country), 1);
            yield return FileLine.Field("Registration number", Text(entity.RegistrationNumber), 1);
            yield return FileLine.Field("Formed on", Text(entity.FormedOn), 1);
            yield return FileLine.Field("Address", Address(entity.Address), 1);
            yield return FileLine.Field("Structure", Text(entity.Structure), 1);
            if (entity is DueDiligenceTrustEntityDto trust)
            {
                yield return FileLine.Field("Beneficiary classes", Text(trust.BeneficiaryClasses), 1);
                yield return FileLine.Field("Charitable objects", Text(trust.CharitableObjects), 1);
            }
        }
    }

    // R25 section 3.
    private static List<FileLine> Verification(RelianceFileContent content, FileArchiveCopies? copies)
    {
        var lines = new List<FileLine>();
        var documentNumbers = content.Documents
            .Select((document, index) => (document.Id, Number: (index + 1).ToString("00", CultureInfo.InvariantCulture)))
            .ToDictionary(row => row.Id, row => row.Number);
        var number = 0;
        foreach (var verification in content.Verifications)
        {
            lines.Add(FileLine.Heading($"V{++number}, {verification.Method}"));
            lines.Add(FileLine.Field("Party", verification.Party, 1));
            lines.Add(FileLine.Field("Verifies", List(verification.Verifies), 1));
            lines.Add(FileLine.Field("Verified values", Verified(verification.Verified), 1));
            lines.Add(FileLine.Field("Verified on", Day(verification.VerifiedOn), 1));
            lines.Add(FileLine.Field("Source", Text(verification.Source), 1));
            lines.Add(FileLine.Field("Source reference", Text(verification.SourceReference), 1));
            lines.Add(FileLine.Field("Documents", List(verification.Documents.Select(id => documentNumbers[id])), 1));
            foreach (var check in verification.IdentityChecks)
            {
                var results = check.Results.Select(result =>
                    $"{result.Source}: name {result.Name}, date of birth {result.DateOfBirth}, document {result.Document}");
                lines.Add(FileLine.Field(
                    "Identity check",
                    $"answered {(check.AnsweredAt is { } at ? Time(at) : NotProvided)}, reference {Text(check.Reference)}; {List(results)}",
                    1));
            }

            if (verification.Link is { } link)
            {
                lines.Add(FileLine.Field(
                    "Link", $"{link.Mechanism}, " + (link.CompletedOn is { } completed ? $"completed {Day(completed)}" : "open"), 1));
            }

            if (verification.Reliance is { } reliance)
            {
                lines.Add(FileLine.Field("By reliance on", $"{reliance.FirmName}, {reliance.Basis}", 1));
                lines.Add(FileLine.Field("Verification records", Records(reliance), 1));
            }

            if (verification.WithdrawnOn is { } withdrawnOn)
            {
                lines.Add(FileLine.Sentence($"Withdrawn on {Day(withdrawnOn)}", 1));
            }
        }

        foreach (var document in content.Documents)
        {
            lines.Add(FileLine.Heading($"{documentNumbers[document.Id]}, {document.Type}"));
            lines.Add(FileLine.Field("Group", document.Group, 1));
            lines.Add(FileLine.Field("Description", Text(document.Description), 1));
            lines.Add(FileLine.Field("Issuing country", Text(document.IssuingCountry), 1));
            lines.Add(FileLine.Field("Number", Text(document.Number), 1));
            lines.Add(FileLine.Field("Issued", Text(document.IssueDate), 1));
            lines.Add(FileLine.Field("Expires", Text(document.ExpiryDate) + (document.Expired ? " (expired)" : string.Empty), 1));
            lines.Add(FileLine.Field("Certification", document.Certification is { } certification
                ? $"{certification.CertifierName}, {certification.Capacity}, {Day(certification.CertifiedOn)}"
                : NotProvided, 1));
            foreach (var copy in document.Copies)
            {
                var line = $"{copy.ContentType}, {copy.SizeBytes.ToString(CultureInfo.InvariantCulture)} bytes, SHA-256 {copy.Sha256}";
                if (copies is not null)
                {
                    line += copies.Included.Contains(copy.Id)
                        ? $"; in the archive as {copy.ArchiveName}"
                        : "; Not in this archive: the stored copy could not be read";
                }

                lines.Add(FileLine.Field($"Copy {copy.Number:00}", line, 1));
            }
        }

        return lines.Count == 0 ? [FileLine.Sentence(DueDiligenceFile.None)] : lines;
    }

    private static string Records(RelianceFileReliance reliance) => reliance.RecordsState switch
    {
        "Requested" => $"Requested on {Text(reliance.RequestedOn)}",
        "Received" => reliance.RequestedOn is { } requested
            ? $"Requested on {Day(requested)}, received on {Text(reliance.ReceivedOn)}"
            : $"Received on {Text(reliance.ReceivedOn)}",
        _ => reliance.RecordsState
    };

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

    // R25 section 4, always, in this order.
    private static List<FileLine> WhatToKnow(RelianceFileContent content, string firmName, DateTimeOffset madeAt) =>
    [
        FileLine.Sentence($"This file prints what the firm held to identify this customer on {Time(madeAt)}, from the due diligence record it approved on {Day(content.ApprovedOn)}. It was made for {firmName}."),
        FileLine.Sentence("A verification is the statement of a person of the firm. The platform judged no document and compared no name."),
        FileLine.Sentence("Not in this file: what the firm decided about the customer beyond the approval and its level, and anything about the customer's accounts."),
        FileLine.Sentence("A firm that relies on this file stays responsible for its own customer due diligence. This file does not say that either firm has met a requirement of the law.")
    ];
}
