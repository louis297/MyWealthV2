using MediatR;
﻿using System.Reflection;
using MyWealthV2.Application.Common.Behaviours;
using Microsoft.Extensions.Hosting;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddAutoMapper(cfg => 
            cfg.AddMaps(Assembly.GetExecutingAssembly()));

        builder.Services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        builder.Services.AddMediatR(cfg => {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.AddOpenRequestPreProcessor(typeof(LoggingBehaviour<>));
            cfg.AddOpenBehavior(typeof(UnhandledExceptionBehaviour<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(TenantScopeBehaviour<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehaviour<,>));
        });

        builder.Services.AddScoped<MyWealthV2.Application.GoalProjections.GoalProjectionReader>();

        // Due-diligence-file-and-register R20: the reader of a file asks the handlers of the routes it prints.
        builder.Services.AddScoped<MyWealthV2.Application.DueDiligence.File.DueDiligenceFileReader>();
        builder.Services.AddScoped<MyWealthV2.Application.DueDiligence.Reliance.RelianceFileReader>();
    }

    /// <summary>
    /// Outbox R2, trade-confirmation R5: the handlers of the domain events the outbox delivers, for the worker, which
    /// does not call <see cref="AddApplicationServices"/>.
    /// </summary>
    public static IServiceCollection AddOutboxEventHandlers(this IServiceCollection services) =>
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            // Only the handlers of notifications: the worker sends no request.
            cfg.TypeEvaluator = type => type.GetInterfaces().Any(contract =>
                contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(INotificationHandler<>));
        });
}
