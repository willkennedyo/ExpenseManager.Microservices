namespace ExpenseManager.Shared.Events;

public class ExpenseFinalized
{
    public Guid ExpenseId { get; set; }
    public decimal Amount { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime FinalizedAt { get; set; }
    
    public Dictionary<string, string> TraceContext { get; set; } = new();
}

