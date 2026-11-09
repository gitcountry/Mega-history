//◆ Scope:        Immutable counts from one bounded browser-diagnostic window, never a network-completeness claim.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ConsoleWindowCounts
    {
        internal ConsoleWindowCounts(long received, long retained, long dropped, long droppedBytes, int bytes, bool exact)
        { Received = received; Retained = retained; Dropped = dropped; DroppedBoundedBytes = droppedBytes; RetainedBytes = bytes; Exact = exact; }
        internal long Received { get; }
        internal long Retained { get; }
        internal long Dropped { get; }
        internal long DroppedBoundedBytes { get; }
        internal int RetainedBytes { get; }
        internal bool Exact { get; }
    }

    internal sealed class HttpWindowCounts
    {
        internal HttpWindowCounts(long received, long retained, long dropped, long malformed, long nonHttp, long excluded, int bytes, bool exact)
        { Received = received; Retained = retained; Dropped = dropped; Malformed = malformed; ExcludedNonHttp = nonHttp; ExcludedByStatus = excluded; RetainedBytes = bytes; Exact = exact; }
        internal long Received { get; }
        internal long Retained { get; }
        internal long Dropped { get; }
        internal long Malformed { get; }
        internal long ExcludedNonHttp { get; }
        internal long ExcludedByStatus { get; }
        internal int RetainedBytes { get; }
        internal bool Exact { get; }
    }

}
