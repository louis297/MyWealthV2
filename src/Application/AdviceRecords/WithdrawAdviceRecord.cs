using System.Text.Json.Serialization;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R19, R35: <c>POST …/advice-records/{adviceRecordId}/withdraw</c>, for a record that was given by
/// mistake. It keeps everything it holds, and a withdrawal is not taken back. A record that a later one replaces is not
/// withdrawn: the one it replaced would be in force beside the later one.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawAdviceRecordCommand : AdviceRecordCommand
{
    public string? Note { get; init; }
}

public class WithdrawAdviceRecordCommandValidator : AdviceRecordCommandValidator<WithdrawAdviceRecordCommand>
{
    public WithdrawAdviceRecordCommandValidator()
    {
        RuleFor(command => command.Note)
            .Must(note => AdviceRecordContent.Normalise(note) is { Length: <= AdviceRecord.WithdrawalNoteMaxLength })
            .WithMessage(AdviceRecord.WithdrawalNoteMessage);
    }
}

public class WithdrawAdviceRecordCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WithdrawAdviceRecordCommand>
{
    private const string ReplacedMessage = "A later advice record replaces this one. Withdraw that one first.";

    public Task Handle(WithdrawAdviceRecordCommand request, CancellationToken cancellationToken) =>
        db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();

            // The lock of the give (R25): no give replaces the record between the check and the save.
            await db.LockTenantAsync(currentUser.TenantId!.Value, token);
            var (_, record) = await AdviceRecordWrites.LoadAsync(db, currentUser, request, token);
            AdviceRecordWrites.ThrowIfAny(record.StatusRefusal(AdviceRecordStatus.Given, "withdrawn"));
            if (await db.AdviceRecords.AnyAsync(
                    later => later.ReplacesAdviceRecordId == record.Id && later.Status == AdviceRecordStatus.Given, token))
            {
                AdviceRecordWrites.ThrowIfAny(new AdviceRefusal(nameof(AdviceRecord.Status), ReplacedMessage));
            }

            var by = currentUser.Person!;
            var at = time.GetUtcNow();
            record.Withdraw(new AdvicePerson(by.Id, by.Name), at, request.Note);
            await AdviceReviewClosings.RecordEndedAsync(db, record, AdviceReviewCaller.Of(currentUser), at, token);
            await AdviceRecordWrites.SaveAsync(db, token);
        }, cancellationToken);
}
