using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;

namespace ExpenseManager.Shared.TraceContext;

public static class TraceContextPropagation
{
    private static readonly TextMapPropagator Propagator = Propagators.DefaultTextMapPropagator;

    public static Dictionary<string, string> ExtractTraceContext()
    {
        var context = new Dictionary<string, string>();
        var activity = Activity.Current;
        
        if (activity != null)
        {
            Propagator.Inject(
                new PropagationContext(activity.Context, Baggage.Current),
                context,
                (carrier, key, value) => carrier[key] = value
            );
        }
        
        return context;
    }

    public static PropagationContext InjectTraceContext(Dictionary<string, string>? traceContext, TextMapPropagator? customPropagator = null)
    {
        if (traceContext == null || !traceContext.Any())
            return default;
        var p = customPropagator ?? Propagator;
        var propagationContext = p.Extract(
            default,
            traceContext,
            (carrier, key) => carrier.TryGetValue(key, out var value) 
                ? new[] { value } 
                : Enumerable.Empty<string>()
        );

        Baggage.Current = propagationContext.Baggage;
        
        if (propagationContext.ActivityContext.IsValid())
        {
            Activity.Current = new Activity("message-processing")
                .SetParentId(propagationContext.ActivityContext.TraceId,
                            propagationContext.ActivityContext.SpanId,
                            propagationContext.ActivityContext.TraceFlags)
                .Start();
        }
        return propagationContext;
    }
}

