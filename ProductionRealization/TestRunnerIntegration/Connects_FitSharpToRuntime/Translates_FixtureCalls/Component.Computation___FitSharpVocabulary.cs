//◆ Scope: Translates supported FitSharp rows and typed line answers at the fixture boundary.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    //◆ Invariant:    Refusal defines exact admitted shapes. Translation preserves authored command, cells and
    //◆               coordinates (REQ-022). Representable durations outside the product range still cross for runtime
    //◆               admission. SendRequest withholds its private body from the preserved cells.
    //◆ Invariant:    Five-cell VerifyProperty comparison asks for one observation under either polarity. Its probe
    //◆               variant uses separate value and text under ambient verification. Only VerifyCollectionMatches
    //◆               interprets REGEX(p). Blank literal expectations stay equality.
    //◆ Invariant:    Typed answer status and continuation govern rows. An absent or unestablished answer stops.
    //◆               Diagnostic text stays opaque.
    //◆ Invariant:    An author spelling's meaning never changes; a different behaviour gets a new word.
    internal static class FitSharpVocabulary
    {
        private const string RequireVisibleCommand = "RequireVisibleWithin";
        private const string DisabledStateProperty = "disabledState";
        private const string DisabledStateCondition = "disabled_state_equals";
        private const string FocusedStateProperty = "focusedState";
        private const string CheckedStateProperty = "checkedState";
        private const string MatchCountProperty = "matchCount";
        private const string MatchCountCondition = "match_count_equals";
        private const string KeyElementCommand = "VerifyCollectionByKeyElement";
        private const long MaximumMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;

        internal static string Refusal(ScriptRowRequest row)
        {
            if (row == null || row.Cells.IsDefault || row.Cells.Length == 0) return "no command cell";
            ImmutableArray<string> cells = row.Cells;
            for (int at = 0; at < cells.Length; at++) if (cells[at] == null) return "a missing field";
            if (ReadableBrowserRows.Recognizes(cells[0]))
            {
                string authoredWord = cells[0];
                cells = ReadableBrowserRows.Lower(cells);
                if (cells.IsDefault || authoredWord != "Expect choice" && Refusal(cells) != null)
                    return "invalid fields for " + authoredWord;
                return null;
            }
            return Refusal(cells);
        }

        private static string Refusal(ImmutableArray<string> cells)
        {
            string command = cells[0];
            if (cells.Length < 2) return "missing Target field for " + command;
            string target = cells[1];
            if (ScriptRowFields.Is(command, "Press"))
                return ScriptRowFields.Exactly(cells, 2, command)
                    ?? (BrowserKey.FromName(target) != null ? null : "unsupported key for Press");
            AccessibleCommand accessible = AccessibleCommand.FromWord(command);
            if (accessible != null)
            {
                if (!AccessibleCommand.HasName(target)) return "missing or invalid accessible name for " + command;
                string shape = ScriptRowFields.Exactly(cells, accessible.FieldCount, command);
                if (shape != null) return shape;
                return accessible.Role == AccessibleRole.Combobox && string.IsNullOrEmpty(cells[2]) ? "missing option for " + command : null;
            }
            if (ScriptRowFields.Is(command, "EndSession") || ScriptRowFields.Is(command, "ResetOperationTimeout")
                || ScriptRowFields.Is(command, "SetVerificationPoint"))
                return Unused(target, command) ?? ScriptRowFields.Exactly(cells, 2, command);
            if (ScriptRowFields.Is(command, "EstablishSession"))
                return ScriptRowFields.Required(target, command)
                    ?? (cells.Length == 2 ? null : ScriptRowFields.Exactly(cells, 3, command)
                        ?? ScriptRowFields.Required(cells[2], command));
            if (ScriptRowFields.Is(command, "Navigate"))
                return ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 2, command);
            //◆ Invariant:    An activation is two cells, or seven when it declares one browser request, followed by
            //◆               one cell per named body field.
            if (ScriptRowFields.Is(command, "ActivateTarget"))
                return ScriptRowFields.Required(target, command)
                    ?? (cells.Length == 2 ? null : RequestDeclaration.Refusal(cells, command));
            if (ScriptRowFields.Is(command, "CheckHttpStatus")) return RequestDeclaration.CheckRefusal(cells, command);
            if (ScriptRowFields.Is(command, "SendRequest")) return RequestDeclaration.SendRefusal(cells, command);
            if (ScriptRowFields.Is(command, "CheckAnswer")) return RequestDeclaration.AnswerRefusal(cells, command);
            if (ScriptRowFields.Is(command, "WaitUntil")) return WaitUntilFields.Refusal(cells);
            if (ScriptRowFields.Is(command, "SetOperationTimeout"))
            {
                string shape = Unused(target, command) ?? ScriptRowFields.Exactly(cells, 3, command);
                if (shape != null) return shape;
                return Milliseconds(cells[2]) < 0 ? "malformed Milliseconds field for SetOperationTimeout" : null;
            }
            if (ScriptRowFields.Is(command, RequireVisibleCommand))
            {
                string shape = ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 3, command);
                if (shape != null) return shape;
                return Milliseconds(cells[2]) < 0 ? "malformed Milliseconds field for " + command : null;
            }
            if (ScriptRowFields.Is(command, "ConfigureViewport")) return Unused(target, command) ?? ScriptRowFields.Exactly(cells, 3, command);
            if (ScriptRowFields.Is(command, "EnterText") || ScriptRowFields.Is(command, "SelectOption") || ScriptRowFields.Is(command, "ReplaceText"))
                return ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 3, command);
            if (ScriptRowFields.Is(command, "VerifyProperty"))
            {
                string required = ScriptRowFields.Required(target, command);
                if (required != null) return required;
                //◆ Invariant:    VerifyProperty admits the five-cell closed-property comparison or four-cell text/value
                //◆               form, without padding or trimming other arities.
                if (cells.Length == 5)
                {
                    if (string.IsNullOrEmpty(cells[2])) return "missing Property field for VerifyProperty";
                    //◆ Invariant:    These reserved spellings never become ordinary attribute comparisons.
                    if (ScriptRowFields.Is(cells[2], "selfOrChildValueOrTextFull/v1")
                        || ScriptRowFields.Is(cells[2], "selfOrChildValueOrTextPartial/v1"))
                        return "unsupported Property field";
                    //◆ Invariant:    The probe uses the final cells as predicate sides. Refuse a side that
                    //◆               normalizes to empty under XML whitespace. NBSP remains text.
                    if (ProbeKind(cells[2]).HasValue)
                        return ScriptRowFields.XmlBlank(cells[3]) || ScriptRowFields.XmlBlank(cells[4])
                            ? "blank probe field for VerifyProperty" : null;
                    //◆ Invariant:    State aliases admit Equals or NotEquals with exactly true or false here.
                    if (ScriptRowFields.Is(cells[2], DisabledStateProperty) || ScriptRowFields.Is(cells[2], FocusedStateProperty)
                        || ScriptRowFields.Is(cells[2], CheckedStateProperty))
                        return !ScriptRowFields.Is(cells[3], "Equals") && !ScriptRowFields.Is(cells[3], "NotEquals")
                            ? "unsupported Rule field for " + cells[2] : State(cells[4], command);
                    //◆ Invariant:    The count alias admits Equals or NotEquals with one canonical decimal count. Its
                    //◆               wait admits the same count, and ObserveValue refuses the alias.
                    if (ScriptRowFields.Is(cells[2], MatchCountProperty))
                        return !ScriptRowFields.Is(cells[3], "Equals") && !ScriptRowFields.Is(cells[3], "NotEquals")
                            ? "unsupported Rule field for " + MatchCountProperty : Count(cells[4], command);
                    if (PatternRule(cells[3]))
                    {
                        if (ScriptRowFields.Is(cells[2], "childElementCount")) return "unsupported Property field for a pattern Rule";
                        return string.IsNullOrEmpty(cells[4]) ? "empty pattern field for VerifyProperty" : null;
                    }
                    return RuleOf(cells[3]).HasValue ? null : "unsupported Rule field";
                }
                string shape = ScriptRowFields.Exactly(cells, 4, command);
                if (shape != null) return shape;
                return ScriptRowFields.Is(cells[2], "text") || ScriptRowFields.Is(cells[2], "value") ? null : "unsupported Property field";
            }
            if (ScriptRowFields.Is(command, "ObserveValue"))
            {
                string shape = ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 3, command);
                if (shape != null) return shape;
                if (ScriptRowFields.Is(cells[2], DisabledStateProperty) || ScriptRowFields.Is(cells[2], FocusedStateProperty)
                    || ScriptRowFields.Is(cells[2], CheckedStateProperty)
                    || ScriptRowFields.Is(cells[2], MatchCountProperty))
                    return "unsupported Property field for ObserveValue";
                return string.IsNullOrEmpty(cells[2]) ? "missing Property field for ObserveValue" : null;
            }
            if (ScriptRowFields.Is(command, "VerifyCollection") || ScriptRowFields.Is(command, "VerifyCollectionMatches")
                || ScriptRowFields.Is(command, KeyElementCommand))
            {
                string shape = ScriptRowFields.Required(target, command);
                if (shape != null) return shape;
                if (cells.Length < 6 || (cells.Length - 4) % 2 != 0)
                    return command + " needs KeyColumn, " + (ScriptRowFields.Is(command, KeyElementCommand) ? "KeyElement" : "RowKey")
                        + " and Column/Expected pairs";
                if (string.IsNullOrEmpty(cells[2])) return "missing KeyColumn field";
                if (ScriptRowFields.Is(command, KeyElementCommand) && string.IsNullOrEmpty(cells[3]))
                    return "missing KeyElement field";
                for (int at = 4; at < cells.Length; at += 2)
                {
                    if (string.IsNullOrEmpty(cells[at])) return "missing Column field";
                    for (int prior = 4; prior < at; prior += 2)
                        if (string.Equals(cells[prior], cells[at])) return "duplicate Column field";
                }
                if (ScriptRowFields.Is(command, "VerifyCollectionMatches"))
                    for (int at = 5; at < cells.Length; at += 2)
                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     Use the wrapper length to detect REGEX() during refusal.
                        //◇   Because:    Translation can decode a nonempty pattern once, after shape admission.
                        if (IsPatternCell(cells[at]) && cells[at].Length == PatternCellMinimumLength)
                            return "empty pattern field for VerifyCollectionMatches";
                return null;
            }
            if (ScriptRowFields.Is(command, "WaitCondition"))
            {
                string shape = ScriptRowFields.Required(target, command) ?? (cells.Length < 4 ? "missing field for WaitCondition" : null);
                if (shape != null) return shape;
                if (!ScriptRowFields.Is(cells[2], "Neutral") && !ScriptRowFields.Is(cells[2], "Verification")) return "malformed wait kind for WaitCondition";
                string condition = cells[3];
                if (ScriptRowFields.Is(condition, "visible")) return ScriptRowFields.Exactly(cells, 4, command);
                if (ScriptRowFields.Is(condition, "text_equals")) return ScriptRowFields.Exactly(cells, 5, command);
                if (ScriptRowFields.Is(condition, DisabledStateCondition))
                    return ScriptRowFields.Exactly(cells, 5, command) ?? State(cells[4], command);
                if (ScriptRowFields.Is(condition, MatchCountCondition))
                    return ScriptRowFields.Exactly(cells, 5, command) ?? Count(cells[4], command);
                if (ScriptRowFields.Is(condition, "text_matches"))
                {
                    string waitShape = ScriptRowFields.Exactly(cells, 5, command);
                    if (waitShape != null) return waitShape;
                    return string.IsNullOrEmpty(cells[4]) ? "empty pattern field for WaitCondition" : null;
                }
                return "unsupported Condition field";
            }
            return "unsupported command " + command;
        }

        //◆ Precondition: Refusal accepted the row.
        internal static AuthoredLine Translate(ScriptRowRequest row)
        {
            ImmutableArray<string> cells = row.Cells;
            if (ReadableBrowserRows.Recognizes(cells[0])) cells = ReadableBrowserRows.Lower(cells);
            string command = cells[0];
            string authoredId = row.Row.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            string target = cells[1];
            if (command == "Expect choice")
                return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.VerifyProperty,
                    WaitIntent.NotAWait, null, target, "selectedOptionMatchCount", ImmutableArray.Create("1"),
                    row.Group, row.Page, row.Cells, null,
                    new BrowserReadSelection(BrowserReadKind.SelectedOptionMatchCount, null, null, none,
                        keyElement: cells[2]), singleObservationRequested: true);
            if (ScriptRowFields.Is(command, "Press"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.PressKey, WaitIntent.NotAWait, null,
                    null, target, none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            AccessibleCommand accessible = AccessibleCommand.FromWord(command);
            if (accessible != null)
                return ScriptRowFields.Line(row, authoredId, accessible.Intent, WaitIntent.NotAWait, null, target,
                    cells.Length == 3 ? cells[2] : "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "SetOperationTimeout"))
            {
                TimeSpan setting = new TimeSpan(Milliseconds(cells[2]) * TimeSpan.TicksPerMillisecond);
                return ScriptRowFields.Line(row, authoredId, CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, setting, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            }
            if (ScriptRowFields.Is(command, RequireVisibleCommand))
            {
                TimeSpan setting = new TimeSpan(Milliseconds(cells[2]) * TimeSpan.TicksPerMillisecond);
                return ScriptRowFields.Line(row, authoredId, CommandIntent.WaitCondition, WaitIntent.Verification, setting, target, "visible/v1", none, null, ScriptRowFields.Selection(BrowserReadKind.Visibility));
            }
            if (ScriptRowFields.Is(command, "WaitCondition"))
            {
                WaitIntent wait = ScriptRowFields.Is(cells[2], "Neutral") ? WaitIntent.Neutral : WaitIntent.Verification;
                string condition = cells[3];
                BrowserReadKind kind = ScriptRowFields.Is(condition, "visible") ? BrowserReadKind.Visibility
                    : ScriptRowFields.Is(condition, DisabledStateCondition) ? BrowserReadKind.DisabledState
                    : ScriptRowFields.Is(condition, MatchCountCondition) ? BrowserReadKind.SelectorMatchCount
                    : BrowserReadKind.TextContent;
                ImmutableArray<bool> waitFlags = ScriptRowFields.Is(condition, "text_matches") ? ImmutableArray.Create(true) : default(ImmutableArray<bool>);
                return ScriptRowFields.Line(row, authoredId, CommandIntent.WaitCondition, wait, null, target, ProtectedCondition(condition), Tail(cells, 4), null, ScriptRowFields.Selection(kind), waitFlags);
            }
            //◆ Invariant:    A probe follows ambient verification rather than requesting one observation. It carries no
            //◆               expected value or rule and asks the browser for the fixed true predicate.
            if (ScriptRowFields.Is(command, "VerifyProperty") && cells.Length == 5)
            {
                BrowserReadKind? probe = ProbeKind(cells[2]);
                if (probe.HasValue)
                    return ScriptRowFields.Line(row, authoredId, CommandIntent.VerifyProperty, WaitIntent.NotAWait,
                        null, target, probe.Value == BrowserReadKind.TextProbeFull
                            ? "selfOrChildValueOrTextFull/v1" : "selfOrChildValueOrTextPartial/v1",
                        ImmutableArray<string>.Empty, null, new BrowserReadSelection(probe.Value, null, null,
                            ImmutableArray<string>.Empty, null, cells[3], cells[4]));
                return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.VerifyProperty,
                    WaitIntent.NotAWait, null, target, cells[2], Tail(cells, 4), row.Group, row.Page, row.Cells,
                    null, ScriptRowFields.Is(cells[2], DisabledStateProperty)
                        ? ScriptRowFields.Selection(BrowserReadKind.DisabledState)
                        : ScriptRowFields.Is(cells[2], FocusedStateProperty)
                        ? ScriptRowFields.Selection(BrowserReadKind.FocusedState)
                        : ScriptRowFields.Is(cells[2], CheckedStateProperty)
                        ? ScriptRowFields.Selection(BrowserReadKind.CheckedState)
                        : ScriptRowFields.Is(cells[2], MatchCountProperty)
                        ? ScriptRowFields.Selection(BrowserReadKind.SelectorMatchCount)
                        : ScriptRowFields.ObservedProperty(cells[2]), singleObservationRequested: true,
                    match: RuleOf(cells[3]).Value, negated: NegatedBy(cells[3]),
                    expectedPatternFlags: PatternRule(cells[3]) ? ImmutableArray.Create(true) : default(ImmutableArray<bool>));
            }
            if (ScriptRowFields.Is(command, "VerifyProperty"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, target, cells[2], Tail(cells, 3), null,
                    ScriptRowFields.Selection(ScriptRowFields.Is(cells[2], "text") ? BrowserReadKind.TextContent : BrowserReadKind.ControlValue));
            if (ScriptRowFields.Is(command, "ObserveValue"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.ObserveValue, WaitIntent.NotAWait, null, target, cells[2], none, null,
                    ScriptRowFields.ObservedProperty(cells[2]));
            if (ScriptRowFields.Is(command, "SetVerificationPoint"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.SetVerificationPoint, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            //◆ Invariant:    The key-element command carries its selector cell as the key element and as the value,
            //◆               with no row key. Its expected cells are literal.
            if (ScriptRowFields.Is(command, KeyElementCommand))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.VerifyCollection, WaitIntent.NotAWait, null,
                    target, cells[3], Alternating(cells, 5), null,
                    new BrowserReadSelection(BrowserReadKind.TableRow, cells[2], null, Alternating(cells, 4),
                        keyElement: cells[3]));
            if (ScriptRowFields.Is(command, "VerifyCollection") || ScriptRowFields.Is(command, "VerifyCollectionMatches"))
            {
                //◆ Invariant:    Only VerifyCollectionMatches decodes pattern cells and supplies flags. The literal
                //◆               command passes its expected cells through unchanged.
                ImmutableArray<string> expectedRaw = Alternating(cells, 5);
                ImmutableArray<string> expectedValues = expectedRaw;
                ImmutableArray<bool> patternFlags = default(ImmutableArray<bool>);
                if (ScriptRowFields.Is(command, "VerifyCollectionMatches"))
                {
                    string[] decoded = new string[expectedRaw.Length];
                    bool[] flags = new bool[expectedRaw.Length];
                    bool anyPattern = false;
                    for (int at = 0; at < expectedRaw.Length; at++)
                    {
                        if (IsPatternCell(expectedRaw[at])) { decoded[at] = PatternOf(expectedRaw[at]); flags[at] = true; anyPattern = true; }
                        else decoded[at] = expectedRaw[at];
                    }
                    if (anyPattern)
                    {
                        expectedValues = ImmutableArray.Create(decoded);
                        patternFlags = ImmutableArray.Create(flags);
                    }
                }
                return ScriptRowFields.Line(row, authoredId, CommandIntent.VerifyCollection, WaitIntent.NotAWait, null, target, cells[3],
                    expectedValues, cells[3],
                    new BrowserReadSelection(BrowserReadKind.TableRow, cells[2], cells[3], Alternating(cells, 4)),
                    patternFlags);
            }
            if (ScriptRowFields.Is(command, "ConfigureViewport"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.ConfigureViewport, WaitIntent.NotAWait, null, target, cells[2], none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "EnterText"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.EnterText, WaitIntent.NotAWait, null, target, cells[2], none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "ReplaceText"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, target, cells[2], none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "SelectOption"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.SelectOption, WaitIntent.NotAWait, null, target, cells[2], none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "Navigate"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.Navigate, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "ActivateTarget"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    target, "", cells.Length == 2 ? none : RequestDeclaration.BodyValues(cells), null,
                    ScriptRowFields.Selection(BrowserReadKind.None),
                    expectedRequest: cells.Length == 2 ? null : RequestDeclaration.Of(cells),
                    publicFields: cells.Length == 2 ? default(ImmutableArray<string>) : RequestDeclaration.PublicFields(cells));
            if (ScriptRowFields.Is(command, "CheckHttpStatus"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.CheckHttpStatus, WaitIntent.NotAWait, null,
                    target, "", ImmutableArray.Create(cells[2]), null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "SendRequest"))
            {
                bool hasBody = cells.Length == 4;
                return ScriptRowFields.Line(row, authoredId, CommandIntent.SendRequest, WaitIntent.NotAWait, null,
                    cells[2], hasBody ? cells[3] : "", none, null, ScriptRowFields.Selection(BrowserReadKind.None),
                    serverMethod: RequestDeclaration.SendMethod(cells[1]),
                    publicFields: hasBody ? ImmutableArray.Create(command, cells[1], cells[2], "[body withheld]") : cells);
            }
            if (ScriptRowFields.Is(command, "CheckAnswer"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.CheckAnswer, WaitIntent.NotAWait, null,
                    null, "", Tail(cells, 1), null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "WaitUntil"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.WaitUntil, WaitIntent.Verification, null,
                    target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.Visibility),
                    waitUntil: WaitUntilFields.Translate(cells));
            if (ScriptRowFields.Is(command, "EstablishSession"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.EstablishSession, WaitIntent.NotAWait, null, target, cells.Length == 3 ? cells[2] : "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "EndSession"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.EndSession, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            return ScriptRowFields.Line(row, authoredId, CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
        }

        //◆ BoundInference:
        //◆   From:       A recognized visibility prerequisite.
        //◆   Warrants:   The endpoint treats its non-Passed reply as a prerequisite stop, even when the
        //◆               verification shape permits continuation.
        internal static bool IsRequireVisibleCommand(string command)
        {
            return ScriptRowFields.Is(command, RequireVisibleCommand) || ReadableBrowserRows.Wait(command);
        }

        internal static ScriptRowAnswer Answer(LineAnswer answer)
        {
            if (answer == null) return new ScriptRowAnswer(ScriptRowStatus.Unestablished, false, "Unestablished: no line answer");
            ScriptRowStatus status = RowStatus(answer.Status);
            return new ScriptRowAnswer(status, answer.Continuation == ContinuationKind.Continue, status + ": " + (answer.Message ?? ""), answer.ObservedValue);
        }

        private static ScriptRowStatus RowStatus(LineStatus status)
        {
            switch (status)
            {
                case LineStatus.Passed: return ScriptRowStatus.Passed;
                case LineStatus.FailedContinue: return ScriptRowStatus.FailedContinue;
                case LineStatus.FailedStop: return ScriptRowStatus.FailedStop;
                case LineStatus.Neutral: return ScriptRowStatus.Neutral;
                case LineStatus.Terminal: return ScriptRowStatus.Terminal;
                case LineStatus.Refused: return ScriptRowStatus.Refused;
                case LineStatus.Expired: return ScriptRowStatus.Expired;
                case LineStatus.Cancelled: return ScriptRowStatus.Cancelled;
                case LineStatus.Unestablished: return ScriptRowStatus.Unestablished;
                default: return ScriptRowStatus.Unestablished;
            }
        }

        //◆ Invariant:    Resolve exact closed Rule aliases without trimming, folding or defaulting. An unsupported
        //◆               spelling refuses. Matches and NotMatches select the pattern flag without a new MatchRule.
        private static MatchRule? RuleOf(string field)
        {
            if (ScriptRowFields.Is(field, "Equals") || ScriptRowFields.Is(field, "NotEquals") || ScriptRowFields.Is(field, "Matches") || ScriptRowFields.Is(field, "NotMatches")) return MatchRule.OrdinalEquals;
            if (ScriptRowFields.Is(field, "Contains") || ScriptRowFields.Is(field, "NotContains")) return MatchRule.Contains;
            if (ScriptRowFields.Is(field, "StartsWith")) return MatchRule.StartsWith;
            if (ScriptRowFields.Is(field, "EqualsIgnoreCase")) return MatchRule.EqualsAsciiIgnoreCase;
            return null;
        }

        private static bool NegatedBy(string field)
        {
            return ScriptRowFields.Is(field, "NotEquals") || ScriptRowFields.Is(field, "NotContains") || ScriptRowFields.Is(field, "NotMatches");
        }

        private static bool PatternRule(string field)
        {
            return ScriptRowFields.Is(field, "Matches") || ScriptRowFields.Is(field, "NotMatches");
        }

        private const int PatternCellMinimumLength = 7;
        private const string PatternCellPrefix = "REGEX(";

        private static bool IsPatternCell(string cell)
        {
            if (cell == null || cell.Length < PatternCellMinimumLength || cell[cell.Length - 1] != ')') return false;
            for (int at = 0; at < PatternCellPrefix.Length; at++) if (cell[at] != PatternCellPrefix[at]) return false;
            return true;
        }

        //◆ Precondition: The cell carries the exact recognized pattern wrapper.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Copy the pattern into a fresh buffer.
        //◇   Because:    The pure Computation kind does not admit Substring.
        private static string PatternOf(string cell)
        {
            int prefixLength = PatternCellPrefix.Length;
            return ScriptRowFields.CopyText(cell, prefixLength, cell.Length - prefixLength - 1);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reserve two exact probe words in five-cell VerifyProperty.
        //◇   Because:    Their two-sided predicate must remain distinct from the ordinary attribute fallback. The cost
        //◇               is that an attribute with exactly either name cannot be read by that row.
        private static BrowserReadKind? ProbeKind(string field)
        {
            if (ScriptRowFields.Is(field, "selfOrChildValueOrTextFull")) return BrowserReadKind.TextProbeFull;
            if (ScriptRowFields.Is(field, "selfOrChildValueOrTextPartial")) return BrowserReadKind.TextProbePartial;
            return null;
        }

        //◆ Invariant:    Protected values are persisted digest input. Authored-word admission does not change these
        //◆               canonical literals.
        private static string ProtectedCondition(string cell)
        {
            if (ScriptRowFields.Is(cell, "visible")) return "visible/v1";
            if (ScriptRowFields.Is(cell, "text_equals")) return "text_equals/v1";
            if (ScriptRowFields.Is(cell, "text_matches")) return "text_matches/v1";
            return cell;
        }

        private static ImmutableArray<string> Alternating(ImmutableArray<string> cells, int first)
        {
            var values = new string[(cells.Length - first + 1) / 2];
            for (int at = first, index = 0; at < cells.Length; at += 2) values[index++] = cells[at];
            return ImmutableArray.Create(values);
        }

        private static ImmutableArray<string> Tail(ImmutableArray<string> cells, int from)
        {
            string[] tail = new string[cells.Length - from];
            for (int at = from; at < cells.Length; at++) tail[at - from] = cells[at];
            return ImmutableArray.Create(tail);
        }

        private static string State(string field, string command)
        {
            return ScriptRowFields.Is(field, "true") || ScriptRowFields.Is(field, "false")
                ? null : "malformed state field for " + command;
        }

        private static string Count(string field, string command)
        {
            return ScriptRowFields.Digits(field, int.MaxValue) < 0 || field.Length > 1 && field[0] == '0'
                ? "malformed count field for " + command : null;
        }

        private static string Unused(string target, string command)
        {
            return string.IsNullOrEmpty(target) ? null : "unused Target field for " + command + " is not empty";
        }

        private static long Milliseconds(string field)
        {
            return ScriptRowFields.Digits(field, MaximumMilliseconds);
        }
    }
}
