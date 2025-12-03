namespace ExpenseManager.Shared.Events;

public class ExpenseRiskAnalyzed
{
    public Guid ExpenseId { get; set; }
    public int RiskScore { get; set; }
    public string RiskLevel { get; set; } = string.Empty;
    public DateTime AnalyzedAt { get; set; }
    
    public Dictionary<string, string> TraceContext { get; set; } = new();
}

