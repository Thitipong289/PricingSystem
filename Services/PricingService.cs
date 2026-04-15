using Microsoft.EntityFrameworkCore;
using PricingSystem.Data;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;
using PricingSystem.Services.Rules;
using System.Text.Json;

namespace PricingSystem.Services;

public class PricingService(
    AppDbContext dbContext,
    IEnumerable<IRuleHandler> handlers,
    IConfiguration config,
    JsonSerializerOptions jsonOptions)
{
    private decimal BasePrice => config.GetValue<decimal>("Pricing:BasePrice", 100m);

    public async Task<QuoteResponse> CalculatePriceAsync(QuoteRequest input)
    {
        if (string.IsNullOrWhiteSpace(input.DestinationZone))
            throw new InvalidOperationException("destination_zone is required.");

        if (input.WeightKg <= 0)
            throw new InvalidOperationException("weight_kg must be > 0.");

        var orderDate = input.OrderDateUtc ?? DateTime.UtcNow;
        var normalizedZoneCode = input.DestinationZone.Trim().ToUpperInvariant();

        // 1. ตรวจสอบพื้นที่ปลายทางที่รองรับ (Supported Zones Validation)
        var zoneRules = await dbContext.Rules
            .Where(r => r.RuleType == RuleType.RemoteZoneSurcharge || r.RuleType == RuleType.SupportedZone)
            .Where(r => r.IsActive)
            .Where(r => !r.EffectiveFromUtc.HasValue || r.EffectiveFromUtc <= orderDate)
            .Where(r => !r.EffectiveToUtc.HasValue || r.EffectiveToUtc >= orderDate)
            .Select(r => new { r.RuleType, r.ConfigJson })
            .ToListAsync();

        var normalizedSupportedZoneCodes = new HashSet<string>();
        foreach (var rule in zoneRules)
        {
            List<string>? codes = null;
            if (rule.RuleType == RuleType.RemoteZoneSurcharge)
            {
                var cfg = JsonSerializer.Deserialize<RemoteZoneSurchargeConfig>(rule.ConfigJson, jsonOptions);
                codes = cfg?.ZoneCodes;
            }
            else if (rule.RuleType == RuleType.SupportedZone)
            {
                var cfg = JsonSerializer.Deserialize<SupportedZoneConfig>(rule.ConfigJson, jsonOptions);
                codes = cfg?.ZoneCodes;
            }

            if (codes != null)
            {
                foreach (var code in codes)
                {
                    normalizedSupportedZoneCodes.Add(code.Trim().ToUpperInvariant());
                }
            }
        }

        if (normalizedSupportedZoneCodes.Count > 0 && !normalizedSupportedZoneCodes.Contains(normalizedZoneCode))
            throw new InvalidOperationException($"destination_zone '{input.DestinationZone}' is not supported. Use GET /zones to see valid zone codes.");

        // 2. ดึงกฎที่ใช้งานอยู่ทั้งหมด (Active Rules Retrieval)
        var activeRules = await dbContext.Rules
            .Where(r => r.IsActive)
            .Where(r => !r.EffectiveFromUtc.HasValue || r.EffectiveFromUtc <= orderDate)
            .Where(r => !r.EffectiveToUtc.HasValue || r.EffectiveToUtc >= orderDate)
            .OrderByDescending(r => r.Priority)
            .ToListAsync();

        var handlerMap = handlers.ToDictionary(h => h.RuleType);

        decimal weightFee = 0m, remoteSurcharge = 0m, promotionDiscount = 0m;
        var appliedRules = new List<string>();
        var breakdown = new List<QuoteBreakdownItem>();
        var warnings = new List<string>();
        var appliedCategories = new HashSet<string>();

        // 3. ประเมินกฎตามลำดับความสำคัญ (Rule Evaluation Pipeline)
        foreach (var rule in activeRules)
        {
            if (!handlerMap.TryGetValue(rule.RuleType, out var handler)) continue;

            var ruleResult = handler.Apply(rule, input, orderDate);
            if (ruleResult is null) continue;

            // ตรวจสอบว่าหมวดหมู่เดิมถูกใช้ไปแล้วหรือยัง (Highest priority wins)
            if (!appliedCategories.Add(ruleResult.Category)) continue;

            switch (ruleResult.Category)
            {
                case "WeightFee":       weightFee = ruleResult.Amount; break;
                case "RemoteSurcharge": remoteSurcharge = ruleResult.Amount; break;
                case "Discount":        promotionDiscount = ruleResult.Amount; break;
            }

            appliedRules.Add($"{ruleResult.RuleType}:{ruleResult.RuleName}");
            var signedAmount = ruleResult.Category == "Discount" ? -ruleResult.Amount : ruleResult.Amount;
            breakdown.Add(new QuoteBreakdownItem(ruleResult.RuleName, ruleResult.RuleType.ToString(), signedAmount));
        }

        if (!appliedCategories.Contains("WeightFee"))
            warnings.Add($"No WeightTier rule matched for {input.WeightKg} kg");

        // 4. สรุปผลราคาสุดท้าย (Final Calculation)
        var subtotal = BasePrice + weightFee + remoteSurcharge;
        var finalPrice = Math.Max(0m, subtotal - promotionDiscount);

        return new QuoteResponse(BasePrice, breakdown, weightFee, remoteSurcharge, promotionDiscount, finalPrice, appliedRules, warnings);
    }

    private record RemoteZoneSurchargeConfig(List<string> ZoneCodes, decimal SurchargeAmount);
    private record SupportedZoneConfig(List<string> ZoneCodes);
}
