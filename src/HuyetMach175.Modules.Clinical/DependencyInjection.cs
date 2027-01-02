using HuyetMach175.Modules.Clinical.BackgroundServices;
using HuyetMach175.Modules.Clinical.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HuyetMach175.Modules.Clinical;

public static class DependencyInjection
{
    public static IServiceCollection AddClinicalModule(this IServiceCollection services)
    {
        services.AddScoped<IPatientsService, PatientsService>();
        services.AddScoped<ICrossmatchService, CrossmatchService>();
        services.AddScoped<IBloodRequestsService, BloodRequestsService>();
        services.AddScoped<IBloodCoordinationService, BloodCoordinationService>();
        services.AddScoped<IBloodHandoversService, BloodHandoversService>();
        services.AddScoped<IBloodReturnsService, BloodReturnsService>();

        services.AddHostedService<HandoverSessionExpirationWorker>();
        services.AddHostedService<ReservationExpirationWorker>();

        services.AddControllers()
            .AddApplicationPart(typeof(DependencyInjection).Assembly);

        return services;
    }
}
