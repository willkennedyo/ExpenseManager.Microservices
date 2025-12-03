using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ExpenseManager.Shared.TraceContext
{
    public class AWSTraceContextPropagator : TextMapPropagator
    {
        public override ISet<string> Fields => new HashSet<string> { "traceparent", "tracestate" };

        public override PropagationContext Extract<T>(PropagationContext context, T carrier, Func<T, string, IEnumerable<string>?> getter)
        {
            if (context.ActivityContext.IsValid())
            {
                return context;
            }

            if (carrier == null)
            {
                return context;
            }

            if (getter == null)
            {
                return context;
            }

            var traceParentCollection = getter(carrier, "traceparent");
            var traceParent = traceParentCollection?.FirstOrDefault();

            if (traceParent == null)
            {
                return context;
            }

            var traceStateCollection = getter(carrier, "tracestate");
            var traceState = traceStateCollection?.FirstOrDefault();

            var result = ActivityContext.Parse(traceParent, traceState);
            if (!result.IsValid())
            {
                return context;
            }

            return new PropagationContext(result, default);
        }

        public override void Inject<T>(PropagationContext context, T carrier, Action<T, string, string> setter)
        {
            if (context.ActivityContext.TraceId == default || context.ActivityContext.SpanId == default)
            {
                return;
            }

            var traceParent = $"00-{context.ActivityContext.TraceId}-{context.ActivityContext.SpanId}-{(context.ActivityContext.TraceFlags == ActivityTraceFlags.Recorded ? "01" : "00")}";
            setter(carrier, "traceparent", traceParent);

            var traceState = context.ActivityContext.TraceState;
            if (!string.IsNullOrEmpty(traceState))
            {
                setter(carrier, "tracestate", traceState);
            }
        }
    }
}

