using PricingSystem.Models;

namespace PricingSystem.Models.Entities;

public class BulkJobEntity
{
    public Guid Id { get; set; }
    public BulkJobStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string InputJson { get; set; } = "[]";
    public string? ResultJson { get; set; }
    public string? ErrorMessage { get; set; }
}
