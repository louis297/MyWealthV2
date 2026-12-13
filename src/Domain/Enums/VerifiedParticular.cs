namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-evidence R23: what a verification verifies, in the order a read lists them. <c>Address</c>
/// is a reserved name, accepted by no write (KY5), so it has no value here.</summary>
public enum VerifiedParticular
{
    Name = 0,
    DateOfBirth = 1
}
