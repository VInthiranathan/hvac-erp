using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using HvacErp.Application.Erp;
using HvacErp.Application.Modules;
using HvacErp.Infrastructure.Persistence;
using HvacErp.Infrastructure.Telemetry;

namespace HvacErp.Infrastructure.Erp;

/// <summary>
/// Sends due ERP exports every <c>Erp:PollSeconds</c>, each through its own company's connection,
/// then reads back the status of sent orders that are due for it (every <c>Erp:StatusPollMinutes</c>
/// per order). Idle (one cheap check) while no company has a connection switched on; failures are
/// recorded on the export rows, never crash the API. Each run that does work is measured
/// (<see cref="AppMetrics"/>), and the outbox is read for its gauges while an exporter observes them.
/// </summary>
public sealed class ErpExportWorker(
    IServiceScopeFactory scopes,
    IOptionsMonitor<ErpOptions> options,
    IModuleSwitches modules,
    AppMetrics metrics,
    TimeProvider clock,
    ILogger<ErpExportWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var started = Stopwatch.GetTimestamp();
            var worked = false;
            var success = true;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                // The outbox holds every tenant's orders and no caller stands behind the worker.
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                using var system = db.AsSystem();
                var connections = scope.ServiceProvider.GetRequiredService<IErpConnections>();
                // A switched-off module sends nothing; its queue waits for the module to come back.
                if (modules.IsEnabled(AppModules.Erp) && await connections.AnyEnabledAsync(stoppingToken))
                {
                    worked = true;
                    var exports = scope.ServiceProvider.GetRequiredService<IErpExportService>();
                    var sent = await exports.ProcessDueAsync(cancellationToken: stoppingToken);
                    if (sent > 0)
                    {
                        logger.LogInformation("Processed {Count} ERP order export(s)", sent);
                    }

                    var settings = options.CurrentValue;
                    if (settings.StatusPollMinutes > 0)
                    {
                        await exports.RefreshStatusesAsync(
                            TimeSpan.FromMinutes(settings.StatusPollMinutes),
                            TimeSpan.FromDays(Math.Max(1, settings.StatusPollDays)),
                            cancellationToken: stoppingToken);
                    }
                }

                if (metrics.OutboxObserved)
                {
                    metrics.RecordOutbox(await ErpOutboxSnapshot.ReadAsync(db, clock.GetUtcNow().UtcDateTime, stoppingToken));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                success = false;
                logger.LogWarning(ex, "ERP export run failed; retrying on the next tick");
            }

            if (worked || !success)
            {
                metrics.RecordJobRun(AppMetrics.ErpExportJob, success, Stopwatch.GetElapsedTime(started));
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, options.CurrentValue.PollSeconds)), stoppingToken);
        }
    }
}
