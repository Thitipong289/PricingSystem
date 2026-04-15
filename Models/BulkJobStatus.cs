namespace PricingSystem.Models;

public enum BulkJobStatus
{
    Pending = 1,
    Processing = 2,
    Completed = 3,
    Failed = 4,
    /// <summary>ประมวลผลจบแล้ว แต่มีบางแถว error (ดูรายละเอียดต่อ row ใน result)</summary>
    CompletedWithErrors = 5
}
