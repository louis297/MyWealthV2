using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Users;

/// <summary>The Adviser that a person of the firm names in the field <c>adviserId</c> of a disclosure line (advice-disclosure
/// R18) or of the give of an advice record (advice-records R25).</summary>
internal static class NamedAdviser
{
    private const string Field = "AdviserId";

    public const string Message = "AdviserId must be an Adviser of the firm. An Adviser names only themself.";

    /// <summary>An Adviser of the Tenant, of any status; an Adviser names only themself. Else 400, the same for an Adviser of
    /// another Tenant as for an unknown id.</summary>
    public static async Task<User> ReadAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid adviserId, CancellationToken cancellationToken)
    {
        var adviser = await db.Users.AsNoTracking().SingleOrDefaultAsync(
            row => row.PublicId == adviserId && row.Role == UserRole.Adviser && row.TenantId == currentUser.TenantId,
            cancellationToken);
        return adviser is null || (currentUser.Role == UserRole.Adviser && adviser.Id != currentUser.Person!.Id)
            ? throw new ValidationException([new ValidationFailure(Field, Message)])
            : adviser;
    }
}
