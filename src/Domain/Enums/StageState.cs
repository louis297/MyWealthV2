namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-disclosure R27: whether lines name every part of a stage at a version that counts. An advice record that is
/// given keeps that of its first stage (R34). It does not say that the disclosure meets the law (R41).</summary>
public enum StageState
{
    Complete = 0,
    Incomplete = 1
}
