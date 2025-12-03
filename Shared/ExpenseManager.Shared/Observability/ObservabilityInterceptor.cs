using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using System.Diagnostics;

namespace ExpenseManager.Shared.Observability;

public class ObservabilityInterceptor(ActivitySource activitySource) : DbCommandInterceptor
{
    private readonly ActivitySource _activitySource = activitySource;

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        StartActivity(command, "SELECT");
        return base.ReaderExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        StartActivity(command, "SELECT");
        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        var operation = GetOperationType(command.CommandText);
        StartActivity(command, operation);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var operation = GetOperationType(command.CommandText);
        StartActivity(command, operation);
        return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
    {
        var activity = Activity.Current;
        if (activity != null && activity.OperationName.StartsWith("Database."))
        {
            activity.SetStatus(ActivityStatusCode.Error, eventData.Exception.Message);
            activity.AddException(eventData.Exception);
        }
        base.CommandFailed(command, eventData);
    }

    public override async Task CommandFailedAsync(
        DbCommand command,
        CommandErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        var activity = Activity.Current;
        if (activity != null && activity.OperationName.StartsWith("Database."))
        {
            activity.SetStatus(ActivityStatusCode.Error, eventData.Exception.Message);
            activity.AddException(eventData.Exception);
        }
        await base.CommandFailedAsync(command, eventData, cancellationToken);
    }

    public override DbDataReader ReaderExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result)
    {
        CompleteActivity(eventData.Duration, result.RecordsAffected);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        CompleteActivity(eventData.Duration, result.RecordsAffected);
        return await base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override int NonQueryExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result)
    {
        CompleteActivity(eventData.Duration, result);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override async ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        CompleteActivity(eventData.Duration, result);
        return await base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void StartActivity(DbCommand command, string operation)
    {
        var activity = _activitySource.StartActivity($"Database.{operation}", ActivityKind.Client);
        
        if (activity != null)
        {
            activity.SetTag("db.system", "postgresql");
            activity.SetTag("db.operation", operation);
            activity.SetTag("db.statement", TruncateStatement(command.CommandText));
            activity.SetTag("db.command_type", command.CommandType.ToString());
            
            if (command.Parameters.Count > 0)
            {
                activity.SetTag("db.parameter_count", command.Parameters.Count);
            }
        }
    }

    private void CompleteActivity(TimeSpan duration, int rowsAffected)
    {
        var activity = Activity.Current;
        if (activity != null && activity.OperationName.StartsWith("Database."))
        {
            activity.SetTag("db.duration_ms", duration.TotalMilliseconds);
            activity.SetTag("db.rows_affected", rowsAffected);
            
            // Detectar queries lentas
            if (duration.TotalMilliseconds > 100)
            {
                activity.AddEvent(new ActivityEvent("SlowQuery",
                    tags: new ActivityTagsCollection
                    {
                        { "threshold_ms", 100 },
                        { "actual_ms", duration.TotalMilliseconds }
                    }));
            }
        }
    }

    private static string GetOperationType(string sql)
    {
        var upper = sql.TrimStart().ToUpperInvariant();
        if (upper.StartsWith("SELECT")) return "SELECT";
        if (upper.StartsWith("INSERT")) return "INSERT";
        if (upper.StartsWith("UPDATE")) return "UPDATE";
        if (upper.StartsWith("DELETE")) return "DELETE";
        return "OTHER";
    }

    private static string TruncateStatement(string statement, int maxLength = 500)
    {
        if (statement.Length <= maxLength) return statement;
        return statement.Substring(0, maxLength) + "...";
    }
}

