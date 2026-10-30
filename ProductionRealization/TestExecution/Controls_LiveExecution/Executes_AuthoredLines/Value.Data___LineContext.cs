// ◆ What a line runs against: binding, grant and frozen settings; the current session is LineStanding's.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class LineContext
    {
        public LineContext(ExecutionBinding binding, WriterGrant grant, OwnedScope scope, LifecycleSettings settings, long arrivalTimestamp, ObservationTime arrival)
        { Binding = binding; Grant = grant; Scope = scope; Settings = settings; ArrivalTimestamp = arrivalTimestamp; Arrival = arrival; }
        public ExecutionBinding Binding { get; }
        public WriterGrant Grant { get; }
        public OwnedScope Scope { get; }
        public LifecycleSettings Settings { get; }
        // [Constraint] the raw timestamp of the one ReadClock reading ExecutionLifecycle took the moment Execute
        //   arrived, before any wait or dispatch (ClockReading.Timestamp). AuthoredLineProtocol stamps the line's
        //   operation cut from it (never from a later time), so a delay before Run spends the line's own budget
        //   instead of extending it; the settlement cut of an obtained answer is stamped separately, when the
        //   operation returns. Process-local, never persisted.
        public long ArrivalTimestamp { get; }
        // [Constraint] that same reading's ClockReading.Observed, copied unchanged (tick, domain, UTC bracket and
        //   precision), never a second arrival read: the line's admission Started and the start its result's Elapsed is
        //   reported from.
        public ObservationTime Arrival { get; }
    }
}
