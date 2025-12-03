namespace ExpenseManager.Shared.Events;

public class ExpenseSubmitted
{
    public Guid ExpenseId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Category { get; set; } = string.Empty;
    public DateTime SubmittedAt { get; set; }
    
    public Dictionary<string, string> TraceContext { get; set; } = new();
}

