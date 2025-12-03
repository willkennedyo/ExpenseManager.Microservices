namespace ExpenseManager.Shared.Events;

public class ExpenseValidated
{
    public Guid ExpenseId { get; set; }
    public bool IsValid { get; set; }
    public List<string> ValidationErrors { get; set; } = new();
    public DateTime ValidatedAt { get; set; }
    
    public Dictionary<string, string> TraceContext { get; set; } = new();
}

