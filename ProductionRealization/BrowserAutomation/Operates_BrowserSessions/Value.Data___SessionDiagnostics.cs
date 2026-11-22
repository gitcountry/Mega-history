//◆ Scope: Carry session console, page-error and first browser policy-denial diagnostics independent of commands.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use one bounded cursor and a dedicated diagnostics standing.
    //◇   Because:    Boundary losses and diagnostics keep independent orders and cannot share a cursor.
    public enum SessionDiagnosticsReadingStatus { Read, Unavailable, Expired, Cancelled }

    public sealed class ReadSessionDiagnosticsRequest
    {
        public ReadSessionDiagnosticsRequest(ExecutionBinding binding, long afterSequence, MonotonicCut cut)
        { Binding = binding; AfterSequence = afterSequence; Cut = cut; }
        public ExecutionBinding Binding { get; }
        //◆ Duty:
        //◆   Actor:      Caller
        //◆   Do:         Supply the last diagnostic sequence already durable. Use zero to read from the first retained
        //◆               event. A read that failed to persist acknowledges nothing.
        public long AfterSequence { get; }
        public MonotonicCut Cut { get; }
    }

    //◆ BoundInference:
    //◆   From:       Retained diagnostic event
    //◆   Warrants:   Sequence identifies one retained callback or first browser policy-denial notification in provider
    //◆               order across pages. Session id and occurrence identify the exact session. Observed is receipt
    //◆               time, null if unread.
    //◆   LeavesOpen: JavaScript emission time and order against another clock domain.
    public sealed class SessionDiagnosticEvent
    {
        public SessionDiagnosticEvent(long sequence, SessionRef session, string kind, string message, int omittedBytes, ObservationTime observed)
        { Sequence = sequence; Session = session; Kind = kind; Message = message; OmittedBytes = omittedBytes; Observed = observed; }
        public long Sequence { get; }
        public SessionRef Session { get; }
        public string Kind { get; }
        public string Message { get; }
        public int OmittedBytes { get; }
        public ObservationTime Observed { get; }
    }

    //◆ BoundInference:
    //◆   From:       Session diagnostics reading
    //◆   Warrants:   Events follow the durable cursor and can outlive retirement. NotApplicable precedes attachment.
    //◆               Observed covers the attached prefix without a recorded loss; Interrupted records a loss in it.
    //◆               An empty Events alone does not establish absence.
    //◆ BoundInference:
    //◆   From:       Diagnostic counters
    //◆   Warrants:   Received counts entered console/page-error callbacks and the first browser policy-denial
    //◆               notification, never all HTTP requests. Dropped counts refused or unaccounted entries; DroppedBytes
    //◆               counts accounted size. CountsExact is false after counter saturation, failed accounting or while
    //◆               console/page-error callbacks act. Positive CallbacksActing leaves an unknown text tail. Drops or
    //◆               acting text callbacks prevent a complete-span claim.
    public sealed class SessionDiagnosticsReading
    {
        public SessionDiagnosticsReading(SessionDiagnosticsReadingStatus status, ImmutableArray<SessionDiagnosticEvent> events,
            long lastSequence, DiagnosticsCollection collection, long received, long dropped, long droppedBytes,
            bool countsExact, int callbacksActing, bool retired)
        {
            Status = status;
            Events = events;
            LastSequence = lastSequence;
            Collection = collection;
            Received = received;
            Dropped = dropped;
            DroppedBytes = droppedBytes;
            CountsExact = countsExact;
            CallbacksActing = callbacksActing;
            Retired = retired;
        }
        public SessionDiagnosticsReadingStatus Status { get; }
        public ImmutableArray<SessionDiagnosticEvent> Events { get; }
        //◆ BoundInference:
        //◆   From:       LastSequence
        //◆   Warrants:   The greatest returned sequence, or the caller’s cursor if no event was returned.
        public long LastSequence { get; }
        public DiagnosticsCollection Collection { get; }
        public long Received { get; }
        public long Dropped { get; }
        public long DroppedBytes { get; }
        public bool CountsExact { get; }
        public int CallbacksActing { get; }
        public bool Retired { get; }
    }
}
