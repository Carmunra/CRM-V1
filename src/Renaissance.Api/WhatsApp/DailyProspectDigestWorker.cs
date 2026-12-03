using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.WhatsApp;

public sealed class DailyProspectDigestWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<DailyProspectDigestWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait briefly after startup so migrations complete cleanly first.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndSendIfDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Daily prospect WhatsApp digest check failed.");
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CheckAndSendIfDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var gateway = scope.ServiceProvider.GetRequiredService<IWhatsAppGateway>();
        if (!gateway.IsConfigured) return;

        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        var cfg = await db.WhatsAppSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (cfg is null || !cfg.Enabled || !cfg.SendDailyDigest || string.IsNullOrWhiteSpace(cfg.TargetPhone))
            return;

        var localNow = WhatsAppAutomationService.GetLocalNow(cfg.TimeZoneId);
        var today = DateOnly.FromDateTime(localNow.DateTime);
        if (cfg.LastDigestSentDate == today)
            return;

        var isDue = localNow.Hour > cfg.DailyDigestHour ||
                    (localNow.Hour == cfg.DailyDigestHour && localNow.Minute >= cfg.DailyDigestMinute);
        if (!isDue)
            return;

        var service = scope.ServiceProvider.GetRequiredService<WhatsAppAutomationService>();
        var result = await service.SendDailyDigestNowAsync(markAsSentToday: true, cancellationToken);
        logger.LogInformation(
            "Daily prospect WhatsApp digest evaluated for {Date}: sent={Sent}, overdue={Overdue}, today={Today}, msg={Msg}",
            today, result.Sent, result.OverdueCount, result.TodayCount, result.Message);
    }
}
