using System.Text.Json;
using PricingSystem.Data;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;
using PricingSystem.Models.Entities;
using PricingSystem.Services;

namespace PricingSystem.Endpoints;

public static class QuoteEndpoints
{
    public static RouteGroupBuilder MapQuoteEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/");

        group.MapPost("/quotes/price", async (QuoteRequest request, PricingService pricingService) =>
        {
            try
            {
                var quote = await pricingService.CalculatePriceAsync(request);
                return Results.Ok(quote);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapPost("/quotes/bulk", async (
            List<QuoteRequest> input,
            AppDbContext dbContext,
            IBulkJobQueue queue,
            JsonSerializerOptions jsonOptions) =>
        {
            if (input == null || input.Count == 0)
            {
                return Results.BadRequest(new { error = "Bulk payload is empty or invalid JSON Array." });
            }

            var job = new BulkJobEntity
            {
                Id = Guid.NewGuid(),
                Status = BulkJobStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow,
                InputJson = JsonSerializer.Serialize(input, jsonOptions)
            };

            dbContext.BulkJobs.Add(job);
            await dbContext.SaveChangesAsync();
            await queue.EnqueueAsync(job.Id);

            return Results.Accepted($"/jobs/{job.Id}", new { job_id = job.Id, status = job.Status.ToString() });
        });

        group.MapGet("/jobs/{jobId:guid}", async (Guid jobId, AppDbContext dbContext, JsonSerializerOptions jsonOptions) =>
        {
            var job = await dbContext.BulkJobs.FindAsync(jobId);
            if (job is null)
            {
                return Results.NotFound(new { error = "Job not found." });
            }

            object? result = null;
            if (!string.IsNullOrWhiteSpace(job.ResultJson))
                result = JsonSerializer.Deserialize<object>(job.ResultJson, jsonOptions);

            return Results.Ok(new
            {
                job_id = job.Id,
                status = job.Status.ToString(),
                created_at_utc = job.CreatedAtUtc,
                started_at_utc = job.StartedAtUtc,
                completed_at_utc = job.CompletedAtUtc,
                error_message = job.ErrorMessage,
                result
            });
        });

        return group;
    }
}
