namespace ExpenseManager.VerificationWorker.Models;

public class Expense
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime SubmittedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? FinalizedAt { get; set; }
    
    // Receipt and verification fields
    public DateTime? OccurredAt { get; set; }
    public string? ReceiptS3Key { get; set; }
    public bool HasReceipt { get; set; }
    public bool? IsVerified { get; set; }
    public string? VerificationNotes { get; set; }
    public DateTime? VerifiedAt { get; set; }
}

