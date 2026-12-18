using HuyetMach175.Modules.Audit.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HuyetMach175.Modules.Audit;

public static class DependencyInjection
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services)
    {
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IAuditLogsService, AuditLogsService>();

        services.AddControllers()
            .AddApplicationPart(typeof(DependencyInjection).Assembly);

        return services;
    }
}
