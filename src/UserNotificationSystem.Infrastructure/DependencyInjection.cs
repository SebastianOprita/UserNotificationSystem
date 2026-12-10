using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UserNotificationSystem.Application.Contracts.Messaging;
using UserNotificationSystem.Application.Repositories;
using UserNotificationSystem.Infrastructure.Messaging;
using UserNotificationSystem.Infrastructure.Repositories;
using UserNotificationSystem.Infrastructure.Sql;

namespace UserNotificationSystem.Infrastructure;

public static class DependencyInjection
{
    public static IHostApplicationBuilder AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddAzureServiceBusClient("servicebus");
        builder.Services.AddSingleton<IUserNotificationMessageSender, UserNotificationMessageSender>();
        builder.Services.AddTransient<IUserRepository, UserRepository>();
        builder.Services.AddHostedService<SqlScriptStartupService>();

        return builder;
    }
}

