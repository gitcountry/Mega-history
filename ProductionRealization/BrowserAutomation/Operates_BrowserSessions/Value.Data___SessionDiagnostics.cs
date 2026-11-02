//◆ Asynchronous session console and page-error observations, owned by time, never by a command.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    //◆ Best-known arts: cursor-acknowledged delivery; bounded buffers; explicit collection standing.
    //◇ Minimal sufficiency: one cursored read replaces a log store, a scheduler and a generic event bus.
    //◆ Deliberately its own status, not BoundaryReadingStatus: a loss and a diagnostic are different
    //◆  observations with independent orders, and one enum shared between them would invite one shared cursor.
    public enum SessionDiagnosticsReadingStatus { Read, Unavailable, Expired, Cancelled }

    public sealed class ReadSessionDiagnosticsRequest
    {
        public ReadSessionDiagnosticsRequest(ExecutionBinding binding, long afterSequence, MonotonicCut cut)
        { Binding = binding; AfterSequence = afterSequence; Cut = cut; }
        public ExecutionBinding Binding { get; }
        //◆ the last diagnostic sequence the caller has made durable; 0 reads from the first retained event.
        //◆  Presenting it is the caller's acknowledgement of everything at or below it: only that releases the
        //◆  producer's retention and its byte budget, so an unacknowledged event is never dropped for a reader
        //◆  that merely read it once and then failed to persist it.
        public long AfterSequence { get; }
        public MonotonicCut Cut { get; }
    }

    //◆ One received callback, with the receipt reading of the observer that took it and the exact session
    //◆  (id and occurrence) whose page produced it. Sequence is the producer's own stamp over all of its pages,
    //◆  in first-observed order, and is the event's identity: no second identifier is minted for it.
    //◆ Observed is null when no clock reading was obtained for that callback. It is a receipt time, never a
    //◆  JavaScript emission time, and carries no claim of order against another clock domain.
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

    //◆ The events retained after the caller's cursor, in first-observed order, with the standing that
    //◆  qualifies them. An empty Events is never by itself a claim that nothing happened: Collection,
    //◆  CallbacksActing and the drop counts are what say whether this reading covers the span.
    //◆ Collection: Observed when a page was attached and no loss or disconnect was observed; Interrupted
    //◆  when one was; NotCollected when no console callback was ever attached. Received counts every callback
    //◆  this producer entered, Dropped those its budget refused or that failed before admission, and
    //◆  DroppedBytes their accounted size; CountsExact is false once a counter saturated or a callback was lost
    //◆  before accounting. Dropped is a disclosed omission, never silence.
    //◆ CallbacksActing is the number of console callbacks inside the producer at the reading: a positive
    //◆  value means this reading has an explicitly unknown tail, not a complete one.
    //◆ Retired records that the browser was retired; retention outlives it and stays readable, so a
    //◆  reading after retirement is still a reading and not an absence.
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
        //◆ the highest sequence in Events, or the caller's own cursor when none was returned.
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
