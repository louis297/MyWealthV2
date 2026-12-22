using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Instruments;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Instruments.Commands.SetInstrumentAssetCategories;

/// <summary>
/// Portfolio-purpose R8: <c>PUT /instruments/{id}/asset-categories</c> replaces every asset category row and the note. Both
/// are required: <c>assetCategories</c> may be empty, <c>assetCategoryNote</c> may be <c>null</c>.
/// </summary>
[Authorize(Policy = Policies.InstrumentsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SetInstrumentAssetCategoriesCommand : IRequest
{
    private string? _assetCategoryNote;

    [JsonIgnore]
    public Guid Id { get; set; }

    public List<AssetCategoryRow?>? AssetCategories { get; init; }

    public string? AssetCategoryNote
    {
        get => _assetCategoryNote;
        init
        {
            _assetCategoryNote = value;
            AssetCategoryNoteSent = true;
        }
    }

    /// <summary>True when the body carried <c>assetCategoryNote</c>, a text or <c>null</c>.</summary>
    [JsonIgnore]
    public bool AssetCategoryNoteSent { get; private init; }

    public string? RowVersion { get; init; }

    /// <summary>The rows as the domain takes them. A value that is not one of the nine by exact name, and a percentage that is
    /// missing, become values that the domain refuses (R5).</summary>
    internal IReadOnlyList<AssetCategoryInput> Rows() => AssetCategories!
        .Select(row => new AssetCategoryInput(CategoryNamed(row?.Category), row?.Percent ?? 0m))
        .ToList();

    private static AssetCategory CategoryNamed(string? name) =>
        Enum.GetValues<AssetCategory>().FirstOrDefault(category => category.ToString() == name);
}

/// <summary>One row of the body: <c>{ category, percent }</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AssetCategoryRow
{
    public string? Category { get; init; }

    public decimal? Percent { get; init; }
}

public class SetInstrumentAssetCategoriesCommandValidator : AbstractValidator<SetInstrumentAssetCategoriesCommand>
{
    public SetInstrumentAssetCategoriesCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.AssetCategories)
            .NotNull()
            .WithMessage("AssetCategories is required; send an empty list for none.");
        RuleFor(command => command.AssetCategoryNote)
            .Must((command, _) => command.AssetCategoryNoteSent)
            .WithMessage("AssetCategoryNote is required; send null for no note.");
        RuleFor(command => command)
            .Custom((command, context) =>
            {
                foreach (var refusal in Instrument.AssetCategoryRefusals(command.Rows(), command.AssetCategoryNote))
                {
                    context.AddFailure(refusal.Field, refusal.Message);
                }
            })
            .When(command => command.AssetCategories is not null && command.AssetCategoryNoteSent);
    }
}

public class SetInstrumentAssetCategoriesCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<SetInstrumentAssetCategoriesCommand>
{
    public async Task Handle(SetInstrumentAssetCategoriesCommand request, CancellationToken cancellationToken)
    {
        var query = db.Instruments.Include(row => row.AssetCategories).Where(row => row.PublicId == request.Id);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            query = query.Where(row => row.TenantId == currentUser.TenantId);
        }

        var instrument = await query.SingleOrDefaultAsync(cancellationToken)
                         ?? throw new NotFoundException("Instrument", request.Id);

        if (!string.Equals(Convert.ToBase64String(instrument.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var before = instrument.AssetCategories.ToList();
        try
        {
            instrument.SetAssetCategories(request.Rows(), request.AssetCategoryNote);
        }
        catch (DomainException exception)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(SetInstrumentAssetCategoriesCommand.AssetCategories), exception.Message)
            ]);
        }

        db.InstrumentAssetCategories.RemoveRange(before.Except(instrument.AssetCategories));

        // R8: the Instrument row is always written, so its rowVersion moves even when nothing changed.
        db.MarkModified(instrument);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }
}
