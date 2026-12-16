using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.Entities;

public class User : BaseAuditableEntity
{
    private User()
    {
    }

    public UserStatus Status { get; private set; }

    public bool IsActive
    {
        get => Status == UserStatus.Active;
        private set { }
    }

    public UserRole Role { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string IdentityUserId { get; private set; } = string.Empty;

    public int? TenantId { get; private set; }

    public int? AdviserId { get; private set; }

    public Guid PublicId { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public static User Create(
        UserRole role,
        string name,
        string email,
        string identityUserId,
        int? tenantId = null,
        int? adviserId = null,
        bool withPassword = true,
        Guid? publicId = null)
    {
        if (string.IsNullOrWhiteSpace(identityUserId))
        {
            throw new DomainException("IdentityUserId is required.");
        }

        EnsureRoleShape(role, tenantId, adviserId);

        var user = new User
        {
            Role = role,
            Name = name,
            Email = email,
            IdentityUserId = identityUserId,
            TenantId = tenantId,
            AdviserId = adviserId,
            PublicId = publicId ?? Guid.NewGuid(),
            Status = withPassword ? UserStatus.Active : UserStatus.PendingActivation
        };

        user.AddDomainEvent(new UserCreated(user));

        if (user.Status == UserStatus.Active)
        {
            user.AddDomainEvent(new UserActivated(user));
        }

        return user;
    }

    public void ReassignAdviser(int newAdviserId)
    {
        if (Role != UserRole.Customer)
        {
            throw new DomainException("Only a Customer can be reassigned with ReassignAdviser.");
        }

        if (newAdviserId == 0)
        {
            throw new DomainException("AdviserId is required.");
        }

        if (AdviserId == newAdviserId)
        {
            return;
        }

        var previousAdviserId = AdviserId!.Value;
        AdviserId = newAdviserId;
        AddDomainEvent(new CustomerAdviserReassigned(Id, TenantId!.Value, previousAdviserId, newAdviserId));
    }

    public void DisableAdviser(bool hasNonDisabledAssignedCustomers)
    {
        if (Role != UserRole.Adviser)
        {
            throw new DomainException("Only an Adviser can be disabled with DisableAdviser.");
        }

        if (hasNonDisabledAssignedCustomers)
        {
            throw new DomainException(
                "Reassign or disable assigned customers before disabling this adviser.");
        }

        Disable();
    }

    /// <summary>Compliance-role R7: disables a ComplianceOfficer, unless it is the last Active one of a Tenant that
    /// reserves compliance.</summary>
    public void DisableComplianceOfficer(bool lastActiveWhileReserved)
    {
        if (Role != UserRole.ComplianceOfficer)
        {
            throw new DomainException("Only a ComplianceOfficer can be disabled with DisableComplianceOfficer.");
        }

        if (lastActiveWhileReserved)
        {
            throw new DomainException(LastOfficerMessage);
        }

        Disable();
    }

    /// <summary>Compliance-role R7: the sentence of the refusal.</summary>
    public const string LastOfficerMessage =
        "Turn off reserved compliance for the tenant, or add another compliance officer, before disabling this one.";

    public void Disable()
    {
        if (Status is not (UserStatus.Active or UserStatus.PendingActivation))
        {
            throw new DomainException("Only Active or PendingActivation users can be disabled.");
        }

        Status = UserStatus.Disabled;
        AddDomainEvent(new UserDisabled(this));
    }

    public void Enable()
    {
        if (Status != UserStatus.Disabled)
        {
            throw new DomainException("Only Disabled users can be enabled.");
        }

        Status = UserStatus.Active;
        AddDomainEvent(new UserActivated(this));
    }

    public void ChangeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Name is required.");
        }

        Name = name;
    }

    public void RecordPasswordChanged()
    {
        AddDomainEvent(new UserPasswordChanged(this));
    }

    public void Activate()
    {
        if (Status != UserStatus.PendingActivation)
        {
            throw new DomainException("Only PendingActivation users can be activated.");
        }

        Status = UserStatus.Active;
        AddDomainEvent(new UserActivated(this));
    }

    private static void EnsureRoleShape(UserRole role, int? tenantId, int? adviserId)
    {
        var valid = role switch
        {
            UserRole.SystemAdmin or UserRole.SimulatorOperator => tenantId is null && adviserId is null,
            UserRole.TenantAdmin or UserRole.Adviser or UserRole.ComplianceOfficer => tenantId is not null && adviserId is null,
            UserRole.Customer => tenantId is not null && adviserId is not null,
            _ => false
        };

        if (!valid)
        {
            throw new DomainException($"Role {role} does not match TenantId/AdviserId shape.");
        }
    }
}
