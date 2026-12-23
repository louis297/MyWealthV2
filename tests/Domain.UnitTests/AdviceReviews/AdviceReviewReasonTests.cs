using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdviceReviews;

/// <summary>Advice-review R5, R7, R11 to R20, R26 to R29: a reason, its kind, its fact key and its detail, what it is about,
/// and how it is closed.</summary>
public class AdviceReviewReasonTests
{
    private const int Tenant = 1;
    private const int Customer = 10;

    private static readonly DateTimeOffset At = new(2027, 3, 10, 16, 30, 5, TimeSpan.Zero);
    private static readonly AdvicePerson Adviser = new(5, "Alex Adviser");

    [Test]
    public void AReasonOfAPerson_IsAboutTheCustomer_WithThePersonAndTheTrimmedNote_AndNoKey()
    {
        var reason = AdviceReviewReason.RaiseByPerson(Tenant, Customer, Adviser, "  They sold their house. ", At);

        (reason.TenantId, reason.CustomerId, reason.Kind, reason.Status)
            .ShouldBe((Tenant, Customer, AdviceReviewReasonKind.RaisedByPerson, AdviceReviewReasonStatus.Open));
        (reason.RaisedByUserId, reason.RaisedByName, reason.Note, reason.RaisedAt)
            .ShouldBe((5, "Alex Adviser", "They sold their house.", At));
        (reason.FactKey, reason.DetailJson, reason.AdviceRecordId, reason.AssignmentId).ShouldBe((null, null, null, null));
        reason.PublicId.ShouldNotBe(Guid.Empty);
        reason.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void AReasonOfAPerson_NeedsANoteOf1To1000Characters()
    {
        foreach (var note in new[] { null, "", " \n ", new string('n', 1001) })
        {
            Should.Throw<DomainException>(() => AdviceReviewReason.RaiseByPerson(Tenant, Customer, Adviser, note, At))
                .Message.ShouldBe("Note is required and must be at most 1000 characters.");
        }

        AdviceReviewReason.RaiseByPerson(Tenant, Customer, Adviser, new string('n', 1000), At).Note!.Length.ShouldBe(1000);
    }
}
