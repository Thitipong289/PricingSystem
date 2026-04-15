using System.Text.Json;
using PricingSystem.Data;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;

namespace PricingSystem.Services;

public class BulkPricingWorker(
    IServiceScopeFactory scopeFactory,
    IBulkJobQueue queue,
    ILogger<BulkPricingWorker> logger,
    JsonSerializerOptions jsonOptions) : BackgroundService
{

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            Guid jobId;
            try
            {
                jobId = await queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                await ProcessJobAsync(jobId, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Bulk job failed unexpectedly: {JobId}", jobId);
                await MarkJobFailedAsync(jobId, ex.Message, stoppingToken);
            }
        }
    }

    private async Task ProcessJobAsync(Guid jobId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pricingService = scope.ServiceProvider.GetRequiredService<PricingService>();

        var job = await db.BulkJobs.FindAsync([jobId], cancellationToken);
        if (job is null) return;

        job.Status = BulkJobStatus.Processing;
        job.StartedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var requests = JsonSerializer.Deserialize<List<QuoteRequest>>(job.InputJson, jsonOptions) ?? [];
        var results = new List<BulkQuoteResult>(requests.Count);

        // แต่ละ row จัดการ error แยกกัน — row อื่นไม่ได้รับผลกระทบ
        for (var i = 0; i < requests.Count; i++)
        {
            try
            {
                var quote = await pricingService.CalculatePriceAsync(requests[i]);
                results.Add(new BulkQuoteResult(i, requests[i], quote, null));
            }
            catch (Exception ex)
            {
                logger.LogWarning("Bulk job {JobId} row {Index} failed: {Error}", jobId, i, ex.Message);
                results.Add(new BulkQuoteResult(i, requests[i], null, ex.Message));
            }
        }

        var hasAnySuccess = results.Any(r => r.Result is not null);
        var hasAnyRowError = results.Any(r => r.Error is not null);

        job.Status = !hasAnySuccess
            ? BulkJobStatus.Failed
            : hasAnyRowError
                ? BulkJobStatus.CompletedWithErrors
                : BulkJobStatus.Completed;
        job.ResultJson = JsonSerializer.Serialize(results, jsonOptions);
        job.CompletedAtUtc = DateTime.UtcNow;

        if (!hasAnySuccess)
            job.ErrorMessage = "All rows failed to process.";
        else
            job.ErrorMessage = null;

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task MarkJobFailedAsync(Guid jobId, string error, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.BulkJobs.FindAsync([jobId], cancellationToken);
        if (job is null) return;

        job.Status = BulkJobStatus.Failed;
        job.ErrorMessage = error;
        job.CompletedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }
}
