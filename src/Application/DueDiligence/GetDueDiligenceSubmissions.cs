using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-decision R40, R41: <c>GET …/due-diligence/submissions</c>, newest number first.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetDueDiligenceSubmissionsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<DueDiligenceSubmissionDto>>;

/// <summary>Due-diligence-decision R40, R41: <c>GET …/due-diligence/submissions/{number}</c>, with its content.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetDueDiligenceSubmissionQuery(Guid CustomerId, int Number) : IRequest<DueDiligenceSubmissionItemDto>;

public class GetDueDiligenceSubmissionsQueryValidator : AbstractValidator<GetDueDiligenceSubmissionsQuery>
{
    public GetDueDiligenceSubmissionsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetDueDiligenceSubmissionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDueDiligenceSubmissionsQuery, PagedList<DueDiligenceSubmissionDto>>
{
    public async Task<PagedList<DueDiligenceSubmissionDto>> Handle(
        GetDueDiligenceSubmissionsQuery request,
        CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        var submissions = record?.Submissions ?? [];
        var page = submissions
            .OrderByDescending(submission => submission.Number)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();
        var view = await SubmissionView.CreateAsync(db, page, DueDiligenceReader.ReadsRating(currentUser), ScreeningReader.ReadsScreening(currentUser), cancellationToken);
        return new PagedList<DueDiligenceSubmissionDto>
        {
            Items = page.Select(view.Line).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = submissions.Count
        };
    }
}

public class GetDueDiligenceSubmissionQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDueDiligenceSubmissionQuery, DueDiligenceSubmissionItemDto>
{
    public async Task<DueDiligenceSubmissionItemDto> Handle(
        GetDueDiligenceSubmissionQuery request,
        CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        var submission = record?.Submissions.SingleOrDefault(row => row.Number == request.Number)
                         ?? throw new NotFoundException("Submission", request.Number);
        var view = await SubmissionView.CreateAsync(db, [submission], DueDiligenceReader.ReadsRating(currentUser), ScreeningReader.ReadsScreening(currentUser), cancellationToken);
        var restsOnIds = submission.RestsOn.Select(row => row.VerificationId).ToList();
        var restsOn = await db.IdentityVerifications.AsNoTracking()
            .Where(row => restsOnIds.Contains(row.Id))
            .OrderBy(row => row.RecordedAt).ThenBy(row => row.Id)
            .Select(row => row.PublicId)
            .ToListAsync(cancellationToken);
        // Due-diligence-review R37, R38: the reasons it answers that the caller may read.
        var answerIds = submission.Answers.Select(row => row.ReasonId).ToList();
        var kinds = ReviewReasonAccess.Readable(currentUser);
        var answers = await db.DueDiligenceReviewReasons.AsNoTracking()
            .Where(reason => answerIds.Contains(reason.Id) && kinds.Contains(reason.Kind))
            .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
            .Select(reason => reason.PublicId)
            .ToListAsync(cancellationToken);
        var line = view.Line(submission);
        var relationship = submission.Relationship;
        return new DueDiligenceSubmissionItemDto(
            line.Number,
            line.Status,
            line.SubmittedBy,
            line.SubmittedAt,
            line.Returned,
            line.Decision,
            line.Discarded,
            record!.Parties
                .Select(party => new DueDiligenceSubmissionPartyDto(
                    party.PublicId,
                    party.Kind.ToString(),
                    party.Role.ToString(),
                    DueDiligenceReader.Person(submission.ParticularsOf(party))))
                .ToList(),
            DueDiligenceReader.Relationship(relationship),
            restsOn)
        {
            Level = line.Level,
            Enhanced = DueDiligenceReader.Enhanced(submission.Enhanced),
            Answers = answers
        };
    }
}
