using System.Diagnostics.CodeAnalysis;
using Degen.Application.MarketData;
using Degen.Domain.MarketData;
using Degen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Degen.Infrastructure.MarketData;

public sealed partial class DailyCandleRefreshJob(
    IServiceScopeFactory scopeFactory,
    ILogger<DailyCandleRefreshJob> logger
) : BackgroundService
{
    // A rolling month per run: covers downtime gaps, stays tiny, and the idempotent
    // save makes re-fetching overlapping days harmless.
    private const int RefreshWindowDays = 31;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Catch-up pass on startup, then aligned daily runs.
        await RefreshAllAsync(stoppingToken).ConfigureAwait(false);

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = DelayUntilNextRun(DateTime.UtcNow, 22);

            LogNextRun(logger, delay);

            try
            {
                await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await RefreshAllAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    internal static TimeSpan DelayUntilNextRun(DateTime utcNow, int hourUtc)
    {
        var next = utcNow.Date.AddHours(hourUtc);

        if (next <= utcNow)
        {
            next = next.AddDays(1);
        }

        return next - utcNow;
    }

    [SuppressMessage(
        "Design",
        "CA1031",
        Justification = "An exception that escapes a background service stops the whole host"
    )]
    private async Task RefreshAllAsync(CancellationToken cancellationToken)
    {
        try
        {
            var scope = scopeFactory.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var priceProvider = scope.ServiceProvider.GetRequiredService<IPriceProvider>();
                var candleStore = scope.ServiceProvider.GetRequiredService<ICandleStore>();

                var instruments = await db
                    .Instruments.AsNoTracking()
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

                var stored = 0;
                var failed = 0;
                foreach (var instrument in instruments)
                {
                    try
                    {
                        var candles = await priceProvider
                            .GetCandlesAsync(
                                instrument.Symbol,
                                Interval.Daily,
                                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-RefreshWindowDays)),
                                cancellationToken
                            )
                            .ConfigureAwait(false);

                        await candleStore
                            .SaveAsync(instrument.Id, Interval.Daily, candles, cancellationToken)
                            .ConfigureAwait(false);

                        stored += candles.Count;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        failed++;

                        LogInstrumentFailed(logger, ex, instrument.Symbol);
                    }
                }

                LogRefreshed(logger, stored, instruments.Count, failed);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown requested mid-run: exit quietly.
        }
        catch (Exception ex)
        {
            LogRunFailed(logger, ex);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Next candle refresh in {Delay:hh\\:mm\\:ss}"
    )]
    private static partial void LogNextRun(ILogger logger, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Candle refresh failed for {Symbol}")]
    private static partial void LogInstrumentFailed(
        ILogger logger,
        Exception exception,
        string symbol
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Candle refresh stored {Stored} candles across {Count} instruments ({Failed} failed)"
    )]
    private static partial void LogRefreshed(ILogger logger, int stored, int count, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Candle refresh run failed")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);
}
