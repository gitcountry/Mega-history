//◆ Scope: Judges a declared request's sealed window and states its status detail and body field child detail.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    The detail names the declared method, origin and path, never an observed URL, query, header or
    //◆               body. Its one status cell holds the expected status and, only for a single answered match, the
    //◆               observed one.
    //◆ Invariant:    The body child detail names each declared path with its disposition only. Neither an expected
    //◆               nor an observed body value reaches a cell, the stage or the identity.
    internal static class RequestEvidence
    {
        internal const string StatusColumn = "httpStatus";
        internal const string BodyMatcher = "json-equals";
        internal const string BodyMatches = "body-matches";
        internal const string BodyDiffers = "body-differs";
        internal const string BodyUnavailable = "body-unavailable";
        internal const string NotCompared = "not-compared";
        private const string ObservedPrefix = "observed-request:";
        private const string BodyPrefix = "observed-request-body:";

        //◆ BoundInference:
        //◆   From:       No facts from a completed action's provider answer.
        //◆   Warrants:   The window was never shown to close, so the verdict is NotClosed and can never pass.
        internal static RequestObservationVerdict Verdict(ExpectedRequest declared, RequestObservationFacts facts)
        {
            return facts == null ? RequestObservationVerdict.NotClosed : facts.Verdict(declared.Status);
        }

        internal static CommandDetail Observed(ExpectedRequest declared, RequestObservationFacts facts,
            RequestObservationVerdict verdict)
        {
            bool answered = verdict == RequestObservationVerdict.Observed
                || verdict == RequestObservationVerdict.StatusDiffers;
            Disposition seen = answered ? Disposition.Observed
                : verdict == RequestObservationVerdict.NotObserved ? Disposition.Absent : Disposition.Unavailable;
            var cell = new ComparisonCell(0, StatusColumn, declared.Status.ToString(CultureInfo.InvariantCulture),
                seen, answered ? facts.Status.ToString(CultureInfo.InvariantCulture) : null,
                ObservedComparison.Matcher, verdict == RequestObservationVerdict.Observed);
            return new CommandDetail(ObservedPrefix + declared.Method + " " + declared.Origin + declared.Path, null,
                Stage(verdict), seen, null, ImmutableArray.Create(cell));
        }

        //◆ BoundInference:
        //◆   From:       A declaration naming body paths, and the window's verdict and facts.
        //◆   Warrants:   One child cell per declared path, in order. Only an answered single match is compared;
        //◆               any other verdict, or facts without one observation per path, is NotCompared with every
        //◆               cell Unavailable. A differing or missing member makes BodyDiffers, else an unavailable body
        //◆               makes BodyUnavailable, else BodyMatches. Null when the declaration names no path.
        internal static CommandDetail Body(ExpectedRequest declared, RequestObservationFacts facts,
            RequestObservationVerdict verdict, string parent)
        {
            int count = declared.BodyFields.Length;
            if (count == 0) return null;
            bool answered = verdict == RequestObservationVerdict.Observed
                || verdict == RequestObservationVerdict.StatusDiffers;
            ImmutableArray<BodyFieldObservation> seen = answered ? facts.BodyFields
                : default(ImmutableArray<BodyFieldObservation>);
            bool compared = !seen.IsDefault && seen.Length == count;
            bool differs = false;
            bool unavailable = false;
            var cells = new ComparisonCell[count];
            for (int at = 0; at < count; at++)
            {
                BodyFieldObservation each = compared ? seen[at] : BodyFieldObservation.Unavailable;
                differs |= each == BodyFieldObservation.Differs || each == BodyFieldObservation.Missing;
                unavailable |= each == BodyFieldObservation.Unavailable;
                Disposition disposition = each == BodyFieldObservation.Missing ? Disposition.Absent
                    : each == BodyFieldObservation.Unavailable ? Disposition.Unavailable : Disposition.Observed;
                cells[at] = new ComparisonCell(0, declared.BodyFields[at], null, disposition, null, BodyMatcher,
                    each == BodyFieldObservation.Equal);
            }
            string stage = !compared ? NotCompared : differs ? BodyDiffers
                : unavailable ? BodyUnavailable : BodyMatches;
            Disposition overall = stage == BodyMatches || stage == BodyDiffers ? Disposition.Observed
                : Disposition.Unavailable;
            return new CommandDetail(BodyPrefix + declared.Method + " " + declared.Origin + declared.Path, parent,
                stage, overall, null, ImmutableArray.Create(cells));
        }

        private static string Stage(RequestObservationVerdict verdict)
        {
            switch (verdict)
            {
                case RequestObservationVerdict.Observed: return "observed";
                case RequestObservationVerdict.StatusDiffers: return "status-differs";
                case RequestObservationVerdict.NotObserved: return "not-observed";
                case RequestObservationVerdict.NotAttributable: return "not-attributable";
                case RequestObservationVerdict.NoResponse: return "no-response";
                default: return "not-closed";
            }
        }
    }
}
