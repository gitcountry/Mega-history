//◆ Scope: Compose HTTP request identity and status comparisons without carrying private response values.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    The detail names GET, the checked origin and the authored path, never a query, header or body.
    //◆               Its one status cell holds the expected status and, only for an answer with a status, the
    //◆               observed one.
    internal static class HttpStatusCheck
    {
        private const string Prefix = "api-request:GET ";

        //◆ Invariant:    One rooted path with no query, fragment, backslash, space or control character, no value, and
        //◆               exactly one canonical status from 100 to 599.
        internal static bool Checkable(string path, string value, ImmutableArray<string> expected)
        {
            return RootedPath(path) && string.IsNullOrEmpty(value) && !expected.IsDefault && expected.Length == 1
                && CanonicalStatus(expected[0]);
        }

        internal static bool Equal(string expected, HttpStatusCheckFacts facts)
        {
            return facts != null && expected == facts.Status.ToString(CultureInfo.InvariantCulture);
        }

        internal static ImmutableArray<string> ServerInputs(ServerRequestMethod method, string path, string body)
        { return ImmutableArray.Create(((int)method).ToString(CultureInfo.InvariantCulture), path, body); }

        //◆ BoundInference:
        //◆   From:       No facts from a completed check's provider answer.
        //◆   Warrants:   No status was shown, so the cell is unavailable and the origin is left out of the identity.
        internal static CommandDetail Detail(string path, string expected, HttpStatusCheckFacts facts)
        { return StatusDetail(Prefix + (facts == null ? "" : facts.Origin) + path, expected, facts); }

        internal static CommandDetail ServerDetail(string expected, HttpStatusCheckFacts facts)
        {
            string identity = facts == null ? "server-answer" : "server-answer:" + facts.ServerAdmissionId;
            return StatusDetail(identity, expected, facts);
        }

        private static CommandDetail StatusDetail(string identity, string expected, HttpStatusCheckFacts facts)
        {
            bool answered = facts != null;
            bool matched = Equal(expected, facts);
            Disposition seen = answered ? Disposition.Observed : Disposition.Unavailable;
            var cell = new ComparisonCell(0, RequestEvidence.StatusColumn, expected, seen,
                answered ? facts.Status.ToString(CultureInfo.InvariantCulture) : null,
                expected == null ? null : ObservedComparison.Matcher,
                matched);
            return new CommandDetail(identity, null,
                !answered ? "no-status" : expected == null ? "answered" : matched ? "status-equal" : "status-differs", seen, null,
                ImmutableArray.Create(cell));
        }

        internal static bool RootedPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '/') return false;
            for (int at = 0; at < path.Length; at++)
            {
                char unit = path[at];
                if (unit <= ' ' || unit == '\u007f' || unit == '?' || unit == '#' || unit == '\\') return false;
            }
            return true;
        }

        internal static bool CanonicalStatus(string status)
        {
            if (status == null || status.Length != 3 || status[0] < '1' || status[0] > '5') return false;
            return status[1] >= '0' && status[1] <= '9' && status[2] >= '0' && status[2] <= '9';
        }
    }
}
