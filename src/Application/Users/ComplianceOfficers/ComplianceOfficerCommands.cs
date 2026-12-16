using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Users.ComplianceOfficers;

// Compliance-role R5, R29: the commands are classes, so a log line prints their type and no value.

[Authorize(Policy = Policies.ComplianceOfficersManage)]
public class CreateComplianceOfficerCommand : IRequest<Guid>
{
    public Guid TenantId { get; init; }

    public required string Name { get; init; }

    public required string Email { get; init; }

    public required string Password { get; init; }

    public bool? IsActive { get; init; }
}

public class CreateComplianceOfficerCommandValidator : AbstractValidator<CreateComplianceOfficerCommand>
{
    public CreateComplianceOfficerCommandValidator()
    {
        RuleFor(command => command.TenantId).NotEmpty();
        RuleFor(command => command.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length is >= 1 and <= 200)
            .WithMessage("Name must be 1 to 200 characters.");
        RuleFor(command => command.Email)
            .Must(email => !string.IsNullOrWhiteSpace(email))
            .WithMessage("Email is required.")
            .EmailAddress()
            .WithMessage("Email must look like an email.");
        RuleFor(command => command.Password).NotEmpty().MinimumLength(8)
            .WithMessage("Password must be at least 8 characters.");
        RuleFor(command => command.IsActive)
            .Must(isActive => isActive is null)
            .WithMessage("IsActive cannot be set.");
    }
}

public class CreateComplianceOfficerCommandHandler(IApplicationDbContext db, IIdentityService identityService)
    : IRequestHandler<CreateComplianceOfficerCommand, Guid>
{
    public async Task<Guid> Handle(CreateComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var email = request.Email.Trim();

        var tenant = await db.Tenants.SingleOrDefaultAsync(
                         row => row.PublicId == request.TenantId, cancellationToken)
                     ?? throw new NotFoundException("Tenant", request.TenantId);

        if (!tenant.IsActive)
        {
            throw new TargetDisabledException(
                "tenant",
                tenant.PublicId,
                "Tenant is disabled",
                "Cannot create a compliance officer while the tenant is disabled. Enable the tenant first.");
        }

        if (await db.Users.AnyAsync(
                person => person.TenantId == tenant.Id && person.Email == email, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(CreateComplianceOfficerCommand.Email),
                    "Email must be unique inside the tenant.")
            ]);
        }

        var publicId = Guid.NewGuid();
        await db.ExecuteInTransactionAsync(async token =>
        {
            var (result, identityUserId) = await identityService.CreateLoginAsync(
                publicId.ToString(), email, request.Password, tenant.Id);
            if (!result.Succeeded)
            {
                throw new ValidationException(
                    result.Errors.Select(error =>
                        new ValidationFailure(nameof(CreateComplianceOfficerCommand.Password), error)));
            }

            db.Users.Add(User.Create(
                UserRole.ComplianceOfficer,
                name,
                email,
                identityUserId,
                tenant.Id,
                withPassword: true,
                publicId: publicId));
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return publicId;
    }
}

[Authorize(Policy = Policies.ComplianceOfficersManage)]
public class UpdateComplianceOfficerCommand : IRequest
{
    public Guid Id { get; set; }

    public string? Name { get; init; }

    public string? RowVersion { get; init; }

    public string? Email { get; init; }

    public Guid? TenantId { get; init; }

    public string? Role { get; init; }

    public string? Password { get; init; }

    public bool? IsActive { get; init; }
}

public class UpdateComplianceOfficerCommandValidator : AbstractValidator<UpdateComplianceOfficerCommand>
{
    public UpdateComplianceOfficerCommandValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length is >= 1 and <= 200)
            .WithMessage("Name must be 1 to 200 characters.");
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.Email).Must(email => email is null).WithMessage("Email cannot be changed.");
        RuleFor(command => command.TenantId).Must(tenantId => tenantId is null).WithMessage("TenantId cannot be changed.");
        RuleFor(command => command.Role).Must(role => role is null).WithMessage("Role cannot be changed.");
        RuleFor(command => command.Password).Must(password => password is null).WithMessage("Password cannot be changed.");
        RuleFor(command => command.IsActive).Must(isActive => isActive is null).WithMessage("IsActive cannot be changed.");
    }
}

public class UpdateComplianceOfficerCommandHandler(IApplicationDbContext db)
    : IRequestHandler<UpdateComplianceOfficerCommand>
{
    public async Task Handle(UpdateComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        var person = await ComplianceOfficerRows.LoadAsync(db, request.Id, request.RowVersion, cancellationToken);
        person.ChangeName(request.Name!.Trim());
        await db.SaveChangesAsync(cancellationToken);
    }
}

[Authorize(Policy = Policies.ComplianceOfficersManage)]
public class DisableComplianceOfficerCommand : IRequest
{
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class DisableComplianceOfficerCommandValidator : AbstractValidator<DisableComplianceOfficerCommand>
{
    public DisableComplianceOfficerCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
    }
}

public class DisableComplianceOfficerCommandHandler(IApplicationDbContext db)
    : IRequestHandler<DisableComplianceOfficerCommand>
{
    public async Task Handle(DisableComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        var person = await ComplianceOfficerRows.LoadAsync(db, request.Id, request.RowVersion, cancellationToken);
        if (person.Status == UserStatus.Disabled)
        {
            return;
        }

        // R7: the last Active officer of a Tenant that reserves compliance stays.
        var reserved = await db.Tenants.AsNoTracking()
            .Where(row => row.Id == person.TenantId)
            .Select(row => row.ComplianceReserved)
            .SingleAsync(cancellationToken);
        var lastActiveWhileReserved = reserved
            && !await db.Users.AnyAsync(
                row => row.TenantId == person.TenantId
                       && row.Role == UserRole.ComplianceOfficer
                       && row.Status == UserStatus.Active
                       && row.Id != person.Id,
                cancellationToken);

        try
        {
            person.DisableComplianceOfficer(lastActiveWhileReserved);
        }
        catch (Domain.Exceptions.DomainException)
        {
            throw new ValidationException([new ValidationFailure(string.Empty, User.LastOfficerMessage)]);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

[Authorize(Policy = Policies.ComplianceOfficersManage)]
public class EnableComplianceOfficerCommand : IRequest
{
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class EnableComplianceOfficerCommandValidator : AbstractValidator<EnableComplianceOfficerCommand>
{
    public EnableComplianceOfficerCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
    }
}

public class EnableComplianceOfficerCommandHandler(IApplicationDbContext db)
    : IRequestHandler<EnableComplianceOfficerCommand>
{
    public async Task Handle(EnableComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        var person = await ComplianceOfficerRows.LoadAsync(db, request.Id, request.RowVersion, cancellationToken);
        if (person.Status == UserStatus.Active)
        {
            return;
        }

        person.Enable();
        await db.SaveChangesAsync(cancellationToken);
    }
}

internal static class ComplianceOfficerRows
{
    /// <summary>The officer with <paramref name="id"/>, tracked; 404 for another role, 409 for a stale row version.</summary>
    public static async Task<User> LoadAsync(
        IApplicationDbContext db, Guid id, string? rowVersion, CancellationToken cancellationToken)
    {
        var person = await db.Users.SingleOrDefaultAsync(
                         row => row.PublicId == id && row.Role == UserRole.ComplianceOfficer, cancellationToken)
                     ?? throw new NotFoundException("ComplianceOfficer", id);

        var expected = Convert.ToBase64String(person.RowVersion ?? []);
        if (!string.Equals(expected, rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        return person;
    }
}
