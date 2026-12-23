using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.AdviceDocuments;

/// <summary>Advice-document R6, R9, R10: whether an advice record gets a document now.</summary>
public class AdviceDocumentRuleTests
{
    [Test]
    public void AGivenRecord_WithNoDocument_OrWithOneThatFailed_GetsOne()
    {
        AdviceDocumentRule.Refusal(AdviceRecordStatus.Given, null).ShouldBeNull();
        AdviceDocumentRule.Refusal(AdviceRecordStatus.Given, "Failed").ShouldBeNull();
    }

    [TestCase("Queued")]
    [TestCase("Running")]
    [TestCase("Succeeded")]
    public void AGivenRecord_WhoseDocumentExistsOrIsBeingMade_GetsNoSecondOne(string status) =>
        AdviceDocumentRule.Refusal(AdviceRecordStatus.Given, status)
            .ShouldBe("The document of this advice record exists or is being made.");

    [TestCase(AdviceRecordStatus.InPreparation, "The advice record is not given.")]
    [TestCase(AdviceRecordStatus.Withdrawn, "The advice record was withdrawn.")]
    public void ARecordThatIsNotGiven_GetsNone_WhateverItHas(AdviceRecordStatus status, string message)
    {
        AdviceDocumentRule.Refusal(status, null).ShouldBe(message);
        AdviceDocumentRule.Refusal(status, "Failed").ShouldBe(message);
        AdviceDocumentRule.Refusal(status, "Succeeded").ShouldBe(message);
    }
}
