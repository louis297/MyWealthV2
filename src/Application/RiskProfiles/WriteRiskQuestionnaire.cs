using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>
/// Risk-profiles R1, R7 to R10, R12: <c>PUT /tenants/{tenantId}/risk-questionnaire</c>, the whole document. It becomes a new
/// version and is the current one at once. A field the spec does not name is refused.
/// </summary>
[Authorize(Policy = Policies.TenantsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WriteRiskQuestionnaireCommand : IRequest
{
    // Not public, so that a body that names it is refused.
    internal Guid TenantId { get; private set; }

    public string? Name { get; init; }

    public List<RiskProfileBody?>? Profiles { get; init; }

    public List<RiskQuestionBody?>? Questions { get; init; }

    /// <summary>R12: the number of the current version as the caller read it.</summary>
    public int? Replaces { get; init; }

    /// <summary>Takes the Tenant from the route.</summary>
    public WriteRiskQuestionnaireCommand For(Guid tenantId)
    {
        TenantId = tenantId;
        return this;
    }

    public override string ToString() => $"{nameof(WriteRiskQuestionnaireCommand)} {{ TenantId = {TenantId}, Replaces = {Replaces} }}";

    internal RiskQuestionnaireContent Content() => new(
        Name,
        (Profiles ?? []).Select(row => new RiskProfileEntry(row?.Name, row?.Description, row?.ScoreFrom)).ToList(),
        (Questions ?? [])
            .Select(row => new RiskQuestionEntry(
                row?.Kind switch
                {
                    nameof(RiskQuestionKind.Tolerance) => RiskQuestionKind.Tolerance,
                    nameof(RiskQuestionKind.Capacity) => RiskQuestionKind.Capacity,
                    _ => null
                },
                row?.Text,
                (row?.Answers ?? []).Select(answer => new RiskAnswerEntry(answer?.Text, answer?.Score, answer?.Ceiling)).ToList()))
            .ToList());
}

/// <summary>Risk-profiles R9: a risk profile as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RiskProfileBody
{
    public string? Name { get; init; }

    public string? Description { get; init; }

    public int? ScoreFrom { get; init; }
}

/// <summary>Risk-profiles R10: a question as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RiskQuestionBody
{
    public string? Kind { get; init; }

    public string? Text { get; init; }

    public List<RiskAnswerBody?>? Answers { get; init; }
}

/// <summary>Risk-profiles R10: an answer of a question as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RiskAnswerBody
{
    public string? Text { get; init; }

    public int? Score { get; init; }

    public string? Ceiling { get; init; }
}

public class WriteRiskQuestionnaireCommandValidator : AbstractValidator<WriteRiskQuestionnaireCommand>
{
    public const string ReplacesMessage = "Replaces is required; send the number of the current version.";

    public WriteRiskQuestionnaireCommandValidator()
    {
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in command.Content().Refusals())
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }

            if (command.Replaces is null)
            {
                context.AddFailure(nameof(command.Replaces), ReplacesMessage);
            }
        });
    }
}

public class WriteRiskQuestionnaireCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<WriteRiskQuestionnaireCommand>
{
    public async Task Handle(WriteRiskQuestionnaireCommand request, CancellationToken cancellationToken)
    {
        var tenant = await RiskQuestionnaireReader.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();

            // R12, R13: the lock lets two writes, and a write and an assessment, run one after the other.
            await db.LockTenantAsync(tenant.Id, token);
            var current = await RiskQuestionnaireReader.CurrentForWriteAsync(db, tenant.Id, token);
            if (current.Number != request.Replaces)
            {
                throw new ConcurrencyException();
            }

            db.RiskQuestionnaireVersions.Add(RiskQuestionnaireVersion.Write(tenant.Id, current.Number + 1, request.Content()));
            try
            {
                await db.SaveChangesAsync(token);
            }
            catch (Common.Exceptions.ValidationException)
            {
                // Under the lock the number is free, so the key that refused is the name of a profile: the database finds
                // some names equal that differ in more than case.
                throw new Common.Exceptions.ValidationException(
                    [new ValidationFailure(nameof(request.Profiles), RiskQuestionnaireContent.ProfilesMessage)]);
            }
        }, cancellationToken);
    }
}
