using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R27 to R30: the assessments of a Customer, and which one is current. Nothing stores that: it is
/// worked out at each read.</summary>
internal static class RiskProfileReader
{
    /// <summary>R29: every assessment of <paramref name="customer"/>, the latest stated day first and then the last recorded. The
    /// current one is the first that is not withdrawn (R27).</summary>
    public static async Task<IReadOnlyList<RiskProfileAssessmentLineDto>> LinesAsync(
        IApplicationDbContext db, User customer, CancellationToken cancellationToken)
    {
        var rows = await Of(db, customer).AsNoTracking()
            .OrderByDescending(row => row.StatedOn).ThenByDescending(row => row.RecordedAt).ThenByDescending(row => row.Id)
            .Select(row => new
            {
                row.PublicId,
                row.StatedOn,
                Version = row.Version.Number,
                Profile = row.Profile.Name,
                ProfilePosition = row.Profile.Position,
                WorkedOutPosition = row.WorkedOutProfile.Position,
                row.RecordedAt,
                Withdrawn = row.WithdrawnAt != null
            })
            .ToListAsync(cancellationToken);
        var current = rows.Find(row => !row.Withdrawn)?.PublicId;
        return rows
            .Select(row => new RiskProfileAssessmentLineDto(
                row.PublicId,
                row.StatedOn,
                row.Version,
                row.Profile,
                RiskProfileAssessment.DepartureOf(row.ProfilePosition, row.WorkedOutPosition).ToString(),
                row.RecordedAt,
                row.Withdrawn,
                row.PublicId == current))
            .ToList();
    }

    /// <summary>R30: the assessment of <paramref name="customer"/> that <paramref name="line"/> names, whole.</summary>
    public static async Task<RiskProfileAssessmentDto> ItemAsync(
        IApplicationDbContext db, User customer, RiskProfileAssessmentLineDto line, CancellationToken cancellationToken)
    {
        // The version first: the assessment and its answers then find its rows, which are tracked.
        var version = (await RiskQuestionnaireReader.VersionAsync(
            db, customer.TenantId!.Value, line.QuestionnaireVersion, cancellationToken))!;
        var assessment = await Of(db, customer)
            .Include(row => row.Answers)
            .SingleAsync(row => row.PublicId == line.Id, cancellationToken);
        var current = await RiskQuestionnaireReader.CurrentAsync(db, customer.TenantId!.Value, cancellationToken);
        var people = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => user.Id == assessment.RecordedByUserId || user.Id == assessment.WithdrawnByUserId)
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);
        return new RiskProfileAssessmentDto(
            assessment.PublicId,
            assessment.StatedOn,
            version.Number,
            version.Name,
            assessment.AnswersInOrder()
                .Select(row => new RiskProfileAssessmentAnswerDto(
                    row.Question.Number,
                    row.Question.Kind.ToString(),
                    row.Question.Text,
                    row.Answer.Number,
                    row.Answer.Text,
                    row.Answer.Score,
                    row.Answer.Ceiling?.Name))
                .ToList(),
            assessment.Score,
            assessment.ScoreProfile.Name,
            assessment.Ceiling?.Name,
            assessment.CeilingFrom(),
            assessment.WorkedOutProfile.Name,
            assessment.Profile.Name,
            assessment.Profile.Description,
            assessment.Reason,
            assessment.Note,
            assessment.Departure().ToString(),
            assessment.AboveCeiling(),
            current.ProfileNamed(assessment.Profile.Name) is not null,
            line.Current,
            people.GetValueOrDefault(assessment.RecordedByUserId),
            assessment.RecordedAt,
            assessment is { WithdrawnByUserId: { } by, WithdrawnAt: { } at, WithdrawalNote: { } note }
                ? new RiskProfileWithdrawalDto(people.GetValueOrDefault(by), at, note)
                : null);
    }

    /// <summary>The rows of one Customer of one Tenant.</summary>
    public static IQueryable<RiskProfileAssessment> Of(IApplicationDbContext db, User customer) =>
        db.RiskProfileAssessments.Where(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId);
}
