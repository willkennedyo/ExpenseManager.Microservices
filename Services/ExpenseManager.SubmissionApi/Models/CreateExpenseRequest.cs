namespace ExpenseManager.SubmissionApi.Models;

public class CreateExpenseRequest
{
    public string UserId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Category { get; set; } = string.Empty;
    public DateTime? OccurredAt { get; set; }
}

