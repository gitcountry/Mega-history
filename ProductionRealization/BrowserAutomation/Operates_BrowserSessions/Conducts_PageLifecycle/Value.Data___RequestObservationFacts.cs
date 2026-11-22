//◆ Scope: What a request-observation window is given to watch, the facts it gives back, and their verdict.
using System;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ BoundInference:
    //◆   From:       ProviderRequestWatch.
    //◆   Warrants:   What the provider may compare on this page's requests: exact method, and the origin and path
    //◆               of the declared http or https address. It carries no expected status.
    internal sealed class ProviderRequestWatch
    {
        internal ProviderRequestWatch(string method, string origin, string path, TimeSpan closeAfter)
        {
            Method = method;
            Origin = origin;
            Path = path;
            CloseAfter = closeAfter;
        }

        internal string Method { get; }
        internal string Origin { get; }
        internal string Path { get; }
        //◆ Invariant:    The window closes at this offset from the original cut's entry.
        internal TimeSpan CloseAfter { get; }
    }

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
        internal RequestObservationFacts(int matches, bool responded, int status, bool reachedClose,
            CommandDetail responseProfile = null)
        {
            Matches = matches;
            Responded = responded;
            Status = status;
            ReachedClose = reachedClose;
            ResponseProfile = responseProfile;
        }

        internal int Matches { get; }
        internal bool Responded { get; }
        internal int Status { get; }
        //◆ Invariant:    True only when the window stayed open until its declared close point.
        internal bool ReachedClose { get; }
        internal CommandDetail ResponseProfile { get; }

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
