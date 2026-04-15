using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PricingSystem.Data;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;
using PricingSystem.Models.Entities;
using Xunit;

namespace PricingSystem.Tests;

public class IntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public IntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<AppDbContext>(options => {
                    options.UseInMemoryDatabase("IntegrationTestDb");
                });
            });
        });
    }

    [Fact]
    public async Task Post_Price_CalculatesCorrectly()
    {
        var client = _factory.CreateClient();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureDeleted();
            db.Database.EnsureCreated();
            
            db.Rules.Add(new RuleEntity {
                Name = "Basic Weight Fee", RuleType = RuleType.WeightTier, Priority = 1, IsActive = true,
                ConfigJson = "{\"minWeightKg\":0, \"maxWeightKg\":100, \"feeAmount\":50}"
            });
            db.Rules.Add(new RuleEntity {
                Name = "Default Zone", RuleType = RuleType.RemoteZoneSurcharge, Priority = 1, IsActive = true,
                ConfigJson = "{\"zoneCodes\":[\"Anywhere\"], \"surchargeAmount\":0}"
            });
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync("/quotes/price", new QuoteRequest("Anywhere", 5.0m, null));
        response.EnsureSuccessStatusCode();
        
        var result = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        Assert.NotNull(result);
        Assert.Equal(50m, result.WeightFee);
        Assert.Equal(150m, result.FinalPrice); // 100 base + 50 fee
    }

    [Fact]
    public async Task Post_Rule_ShouldBeRetrievableByGetRules()
    {
        var client = _factory.CreateClient();
        
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureDeleted();
            db.Database.EnsureCreated();
        }

        var ruleRequest = new {
            name = "Integration Test Rule",
            ruleType = (int)RuleType.WeightTier,
            priority = 500,
            isActive = true,
            config = new { minWeightKg = 0, maxWeightKg = 10, feeAmount = 99 }
        };

        // 1. Post new rule
        var postResponse = await client.PostAsJsonAsync("/rules", ruleRequest);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);

        // 2. Get all rules and verify
        var getResponse = await client.GetAsync("/rules");
        getResponse.EnsureSuccessStatusCode();
        
        var rules = await getResponse.Content.ReadFromJsonAsync<List<RuleResponse>>();
        Assert.NotNull(rules);
        Assert.Contains(rules, r => r.Name == "Integration Test Rule" && r.Priority == 500);
    }
}
