using System.Text.Json.Serialization;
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
/// Advice-disclosure R2, R21: <c>POST …/disclosures/{disclosureId}/acknowledgement</c>, that the Customer said they received what
/// the line names. A class, not a record, with a <see cref="ToString"/> that names the ids only, so the request log does not
/// print the note (R40).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AcknowledgeDisclosureLineCommand : IRequest
{
    // Not public, so that a body that names them is refused.
    internal Guid CustomerId { get; private set; }

    internal Guid DisclosureId { get; private set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? AcknowledgedOn { get; init; }

    public string? Channel { get; init; }

    public string? Note { get; init; }

    /// <summary>Takes the Customer and the line from the route.</summary>
    public AcknowledgeDisclosureLineCommand For(Guid customerId, Guid disclosureId)
    {
        CustomerId = customerId;
        DisclosureId = disclosureId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(AcknowledgeDisclosureLineCommand)} {{ CustomerId = {CustomerId}, DisclosureId = {DisclosureId} }}";
}

public class AcknowledgeDisclosureLineCommandValidator : AbstractValidator<AcknowledgeDisclosureLineCommand>
{
    public AcknowledgeDisclosureLineCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R40).
        RuleFor(command => command.AcknowledgedOn)
            .Must(sent => AdviceRecordDocuments.Day(sent) is { } day && day <= AdviceRecordDocuments.LatestDay(time))
            .WithMessage(DisclosureLine.AcknowledgedOnMessage);
        RuleFor(command => command.Channel)
            .Must(channel => AdviceRecordDocuments.Name<AdviceChannel>(channel) is not null)
            .WithMessage(DisclosureLineContent.ChannelMessage);
        RuleFor(command => command.Note)
            .Must(note => DisclosureStatementContent.Normalise(note) is null or { Length: <= DisclosureLineContent.NoteMaxLength })
            .WithMessage(DisclosureLineContent.NoteMessage);
    }
}

public class AcknowledgeDisclosureLineCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<AcknowledgeDisclosureLineCommand>
{
    public async Task Handle(AcknowledgeDisclosureLineCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var by = new AdvicePerson(currentUser.Person!.Id, currentUser.Person.Name);
        var on = AdviceRecordDocuments.Day(request.AcknowledgedOn)!.Value;
        var channel = AdviceRecordDocuments.Name<AdviceChannel>(request.Channel)!.Value;
        await DisclosureLineWrites.ChangeAsync(
            db,
            customer,
            request.DisclosureId,
            line => line.AcknowledgementRefusal(on),
            line => line.Acknowledge(on, channel, request.Note, by, time.GetUtcNow()),
            cancellationToken);
    }
}
