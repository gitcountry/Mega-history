//◆ Translates supported FitSharp rows and typed line answers at the fixture boundary.
//◆ Best-known arts: anti-corruption layer; explicit vocabulary.
//◇ Minimal sufficiency: unknown and extra fields are refused; no free-form command language.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Refusal defines the accepted row shapes. Translate preserves the original command, cells and coordinates
    //◆ as authored (REQ-022), independently of any typed normalization. Alias admission is explicit.
    //◆ A representable duration outside the product range crosses intact for the runtime's admission decision.
    //◆ Five-cell VerifyProperty comparison requests one observation under either polarity. Its probe form
    //◆ carries separate value and text candidates for the browser's fixed predicate under ambient verification.
    //◆ VerifyCollectionMatches alone interprets REGEX(p) per expected cell. Blank literal expectations remain
    //◆ equality. ObserveValue treats property spellings outside its reserved aliases as DOM attribute names.
    //◆ A reply's typed status and continuation govern the script. Message text stays opaque, and a missing
    //◆ or unestablished reply stops the script.
    internal static class FitSharpVocabulary
    {
        private const string RequireVisibleCommand = "RequireVisibleWithin";
        private const long MaximumMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;

        //◆ null when the row crosses; otherwise why it is refused, naming the command or field. Every
        //◆  company-only row is refused by its own owner before this unit's own Target-bearing check below
        //◆  ever runs (the order trap: a missing Target field for a company row is still that owner's own
        //◆  message, not this one's).
        internal static string Refusal(ScriptRowRequest row)
        {
            if (row == null || row.Cells.IsDefault || row.Cells.Length == 0) return "no command cell";
            ImmutableArray<string> cells = row.Cells;
            for (int at = 0; at < cells.Length; at++) if (cells[at] == null) return "a missing field";
            string command = cells[0];
            if (CompanyRowVocabulary.Recognizes(command))
                return CompanyRowVocabulary.Refusal(cells, command);
            if (cells.Length < 2) return "missing Target field for " + command;
            string target = cells[1];
            if (IsHVerifyAttribute(command))
            {
                string shape = ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 4, command);
                if (shape != null) return shape;
                return string.IsNullOrEmpty(cells[2]) ? "missing Property field for " + command : null;
            }
            if (ScriptRowFields.Is(command, "EndSession") || ScriptRowFields.Is(command, "ResetOperationTimeout")
                || ScriptRowFields.Is(command, "SetVerificationPoint"))
                return Unused(target, command) ?? ScriptRowFields.Exactly(cells, 2, command);
            if (ScriptRowFields.Is(command, "EstablishSession") || ScriptRowFields.Is(command, "Navigate") || ScriptRowFields.Is(command, "ActivateTarget"))
                return ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 2, command);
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
                //◆ Five cells is the comparing shape over the closed Property set; four is the existing
                //◆  text|value shape. Any other count is refused, never trimmed or padded into one of them.
                if (cells.Length == 5)
                {
                    if (string.IsNullOrEmpty(cells[2])) return "missing Property field for VerifyProperty";
                    //◆ A probe alias in the Property cell selects the probe shape, whose last two cells are the
                    //◆  predicate's two sides rather than a Rule and an Expected value. Each side must be text
                    //◆  the predicate can ask for: XML-whitespace-only normalizes away to nothing, so it is
                    //◆  refused here rather than sent to settle as a negative. A non-breaking space is not XML
                    //◆  whitespace and is a real side.
                    if (ProbeKind(cells[2]).HasValue)
                        return ScriptRowFields.XmlBlank(cells[3]) || ScriptRowFields.XmlBlank(cells[4])
                            ? "blank probe field for VerifyProperty" : null;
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
                return string.IsNullOrEmpty(cells[2]) ? "missing Property field for ObserveValue" : null;
            }
            if (ScriptRowFields.Is(command, "VerifyCollection") || ScriptRowFields.Is(command, "VerifyCollectionMatches"))
            {
                string shape = ScriptRowFields.Required(target, command);
                if (shape != null) return shape;
                if (cells.Length < 6 || (cells.Length - 4) % 2 != 0) return command + " needs KeyColumn, RowKey and Column/Expected pairs";
                if (string.IsNullOrEmpty(cells[2])) return "missing KeyColumn field";
                for (int at = 4; at < cells.Length; at += 2)
                {
                    if (string.IsNullOrEmpty(cells[at])) return "missing Column field";
                    for (int prior = 4; prior < at; prior += 2)
                        if (string.Equals(cells[prior], cells[at])) return "duplicate Column field";
                }
                if (ScriptRowFields.Is(command, "VerifyCollectionMatches"))
                    for (int at = 5; at < cells.Length; at += 2)
                        //◆ Length alone tells "REGEX()" apart from a real pattern; no substring is built just
                        //◆  to check it here, and Translate below decodes the real one exactly once.
                        if (IsPatternCell(cells[at]) && cells[at].Length == PatternCellMinimumLength)
                            return "empty pattern field for VerifyCollectionMatches";
                return null;
            }
            if (ScriptRowFields.Is(command, "WaitCondition"))
            {
                string shape = ScriptRowFields.Required(target, command) ?? (cells.Length < 4 ? "missing field for WaitCondition" : null);
                if (shape != null) return shape;
                if (!ScriptRowFields.Is(cells[2], "Neutral") && !ScriptRowFields.Is(cells[2], "Verification")) return "malformed wait kind for WaitCondition";
                if (ScriptRowFields.Is(cells[3], "visible/v1")) return ScriptRowFields.Exactly(cells, 4, command);
                if (ScriptRowFields.Is(cells[3], "text_equals/v1")) return ScriptRowFields.Exactly(cells, 5, command);
                if (ScriptRowFields.Is(cells[3], "text_matches/v1"))
                {
                    string waitShape = ScriptRowFields.Exactly(cells, 5, command);
                    if (waitShape != null) return waitShape;
                    return string.IsNullOrEmpty(cells[4]) ? "empty pattern field for WaitCondition" : null;
                }
                return "unsupported Condition field";
            }
            return "unsupported command " + command;
        }

        //◆ Precondition: Refusal(row) is null. The row's typed line. Every company-only row, including the
        //◆  no-Target Close/HResetPollingTimeout shapes, is translated by its own owner before this unit's
        //◆  own cells[1] (Target) access below ever runs; the Login spelling never reaches here at all
        //◆  (FixtureEndpoint routes it to the bounded course instead).
        internal static AuthoredLine Translate(ScriptRowRequest row)
        {
            ImmutableArray<string> cells = row.Cells;
            string command = cells[0];
            string authoredId = row.Row.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            if (CompanyRowVocabulary.Recognizes(command))
                return CompanyRowVocabulary.Translate(row, authoredId, command, cells);
            string target = cells[1];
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
                BrowserReadKind kind = ScriptRowFields.Is(cells[3], "visible/v1") ? BrowserReadKind.Visibility : BrowserReadKind.TextContent;
                ImmutableArray<bool> waitFlags = ScriptRowFields.Is(cells[3], "text_matches/v1") ? ImmutableArray.Create(true) : default(ImmutableArray<bool>);
                return ScriptRowFields.Line(row, authoredId, CommandIntent.WaitCondition, wait, null, target, cells[3], Tail(cells, 4), null, ScriptRowFields.Selection(kind), waitFlags);
            }
            //◆ The probe shape polls like the legacy retry it replaces, so it asks for no single observation of
            //◆  its own; the execution's ambient verification point still makes it one read. It supplies no
            //◆  expected value and no rule: its expected result is the fixed true the browser box states.
            if (ScriptRowFields.Is(command, "VerifyProperty") && cells.Length == 5 && ProbeKind(cells[2]).HasValue)
                return ScriptRowFields.Line(row, authoredId, CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, target,
                    cells[2], ImmutableArray<string>.Empty, null,
                    new BrowserReadSelection(ProbeKind(cells[2]).Value, null, null,
                        ImmutableArray<string>.Empty, null, cells[3], cells[4]));
            if (ScriptRowFields.Is(command, "VerifyProperty") && cells.Length == 5)
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.VerifyProperty,
                    WaitIntent.NotAWait, null, target, cells[2], Tail(cells, 4), row.Group, row.Page, row.Cells,
                    null, ScriptRowFields.ObservedProperty(cells[2]), singleObservationRequested: true,
                    match: RuleOf(cells[3]).Value, negated: NegatedBy(cells[3]),
                    expectedPatternFlags: PatternRule(cells[3]) ? ImmutableArray.Create(true) : default(ImmutableArray<bool>));
            if (IsHVerifyAttribute(command))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.VerifyProperty,
                    WaitIntent.NotAWait, null, target, cells[2], ImmutableArray.Create(cells[3]), row.Group, row.Page, row.Cells,
                    null, ScriptRowFields.ObservedProperty(cells[2]), singleObservationRequested: true,
                    match: HVerifyAttributeRule(command), negated: HVerifyAttributeNegated(command));
            if (ScriptRowFields.Is(command, "VerifyProperty"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, target, cells[2], Tail(cells, 3), null,
                    ScriptRowFields.Selection(ScriptRowFields.Is(cells[2], "text") ? BrowserReadKind.TextContent : BrowserReadKind.ControlValue));
            if (ScriptRowFields.Is(command, "ObserveValue"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.ObserveValue, WaitIntent.NotAWait, null, target, cells[2], none, null,
                    ScriptRowFields.ObservedProperty(cells[2]));
            if (ScriptRowFields.Is(command, "SetVerificationPoint"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.SetVerificationPoint, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "VerifyCollection") || ScriptRowFields.Is(command, "VerifyCollectionMatches"))
            {
                //◆ One shared row construction for the literal command and its pattern-decoding alias: the
                //◆  literal fast path hands its own Alternating result straight through, untouched and with
                //◆  no flags, exactly as before this alias existed; only VerifyCollectionMatches decodes.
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
                return ScriptRowFields.Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "EstablishSession"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.EstablishSession, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            if (ScriptRowFields.Is(command, "EndSession"))
                return ScriptRowFields.Line(row, authoredId, CommandIntent.EndSession, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
            return ScriptRowFields.Line(row, authoredId, CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, target, "", none, null, ScriptRowFields.Selection(BrowserReadKind.None));
        }

        //◆ True only for the one authored spelling FixtureEndpoint's row latch must force to stop on a
        //◆  non-Passed reply (the login prerequisite), regardless of this shape's own ordinarily
        //◆  continuing Verification classification.
        internal static bool IsRequireVisibleCommand(string command)
        {
            return ScriptRowFields.Is(command, RequireVisibleCommand);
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

        //◆ The closed alias set of the Rule field: the one comparison that spelling names, and absent for every
        //◆ other text, which is what makes an unsupported spelling a refusal rather than a default. Matches and
        //◆ NotMatches ask for a pattern decision (PatternRule), not a different MatchRule; nothing here is
        //◆ trimmed, folded or defaulted.
        private static MatchRule? RuleOf(string field)
        {
            if (ScriptRowFields.Is(field, "Equals") || ScriptRowFields.Is(field, "NotEquals") || ScriptRowFields.Is(field, "Matches") || ScriptRowFields.Is(field, "NotMatches")) return MatchRule.OrdinalEquals;
            if (ScriptRowFields.Is(field, "Contains") || ScriptRowFields.Is(field, "NotContains")) return MatchRule.Contains;
            if (ScriptRowFields.Is(field, "StartsWith")) return MatchRule.StartsWith;
            if (ScriptRowFields.Is(field, "EqualsIgnoreCase")) return MatchRule.EqualsAsciiIgnoreCase;
            return null;
        }

        //◆ These spellings invert the result of their selected comparison.
        private static bool NegatedBy(string field)
        {
            return ScriptRowFields.Is(field, "NotEquals") || ScriptRowFields.Is(field, "NotContains") || ScriptRowFields.Is(field, "NotMatches");
        }

        private static bool IsHVerifyAttribute(string command)
        {
            return ScriptRowFields.Is(command, "HVerifyElementAttributeEquals") || ScriptRowFields.Is(command, "HVerifyElementAttributeContains")
                || ScriptRowFields.Is(command, "HVerifyElementAttributeStartsWith") || ScriptRowFields.Is(command, "HVerifyElementAttributeEqualsIgnoreCase")
                || ScriptRowFields.Is(command, "HVerifyElementAttributeNotEquals") || ScriptRowFields.Is(command, "HVerifyElementAttributeNotContains");
        }

        private static MatchRule HVerifyAttributeRule(string command)
        {
            if (ScriptRowFields.Is(command, "HVerifyElementAttributeContains") || ScriptRowFields.Is(command, "HVerifyElementAttributeNotContains")) return MatchRule.Contains;
            if (ScriptRowFields.Is(command, "HVerifyElementAttributeStartsWith")) return MatchRule.StartsWith;
            if (ScriptRowFields.Is(command, "HVerifyElementAttributeEqualsIgnoreCase")) return MatchRule.EqualsAsciiIgnoreCase;
            return MatchRule.OrdinalEquals;
        }

        private static bool HVerifyAttributeNegated(string command)
        {
            return ScriptRowFields.Is(command, "HVerifyElementAttributeNotEquals") || ScriptRowFields.Is(command, "HVerifyElementAttributeNotContains");
        }

        //◆ Matches/NotMatches keep the OrdinalEquals rule above but ask for a pattern decision instead of a
        //◆  literal one; this names only that intent, not a new MatchRule member.
        private static bool PatternRule(string field)
        {
            return ScriptRowFields.Is(field, "Matches") || ScriptRowFields.Is(field, "NotMatches");
        }

        //◆ "REGEX(" + ")" wrapping nothing: the shortest a pattern cell can be, so Refusal tells that empty
        //◆  case apart from a real pattern by length alone, with no substring built just to check it.
        private const int PatternCellMinimumLength = 7;
        private const string PatternCellPrefix = "REGEX(";

        //◆ Recognizes the exact REGEX(p) wrapper. Refusal rejects an empty pattern before translation.
        private static bool IsPatternCell(string cell)
        {
            if (cell == null || cell.Length < PatternCellMinimumLength || cell[cell.Length - 1] != ')') return false;
            for (int at = 0; at < PatternCellPrefix.Length; at++) if (cell[at] != PatternCellPrefix[at]) return false;
            return true;
        }

        //◆ Precondition: IsPatternCell(cell). The bare pattern between the fixed wrapper, built one code
        //◆  unit at a time into a fresh local buffer (a pure Computation kind admits no Substring).
        private static string PatternOf(string cell)
        {
            int prefixLength = PatternCellPrefix.Length;
            return ScriptRowFields.CopyText(cell, prefixLength, cell.Length - prefixLength - 1);
        }

        //◆ The closed alias set of the Property field: the three named reads select their own kind
        //◆ and carry no attribute name, and every other spelling is the DOM attribute of that exact name.
        //◆ Precondition: the field is non-empty (Refusal).
        //◆ The two probe aliases, closed and exact, or null for a spelling that is not one. Each names the actual
        //◆  predicate -- the node's own @value OR its text -- and carries the /v1 suffix every condition spelling
        //◆  at this boundary carries, which also makes it impossible to confuse with a DOM attribute name, since
        //◆  no attribute name may contain a solidus.
        private static BrowserReadKind? ProbeKind(string field)
        {
            if (ScriptRowFields.Is(field, "selfOrChildValueOrTextFull/v1")) return BrowserReadKind.TextProbeFull;
            if (ScriptRowFields.Is(field, "selfOrChildValueOrTextPartial/v1")) return BrowserReadKind.TextProbePartial;
            return null;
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

        private static string Unused(string target, string command)
        {
            return string.IsNullOrEmpty(target) ? null : "unused Target field for " + command + " is not empty";
        }

        //◆ This unit's own alias-specific wrapper: only SetOperationTimeout and RequireVisibleWithin need a
        //◆  milliseconds reading, so ScriptRowFields keeps just the shared Digits primitive and its bound.
        private static long Milliseconds(string field)
        {
            return ScriptRowFields.Digits(field, MaximumMilliseconds);
        }
    }
}
