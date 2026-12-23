using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure R2 to R4, R17 to R20: <c>POST /users/customers/{customerId}/disclosures</c>, that a person of the firm gave
/// a Customer disclosure. A field the spec does not name is refused. A class, not a record, with a <see cref="ToString"/> that
/// names the Customer only, so the request log prints none of its values (R40).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordDisclosureLineCommand : IRequest<Guid>
{
    // Not public, so that a body that names it is refused.
    internal Guid CustomerId { get; private set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? GivenOn { get; init; }

    public string? Channel { get; init; }

    public bool? InWriting { get; init; }

    public bool? WrittenOffered { get; init; }

    public int? StatementVersion { get; init; }

    public List<string?>? Sections { get; init; }

    public Guid? AdviserId { get; init; }

    public int? AdviserVersion { get; init; }

    public string? Note { get; init; }

    /// <summary>Takes the Customer from the route.</summary>
    public RecordDisclosureLineCommand For(Guid customerId)
    {
        CustomerId = customerId;
        return this;
    }

    public override string ToString() => $"{nameof(RecordDisclosureLineCommand)} {{ CustomerId = {CustomerId} }}";

    internal DisclosureLineContent Content() => new()
    {
        GivenOn = AdviceRecordDocuments.Day(GivenOn),
        Channel = AdviceRecordDocuments.Name<AdviceChannel>(Channel),
        InWriting = InWriting,
        WrittenOffered = WrittenOffered,
        StatementVersion = StatementVersion,
        Sections = (Sections ?? []).Select(AdviceRecordDocuments.Name<DisclosureSection>).ToList(),
        NamesAdviser = AdviserId is not null,
        AdviserVersion = AdviserVersion,
        Note = Note
    };
}

public class RecordDisclosureLineCommandValidator : AbstractValidator<RecordDisclosureLineCommand>
{
    public RecordDisclosureLineCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R40).
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in command.Content().Refusals(AdviceRecordDocuments.LatestDay(time)))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

public class RecordDisclosureLineCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<RecordDisclosureLineCommand, Guid>
{
    public const string AdviserIdMessage = "AdviserId must be an Adviser of the firm. An Adviser names only themself.";

    public async Task<Guid> Handle(RecordDisclosureLineCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var by = currentUser.Person!;
        var content = request.Content();
        var adviser = request.AdviserId is { } adviserId ? await AdviserAsync(adviserId, cancellationToken) : null;

        // Tracked, since the line points at them. A version never changes, so no lock is needed.
        var statement = await db.DisclosureStatementVersions.Include(version => version.Sections).SingleOrDefaultAsync(
            version => version.TenantId == customer.TenantId && version.Number == request.StatementVersion, cancellationToken);
        var adviserStatement = adviser is null
            ? null
            : await db.AdviserStatementVersions.SingleOrDefaultAsync(
                version => version.TenantId == customer.TenantId
                           && version.AdviserId == adviser.Id
                           && version.Number == request.AdviserVersion,
                cancellationToken);
        DisclosureLineWrites.ThrowIfAny(content.RefusalsAgainst(statement, adviserStatement));

        var line = DisclosureLine.Record(
            customer, content, statement, adviserStatement, adviser?.Name, new AdvicePerson(by.Id, by.Name), time.GetUtcNow());
        db.DisclosureLines.Add(line);
        await db.SaveChangesAsync(cancellationToken);
        return line.PublicId;
    }

    /// <summary>R18: an Adviser of the Tenant, of any status; an Adviser names only themself.</summary>
    private async Task<User> AdviserAsync(Guid adviserId, CancellationToken cancellationToken)
    {
        var adviser = await db.Users.AsNoTracking().SingleOrDefaultAsync(
            row => row.PublicId == adviserId && row.Role == UserRole.Adviser && row.TenantId == currentUser.TenantId,
            cancellationToken);
        if (adviser is null || (currentUser.Role == UserRole.Adviser && adviser.Id != currentUser.Person!.Id))
        {
            throw new Common.Exceptions.ValidationException([new ValidationFailure(nameof(RecordDisclosureLineCommand.AdviserId), AdviserIdMessage)]);
        }

        return adviser;
    }
}
