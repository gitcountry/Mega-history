// ◆ The exact, machine-readable text of one recorded command fact: meaning, timing, result and uncertainty.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] The review rows timeline appends this after its unchanged display prefix, space separated key/value
    //   tokens in the fixed order below. A reader tokenizes outside double quotes; an unquoted token is a key, number,
    //   enum name, true/false, none, ( ) [ ] or a nine-field time.
    //   String: none is null; otherwise a double-quoted ASCII text. Only space and the printable ASCII other than
    //   the double quote and the backslash stand for themselves. \" \\ \t \n \r name those characters; every other
    //   UTF-16 unit is \u{HEX}, uppercase and without leading zeros: one code point for a valid surrogate pair, the
    //   lone unit for an unpaired surrogate. Empty is "", never none, and nothing is trimmed or normalized.
    //   Array: none is a missing array; [ ] is present and empty; otherwise [ item item ].
    //   A group is ( key value ... ).
    //   Time: the values of the keys started, effect-started and observed (in the fact, details, diagnostics, polls
    //   and observations) are none, or the ObservationTimeText nine fields with the clock domain quoted as a string
    //   (never null; an unknown domain is ""). No other key holds a time.
    //   Numbers are signed invariant decimals; TimeSpan values are Int64 ticks; an unmeasured duration is none.
    //   Order: execution, admission, meaning, classification, started, admission-revision, issuance, result,
    //   uncertainty, fact-observations, soft-failures. ProtectedInputDigest is not printed; it digests the protected
    //   input values.
    internal static class CommandFactText
    {
        internal static string Format(CommandFact fact)
        {
            if (fact == null) return "";
            CommandAdmission admission = fact.Admission;
            CommandReference reference = admission == null ? null : admission.Reference;
            string text = " execution " + (reference == null ? "none" : Quote(reference.ExecutionId)) + " admission " + (reference == null ? "none" : Quote(reference.AdmissionId));
            text += " meaning " + Meaning(admission == null ? null : admission.Meaning);
            text += " classification " + (admission == null ? "none" : "" + admission.Classification) + " started " + (admission == null ? "none" : Time(admission.Started));
            text += " admission-revision " + (admission == null ? "none" : Number(admission.Revision)) + " issuance " + Issuance(fact.Issuance) + " result " + Result(fact.Result);
            return text + " uncertainty " + fact.Uncertainty + " fact-observations " + Observations(fact.Observations) + " soft-failures " + Number(fact.SoftFailureCount);
        }

        private static string Meaning(ProtectedCommandMeaning meaning)
        {
            if (meaning == null) return "none";
            return "( authored-id " + Quote(meaning.AuthoredId) + " row " + Number(meaning.Row) + " intent " + meaning.Intent + " command " + Quote(meaning.OriginalCommand) +
                " target " + Quote(meaning.OriginalTarget) + " group " + Quote(meaning.Group) + " page " + Quote(meaning.Page) + " fields " + Strings(meaning.OriginalFields) +
                " session " + Quote(meaning.SessionId) + " wait " + meaning.WaitIntent + " row-key " + Quote(meaning.CollectionRowKey) +
                " timeout-ticks " + Number(meaning.EffectiveTimeout.Ticks) + " timeout-source " + Quote(meaning.TimeoutSource) + " )";
        }

        private static string Issuance(EffectIssuance issuance)
        {
            if (issuance == null) return "none";
            return "( attempt " + Quote(issuance.AttemptId) + " reason " + issuance.Reason + " justification " + Quote(issuance.Justification) + " revision " + Number(issuance.IssuedRevision) + " )";
        }

        private static string Result(ObjectiveResult result)
        {
            return result == null ? "none" : "( kind " + result.Kind + " observations " + Observations(result.Observations) + " )";
        }

        private static string Observations(CommandObservations observations)
        {
            if (observations == null) return "none";
            return "( provider-code " + Quote(observations.ProviderCode) + " details " + Details(observations.Details) + " diagnostics " + Diagnostics(observations.Diagnostics) +
                " collection " + observations.DiagnosticsCollection + " polls " + Polls(observations.Polls) + " session " + Session(observations.Session) +
                " effect-started " + Time(observations.EffectStarted) + " effect-observed " + Flag(observations.EffectObserved) +
                " completion-observed " + Flag(observations.CompletionObserved) + " elapsed-ticks " + (observations.Elapsed.HasValue ? Number(observations.Elapsed.Value.Ticks) : "none") +
                " observed " + Time(observations.Observed) + " )";
        }

        private static string Details(ImmutableArray<CommandDetail> details)
        {
            if (details.IsDefault) return "none";
            var items = new string[details.Length];
            for (int i = 0; i < items.Length; i++) items[i] = Detail(details[i]);
            return List(items);
        }

        private static string Detail(CommandDetail detail)
        {
            if (detail == null) return "none";
            string text = "( id " + Quote(detail.Identity) + " parent " + Quote(detail.ParentIdentity) + " stage " + Quote(detail.Stage) + " observation " + detail.Observation +
                " observed " + Time(detail.Observed) + " cells ";
            if (detail.Cells.IsDefault) return text + "none )";
            var items = new string[detail.Cells.Length];
            for (int i = 0; i < items.Length; i++) items[i] = Cell(detail.Cells[i]);
            return text + List(items) + " )";
        }

        private static string Cell(ComparisonCell cell)
        {
            if (cell == null) return "none";
            return "( row " + Number(cell.Row) + " column " + Quote(cell.Column) + " expected " + Quote(cell.ProtectedExpected) + " observation " + cell.Observation +
                " actual " + Quote(cell.ProtectedObserved) + " matcher " + Quote(cell.Matcher) + " matched " + Flag(cell.Matched) + " )";
        }

        private static string Diagnostics(ImmutableArray<ResultDiagnostic> diagnostics)
        {
            if (diagnostics.IsDefault) return "none";
            var items = new string[diagnostics.Length];
            for (int i = 0; i < items.Length; i++)
            {
                ResultDiagnostic item = diagnostics[i];
                items[i] = item == null ? "none" : "( kind " + Quote(item.Kind) + " message " + Quote(item.Message) + " omitted-bytes " + Number(item.OmittedBytes) + " observed " + Time(item.Observed) + " )";
            }
            return List(items);
        }

        private static string Polls(ImmutableArray<ResultPoll> polls)
        {
            if (polls.IsDefault) return "none";
            var items = new string[polls.Length];
            for (int i = 0; i < items.Length; i++)
            {
                ResultPoll item = polls[i];
                items[i] = item == null ? "none" : "( index " + Number(item.Index) + " satisfied " + Flag(item.Satisfied) + " observed " + Time(item.Observed) + " )";
            }
            return List(items);
        }

        private static string Session(ObservedSession session)
        {
            return session == null ? "none" : "( id " + Quote(session.SessionId) + " occurrence " + Number(session.Occurrence) + " )";
        }

        private static string Strings(ImmutableArray<string> values)
        {
            if (values.IsDefault) return "none";
            var items = new string[values.Length];
            for (int i = 0; i < items.Length; i++) items[i] = Quote(values[i]);
            return List(items);
        }

        // [Constraint] One copy of the whole list into one array: concatenating item by item is quadratic in its size.
        private static string List(string[] items)
        {
            int length = 3;
            for (int i = 0; i < items.Length; i++) length += 1 + items[i].Length;
            var buffer = new char[length];
            int at = 0;
            buffer[at++] = '[';
            for (int i = 0; i < items.Length; i++)
            {
                buffer[at++] = ' ';
                string item = items[i];
                for (int k = 0; k < item.Length; k++) buffer[at++] = item[k];
            }
            buffer[at++] = ' ';
            buffer[at++] = ']';
            return new string(buffer);
        }

        private static string Time(ObservationTime time)
        {
            return time == null ? "none" : ObservationTimeText.Format(time, Quote(time.ClockDomain));
        }

        private static string Flag(bool value)
        {
            return value ? "true" : "false";
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Quote(string value)
        {
            if (value == null) return "none";
            int length = 2;
            for (int i = 0; i < value.Length; i++)
            {
                int point = CodePoint(value, i);
                length += Width(point);
                if (point >= 0x10000) i++;
            }
            var buffer = new char[length];
            int at = 0;
            buffer[at++] = '"';
            for (int i = 0; i < value.Length; i++)
            {
                int point = CodePoint(value, i);
                if (point >= 0x10000) i++;
                if (point == '"' || point == '\\') { buffer[at++] = '\\'; buffer[at++] = (char)point; }
                else if (point == 9) { buffer[at++] = '\\'; buffer[at++] = 't'; }
                else if (point == 10) { buffer[at++] = '\\'; buffer[at++] = 'n'; }
                else if (point == 13) { buffer[at++] = '\\'; buffer[at++] = 'r'; }
                else if (point >= 0x20 && point <= 0x7E) buffer[at++] = (char)point;
                else
                {
                    buffer[at++] = '\\'; buffer[at++] = 'u'; buffer[at++] = '{';
                    for (int shift = (Digits(point) - 1) * 4; shift >= 0; shift -= 4)
                    {
                        int nibble = (point >> shift) & 15;
                        buffer[at++] = (char)(nibble < 10 ? '0' + nibble : 'A' + nibble - 10);
                    }
                    buffer[at++] = '}';
                }
            }
            buffer[at++] = '"';
            return new string(buffer);
        }

        private static int CodePoint(string value, int index)
        {
            char first = value[index];
            if (first >= '\uD800' && first <= '\uDBFF' && index + 1 < value.Length && value[index + 1] >= '\uDC00' && value[index + 1] <= '\uDFFF')
                return 0x10000 + ((first - 0xD800) << 10) + (value[index + 1] - 0xDC00);
            return first;
        }

        private static int Width(int point)
        {
            if (point == '"' || point == '\\' || point == 9 || point == 10 || point == 13) return 2;
            if (point >= 0x20 && point <= 0x7E) return 1;
            return 4 + Digits(point);
        }

        private static int Digits(int point)
        {
            int digits = 1;
            for (int rest = point >> 4; rest != 0; rest >>= 4) digits++;
            return digits;
        }
    }
}
