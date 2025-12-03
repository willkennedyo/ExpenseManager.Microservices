namespace ExpenseManager.VerificationWorker.Models;

public class OcrCompleted
{
    public Guid ExpenseId { get; set; }
    public decimal? Amount { get; set; }
    public DateTime? Date { get; set; }
    public decimal Confidence { get; set; }
    public Dictionary<string, string>? TraceContext { get; set; }
}

