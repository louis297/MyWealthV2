using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure R1, R13, R14: <c>PUT /users/advisers/{id}/adviser-statement</c>, what the firm states about an Adviser. It
/// becomes a new version. A field the spec does not name is refused. A class, not a record, with a <see cref="ToString"/> that
/// names the Adviser only, so the request log does not print the reliability events (R40).
/// </summary>
[Authorize(Policy = Policies.AdvisersManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WriteAdviserStatementCommand : IRequest
{
    // Not public, so that a body that names it is refused.
    internal Guid AdviserId { get; private set; }

    /// <summary>R14: the number of the current version as the caller read it, 0 while none was written.</summary>
    public int? Replaces { get; init; }

    public bool? FinancialAdviser { get; init; }

    public string? Reliability { get; init; }

    /// <summary>R14: whether this version changes the statement materially, as the person who writes it says.</summary>
    public bool? Material { get; init; }

    /// <summary>Takes the Adviser from the route.</summary>
    public WriteAdviserStatementCommand For(Guid adviserId)
    {
        AdviserId = adviserId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(WriteAdviserStatementCommand)} {{ AdviserId = {AdviserId}, Replaces = {Replaces} }}";

    internal AdviserStatementContent Content() => new(FinancialAdviser, Reliability, Material);
}

public class WriteAdviserStatementCommandValidator : AbstractValidator<WriteAdviserStatementCommand>
{
    public WriteAdviserStatementCommandValidator()
    {
        // Every message names the field and the rule, never the value sent (R40).
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in command.Content().Refusals())
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }

            if (command.Replaces is null)
            {
                context.AddFailure(nameof(command.Replaces), WriteDisclosureStatementCommandValidator.ReplacesMessage);
            }
        });
    }
}

public class WriteAdviserStatementCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WriteAdviserStatementCommand>
{
    public async Task Handle(WriteAdviserStatementCommand request, CancellationToken cancellationToken)
    {
        var adviser = await AdviserStatementReader.AdviserAsync(db, currentUser, request.AdviserId, cancellationToken);
        var by = new AdvicePerson(currentUser.Person!.Id, currentUser.Person.Name);
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();

            // R14: the lock lets two writes run one after the other.
            await db.LockTenantAsync(adviser.TenantId!.Value, token);
            var current = (await DisclosureReader.AdviserVersionsAsync(db, adviser, token)).LastOrDefault();
            if ((current?.Number ?? 0) != request.Replaces)
            {
                throw new ConcurrencyException();
            }

            db.AdviserStatementVersions.Add(
                AdviserStatementVersion.Write(adviser, request.Content(), current, by, time.GetUtcNow()));
            await db.SaveChangesAsync(token);
        }, cancellationToken);
    }
}
