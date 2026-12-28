using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.Commands.RetryReportBatch;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Application.Reports.CustomerAdviceDocument.EventHandlers;
using MyWealthV2.Application.Reports.CustomerPricingErrorNotice.EventHandlers;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation.EventHandlers;
using MyWealthV2.Application.Reports.CustomerUnitConfirmation.EventHandlers;
using MyWealthV2.Domain.Events;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using MyWealthV2.Shared;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>
/// Outbox R2, trade-confirmation R5: the worker publishes the events the outbox delivers to their handlers. It registers
/// the handlers of domain events, and no request handler.
/// </summary>
[Parallelizable]
public class WorkerOutboxHandlersTests
{
    [Test]
    public void TheWorker_ResolvesTheMediator_AndTheHandlersOfDomainEvents()
    {
        using var host = WorkerHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetService<IMediator>().ShouldNotBeNull();
        scope.ServiceProvider.GetServices<INotificationHandler<UserDisabled>>().ShouldNotBeEmpty();
        scope.ServiceProvider.GetService<OutboxProcessor>().ShouldNotBeNull();
    }

    // Trade-confirmation R5: the handlers of the two events of a fill, and the generator of the report, on the worker.
    [Test]
    public void TheWorker_ResolvesTheHandlersOfAFill_AndTheGeneratorOfTheTradeConfirmation()
    {
        using var host = WorkerHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetServices<INotificationHandler<OrderFillPosted>>().Select(handler => handler.GetType())
            .ShouldBe([typeof(QueueTradeConfirmation)]);
        scope.ServiceProvider.GetServices<INotificationHandler<OrderFillBroken>>().Select(handler => handler.GetType())
            .ShouldBe([typeof(QueueTradeCancellation)]);
        scope.ServiceProvider.GetRequiredService<IReportGeneratorRegistry>()
            .Find(CustomerTradeConfirmationReportRequests.ReportCode).ShouldBeOfType<CustomerTradeConfirmationReportGenerator>();
    }

    // Advice-document R6.
    [Test]
    public void TheWorker_ResolvesTheHandlerOfAGivenAdviceRecord_AndTheGeneratorOfItsDocument()
    {
        using var host = WorkerHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetServices<INotificationHandler<AdviceRecordGiven>>().Select(handler => handler.GetType())
            .ShouldBe([typeof(QueueAdviceDocument)]);
        scope.ServiceProvider.GetRequiredService<IReportGeneratorRegistry>()
            .Find(CustomerAdviceDocumentReportRequests.ReportCode).ShouldBeOfType<CustomerAdviceDocumentReportGenerator>();
    }

    // Fund-tax-statements R23, R24.
    [Test]
    public void TheWorker_ResolvesTheHandlerOfAnAppliedTaxQuarter_AndTheGeneratorOfTheExitNotice()
    {
        using var host = WorkerHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetServices<INotificationHandler<FundTaxQuarterApplied>>().Select(handler => handler.GetType().Name)
            .ShouldBe(["MakeFundExitNotices"]);
        scope.ServiceProvider.GetRequiredService<IReportGeneratorRegistry>()
            .Find("customer-fund-exit-notice").ShouldNotBeNull().GetType().Name.ShouldBe("FundExitNoticeReportGenerator");
    }

    // Fund-dealing R37, R38.
    [Test]
    public void TheWorker_ResolvesTheHandlerOfADealtInstruction_AndTheGeneratorOfItsConfirmation()
    {
        using var host = WorkerHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetServices<INotificationHandler<DealingInstructionDealt>>().Select(handler => handler.GetType())
            .ShouldBe([typeof(QueueUnitConfirmation)]);
        scope.ServiceProvider.GetRequiredService<IReportGeneratorRegistry>()
            .Find("customer-unit-confirmation").ShouldNotBeNull().GetType().Name.ShouldBe("CustomerUnitConfirmationReportGenerator");
    }

    /// <summary>Fund-pricing-errors R37.</summary>
    [Test]
    public void TheWorker_MakesTheNoticesOfAPricingErrorThatWasApplied()
    {
        using var host = WorkerHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetServices<INotificationHandler<PricingErrorApplied>>().Select(handler => handler.GetType())
            .ShouldBe([typeof(QueuePricingErrorNotices)]);
        scope.ServiceProvider.GetRequiredService<IReportGeneratorRegistry>()
            .Find("customer-pricing-error-notice").ShouldNotBeNull().GetType().Name.ShouldBe("CustomerPricingErrorNoticeReportGenerator");
    }

    [Test]
    public void TheWorker_RegistersNoRequestHandler()
    {
        using var host = WorkerHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetService<IMediator>().ShouldNotBeNull();
        scope.ServiceProvider.GetServices<IRequestHandler<RetryReportBatchCommand>>().ShouldBeEmpty();
    }

    /// <summary>The services of the worker, as <c>src/Worker/Program.cs</c> composes them.</summary>
    internal static IHost WorkerHost()
    {
        var builder = TestHost.CreateBuilder();
        builder.Configuration[$"ConnectionStrings:{Services.Database}"] = SchemaDatabaseSetup.ConnectionString;
        builder.AddInfrastructureServices();
        builder.Services.AddScoped<IUser, SystemUser>();
        builder.Services.AddScoped<OutboxProcessor>();
        builder.Services.AddOutboxEventHandlers();

        // Nothing is queued here. Resolving the Hangfire scheduler, which the handlers of a fill take, would set
        // Hangfire's global storage to this database for the tests that run after it.
        builder.Services.RemoveAll<IReportScheduler>();
        builder.Services.AddSingleton<IReportScheduler, NoScheduler>();
        return builder.Build();
    }

    private sealed class NoScheduler : IReportScheduler
    {
        public void Enqueue(Guid executionId)
        {
        }

        public void EnqueueBatch(Guid batchId)
        {
        }

        public void AddOrUpdateRecurring(Guid scheduleId, string cron)
        {
        }

        public void RemoveRecurring(Guid scheduleId)
        {
        }
    }
}
