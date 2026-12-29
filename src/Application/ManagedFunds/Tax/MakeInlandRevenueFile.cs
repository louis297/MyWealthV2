using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R34: the bytes of a file, its content type and its name.</summary>
public sealed record InlandRevenueFileResult(byte[] Content, string ContentType, string FileName);

/// <summary>Fund-tax-statements R33: a TenantAdmin makes one file of a fund in Inland Revenue's layout. A periodic return names its quarter;
/// the two files of a year name the tax year.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class MakeInlandRevenueFileCommand : IRequest<InlandRevenueFileResult>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Kind { get; init; }

    public Guid? FundTaxQuarterId { get; init; }

    public int? TaxYear { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }

    internal InlandRevenueFileKind? KindOf => Enum.GetNames<InlandRevenueFileKind>().Contains(Kind, StringComparer.Ordinal)
        ? Enum.Parse<InlandRevenueFileKind>(Kind!)
        : null;
}

public class MakeInlandRevenueFileCommandValidator : AbstractValidator<MakeInlandRevenueFileCommand>
{
    public MakeInlandRevenueFileCommandValidator()
    {
        RuleFor(command => command.Kind).Must((command, _) => command.KindOf is not null)
            .WithMessage($"Kind must be one of {string.Join(", ", Enum.GetNames<InlandRevenueFileKind>())}.");
        When(command => command.KindOf == InlandRevenueFileKind.PeriodicReturn, () =>
        {
            RuleFor(command => command.FundTaxQuarterId).NotNull().WithMessage("FundTaxQuarterId is required for a periodic return.");
            RuleFor(command => command.TaxYear).Null().WithMessage("TaxYear is for a file of a tax year.");
        });
        When(command => command.KindOf is InlandRevenueFileKind.AnnualReconciliation or InlandRevenueFileKind.InvestorCertificates, () =>
        {
            RuleFor(command => command.TaxYear).NotNull().WithMessage("TaxYear is required for a file of a tax year.");
            RuleFor(command => command.FundTaxQuarterId).Null().WithMessage("FundTaxQuarterId is for a periodic return.");
        });
        this.RefuseTenant(command => command.TenantId);
    }
}

public class MakeInlandRevenueFileCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<MakeInlandRevenueFileCommand, InlandRevenueFileResult>
{
    private const string ContentType = "text/csv; charset=us-ascii";

    /// <summary>What a file says and what its record keeps of it.</summary>
    private sealed record Made(string Text, int TaxYear, int? QuarterId, DateOnly PeriodEnd, int Lines, int NumbersMissing);

    public async Task<InlandRevenueFileResult> Handle(MakeInlandRevenueFileCommand request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var kind = request.KindOf!.Value;
        var made = kind == InlandRevenueFileKind.PeriodicReturn
            ? await ReturnAsync(fund, request.FundTaxQuarterId!.Value, cancellationToken)
            : await YearAsync(fund, kind, request.TaxYear!.Value, cancellationToken);
        var content = Encoding.ASCII.GetBytes(made.Text);
        var symbol = await db.Instruments.AsNoTracking().Where(unit => unit.ManagedFundId == fund.Id).Select(unit => unit.Symbol)
            .SingleAsync(cancellationToken);

        // R39: the row is committed before the first byte of the response is sent.
        var person = currentUser.Person!;
        db.InlandRevenueFiles.Add(InlandRevenueFile.Record(
            fund.TenantId, fund.Id, kind, made.TaxYear, made.QuarterId, made.PeriodEnd, made.Lines, made.NumbersMissing, SHA256.HashData(content),
            person.Id, person.Name, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        return new InlandRevenueFileResult(content, ContentType, InlandRevenueFileLayout.FileName(kind, symbol, made.PeriodEnd));
    }

    /// <summary>R35: the return of one applied quarter.</summary>
    private async Task<Made> ReturnAsync(ManagedFund fund, Guid quarterId, CancellationToken cancellationToken)
    {
        var quarter = await FundTaxQuarterReader.FindAsync(db, fund, quarterId, cancellationToken);
        var number = await FundNumberAsync(fund, cancellationToken);
        FundTaxQuarterWrites.Apply(quarter.EnsureApplied);
        var withLines = await FundTaxQuarterReader.Of(db, fund).Include(row => row.Lines).SingleAsync(row => row.Id == quarter.Id, cancellationToken);
        var figures = await QuarterReturnReader.ReadAsync(db, fund, withLines, cancellationToken);
        return new Made(
            InlandRevenueFileLayout.PeriodicReturn(fund.Name, number, figures), quarter.TaxYear, quarter.Id, quarter.To, Lines: 1, NumbersMissing: 0);
    }

    /// <summary>R36, R37: the reconciliation or the certificates of a final tax year.</summary>
    private async Task<Made> YearAsync(ManagedFund fund, InlandRevenueFileKind kind, int taxYear, CancellationToken cancellationToken)
    {
        var number = await FundNumberAsync(fund, cancellationToken);
        var year = (await UnitHolderTaxSummaries.YearsOfFundAsync(db, fund, [taxYear], cancellationToken)).SingleOrDefault();
        if (year is not { Final: true })
        {
            var lastPieDay = (await FundTaxSettingsReader.LastPieDaysAsync(db, fund.TenantId, [fund.Id], cancellationToken))[fund.Id];
            throw ManagedFundRules.Error(
                string.Empty, $"The tax of this fund for tax year {taxYear} is not applied through {FundTaxYearText.LastDayOf(taxYear, lastPieDay)} yet.");
        }

        if (year.CertificateCount == 0)
        {
            throw ManagedFundRules.Error(string.Empty, $"No unit holder has a certificate for tax year {taxYear}.");
        }

        if (kind == InlandRevenueFileKind.AnnualReconciliation)
        {
            return new Made(InlandRevenueFileLayout.AnnualReconciliation(fund.Name, number, year), taxYear, null, year.To, Lines: 1, NumbersMissing: 0);
        }

        var rows = await UnitHolderTaxSummaries.RowsAsync(db, fund.TenantId, year.Summaries, cancellationToken);
        var holders = await UnitHolderParticularsReader.ReadAsync(db, fund.TenantId, rows.Select(row => row.Customer), cancellationToken);
        var certificates = rows.Select(row => new InvestorCertificate(row.Reference, row.Summary, holders[row.Customer.Id])).ToList();
        return new Made(
            InlandRevenueFileLayout.InvestorCertificates(fund.Name, number, year.To, certificates), taxYear, null, year.To, certificates.Count,
            certificates.Count(certificate => certificate.Holder.IrdNumber is null));
    }

    private async Task<IrdNumber> FundNumberAsync(ManagedFund fund, CancellationToken cancellationToken) =>
        (await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken))?.IrdNumber
        ?? throw ManagedFundRules.Error(string.Empty, "Set the IRD number of the fund first.");
}
