using System.Xml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkyApi.Model;
using SkyApi.Repository.Contracts;
using SkyApi.Service.Contracts;

namespace SkyApi.Worker;

public sealed class ApiMonitorWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly FailureMonitoringOptions _options;
    private readonly ILogger<ApiMonitorWorker> _logger;

    public ApiMonitorWorker(IServiceScopeFactory scopeFactory, IOptions<FailureMonitoringOptions> options,
        ILogger<ApiMonitorWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool waitBeforePolling = true;

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IApiMonitorProcessingRepository>();
                DateTime staleBeforeUtc = DateTime.UtcNow.AddMinutes(-_options.StaleProcessingTimeoutMinutes);
                await repository.RecoverStaleClaimsAsync(staleBeforeUtc, stoppingToken);

                ApiMonitorRecord? record = await repository.ClaimNextDueAsync(stoppingToken);
                if (record != null)
                {
                    waitBeforePolling = false;
                    await ProcessRecordAsync(record, repository, scope.ServiceProvider, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing api_monitor records.");
                waitBeforePolling = true;
            }

            if (waitBeforePolling)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(_options.PollingIntervalSeconds), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private async Task ProcessRecordAsync(ApiMonitorRecord record, IApiMonitorProcessingRepository repository,
        IServiceProvider services, CancellationToken stoppingToken)
    {
        if (!IsValidStoredXml(record.XmlEnviado))
        {
            bool marked = await repository.MarkInvalidXmlAsync(record.Id, record.UltimoIntento,
                "Stored XML is missing or invalid; manual review is required.", stoppingToken);
            LogLostClaim(record.Id, marked);
            return;
        }

        if (record.Intentos < 1)
        {
            throw new InvalidOperationException($"Monitor record {record.Id} has an invalid attempt count.");
        }

        if (record.Intentos > _options.RetryDelaysMinutes.Length)
        {
            bool exhausted = await repository.MarkExhaustedAsync(record.Id, record.UltimoIntento, stoppingToken);
            LogLostClaim(record.Id, exhausted);
            return;
        }

        stoppingToken.ThrowIfCancellationRequested();
        var integration = services.GetRequiredService<IIntegrationService>();
        string? response;
        bool succeeded;

        try
        {
            response = integration.SendXml(record.XmlEnviado!);
            succeeded = integration.IsSuccessfulResponse(response);
        }
        catch (Exception ex)
        {
            response = ex.Message;
            succeeded = false;
        }

        DateTime attemptedAtUtc = DateTime.UtcNow;
        bool updated;
        if (succeeded)
        {
            updated = await repository.MarkSucceededAsync(record.Id, record.UltimoIntento, attemptedAtUtc,
                CancellationToken.None);
        }
        else
        {
            DateTime? nextAttemptUtc = record.Intentos < _options.RetryDelaysMinutes.Length
                ? attemptedAtUtc.AddMinutes(_options.RetryDelaysMinutes[record.Intentos])
                : null;
            updated = await repository.MarkFailedAsync(record.Id, record.UltimoIntento, attemptedAtUtc,
                string.IsNullOrEmpty(response) ? "Siesa returned no error detail." : response, nextAttemptUtc,
                CancellationToken.None);
        }

        LogLostClaim(record.Id, updated);
    }

    private void LogLostClaim(long id, bool updated)
    {
        if (!updated)
        {
            _logger.LogWarning("Monitor record {RecordId} no longer matches its claim.", id);
        }
    }

    private static bool IsValidStoredXml(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml) || !xml.StartsWith("<Linea>", StringComparison.Ordinal))
        {
            return false;
        }

        int firstLineEnd = xml.IndexOf("</Linea>", StringComparison.Ordinal);
        if (firstLineEnd < "<Linea>".Length + 18)
        {
            return false;
        }

        try
        {
            var settings = new XmlReaderSettings
            {
                ConformanceLevel = ConformanceLevel.Fragment,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };
            using var textReader = new StringReader(xml);
            using var reader = XmlReader.Create(textReader, settings);
            bool hasLine = false;

            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    if (reader.Depth != 0 || reader.Name != "Linea" || reader.HasAttributes || reader.IsEmptyElement)
                    {
                        return false;
                    }

                    hasLine = true;
                }
                else if (reader.Depth == 0 && (reader.NodeType == XmlNodeType.Text || reader.NodeType == XmlNodeType.CDATA))
                {
                    return false;
                }
            }

            return hasLine;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
