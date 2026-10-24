// ◆ What a line runs against: binding, grant and frozen settings; the current session is LineStanding's.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class LineContext
    {
        public LineContext(ExecutionBinding binding, WriterGrant grant, OwnedScope scope, LifecycleSettings settings, long arrivalTimestamp)
        { Binding = binding; Grant = grant; Scope = scope; Settings = settings; ArrivalTimestamp = arrivalTimestamp; }
        public ExecutionBinding Binding { get; }
        public WriterGrant Grant { get; }
        public OwnedScope Scope { get; }
        public LifecycleSettings Settings { get; }
        // [Constraint] the process TimeProvider's timestamp taken by ExecutionLifecycle the moment Execute arrived,
        //   before any wait or dispatch. AuthoredLineProtocol stamps the line's one cut from it (never from a later
        //   time), so a delay before Run spends the line's own budget instead of extending it.
        public long ArrivalTimestamp { get; }
    }
}
