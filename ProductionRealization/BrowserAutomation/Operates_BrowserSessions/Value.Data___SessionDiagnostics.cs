//◆ Scope:        Carry asynchronous session console and page-error observations independent of commands.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    //◆ Best-known arts: cursor-acknowledged delivery; bounded buffers; explicit collection standing.
    //◇ Minimal sufficiency: one cursored read replaces a log store, a scheduler and a generic event bus.
    //◇ Reason:
    //◇   Choice:     Use a dedicated diagnostics standing.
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

    //◆ Meaning:
    //◆   From:       Retained diagnostic event
    //◆   Warrants:   Sequence identifies one callback in the provider’s order across all its pages. Session id and
    //◆               occurrence identify its exact page session. Observed is receipt time, or null when unread.
    //◆   Excludes:   JavaScript emission time or order against another clock domain.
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

    //◆ Meaning:
    //◆   From:       Session diagnostics reading
    //◆   Warrants:   Events follow the durable cursor and can outlive retirement. Observed means a callback was taken
    //◆               and no loss or disconnect was observed. Interrupted records observed loss or disconnect after
    //◆               collection began. NotCollected means no console or page-error callback was taken.
    //◆   Excludes:   A claim that nothing happened when Events is empty.
    //◆ Meaning:
    //◆   From:       Diagnostic counters
    //◆   Warrants:   Received counts entered callbacks, Dropped counts refused or unaccounted callbacks, and
    //◆               DroppedBytes counts their accounted size. CountsExact is false after saturation, failed accounting
    //◆               or while callbacks act. Positive CallbacksActing means the reading has an unknown tail.
    //◆   Excludes:   A complete span when drops or an active tail are reported.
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
        //◆ Meaning:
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
