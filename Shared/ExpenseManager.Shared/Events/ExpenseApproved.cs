namespace ExpenseManager.Shared.Events;

public class ExpenseApproved
{
    public Guid ExpenseId { get; set; }
    public bool IsApproved { get; set; }
    public string ApprovalReason { get; set; } = string.Empty;
    public DateTime ApprovedAt { get; set; }
    
    public Dictionary<string, string> TraceContext { get; set; } = new();
}

