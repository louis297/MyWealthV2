namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: what both staff lists take. Each filter is one name, or null for all.</summary>
public interface IAdviceRecordListQuery
{
    string? Status { get; }

    /// <summary>An outcome, or <c>None</c> for the records with no decision.</summary>
    string? Decision { get; }

    string? ProfileMatch { get; }

    int Page { get; }

    int PageSize { get; }
}

public abstract class AdviceRecordListQueryValidator<T> : AbstractValidator<T>
    where T : IAdviceRecordListQuery
{
    protected AdviceRecordListQueryValidator()
    {
    }
}
