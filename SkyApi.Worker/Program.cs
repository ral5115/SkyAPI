using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
            .ValidateOnStart();
    })
    .Build()
    .RunAsync();
