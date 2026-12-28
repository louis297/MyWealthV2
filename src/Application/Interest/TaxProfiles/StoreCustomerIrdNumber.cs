using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Interest.TaxProfiles;

/// <summary>Fund-tax-statements R5: <c>PUT /users/customers/{customerId}/tax-profile/ird-number</c>.</summary>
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
}

public class StoreCustomerIrdNumberCommandValidator : AbstractValidator<StoreCustomerIrdNumberCommand>;
