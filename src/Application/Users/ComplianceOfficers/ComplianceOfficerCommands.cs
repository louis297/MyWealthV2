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

public class CreateComplianceOfficerCommandHandler
    : IRequestHandler<CreateComplianceOfficerCommand, Guid>
{
    public Task<Guid> Handle(CreateComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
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

public class UpdateComplianceOfficerCommandHandler
    : IRequestHandler<UpdateComplianceOfficerCommand>
{
    public Task Handle(UpdateComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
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

public class DisableComplianceOfficerCommandHandler
    : IRequestHandler<DisableComplianceOfficerCommand>
{
    public Task Handle(DisableComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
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

public class EnableComplianceOfficerCommandHandler
    : IRequestHandler<EnableComplianceOfficerCommand>
{
    public Task Handle(EnableComplianceOfficerCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}

