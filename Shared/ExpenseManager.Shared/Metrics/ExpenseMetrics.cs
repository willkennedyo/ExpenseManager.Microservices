using System.Diagnostics.Metrics;

namespace ExpenseManager.Shared.Metrics;

public class ExpenseMetrics
{
    private readonly Meter _meter;
    
    // Counters
    private readonly Counter<long> _expensesSubmitted;
    private readonly Counter<long> _expensesValidated;
    private readonly Counter<long> _expensesApproved;
    private readonly Counter<long> _expensesRejected;
    private readonly Counter<long> _notificationsSent;
    private readonly Counter<long> _paymentsProcessed;
    private readonly Counter<long> _analyticsEventsProcessed;
    
    // Histograms
    private readonly Histogram<double> _expenseAmount;
    private readonly Histogram<double> _validationDuration;
    private readonly Histogram<double> _riskAnalysisDuration;
    private readonly Histogram<double> _approvalDecisionDuration;
    private readonly Histogram<double> _paymentDuration;
    
    // Observable Gauge
    private readonly ObservableGauge<int> _riskScoreCurrent;
    private int _currentRiskScore;
    
    // Health Status
    private readonly ObservableGauge<int> _healthStatus;
    private int _currentHealthStatus = 1; // 1=Healthy, 0=Unhealthy
    
    // Slow Queries
    private readonly Counter<long> _slowQueries;

    public ExpenseMetrics()
    {
        _meter = new Meter("expensemanager.metrics", "1.0.0");
        
        // Initialize Counters
        _expensesSubmitted = _meter.CreateCounter<long>(
            "expensemanager.expenses.submitted.total",
            description: "Total number of expenses submitted");
        
        _expensesValidated = _meter.CreateCounter<long>(
            "expensemanager.expenses.validated.total",
            description: "Total number of expenses validated");
        
        _expensesApproved = _meter.CreateCounter<long>(
            "expensemanager.expenses.approved.total",
            description: "Total number of expenses approved");
        
        _expensesRejected = _meter.CreateCounter<long>(
            "expensemanager.expenses.rejected.total",
            description: "Total number of expenses rejected");
        
        _notificationsSent = _meter.CreateCounter<long>(
            "expensemanager.notifications.sent.total",
            description: "Total number of notifications sent");
        
        _paymentsProcessed = _meter.CreateCounter<long>(
            "expensemanager.payments.processed.total",
            description: "Total number of payments processed");
        
        _analyticsEventsProcessed = _meter.CreateCounter<long>(
            "expensemanager.analytics.events.processed.total",
            description: "Total number of analytics events processed");
        
        // Initialize Histograms
        _expenseAmount = _meter.CreateHistogram<double>(
            "expensemanager.expense.amount",
            unit: "currency",
            description: "Distribution of expense amounts");
        
        _validationDuration = _meter.CreateHistogram<double>(
            "expensemanager.validation.duration",
            unit: "s",
            description: "Duration of expense validation");
        
        _riskAnalysisDuration = _meter.CreateHistogram<double>(
            "expensemanager.risk_analysis.duration",
            unit: "s",
            description: "Duration of risk analysis");
        
        _approvalDecisionDuration = _meter.CreateHistogram<double>(
            "expensemanager.approval.decision.duration",
            unit: "s",
            description: "Duration of approval decision");
        
        _paymentDuration = _meter.CreateHistogram<double>(
            "expensemanager.payment.duration",
            unit: "s",
            description: "Duration of payment processing");
        
        // Initialize Observable Gauge
        _riskScoreCurrent = _meter.CreateObservableGauge(
            "expensemanager.risk.score.current",
            () => _currentRiskScore,
            description: "Current risk score being processed");
        
        // Initialize Health Status
        _healthStatus = _meter.CreateObservableGauge(
            "expensemanager.service.health.status",
            () => _currentHealthStatus,
            description: "Service health status (1=healthy, 0=unhealthy)");
        
        // Initialize Slow Queries Counter
        _slowQueries = _meter.CreateCounter<long>(
            "expensemanager.database.slow_queries.total",
            description: "Total number of slow database queries (>100ms)");
    }
    
    // Expense Submission
    public void RecordExpenseSubmitted(string category, string userId)
    {
        _expensesSubmitted.Add(1, 
            new KeyValuePair<string, object?>("category", category),
            new KeyValuePair<string, object?>("user_id", userId));
    }
    
    public void RecordExpenseAmount(double amount, string category)
    {
        _expenseAmount.Record(amount,
            new KeyValuePair<string, object?>("category", category));
    }
    
    // Validation
    public void RecordExpenseValidated(bool isValid, string category)
    {
        _expensesValidated.Add(1,
            new KeyValuePair<string, object?>("valid", isValid.ToString().ToLower()),
            new KeyValuePair<string, object?>("category", category));
    }
    
    public void RecordValidationDuration(double durationSeconds, bool isValid)
    {
        _validationDuration.Record(durationSeconds,
            new KeyValuePair<string, object?>("valid", isValid.ToString().ToLower()));
    }
    
    // Risk Analysis
    public void RecordRiskAnalysisDuration(double durationSeconds, string riskLevel)
    {
        _riskAnalysisDuration.Record(durationSeconds,
            new KeyValuePair<string, object?>("risk_level", riskLevel));
    }
    
    public void UpdateRiskScore(int score)
    {
        _currentRiskScore = score;
    }
    
    // Approval
    public void RecordExpenseApproved(string riskLevel)
    {
        _expensesApproved.Add(1,
            new KeyValuePair<string, object?>("risk_level", riskLevel));
    }
    
    public void RecordExpenseRejected(string reason)
    {
        _expensesRejected.Add(1,
            new KeyValuePair<string, object?>("reason", reason));
    }
    
    public void RecordApprovalDecisionDuration(double durationSeconds, bool approved)
    {
        _approvalDecisionDuration.Record(durationSeconds,
            new KeyValuePair<string, object?>("approved", approved.ToString().ToLower()));
    }
    
    // Notifications
    public void RecordNotificationSent(string notificationType, bool success)
    {
        _notificationsSent.Add(1,
            new KeyValuePair<string, object?>("type", notificationType),
            new KeyValuePair<string, object?>("success", success.ToString().ToLower()));
    }
    
    // Payments
    public void RecordPaymentProcessed(bool success, string? errorReason = null)
    {
        _paymentsProcessed.Add(1,
            new KeyValuePair<string, object?>("success", success.ToString().ToLower()),
            new KeyValuePair<string, object?>("error_reason", errorReason ?? "none"));
    }
    
    public void RecordPaymentDuration(double durationSeconds, bool success)
    {
        _paymentDuration.Record(durationSeconds,
            new KeyValuePair<string, object?>("success", success.ToString().ToLower()));
    }
    
    // Analytics
    public void RecordAnalyticsEventProcessed(string eventType)
    {
        _analyticsEventsProcessed.Add(1,
            new KeyValuePair<string, object?>("event_type", eventType));
    }
    
    // Health Status
    public void UpdateHealthStatus(bool isHealthy)
    {
        _currentHealthStatus = isHealthy ? 1 : 0;
    }
    
    // Slow Queries
    public void RecordSlowQuery(string operation)
    {
        _slowQueries.Add(1,
            new KeyValuePair<string, object?>("operation", operation));
    }
}

