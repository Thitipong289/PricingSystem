using PricingSystem.Models;
using PricingSystem.Models.Dtos;
using PricingSystem.Models.Entities;
using System.Text.Json;

namespace PricingSystem.Services.Rules;

/// <summary>
/// มาตรฐานกลางสำหรับตัวจัดการกฎ (Rule Handlers) ทุกประเภท
/// </summary>
public interface IRuleHandler
{
    RuleType RuleType { get; }
    RuleEffect? Apply(RuleEntity rule, QuoteRequest input, DateTime evaluationTime);
}

public record RuleEffect(string RuleName, RuleType RuleType, string Category, decimal Amount);

// --- 1. กฎช่วงน้ำหนัก (Weight Tier) ---
public class WeightTierHandler(JsonSerializerOptions jsonOptions) : IRuleHandler
{
    public RuleType RuleType => RuleType.WeightTier;

    public RuleEffect? Apply(RuleEntity rule, QuoteRequest input, DateTime evaluationTime)
    {
        var weightConfig = JsonSerializer.Deserialize<WeightTierConfig>(rule.ConfigJson, jsonOptions);
        if (weightConfig == null || input.WeightKg < weightConfig.MinWeightKg || input.WeightKg > weightConfig.MaxWeightKg) return null;
        return new RuleEffect(rule.Name, RuleType, "WeightFee", weightConfig.FeeAmount);
    }

    private record WeightTierConfig(decimal MinWeightKg, decimal MaxWeightKg, decimal FeeAmount);
}

// --- 2. กฎพื้นที่ห่างไกล (Remote Zone Surcharge) ---
public class RemoteZoneSurchargeHandler(JsonSerializerOptions jsonOptions) : IRuleHandler
{
    public RuleType RuleType => RuleType.RemoteZoneSurcharge;

    public RuleEffect? Apply(RuleEntity rule, QuoteRequest input, DateTime evaluationTime)
    {
        var zoneConfig = JsonSerializer.Deserialize<RemoteZoneSurchargeConfig>(rule.ConfigJson, jsonOptions);
        if (zoneConfig == null || !zoneConfig.ZoneCodes.Contains(input.DestinationZone, StringComparer.OrdinalIgnoreCase)) return null;
        return new RuleEffect(rule.Name, RuleType, "RemoteSurcharge", zoneConfig.SurchargeAmount);
    }

    private record RemoteZoneSurchargeConfig(List<string> ZoneCodes, decimal SurchargeAmount);
}

// --- 3. กฎโปรโมชั่นช่วงเวลา (Time Window Promotion) ---
public class TimeWindowPromotionHandler(JsonSerializerOptions jsonOptions) : IRuleHandler
{
    public RuleType RuleType => RuleType.TimeWindowPromotion;

    public RuleEffect? Apply(RuleEntity rule, QuoteRequest input, DateTime evaluationTime)
    {
        var promoConfig = JsonSerializer.Deserialize<TimeWindowPromotionConfig>(rule.ConfigJson, jsonOptions);
        if (promoConfig == null) return null;

        // เช็คช่วงวันที่ (UTC Date Range)
        if (promoConfig.WindowStartUtc.HasValue && evaluationTime < promoConfig.WindowStartUtc.Value) return null;
        if (promoConfig.WindowEndUtc.HasValue && evaluationTime > promoConfig.WindowEndUtc.Value) return null;

        // เช็คช่วงชั่วโมง (Hour Range)
        int hour = evaluationTime.Hour;
        if (hour < promoConfig.StartHourInclusive || hour >= promoConfig.EndHourExclusive) return null;

        return new RuleEffect(rule.Name, RuleType, "Discount", promoConfig.DiscountAmount);
    }

    private record TimeWindowPromotionConfig(int StartHourInclusive, int EndHourExclusive, decimal DiscountAmount, DateTime? WindowStartUtc, DateTime? WindowEndUtc);
}

// --- 4. กฎพื้นที่รองรับ (Supported Zone - No Surcharge) ---
public class SupportedZoneHandler(JsonSerializerOptions jsonOptions) : IRuleHandler
{
    public RuleType RuleType => RuleType.SupportedZone;

    public RuleEffect? Apply(RuleEntity rule, QuoteRequest input, DateTime evaluationTime)
    {
        var zoneConfig = JsonSerializer.Deserialize<SupportedZoneConfig>(rule.ConfigJson, jsonOptions);
        if (zoneConfig == null || !zoneConfig.ZoneCodes.Contains(input.DestinationZone, StringComparer.OrdinalIgnoreCase)) return null;
        
        // กฎนี้ใช้แค่ตรวจสอบความถูกต้อง (Validation) ไม่ต้องเพิ่มหรือลดเงิน
        return new RuleEffect(rule.Name, RuleType, "StandardZone", 0m);
    }

    private record SupportedZoneConfig(List<string> ZoneCodes);
}
