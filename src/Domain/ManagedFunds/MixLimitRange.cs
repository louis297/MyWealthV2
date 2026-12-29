namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>How far the share of one asset category may be from its target (docs/features/fund-limits.md R5): two whole percentages, with
/// the target between them.</summary>
public sealed record MixLimitRange(int Min, int Max);

/// <summary>One row of a target investment mix as a person states it (docs/features/fund-limits.md R5): the range has both ends or
/// neither.</summary>
public sealed record TargetMixRowInput(AssetCategory Category, decimal Percent, decimal? Min = null, decimal? Max = null);
