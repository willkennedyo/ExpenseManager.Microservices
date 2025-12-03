namespace ExpenseManager.SubmissionApi.Models;

public class ExpenseOcrRequest
{
    public Guid ExpenseId { get; set; }
    public string ReceiptS3Key { get; set; } = string.Empty;
    public decimal ExpectedAmount { get; set; }
    public DateTime ExpectedDate { get; set; }
    public Dictionary<string, string>? TraceContext { get; set; }
}

