using System.Diagnostics;

namespace ExpenseManager.Shared.Tracing;

public static class ActivitySources
{
    public const string ExpenseSource = "ExpenseManager.Expenses";
    public static readonly ActivitySource ExpenseActivitySource = new(ExpenseSource);
}

