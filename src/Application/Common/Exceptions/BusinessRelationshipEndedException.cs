namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The Customer has an end of the business relationship in force, so no account is opened or reopened for them
/// (api-design §4.2 <c>business_relationship_ended</c>; due-diligence-file-and-register R7).</summary>
public sealed class BusinessRelationshipEndedException()
    : ProblemException(
        ProblemKind.Rule,
        "business_relationship_ended",
        "The business relationship has ended",
        "An account can be opened once the end of the business relationship is withdrawn.");
