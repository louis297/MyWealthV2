using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R18: <c>POST …/due-diligence/verifications/{verificationId}/records/request</c>. A
/// class whose <see cref="ToString"/> names the Customer and the verification only (R37).</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RequestVerificationRecordsCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? RequestedOn { get; init; }

    public override string ToString() =>
        $"{nameof(RequestVerificationRecordsCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

/// <summary>Due-diligence-reliance R19: <c>POST …/due-diligence/verifications/{verificationId}/records/receive</c>. A
/// class whose <see cref="ToString"/> names the Customer and the verification only, never the note (R37).</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ReceiveVerificationRecordsCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? ReceivedOn { get; init; }

    public List<Guid>? Documents { get; init; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(ReceiveVerificationRecordsCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

public class RequestVerificationRecordsCommandValidator : AbstractValidator<RequestVerificationRecordsCommand>
{
    public RequestVerificationRecordsCommandValidator()
    {
        // R37: the message names the field and the rule, never the value sent.
        RuleFor(command => command.RequestedOn)
            .Must(day => day is not null && DueDiligenceBodies.TryParseDay(day, out _))
            .WithMessage(IdentityVerification.RequestedOnMessage);
    }
}

public class ReceiveVerificationRecordsCommandValidator : AbstractValidator<ReceiveVerificationRecordsCommand>
{
    public ReceiveVerificationRecordsCommandValidator()
    {
        RuleFor(command => command.ReceivedOn)
            .Must(day => day is not null && DueDiligenceBodies.TryParseDay(day, out _))
            .WithMessage(IdentityVerification.ReceivedOnMessage);
    }
}

/// <summary>R18, R19: the verification of the Customer in the path, under the scope of every
/// <c>/users/customers</c> route; else 404.</summary>
internal static class VerificationRecordsReader
{
    public static async Task<(User Customer, IdentityVerification Verification)> VerificationAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid customerId,
        Guid verificationId,
        CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, customerId, cancellationToken);
        var partyIds = EvidenceReader.PartyIdsOf(db, customer.Id);
        var verification = await db.IdentityVerifications
                               .Include(row => row.Documents)
                               .SingleOrDefaultAsync(
                                   row => row.PublicId == verificationId && partyIds.Contains(row.PartyId),
                                   cancellationToken)
                           ?? throw new NotFoundException("Verification", verificationId);
        return (customer, verification);
    }

    public static ValidationException Refused(IEnumerable<DueDiligenceRefusal> refusals) =>
        new(refusals.DistinctBy(refusal => refusal.Field)
            .Select(refusal => new ValidationFailure(refusal.Field, refusal.Message))
            .ToArray());
}

public class RequestVerificationRecordsCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<RequestVerificationRecordsCommand>
{
    public async Task Handle(RequestVerificationRecordsCommand request, CancellationToken cancellationToken)
    {
        var (_, verification) = await VerificationRecordsReader.VerificationAsync(
            db, currentUser, request.CustomerId, request.VerificationId, cancellationToken);

        // R20: a request adds a fact and changes no cover, so it is made in any status of the record.
        var at = timeProvider.GetUtcNow();
        var requestedOn = EvidenceBodies.Day(request.RequestedOn);
        if (verification.RequestRecordsRefusalsOf(requestedOn, DateOnly.FromDateTime(at.UtcDateTime)) is { Count: > 0 } refusals)
        {
            throw VerificationRecordsReader.Refused(refusals);
        }

        verification.RequestRecords(requestedOn!.Value, DueDiligenceActions.Caller(currentUser), at);
        await db.SaveChangesAsync(cancellationToken);
    }
}

public class ReceiveVerificationRecordsCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<ReceiveVerificationRecordsCommand>
{
    public async Task Handle(ReceiveVerificationRecordsCommand request, CancellationToken cancellationToken)
    {
        var (_, verification) = await VerificationRecordsReader.VerificationAsync(
            db, currentUser, request.CustomerId, request.VerificationId, cancellationToken);

        // R19: the documents under the tenant filter; one of another Tenant or unknown is not found.
        var ids = request.Documents ?? [];
        var found = await db.IdentityDocuments
            .Where(document => ids.Contains(document.PublicId))
            .ToDictionaryAsync(document => document.PublicId, cancellationToken);
        var documents = ids.Select(id => found.GetValueOrDefault(id)).ToList();
        var at = timeProvider.GetUtcNow();
        var receivedOn = EvidenceBodies.Day(request.ReceivedOn);
        if (verification.ReceiveRecordsRefusalsOf(receivedOn, documents, request.Note, DateOnly.FromDateTime(at.UtcDateTime))
            is { Count: > 0 } refusals)
        {
            throw VerificationRecordsReader.Refused(refusals);
        }

        // R20: a receipt adds a fact and changes no cover, so it is made in any status of the record.
        verification.ReceiveRecords(receivedOn!.Value, documents!, request.Note, DueDiligenceActions.Caller(currentUser), at);
        await db.SaveChangesAsync(cancellationToken);
    }
}
