using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SkyApi.Repository;
using SkyApi.Repository.Contracts;
using SkyApi.Service;
using SkyApi.Service.Contracts;
using SkyApi.Worker;

await Host.CreateDefaultBuilder(args)
    .UseContentRoot(AppContext.BaseDirectory)
    .ConfigureServices((context, services) =>
    {
        services.AddOptions<FailureMonitoringOptions>()
            .Bind(context.Configuration.GetSection(FailureMonitoringOptions.SectionName))
            .Validate(options => options.RetryDelaysMinutes is { Length: > 0 } delays && delays.All(delay => delay > 0),
                "FailureMonitoring:RetryDelaysMinutes must contain positive values.")
            .Validate(options => options.PollingIntervalSeconds > 0,
                "FailureMonitoring:PollingIntervalSeconds must be positive.")
            .Validate(options => options.StaleProcessingTimeoutMinutes > 0,
                "FailureMonitoring:StaleProcessingTimeoutMinutes must be positive.")
            .Validate(options => options.WindowStartTime >= TimeSpan.Zero
                && options.WindowStartTime < TimeSpan.FromDays(1)
                && options.WindowEndTime >= TimeSpan.Zero
                && options.WindowEndTime < TimeSpan.FromDays(1)
                && options.WindowStartTime != options.WindowEndTime,
                "FailureMonitoring window times must be valid and different.")
            .Validate(options =>
            {
                if (string.IsNullOrWhiteSpace(options.TimeZoneId))
                {
                    return false;
                }

                try
                {
                    _ = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZoneId);
                    return true;
                }
                catch (TimeZoneNotFoundException)
                {
                    return false;
                }
                catch (InvalidTimeZoneException)
                {
                    return false;
                }
            }, "FailureMonitoring:TimeZoneId must identify a valid timezone.")
            .ValidateOnStart();

        services.AddScoped<ApiMonitorRepository>();
        services.AddScoped<IApiMonitorRepository>(provider => provider.GetRequiredService<ApiMonitorRepository>());
        services.AddScoped<IApiMonitorProcessingRepository>(provider => provider.GetRequiredService<ApiMonitorRepository>());
        services.AddScoped<IWSSiesaService, WSSiesaService>();
        services.AddScoped<IPlaneBuilderService, PlaneBuilderService>();
        services.AddScoped<IConectorStructRepository, ConectorStructRepository>();
        services.AddScoped<IIntegrationService, IntegrationService>();
        services.AddHostedService<ApiMonitorWorker>();
    })
    .Build()
    .RunAsync();
