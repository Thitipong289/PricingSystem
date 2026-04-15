using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PricingSystem.Data;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;
using PricingSystem.Services;

namespace PricingSystem.Endpoints;

public static class RuleEndpoints
{
    public static RouteGroupBuilder MapRuleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/");

        group.MapGet("/rules", async (AppDbContext dbContext) =>
        {
            var rules = await dbContext.Rules
                .OrderByDescending(r => r.Priority)
                .ThenBy(r => r.Id)
                .ToListAsync();
            return Results.Ok(rules.Select(RuleResponse.FromEntity));
        });

        group.MapGet("/zones", async (AppDbContext dbContext, JsonSerializerOptions jsonOptions) =>
        {
            var remoteRules = await dbContext.Rules
                .Where(r => r.RuleType == RuleType.RemoteZoneSurcharge && r.IsActive)
                .Select(r => r.ConfigJson)
                .ToListAsync();

            var zoneCodes = remoteRules
                .Select(configJson => JsonSerializer.Deserialize<RemoteZoneSurchargeConfig>(configJson, jsonOptions))
                .Where(config => config != null)
                .SelectMany(config => config!.ZoneCodes)
                .Select(code => code.Trim().ToUpperInvariant())
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Distinct()
                .OrderBy(c => c)
                .ToList();

            return Results.Ok(new
            {
                count = zoneCodes.Count,
                zones = zoneCodes
            });
        });

        group.MapGet("/rules/{id:guid}", async (Guid id, AppDbContext dbContext) =>
        {
            var rule = await dbContext.Rules.FindAsync(id);
            return rule is null
                ? Results.NotFound(new { error = "Rule not found." })
                : Results.Ok(RuleResponse.FromEntity(rule));
        });

        group.MapPost("/rules", async (RuleUpsertRequest request, AppDbContext dbContext, JsonSerializerOptions jsonOptions) =>
        {
            var validation = RuleValidator.Validate(request, jsonOptions);
            if (!validation.IsValid)
            {
                return Results.BadRequest(new { error = validation.ErrorMessage });
            }

            var rule = request.ToEntity();
            dbContext.Rules.Add(rule);
            await dbContext.SaveChangesAsync();
            return Results.Created($"/rules/{rule.Id}", RuleResponse.FromEntity(rule));
        });

        group.MapPut("/rules/{id:guid}", async (Guid id, RuleUpsertRequest request, AppDbContext dbContext, JsonSerializerOptions jsonOptions) =>
        {
            var validation = RuleValidator.Validate(request, jsonOptions);
            if (!validation.IsValid)
            {
                return Results.BadRequest(new { error = validation.ErrorMessage });
            }

            var existing = await dbContext.Rules.FindAsync(id);
            if (existing is null)
            {
                return Results.NotFound(new { error = "Rule not found." });
            }

            existing.Name = request.Name.Trim();
            existing.RuleType = request.RuleType;
            existing.Priority = request.Priority;
            existing.EffectiveFromUtc = request.EffectiveFromUtc;
            existing.EffectiveToUtc = request.EffectiveToUtc;
            existing.IsActive = request.IsActive;
            existing.ConfigJson = request.Config.GetRawText();
            existing.UpdatedAtUtc = DateTime.UtcNow;

            await dbContext.SaveChangesAsync();
            return Results.Ok(RuleResponse.FromEntity(existing));
        });

        group.MapDelete("/rules/{id:guid}", async (Guid id, AppDbContext dbContext) =>
        {
            var existing = await dbContext.Rules.FindAsync(id);
            if (existing is null)
            {
                return Results.NotFound(new { error = "Rule not found." });
            }

            dbContext.Rules.Remove(existing);
            await dbContext.SaveChangesAsync();
            return Results.NoContent();
        });

        return group;
    }
}
