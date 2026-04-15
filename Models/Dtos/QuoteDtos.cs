namespace PricingSystem.Models.Dtos;

public record QuoteRequest(
    string DestinationZone,
    decimal WeightKg,
    DateTime? OrderDateUtc);

public record QuoteResponse(
    decimal BasePrice,
    List<QuoteBreakdownItem> Breakdown,
    decimal WeightFee,
    decimal RemoteSurcharge,
    decimal PromotionDiscount,
    decimal FinalPrice,
    List<string> AppliedRules,
    List<string> Warnings);

public record QuoteBreakdownItem(
    string Rule,
    string Type,
    decimal Amount);

/// <param name="Error">ถ้าแถวนี้คำนวณไม่ได้ — มีข้อความ error; ถ้าสำเร็จเป็น null</param>
public record BulkQuoteResult(int Index, QuoteRequest Input, QuoteResponse? Result, string? Error);
