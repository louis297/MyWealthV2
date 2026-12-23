using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using System.Text.Json.Serialization;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R19, R35: <c>POST …/advice-records/{adviceRecordId}/withdraw</c>, for a record that was given by
/// mistake. It keeps everything it holds, and a withdrawal is not taken back.</summary>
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
    public async Task Handle(WithdrawAdviceRecordCommand request, CancellationToken cancellationToken)
    {
        var (_, record) = await AdviceRecordWrites.LoadAsync(db, currentUser, request, cancellationToken);
        AdviceRecordWrites.ThrowIfAny(record.StatusRefusal(Domain.Enums.AdviceRecordStatus.Given, "withdrawn"));

        var by = currentUser.Person!;
        var at = time.GetUtcNow();
        record.Withdraw(new AdvicePerson(by.Id, by.Name), at, request.Note);
        await AdviceReviewClosings.RecordEndedAsync(db, record, AdviceReviewCaller.Of(currentUser), at, cancellationToken);
        await AdviceRecordWrites.SaveAsync(db, cancellationToken);
    }
}
