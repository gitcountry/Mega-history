//◆ Scope: What a request-observation window is given to watch, the facts it gives back, and their verdict.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ BoundInference:
    //◆   From:       ProviderRequestWatch.
    //◆   Warrants:   What the provider may compare on this page's requests: exact method, the origin and path of
    //◆               the declared http or https address, and each declared body path with its expected JSON value,
    //◆               compared on the one attributed match only. It carries no expected status.
    internal sealed class ProviderRequestWatch
    {
        internal ProviderRequestWatch(string method, string origin, string path, TimeSpan closeAfter,
            ImmutableArray<string> bodyFields = default(ImmutableArray<string>),
            ImmutableArray<string> bodyLiterals = default(ImmutableArray<string>))
        {
            Method = method;
            Origin = origin;
            Path = path;
            CloseAfter = closeAfter;
            BodyFields = bodyFields.IsDefault ? ImmutableArray<string>.Empty : bodyFields;
            BodyLiterals = bodyLiterals.IsDefault ? ImmutableArray<string>.Empty : bodyLiterals;
        }

        internal string Method { get; }
        internal string Origin { get; }
        internal string Path { get; }
        //◆ Invariant:    The window closes at this offset from the original cut's entry.
        internal TimeSpan CloseAfter { get; }
        internal ImmutableArray<string> BodyFields { get; }
        //◆ Invariant:    One protected expected JSON value per body path, in the same order. Never recorded.
        internal ImmutableArray<string> BodyLiterals { get; }
    }

    internal enum RequestObservationVerdict
    {
        Observed, StatusDiffers, NotObserved, NotAttributable, NoResponse, NotClosed
    }

    //◆ BoundInference:
    //◆   From:       One BodyFieldObservation.
    //◆   Warrants:   Equal and Differs: the named member exists and its value equals, or does not equal, the declared
    //◆               literal. Missing: the body is one JSON value without that member. Unavailable: the body was
    //◆               absent, over its bound, not one unambiguous JSON value, or unreadable; it states nothing about
    //◆               the member.
    internal enum BodyFieldObservation { Equal, Differs, Missing, Unavailable }

    //◆ BoundInference:
    //◆   From:       Matches, Responded and Status.
    //◆   Warrants:   How many requests the provider judged matching while the window was open, saturating, and the
    //◆               first match's response status once it responded.
    //◆   LeavesOpen: Which page action started a matching request.
    //◆ BoundInference:
    //◆   From:       BodyFields.
    //◆   Warrants:   One observation per declared body path, in declared order, for the one attributed match of a
    //◆               window that reached its close point. Missing (default) when no body was compared.
    internal sealed class RequestObservationFacts
    {
        internal RequestObservationFacts(int matches, bool responded, int status, bool reachedClose,
            CommandDetail responseProfile = null,
            ImmutableArray<BodyFieldObservation> bodyFields = default(ImmutableArray<BodyFieldObservation>))
        {
            Matches = matches;
            Responded = responded;
            Status = status;
            ReachedClose = reachedClose;
            ResponseProfile = responseProfile;
            BodyFields = bodyFields;
        }

        internal int Matches { get; }
        internal bool Responded { get; }
        internal int Status { get; }
        //◆ Invariant:    True only when the window stayed open until its declared close point.
        internal bool ReachedClose { get; }
        internal CommandDetail ResponseProfile { get; }
        internal ImmutableArray<BodyFieldObservation> BodyFields { get; }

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
