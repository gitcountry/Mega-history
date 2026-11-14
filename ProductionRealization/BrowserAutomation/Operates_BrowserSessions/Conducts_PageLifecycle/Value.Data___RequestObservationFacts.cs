//◆ Scope: The facts one sealed request-observation window gives the page lifecycle, and their verdict.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum RequestObservationVerdict
    {
        Observed, StatusDiffers, NotObserved, NotAttributable, NoResponse, NotClosed
    }

    //◆ BoundInference:
    //◆   From:       Matches, Responded and Status.
    //◆   Warrants:   How many requests the provider judged matching while the window was open, saturating, and the
    //◆               first match's response status once it responded.
    //◆   LeavesOpen: Which page action started a matching request.
    internal sealed class RequestObservationFacts
    {
        internal RequestObservationFacts(int matches, bool responded, int status, bool reachedClose)
        {
            Matches = matches;
            Responded = responded;
            Status = status;
            ReachedClose = reachedClose;
        }

        internal int Matches { get; }
        internal bool Responded { get; }
        internal int Status { get; }
        //◆ Invariant:    True only when the window stayed open until its declared close point.
        internal bool ReachedClose { get; }

        //◆ Invariant:    Only a window that reached its close point with exactly one match and that match's response
        //◆               decides on status. Zero matches by the close point is NotObserved. Every other case is
        //◆               unknown, never a pass or a failure.
        internal RequestObservationVerdict Verdict(int expectedStatus)
        {
            if (!ReachedClose) return RequestObservationVerdict.NotClosed;
            if (Matches == 0) return RequestObservationVerdict.NotObserved;
            if (Matches > 1) return RequestObservationVerdict.NotAttributable;
            if (!Responded) return RequestObservationVerdict.NoResponse;
            return Status == expectedStatus ? RequestObservationVerdict.Observed : RequestObservationVerdict.StatusDiffers;
        }
    }
}
