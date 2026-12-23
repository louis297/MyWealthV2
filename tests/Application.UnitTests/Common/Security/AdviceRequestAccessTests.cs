using System.Reflection;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Portfolios.Commands.LinkAssignmentAdvice;
using MyWealthV2.Application.Portfolios.Queries.GetAccountPortfolioAssignments;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Common.Security;

/// <summary>Advice-records R2: the requests of the fact find and of the risk profile take the two permissions of advice, and
/// no role gains or loses one of them by it.</summary>
public class AdviceRequestAccessTests
{
    private static readonly UserRole[] Writers = [UserRole.TenantAdmin, UserRole.Adviser];
    private static readonly UserRole[] Readers = [.. Writers, UserRole.ComplianceOfficer];

    private static readonly TestCaseData[] Requests =
    [
        Case(typeof(GetCustomerFactFindQuery), [Policies.AdviceRead], Readers),
        Case(typeof(GetCustomerFactFindVersionQuery), [Policies.AdviceRead], Readers),
        Case(typeof(SaveCustomerFactFindCommand), [Policies.AdviceManage], Writers),
        Case(typeof(OpenAdviceRecordCommand), [Policies.AdviceManage], Writers),
        Case(typeof(SaveAdviceRecordCommand), [Policies.AdviceManage], Writers),
        Case(typeof(DiscardAdviceRecordCommand), [Policies.AdviceManage], Writers),
        Case(typeof(GiveAdviceRecordCommand), [Policies.AdviceManage], Writers),
        Case(typeof(WithdrawAdviceRecordCommand), [Policies.AdviceManage], Writers),
        Case(typeof(RecordAdviceDecisionCommand), [Policies.AdviceManage], Writers),
        Case(typeof(GetCustomerAdviceRecordQuery), [Policies.AdviceRead], Readers),
        Case(typeof(GetCustomerAdviceRecordsQuery), [Policies.AdviceRead], Readers),
        Case(typeof(GetAdviceRecordsQuery), [Policies.AdviceRead], Readers),
        Case(typeof(LinkAssignmentAdviceCommand), [Policies.AdviceManage], Writers),
        Case(typeof(GetAccountPortfolioAssignmentsQuery), [Policies.PortfoliosRead, Policies.AdviceRead], [UserRole.SystemAdmin, .. Readers]),
        Case(typeof(GetCustomerRiskProfileQuery), [Policies.AdviceRead], Readers),
        Case(typeof(GetCustomerRiskProfileAssessmentQuery), [Policies.AdviceRead], Readers),
        Case(typeof(RecordRiskProfileAssessmentCommand), [Policies.AdviceManage], Writers),
        Case(typeof(WithdrawRiskProfileAssessmentCommand), [Policies.AdviceManage], Writers),
        Case(typeof(GetRiskQuestionnaireQuery), [Policies.TenantsManage, Policies.AdviceRead], [UserRole.SystemAdmin, .. Readers]),
        Case(typeof(PreviewRiskOutcomeQuery), [Policies.TenantsManage, Policies.AdviceManage], [UserRole.SystemAdmin, .. Writers]),
        Case(typeof(WriteRiskQuestionnaireCommand), [Policies.TenantsManage], [UserRole.SystemAdmin]),
        Case(typeof(GetProjectionAssumptionsQuery), [Policies.TenantsManage, Policies.AdviceRead], [UserRole.SystemAdmin, .. Readers]),
        Case(typeof(WriteProjectionAssumptionsCommand), [Policies.TenantsManage], [UserRole.SystemAdmin]),
        Case(typeof(PreviewGoalProjectionQuery), [Policies.AdviceManage], Writers),
        Case(typeof(GetAdviceReviewQuery), [Policies.AdviceRead], Readers),
        Case(typeof(GetCustomerAdviceReviewReasonsQuery), [Policies.AdviceRead], Readers),
        Case(typeof(GetAdviceReviewReasonsQuery), [Policies.AdviceRead], Readers),
        Case(typeof(RaiseAdviceReviewReasonCommand), [Policies.AdviceManage], Writers),
        Case(typeof(CheckAdviceReviewCommand), [Policies.AdviceManage], Writers),
        Case(typeof(DecideNoNewAdviceCommand), [Policies.AdviceManage], Writers),
        Case(typeof(GetNoNewAdviceDecisionsQuery), [Policies.AdviceRead], Readers)
    ];

    [TestCaseSource(nameof(Requests))]
    public void ARequest_TakesTheNamesOfAdvice_AndTheSameRolesAsBefore(Type request, string[] policies, UserRole[] roles)
    {
        var named = request.GetCustomAttributes<AuthorizeAttribute>().Single().Policy.Split(',');

        named.ShouldBe(policies, ignoreOrder: true);
        foreach (var reserved in new[] { false, true })
        {
            Enum.GetValues<UserRole>()
                .Where(role => named.Any(policy => RolePermissions.Has(role, policy, reserved)))
                .ShouldBe(roles, ignoreOrder: true);
        }
    }

    private static TestCaseData Case(Type request, string[] policies, UserRole[] roles) =>
        new TestCaseData(request, policies, roles).SetArgDisplayNames(request.Name);
}
