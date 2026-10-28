// ◆ Per-owned-leaf cleanup facts; identifiers and fixed reason codes contain no physical path or profile content.
namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public enum BrowserProfileCleanupStatus { Pending, Removed, AlreadyAbsent, Retained }

    public sealed class BrowserProfileCleanup
    {
        public BrowserProfileCleanup(string leafId, BrowserProfileCleanupStatus status, string reason)
        { LeafId = leafId; Status = status; Reason = reason; }
        public string LeafId { get; }
        public BrowserProfileCleanupStatus Status { get; }
        public string Reason { get; }
    }
}
