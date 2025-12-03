namespace ExpenseManager.VerificationWorker.Models;

public class OcrResult
{
    public string ExpenseId { get; set; } = string.Empty;
    public string? ReceiptKey { get; set; }
    public decimal? TotalAmount { get; set; }
    public string? VendorName { get; set; }
    public DateTime? Date { get; set; }
    public decimal Confidence { get; set; }
    public DateTime ProcessedAt { get; set; }
    public string RawData { get; set; } = string.Empty;
}

