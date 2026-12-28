using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Application.Interest.TaxProfiles;

/// <summary>Fund-tax R5: <c>POST /users/customers/{customerId}/tax-profile/investor-rate-notices</c>: records that a Customer told the
/// firm a rate for the income of a multi-rate PIE. The tax profile itself does not change.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordInvestorRateNoticeCommand : IRequest<Guid>
{
    /// <summary>The Customer from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid Path { get; set; }

    public decimal? RatePercent { get; init; }

    public DateOnly? NotifiedOn { get; init; }

    /// <summary>Present only so that a value for it is refused, as the two below are.</summary>
    public JsonElement? TenantId { get; init; }

    public JsonElement? CustomerId { get; init; }

    public JsonElement? Id { get; init; }
}

public class RecordInvestorRateNoticeCommandValidator : AbstractValidator<RecordInvestorRateNoticeCommand>
{
    public RecordInvestorRateNoticeCommandValidator()
    {
        RuleFor(command => command.RatePercent).NotNull().WithMessage("RatePercent is required.");
        RuleFor(command => command.NotifiedOn).NotNull().WithMessage("NotifiedOn is required.");
        RuleFor(command => command.TenantId).Must(value => value is null).WithMessage("TenantId cannot be set; the tenant is the caller's.");
        RuleFor(command => command.CustomerId).Must(value => value is null).WithMessage("CustomerId cannot be set; the customer is the path's.");
        RuleFor(command => command.Id).Must(value => value is null).WithMessage("Id cannot be set.");
    }
}

public class RecordInvestorRateNoticeCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RecordInvestorRateNoticeCommand, Guid>
{
    public async Task<Guid> Handle(RecordInvestorRateNoticeCommand request, CancellationToken cancellationToken)
    {
        var customer = await TaxProfileReader.CustomerAsync(db, currentUser, request.Path, cancellationToken);
        var profile = await db.CustomerTaxProfiles.AsNoTracking().SingleOrDefaultAsync(row => row.UserId == customer.Id, cancellationToken)
                      ?? CustomerTaxProfile.NotProvided;
        var holderKind = await HolderKinds.OfAsync(db, customer.Id, cancellationToken);
        var now = timeProvider.GetUtcNow();
        InvestorRateNotice notice;
        try
        {
            notice = InvestorRateNotice.Record(
                customer.TenantId!.Value, customer.Id, profile, holderKind, request.RatePercent!.Value, request.NotifiedOn!.Value,
                currentUser.Person!.Id, DateOnly.FromDateTime(now.UtcDateTime), now);
        }
        catch (InvestorRateNoticeException exception)
        {
            throw new Common.Exceptions.ValidationException([new ValidationFailure(exception.Field, exception.Message)]);
        }

        db.InvestorRateNotices.Add(notice);
        await db.SaveChangesAsync(cancellationToken);
        return notice.PublicId;
    }
}
