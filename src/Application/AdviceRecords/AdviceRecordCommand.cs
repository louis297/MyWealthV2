using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>
/// Advice-records R19: a write on a stored record, with the row version the read returned. Classes, not records, with a
/// <see cref="ToString"/> that names the Customer and the record only, so the request log prints none of their texts (R46).
/// </summary>
public abstract class AdviceRecordCommand : IRequest
{
    // Not public, so that a body that names them is refused.
    internal Guid CustomerId { get; set; }

    internal Guid AdviceRecordId { get; set; }

    public string? RowVersion { get; init; }

    public sealed override string ToString() =>
        $"{GetType().Name} {{ CustomerId = {CustomerId}, AdviceRecordId = {AdviceRecordId} }}";
}

public static class AdviceRecordCommandExtensions
{
    /// <summary>Takes the Customer and the record from the route.</summary>
    public static T For<T>(this T command, Guid customerId, Guid adviceRecordId) where T : AdviceRecordCommand
    {
        command.CustomerId = customerId;
        command.AdviceRecordId = adviceRecordId;
        return command;
    }
}

/// <summary>R19: the row version is asked for on every write after the first.</summary>
public abstract class AdviceRecordCommandValidator<T> : AbstractValidator<T> where T : AdviceRecordCommand
{
    public const string RowVersionMessage = "RowVersion is required.";

    protected AdviceRecordCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(RowVersionMessage);
    }
}

/// <summary>What the writes on a record share.</summary>
internal static class AdviceRecordWrites
{
    /// <summary>R1, R19: the record of the Customer in the caller's scope, else 404, with the row version the caller read, else
    /// 409. The row version comes before the status and the ids: a caller with a stale read hears that first.</summary>
    public static async Task<(User Customer, AdviceRecord Record)> LoadAsync(
        IApplicationDbContext db, ICurrentUser currentUser, AdviceRecordCommand command, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, command.CustomerId, cancellationToken);
        var record = await AdviceRecordReader.StoredAsync(db, customer, command.AdviceRecordId, cancellationToken);
        return string.Equals(Convert.ToBase64String(record.RowVersion), command.RowVersion, StringComparison.Ordinal)
            ? (customer, record)
            : throw new ConcurrencyException();
    }

    /// <summary>Saves, with a write that came between as 409.</summary>
    public static async Task SaveAsync(IApplicationDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }

    public static void ThrowIfAny(params IEnumerable<AdviceRefusal?> refusals)
    {
        var failures = refusals.OfType<AdviceRefusal>().Distinct()
            .Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)).ToList();
        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }
    }
}
