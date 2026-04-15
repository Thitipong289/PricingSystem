using System.Text.Json;
using PricingSystem.Models.Entities;

namespace PricingSystem.Models.Dtos;

public record RuleUpsertRequest(
    string Name,
    RuleType RuleType,
    int Priority,
    DateTime? EffectiveFromUtc,
    DateTime? EffectiveToUtc,
    bool IsActive,
    JsonElement Config)
{
    public RuleEntity ToEntity()
    {
        return new RuleEntity
        {
            Id = Guid.NewGuid(),
            Name = Name.Trim(),
            RuleType = RuleType,
            Priority = Priority,
            EffectiveFromUtc = EffectiveFromUtc,
            EffectiveToUtc = EffectiveToUtc,
            IsActive = IsActive,
            ConfigJson = Config.GetRawText(),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
    }
}

public record RuleResponse(
    Guid Id,
    string Name,
    RuleType RuleType,
    int Priority,
    DateTime? EffectiveFromUtc,
    DateTime? EffectiveToUtc,
    bool IsActive,
    JsonElement Config,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static RuleResponse FromEntity(RuleEntity entity)
    {
        var config = JsonDocument.Parse(entity.ConfigJson).RootElement.Clone();
        return new RuleResponse(
            entity.Id,
            entity.Name,
            entity.RuleType,
            entity.Priority,
            entity.EffectiveFromUtc,
            entity.EffectiveToUtc,
            entity.IsActive,
            config,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
    }
}

// WindowStartUtc / WindowEndUtc: optional ช่วงวันที่ UTC (inclusive ตาม calendar date); ถ้าไม่ระบุทั้งคู่ = ใช้แค่ช่วงชั่วโมงทุกวัน
public record TimeWindowPromotionConfig(
    int StartHourInclusive,
    int EndHourExclusive,
    decimal DiscountAmount,
    DateTime? WindowStartUtc = null,
    DateTime? WindowEndUtc = null);
public record RemoteZoneSurchargeConfig(List<string> ZoneCodes, decimal SurchargeAmount);
public record WeightTierConfig(decimal MinWeightKg, decimal MaxWeightKg, decimal FeeAmount);
public record ValidationResult(bool IsValid, string? ErrorMessage = null);
