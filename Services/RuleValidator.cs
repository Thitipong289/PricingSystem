using System.Text.Json;
using PricingSystem.Models;
using PricingSystem.Models.Dtos;

namespace PricingSystem.Services;

public static class RuleValidator
{
    public static ValidationResult Validate(RuleUpsertRequest request, JsonSerializerOptions jsonOptions)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return new ValidationResult(false, "Rule name is required.");
        }

        if (request.EffectiveFromUtc.HasValue && request.EffectiveToUtc.HasValue &&
            request.EffectiveFromUtc > request.EffectiveToUtc)
        {
            return new ValidationResult(false, "effective_from_utc must be <= effective_to_utc.");
        }

        try
        {
            switch (request.RuleType)
            {
                case RuleType.TimeWindowPromotion:
                    var promo = request.Config.Deserialize<TimeWindowPromotionConfig>(jsonOptions);
                    if (promo is null || promo.StartHourInclusive < 0 || promo.StartHourInclusive > 23 ||
                        promo.EndHourExclusive < 1 || promo.EndHourExclusive > 24 ||
                        promo.StartHourInclusive >= promo.EndHourExclusive || promo.DiscountAmount < 0)
                    {
                        return new ValidationResult(false, "Invalid TimeWindowPromotion config.");
                    }

                    if (promo.WindowStartUtc.HasValue && promo.WindowEndUtc.HasValue &&
                        promo.WindowStartUtc.Value.Date > promo.WindowEndUtc.Value.Date)
                    {
                        return new ValidationResult(false, "TimeWindowPromotion window_start_utc date must be <= window_end_utc date.");
                    }

                    break;
                case RuleType.RemoteZoneSurcharge:
                    var remote = request.Config.Deserialize<RemoteZoneSurchargeConfig>(jsonOptions);
                    if (remote is null || remote.SurchargeAmount < 0 || remote.ZoneCodes.Count == 0)
                    {
                        return new ValidationResult(false, "RemoteZoneSurcharge must have positive SurchargeAmount and at least one zone code.");
                    }

                    break;
                case RuleType.WeightTier:
                    var tier = request.Config.Deserialize<WeightTierConfig>(jsonOptions);
                    if (tier is null || tier.MinWeightKg < 0 || tier.MaxWeightKg <= tier.MinWeightKg || tier.FeeAmount < 0)
                    {
                        return new ValidationResult(false, "Invalid WeightTier config.");
                    }

                    break;
                case RuleType.SupportedZone:
                    var supported = request.Config.Deserialize<SupportedZoneConfig>(jsonOptions);
                    if (supported is null || supported.ZoneCodes.Count == 0)
                    {
                        return new ValidationResult(false, "SupportedZone must have at least one zone code.");
                    }

                    break;
                default:
                    return new ValidationResult(false, "Unsupported rule type.");
            }
        }
        catch
        {
            return new ValidationResult(false, "Invalid rule config JSON.");
        }

        return new ValidationResult(true);
    }

    private record TimeWindowPromotionConfig(int StartHourInclusive, int EndHourExclusive, decimal DiscountAmount, DateTime? WindowStartUtc, DateTime? WindowEndUtc);
    private record RemoteZoneSurchargeConfig(List<string> ZoneCodes, decimal SurchargeAmount);
    private record WeightTierConfig(decimal MinWeightKg, decimal MaxWeightKg, decimal FeeAmount);
    private record SupportedZoneConfig(List<string> ZoneCodes);
}
