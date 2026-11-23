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

        internal static CommandDetail SchemaDetail(string name, string parent, AnswerSchemaVerdict verdict)
        {
            string identity = "answer-schema:" + name;
            if (verdict?.Sha256 != null) identity += ":sha256:" + verdict.Sha256;
            string stage = SchemaStage(verdict);
            bool match = stage == "schema-matches";
            bool seen = verdict != null && (verdict.Status == AnswerSchemaStatus.Evaluated
                || verdict.Status == AnswerSchemaStatus.InvalidJson);
            Disposition disposition = seen ? Disposition.Observed : Disposition.Unavailable;
            string outcome = match ? "conforms" : verdict?.Status == AnswerSchemaStatus.Evaluated
                ? ViolationText(verdict.Violations) : seen ? "invalid or ambiguous JSON" : null;
            return new CommandDetail(identity, parent, stage, disposition, null,
                ImmutableArray.Create(new ComparisonCell(0, "answerSchema", "conforms", disposition,
                    outcome, "answer-schema/2020-12", match)));
        }

        private static string SchemaStage(AnswerSchemaVerdict verdict)
        {
            if (verdict == null) return "schema-no-answer";
            switch (verdict.Status)
            {
                case AnswerSchemaStatus.ContractUnavailable: return "schema-contract-unavailable";
                case AnswerSchemaStatus.InvalidContract: return "schema-contract-invalid";
                case AnswerSchemaStatus.BodyUnavailable: return "schema-body-unavailable";
                case AnswerSchemaStatus.BodyTooLarge: return "schema-body-too-large";
                case AnswerSchemaStatus.InvalidJson: return "schema-body-invalid";
                case AnswerSchemaStatus.Evaluated:
                    return verdict.Violations == AnswerSchemaViolation.None ? "schema-matches" : "schema-mismatch";
                default: return "schema-evaluation-unavailable";
            }
        }

        private static string ViolationText(AnswerSchemaViolation violations)
        {
            string text = "";
            if ((violations & AnswerSchemaViolation.Required) != 0) text = AddViolation(text, "missing required property");
            if ((violations & AnswerSchemaViolation.Type) != 0) text = AddViolation(text, "incorrect type");
            if ((violations & AnswerSchemaViolation.Enum) != 0) text = AddViolation(text, "disallowed value");
            if ((violations & AnswerSchemaViolation.Additional) != 0) text = AddViolation(text, "unexpected property");
            if ((violations & AnswerSchemaViolation.Other) != 0) text = AddViolation(text, "other schema violation");
            return text;
        }

        private static string AddViolation(string text, string finding)
        { return text.Length == 0 ? finding : text + ", " + finding; }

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
