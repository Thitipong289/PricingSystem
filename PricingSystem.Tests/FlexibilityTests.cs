using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PricingSystem.Data;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;
using PricingSystem.Models.Entities;
using PricingSystem.Services;
using PricingSystem.Services.Rules;
using Xunit;
using System.Text.Json;

namespace PricingSystem.Tests;

public class FlexibilityTests
{
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    private AppDbContext GetDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private PricingService GetService(AppDbContext db, IConfiguration config)
    {
        var handlers = new List<IRuleHandler>
        {
            new WeightTierHandler(_jsonOptions),
            new RemoteZoneSurchargeHandler(_jsonOptions),
            new TimeWindowPromotionHandler(_jsonOptions),
            new SupportedZoneHandler(_jsonOptions)
        };
        return new PricingService(db, handlers, config, _jsonOptions);
    }

    [Fact]
    public async Task ShouldAllow_StandardZone_WhenRegisteredAsSupported()
    {
        var db = GetDbContext();
        // Register Bangkok as Supported
        db.Rules.Add(new RuleEntity {
            Name = "Standard Area", RuleType = RuleType.SupportedZone, Priority = 1, IsActive = true,
            ConfigJson = "{\"zoneCodes\":[\"Bangkok\"]}"
        });
        // Register Chiang Mai as Remote
        db.Rules.Add(new RuleEntity {
            Name = "Remote Area", RuleType = RuleType.RemoteZoneSurcharge, Priority = 10, IsActive = true,
            ConfigJson = "{\"zoneCodes\":[\"Chiang Mai\"],\"surchargeAmount\":50}"
        });
        // Add Weight rule to avoid warnings
        db.Rules.Add(new RuleEntity {
            Name = "Weight Fee", RuleType = RuleType.WeightTier, Priority = 5, IsActive = true,
            ConfigJson = "{\"minWeightKg\":0,\"maxWeightKg\":100,\"feeAmount\":30}"
        });
        await db.SaveChangesAsync();

        var service = GetService(db, new ConfigurationBuilder().Build());
        
        // 1. Check Bangkok (Should NOT throw, Surcharge should be 0)
        var resultBkk = await service.CalculatePriceAsync(new QuoteRequest("Bangkok", 1.0m, null));
        Assert.Equal(0m, resultBkk.RemoteSurcharge);

        // 2. Check Chiang Mai (Should NOT throw, Surcharge should be 50)
        var resultCm = await service.CalculatePriceAsync(new QuoteRequest("Chiang Mai", 1.0m, null));
        Assert.Equal(50m, resultCm.RemoteSurcharge);
    }

    [Fact]
    public async Task ShouldStillThrow_WhenZoneIsNotRegisteredAtAll()
    {
        var db = GetDbContext();
        db.Rules.Add(new RuleEntity {
            Name = "Remote Area", RuleType = RuleType.RemoteZoneSurcharge, Priority = 10, IsActive = true,
            ConfigJson = "{\"zoneCodes\":[\"Chiang Mai\"],\"surchargeAmount\":50}"
        });
        await db.SaveChangesAsync();

        var service = GetService(db, new ConfigurationBuilder().Build());
        
        // This should still throw because Bangkok is not in ANY rule
        await Assert.ThrowsAsync<InvalidOperationException>(() => 
            service.CalculatePriceAsync(new QuoteRequest("Bangkok", 1.0m, null)));
    }
}
