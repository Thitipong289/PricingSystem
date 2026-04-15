using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PricingSystem.Data;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;
using PricingSystem.Models.Entities;
using PricingSystem.Services;
using PricingSystem.Services.Rules;
using Xunit;

namespace PricingSystem.Tests;

public class PricingServiceTests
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
            new TimeWindowPromotionHandler(_jsonOptions)
        };
        return new PricingService(db, handlers, config, _jsonOptions);
    }

    [Fact]
    public async Task WeightTier_ShouldMatch_WhenWithinRange()
    {
        var db = GetDbContext();
        db.Rules.Add(new RuleEntity {
            Name = "Tier 0-5kg", RuleType = RuleType.WeightTier, Priority = 10, IsActive = true,
            ConfigJson = "{\"minWeightKg\":0,\"maxWeightKg\":5,\"feeAmount\":30}"
        });
        await db.SaveChangesAsync();

        var service = GetService(db, new ConfigurationBuilder().Build());
        var result = await service.CalculatePriceAsync(new QuoteRequest("Bangkok", 3.0m, null));

        Assert.Equal(30m, result.WeightFee);
    }

    [Fact]
    public async Task WeightTier_ShouldNotMatch_WhenOutsideRange()
    {
        var db = GetDbContext();
        db.Rules.Add(new RuleEntity {
            Name = "Tier 0-5kg", RuleType = RuleType.WeightTier, Priority = 10, IsActive = true,
            ConfigJson = "{\"minWeightKg\":0,\"maxWeightKg\":5,\"feeAmount\":30}"
        });
        await db.SaveChangesAsync();

        var service = GetService(db, new ConfigurationBuilder().Build());
        var result = await service.CalculatePriceAsync(new QuoteRequest("Bangkok", 6.0m, null));

        Assert.Equal(0m, result.WeightFee);
        Assert.Contains("No WeightTier rule matched", result.Warnings[0]);
    }

    [Fact]
    public async Task RemoteZoneSurcharge_ShouldMatch_SpecificZoneCode()
    {
        var db = GetDbContext();
        db.Rules.Add(new RuleEntity {
            Name = "Remote Zone", RuleType = RuleType.RemoteZoneSurcharge, Priority = 10, IsActive = true,
            ConfigJson = "{\"zoneCodes\":[\"Chiang Mai\"],\"surchargeAmount\":50}"
        });
        await db.SaveChangesAsync();

        var service = GetService(db, new ConfigurationBuilder().Build());
        var result = await service.CalculatePriceAsync(new QuoteRequest("Chiang Mai", 1.0m, null));

        Assert.Equal(50m, result.RemoteSurcharge);
    }

    [Fact]
    public async Task TimeWindowPromotion_ShouldMatch_OnlyOnSpecifiedDate()
    {
        var db = GetDbContext();
        var promoDate = new DateTime(2026, 5, 20, 12, 0, 0, DateTimeKind.Utc);
        db.Rules.Add(new RuleEntity {
            Name = "Special Day Promo", RuleType = RuleType.TimeWindowPromotion, Priority = 100, IsActive = true,
            ConfigJson = "{\"discountAmount\":25, \"startHourInclusive\":0, \"endHourExclusive\":24, \"windowStartUtc\":\"2026-05-20T00:00:00Z\", \"windowEndUtc\":\"2026-05-20T23:59:59Z\"}"
        });
        await db.SaveChangesAsync();

        var service = GetService(db, new ConfigurationBuilder().Build());
        
        // Match case
        var matchResult = await service.CalculatePriceAsync(new QuoteRequest("Bangkok", 1.0m, promoDate));
        Assert.Equal(25m, matchResult.PromotionDiscount);

        // Not match case (another day)
        var noMatchResult = await service.CalculatePriceAsync(new QuoteRequest("Bangkok", 1.0m, promoDate.AddDays(1)));
        Assert.Equal(0m, noMatchResult.PromotionDiscount);
    }

    [Fact]
    public async Task CalculateFinalPrice_ShouldBeCorrect()
    {
        // Base(100) + Weight(30) + Remote(50) - Promo(20) = 160
        var db = GetDbContext();
        db.Rules.AddRange(
            new RuleEntity { Name="W", RuleType=RuleType.WeightTier, Priority=10, IsActive=true, ConfigJson="{\"minWeightKg\":0,\"maxWeightKg\":10,\"feeAmount\":30}" },
            new RuleEntity { Name="R", RuleType=RuleType.RemoteZoneSurcharge, Priority=10, IsActive=true, ConfigJson="{\"zoneCodes\":[\"BKK\"],\"surchargeAmount\":50}" },
            new RuleEntity { Name="P", RuleType=RuleType.TimeWindowPromotion, Priority=10, IsActive=true, ConfigJson="{\"discountAmount\":20, \"startHourInclusive\":0, \"endHourExclusive\":24}" }
        );
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pricing:BasePrice"] = "100" }).Build();
        var service = GetService(db, config);
        var result = await service.CalculatePriceAsync(new QuoteRequest("BKK", 1.0m, null));

        Assert.Equal(160m, result.FinalPrice);
    }

    [Fact]
    public async Task FinalPrice_ShouldNeverBeNegative()
    {
        // Base(10) + Weight(0) + Remote(0) - Promo(100) = -90 -> Should be 0
        var db = GetDbContext();
        db.Rules.Add(new RuleEntity {
            Name = "Huge Discount", RuleType = RuleType.TimeWindowPromotion, Priority = 10, IsActive = true,
            ConfigJson = "{\"discountAmount\":100, \"startHourInclusive\":0, \"endHourExclusive\":24}"
        });
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pricing:BasePrice"] = "10" }).Build();
        var service = GetService(db, config);
        var result = await service.CalculatePriceAsync(new QuoteRequest("Any", 1.0m, null));

        Assert.Equal(0m, result.FinalPrice);
    }

    [Fact]
    public async Task CalculatePriceAsync_ShouldThrow_WhenWeightIsZeroOrLess()
    {
        var db = GetDbContext();
        var service = GetService(db, new ConfigurationBuilder().Build());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculatePriceAsync(new QuoteRequest("BKK", 0m, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculatePriceAsync(new QuoteRequest("BKK", -1m, null)));
    }

    [Fact]
    public async Task CalculatePriceAsync_ShouldThrow_WhenZoneIsEmpty()
    {
        var db = GetDbContext();
        var service = GetService(db, new ConfigurationBuilder().Build());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculatePriceAsync(new QuoteRequest("", 1m, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CalculatePriceAsync(new QuoteRequest("  ", 1m, null)));
    }
}
