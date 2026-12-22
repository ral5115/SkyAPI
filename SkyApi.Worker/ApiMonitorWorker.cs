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
    private readonly TimeZoneInfo _timeZone;

    public ApiMonitorWorker(IServiceScopeFactory scopeFactory, IOptions<FailureMonitoringOptions> options,
        ILogger<ApiMonitorWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(_options.TimeZoneId);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool waitBeforePolling = true;

            try
            {
                DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
                DateTimeOffset localNow = TimeZoneInfo.ConvertTime(nowUtc, _timeZone);
                if (!IsWithinProcessingWindow(localNow.TimeOfDay))
                {
                    TimeSpan delay = GetDelayUntilWindowStart(localNow);
                    _logger.LogInformation("Worker is outside its processing window and will resume in {Delay}.", delay);
                    await Task.Delay(delay, stoppingToken);
                    continue;
                }

                using var scope = _scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IApiMonitorProcessingRepository>();
                DateTime staleBeforeUtc = DateTime.UtcNow.AddMinutes(-_options.StaleProcessingTimeoutMinutes);
                await repository.RecoverStaleClaimsAsync(staleBeforeUtc, stoppingToken);

                IReadOnlyList<ApiMonitorRecord> records = await repository.ClaimNextDueAsync(stoppingToken);
                if (records.Count > 0)
                {
                    waitBeforePolling = false;
                    foreach (ApiMonitorRecord record in records)
                    {
                        DateTimeOffset recordLocalTime = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _timeZone);
                        if (!IsWithinProcessingWindow(recordLocalTime.TimeOfDay))
                        {
                            break;
                        }

                        try
                        {
                            await ProcessRecordAsync(record, repository, scope.ServiceProvider, stoppingToken);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error processing api_monitor record {RecordId}.", record.Id);
                        }
                    }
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

    private bool IsWithinProcessingWindow(TimeSpan currentTime)
    {
        if (_options.WindowStartTime < _options.WindowEndTime)
        {
            return currentTime >= _options.WindowStartTime && currentTime < _options.WindowEndTime;
        }

        return currentTime >= _options.WindowStartTime || currentTime < _options.WindowEndTime;
    }

    private TimeSpan GetDelayUntilWindowStart(DateTimeOffset localNow)
    {
        DateTime nextStartLocal = DateTime.SpecifyKind(
            localNow.Date.Add(_options.WindowStartTime), DateTimeKind.Unspecified);
        if (localNow.TimeOfDay >= _options.WindowStartTime)
        {
            nextStartLocal = nextStartLocal.AddDays(1);
        }

        DateTime nextStartUtc = TimeZoneInfo.ConvertTimeToUtc(nextStartLocal, _timeZone);
        return nextStartUtc - localNow.UtcDateTime;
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
