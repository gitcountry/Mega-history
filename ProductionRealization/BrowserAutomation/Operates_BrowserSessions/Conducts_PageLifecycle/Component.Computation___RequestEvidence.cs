//◆ Scope: Judges a declared request's sealed window and states its one status detail.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    The detail names the declared method, origin and path, never an observed URL, query, header or
    //◆               body. Its one status cell holds the expected status and, only for a single answered match, the
    //◆               observed one.
    internal static class RequestEvidence
    {
        internal const string StatusColumn = "httpStatus";
        private const string ObservedPrefix = "observed-request:";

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
