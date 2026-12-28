using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.Interest.TaxProfiles;

/// <summary>Fund-tax-statements R4, R5: <c>PUT /users/customers/{customerId}/tax-profile/ird-number</c>: stores the IRD number of a
/// Customer whose tax profile says that the firm holds it. The three attributes of the profile do not change.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class StoreCustomerIrdNumberCommand : IRequest
{
    /// <summary>The Customer from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid Path { get; set; }

    public string? IrdNumber { get; init; }

    /// <summary>Present only so that a value for it is refused, as the two below are.</summary>
    public JsonElement? TenantId { get; init; }

    public JsonElement? CustomerId { get; init; }

    public JsonElement? Id { get; init; }

    /// <summary>R6: the host logs a command with its text, so the text has no number.</summary>
    public override string ToString() => $"{nameof(StoreCustomerIrdNumberCommand)} {{ CustomerId = {Path} }}";
}

public class StoreCustomerIrdNumberCommandValidator : AbstractValidator<StoreCustomerIrdNumberCommand>
{
    public StoreCustomerIrdNumberCommandValidator()
    {
        RuleFor(command => command.IrdNumber).MustBeAnIrdNumber();
        RuleFor(command => command.TenantId).Must(value => value is null).WithMessage("TenantId cannot be set; the tenant is the caller's.");
        RuleFor(command => command.CustomerId).Must(value => value is null).WithMessage("CustomerId cannot be set; the customer is the path's.");
        RuleFor(command => command.Id).Must(value => value is null).WithMessage("Id cannot be set.");
    }
}

public class StoreCustomerIrdNumberCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<StoreCustomerIrdNumberCommand>
{
    public Task Handle(StoreCustomerIrdNumberCommand request, CancellationToken cancellationToken) =>
        IrdNumberWrites.RunAsync(db, currentUser, request.Path, profile =>
        {
            if ((profile ?? CustomerTaxProfile.NotProvided).RefusalOfIrdNumber() is { } refusal)
            {
                throw new Common.Exceptions.ValidationException([new ValidationFailure(nameof(request.IrdNumber), refusal)]);
            }

            profile!.StoreIrdNumber(IrdNumber.TryParse(request.IrdNumber)!, currentUser.Person!.Id, timeProvider.GetUtcNow());
        }, cancellationToken);
}

/// <summary>Fund-tax-statements R5: <c>DELETE /users/customers/{customerId}/tax-profile/ird-number</c>: takes the stored number away.
/// Nothing is said when none is stored.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record RemoveCustomerIrdNumberCommand(Guid CustomerId) : IRequest;

public class RemoveCustomerIrdNumberCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<RemoveCustomerIrdNumberCommand>
{
    public Task Handle(RemoveCustomerIrdNumberCommand request, CancellationToken cancellationToken) =>
        IrdNumberWrites.RunAsync(db, currentUser, request.CustomerId, profile => profile?.RemoveIrdNumber(), cancellationToken);
}

/// <summary>What the two writes of a Customer's number share (R5).</summary>
internal static class IrdNumberWrites
{
    private const int Attempts = 5;

    /// <summary>Runs <paramref name="write"/> on the profile of the Customer in the caller's scope, which is none while nothing was
    /// saved, and saves it. No row version is asked for: when another write got in between, the profile is read again and the write is
    /// made on what it says then, so the last of two holds.</summary>
    public static async Task RunAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid customerId, Action<CustomerTaxProfile?> write, CancellationToken cancellationToken)
    {
        var customer = await TaxProfileReader.CustomerAsync(db, currentUser, customerId, cancellationToken);
        for (var attempt = 1; ; attempt++)
        {
            write(await db.CustomerTaxProfiles.SingleOrDefaultAsync(row => row.UserId == customer.Id, cancellationToken));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < Attempts)
            {
                db.ClearTrackedChanges();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConcurrencyException();
            }
        }
    }
}

/// <summary>Fund-tax-statements R5, R7: the refusal of what is no IRD number. The message does not say what was sent (R6).</summary>
internal static class IrdNumberRules
{
    public const string Message = "IrdNumber is not a valid IRD number.";

    public static IRuleBuilderOptions<T, string?> MustBeAnIrdNumber<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(text => IrdNumber.TryParse(text) is not null).WithMessage(Message);
}
