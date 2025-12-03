namespace ExpenseManager.VerificationWorker.Services;

public class VerificationResult
{
    public bool IsMatch { get; set; }
    public string? Notes { get; set; }
    public decimal Confidence { get; set; }
}

