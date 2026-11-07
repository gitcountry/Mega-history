//◆ Translates supported FitSharp rows and typed line answers at the fixture boundary.
//◆ Best-known arts: anti-corruption layer; explicit vocabulary.
//◇ Minimal sufficiency: unknown and extra fields are refused; no free-form command language.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Computation: Translate is the only place an outward command spelling or field syntax is read. It
    //◆  maps each supported outward command and its fields to one typed AuthoredLine: its CommandIntent and WaitIntent
    //◆  (WaitCondition Neutral or Verification, every other intent NotAWait); for a SetOperationTimeout line the
    //◆  setting normalized from its milliseconds field to whole milliseconds (OperationTimeout, null for every other
    //◆  intent) with an empty ProtectedValue and no ExpectedValues; otherwise the consumed values in order. Command
    //◆  and OriginalFields keep the row's command and fields exactly as written (REQ-022), independent of any
    //◆  normalization. An unsupported spelling; an unknown, missing, extra or malformed field; a negative,
    //◆  fractional or unrepresentable number; or any classification override is refused before crossing. A
    //◆  representable setting outside 100 ms to 90 s is not malformed and crosses unchanged (LE admits and fails it).
    //◆ PROVISIONAL development vocabulary, not the commissioned company vocabulary and not compatible with
    //◆  company PFBN scripts; it changes only by a reviewed vocabulary change, never by a runtime alias. A row's cells
    //◆  are positional: cell 0 is the command, exactly one current CommandIntent member's name (case-sensitive; no
    //◆  alias, no numeric form, no future member); cell 1 is Target, present in every row and empty where unused. The
    //◆  complete row shapes ("+" = one or more):
    //◆  EstablishSession (Target is the start location), Navigate, ActivateTarget: Command, Target.
    //◆  EndSession, ResetOperationTimeout: Command, Target(empty).
    //◆  SetOperationTimeout: Command, Target(empty), Milliseconds (whole, invariant decimal digits only).
    //◆  ConfigureViewport: Command, Target(empty), Value.
    //◆  EnterText, SelectOption, ReplaceText: Command, Target, Value. EnterText types the value into the target
    //◆   as it is; ReplaceText makes the target's whole contents that value, by the browser box's own bounded
    //◆   focus/select-all/delete/type course. The same three cells, because a replacement needs no other input.
    //◆  VerifyProperty: Command, Target, text|value, Expected -- the existing four-cell shape, unchanged.
    //◆  VerifyProperty: Command, Target, Property, Rule, Expected -- the five-cell shape, which selects the same
    //◆   closed Property alias set the pure read uses and names its own comparison. Its cell count alone
    //◆   distinguishes it, exactly as WaitCondition's condition distinguishes that command's two shapes.
    //◆   This shape asks to be decided on ONE observation, so a converted check neither polls nor needs the
    //◆   execution's ambient verification point, under either polarity.
    //◆  VerifyProperty: Command, Target, selfOrChildValueOrTextFull/v1 | selfOrChildValueOrTextPartial/v1,
    //◆   ProbeValue, ProbeText -- the text-probe shape, also five cells and distinguished by its Property cell
    //◆   alone, as WaitCondition's condition cell distinguishes that command's two shapes. Its last two cells are
    //◆   the two sides of one fixed DOM predicate, not a Rule and an Expected value: the browser box asks whether
    //◆   any node of the target's descendant-or-self carries ProbeValue as its normalized @value or ProbeText as
    //◆   its normalized text, by equality or by containment, and compares the one boolean against its own fixed
    //◆   true. A source row naming one text supplies it as both cells; this boundary performs no splitting,
    //◆   defaulting or duplication of its own. Each side must be text the predicate can ask for, so an empty or
    //◆   XML-whitespace-only side is refused. Neither a Rule nor an Expected cell is carried, and this shape
    //◆   polls like the retry it replaces rather than asking for one observation.
    //◆ The Rule aliases, closed and exact: "Equals", "Contains", "StartsWith" and "EqualsIgnoreCase" assert that
    //◆  comparison holds; "NotEquals" and "NotContains" assert the same comparison does not hold; "Matches" and
    //◆  "NotMatches" assert the same, but as a .NET regex pattern (CultureInvariant, case-sensitive) against the
    //◆  Expected cell instead of a literal text comparison, refused for childElementCount or an empty pattern.
    //◆  Each maps to one MatchRule (pattern rules keep OrdinalEquals) and one polarity; only Matches/NotMatches
    //◆  read their Expected cell as a pattern.
    //◆  VerifyCollection: Command, Target, KeyColumn, RowKey, (Column, Expected)+. VerifyCollectionMatches is the
    //◆  identical shape; an Expected cell spelled "REGEX(p)" is a pattern (p literal between the fixed wrapper,
    //◆  non-empty), every other cell literal (blank still means equality). Plain VerifyCollection never reads
    //◆  that spelling.
    //◆  WaitCondition: Command, Target, Neutral|Verification, visible/v1 (no Expected), text_equals/v1 (Expected
    //◆  literal) or text_matches/v1 (Expected a non-empty pattern, positive only).
    //◆  SetVerificationPoint: Command, Target(empty).
    //◆  ObserveValue: Command, Target, Property. Property is the closed alias set below and no Expected cell
    //◆   is carried, because this row observes and compares nothing.
    //◆ The Property aliases, closed and exact, shared by ObserveValue and the five-cell VerifyProperty:
    //◆  "textContent" is the existing raw text read,
    //◆  "value" the existing native control-value read (a non-control target is refused by the browser, visibly),
    //◆  "childElementCount" the immediate element-children count, and every other spelling the named DOM
    //◆  attribute itself (AttributeName). Only that last case carries an AttributeName; the three named aliases
    //◆  leave it absent. No spelling reaches an arbitrary property getter or evaluated expression.
    //◆  Value, Property, RowKey and Condition are the ProtectedValue (RowKey is also CollectionRowKey); Expected cells
    //◆  are the ExpectedValues in order; a shape with no such field carries an empty ProtectedValue and no
    //◆  ExpectedValues, so no unused field is ever counted as a consumed value. "Target" (not marked empty) must be
    //◆  non-empty; a Target marked "(empty)" must be empty. A row with fewer or more cells than its shape, or any
    //◆  other field, is refused, never trimmed or padded. AuthoredId is the row number in invariant decimal; Group
    //◆  and Page are the request's own. KeyColumn and Columns are nonempty exact names; Columns are unique, in authored
    //◆  order. RowKey may be empty but must be supplied. Qualifiers never default, alias or trim.
    //◆ Answer maps named runtime LineStatus values to the boundary's closed ScriptRowStatus. Passed is
    //◆  true only for Passed; Neutral remains distinct from failure (REQ-041/042). Unestablished, no answer and an
    //◆  unknown kind stop; every other known kind preserves actual Continue/Stop. Message begins with the mapped
    //◆  status name, then ": " and the runtime's opaque message; it never determines status or continuation.
    internal static class FitSharpVocabulary
    {
        private const long MaximumMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;

        //◆ The one company Login spelling this vertical supports, and the fixed course it expands to: this
        //◆  name alone selects TranslateLoginCourse instead of the single-line Translate fast path.
        private const string LoginCommand = "LoginWithWebAddressClientNameUserNamePassword";
        private const string HWidgetClickCommand = "HWidgetClickOnElementIdentifiedBy";
        private const string HWidgetSetTextCommand = "HWidgetElementIdentifiedBySetText";
        private const string HWidgetClearTextCommand = "HWidgetElementIdentifiedByClearText";
        private const string HWaitForAppearCommand = "HWaitForWidgetElementIdentifiedByAppearWithTimeout";
        private const string HWaitForGoneCommand = "HWaitForWidgetElementIdentifiedByGoneWithTimeout";
        private const string HWidgetStateCommand = "HWidgetElementIdentifiedByStateIs";
        private const string HWidgetPresenceCommand = "HWidgetElementIsDisplayingByIdentifiers";
        private const string HWidgetAbsenceCommand = "HWidgetElementIsNotDisplayingByIdentifiers";
        private const string WidgetTextFullCommand = "HWidgetElementIsDisplayingTextByIdentifiers";
        private const string WidgetTextPartialCommand = "HWidgetElementIsDisplayingPartialTextByIdentifiers";
        private const string WidgetTextNotFullCommand = "HWidgetElementIsNotDisplayingTextByIdentifiers";
        private const string WidgetTextNotPartialCommand = "HWidgetElementIsNotDisplayingPartialTextByIdentifiers";
        private const string WidgetTextSlotSeparator = "::";
        //◇ The no-pause spelling shares the full-value target; Browser owns the action budget.
        private const string DropDownClickCommand = "HDropDownClickOnValue";
        private const string DropDownClickPartialCommand = "HDropDownClickOnPartialValue";
        private const string DropDownClickNoPauseCommand = "HDropDownClickOnValueNoBuiltInPause";
        private const string DropDownPresenceCommand = "HDropDownElementIsDisplayingByValue";
        private const string DropDownPartialPresenceCommand = "HDropDownElementIsDisplayingByPartialValue";
        private const string HGetAttributeCommand = "HGetElementAttributeAndAttributeName";
        private const string HSetPollingCommand = "HSetPollingTimeout";
        private const string HResetPollingCommand = "HResetPollingTimeout";
        private const string GridClickByCoordCommand = "HWidgetGridClickCellByRowNumberColumnNumber";
        private const string GridRowCountCommand = "HWidgetGridRowCountIs";
        private const string LoginCompanyIdTarget = "#txtCompanyId";
        private const string LoginUserNameTarget = "#txtNewUserName";
        private const string LoginPasswordTarget = "#txtNewUserPass";
        private const string LoginNextTarget = "#MainContent_loginUI_cmdLogin";
        //◆ Legacy's own success predicate (Navigation.cs/PayrollFeatureToolbar.cs), read only, narrowed to one
        //◆  positive first-VISIBLE witness: the pinned Playwright 1.63.0 CSS :visible union of both candidate
        //◆  ids, chained to its own first match (`>> nth=0`) -- supported engine grammar, not a new query shape.
        //◆  Effects keep their own separate strict locators; this narrowing is for this one read only.
        private const string LoginToolbarTarget =
            "css=[id*='Client_FeatureToolbar_0']:visible, #DAYFORCE_GLOBAL_HEADER:visible >> nth=0";
        //◆ A fixed 60 s ceiling supplied directly as this one WaitCondition line's own OperationTimeout --
        //◆  no SetOperationTimeout/ResetOperationTimeout frame, no ambient mutation, and not derived from any
        //◆  Login argument. Core's own admission of a present OperationTimeout for WaitCondition/Verification
        //◆  is a separate change; this unit only supplies the typed line.
        private static readonly TimeSpan LoginToolbarTimeout = TimeSpan.FromSeconds(60);

        //◆ null when the row crosses; otherwise why it is refused, naming the command or field.
        internal static string Refusal(ScriptRowRequest row)
        {
            if (row == null || row.Cells.IsDefault || row.Cells.Length == 0) return "no command cell";
            ImmutableArray<string> cells = row.Cells;
            for (int at = 0; at < cells.Length; at++) if (cells[at] == null) return "a missing field";
            string command = cells[0];
            //◆ Company Close is the one supported command with no Target cell at all (A06): its own single
            //◆  raw cell, mapped to the existing generic EndSession, which the Target-bearing check below
            //◆  still requires and keeps unchanged.
            if (Is(command, "Close") || Is(command, HResetPollingCommand)) return Exactly(cells, 1, command);
            if (cells.Length < 2) return "missing Target field for " + command;
            string target = cells[1];
            if (Is(command, LoginCommand))
                return Required(target, command) ?? Exactly(cells, 5, command);
            if (Is(command, HWidgetClickCommand) || Is(command, HWidgetPresenceCommand)
                || Is(command, HWidgetAbsenceCommand) || Is(command, HWidgetClearTextCommand))
                return Exactly(cells, 4, command) ?? CompanyIdRefusal(cells, command);
            if (CompanyWidgetText(command))
            {
                string refusal = Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command, identifierAt: 4);
                return refusal ?? CompanyWidgetTextRefusal(cells[3], command);
            }
            if (Is(command, HWidgetSetTextCommand))
                return Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
            //◆ 0 and a representable over-90 value are not malformed here; the existing
            //◆  OperationTimeout admission refuses them.
            if (Is(command, HWaitForAppearCommand) || Is(command, HWaitForGoneCommand))
            {
                string shape = Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
                if (shape != null) return shape;
                return WholeSeconds(cells[4]) < 0 ? "malformed seconds field for " + command : null;
            }
            if (Is(command, HWidgetStateCommand))
            {
                string shape = Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
                if (shape != null) return shape;
                return CompanyTargetMapping.StatePredicate(cells[4]) == null
                    ? "unsupported states field for " + command + ": " + cells[4] : null;
            }
            if (IsHVerifyAttribute(command))
            {
                string shape = Required(target, command) ?? Exactly(cells, 4, command);
                if (shape != null) return shape;
                return string.IsNullOrEmpty(cells[2]) ? "missing Property field for " + command : null;
            }
            if (Is(command, HSetPollingCommand))
                return Exactly(cells, 2, command)
                    ?? (WholeSeconds(cells[1]) < 0 ? "malformed seconds field for " + command : null);
            if (Is(command, DropDownClickCommand) || Is(command, DropDownClickPartialCommand)
                || Is(command, DropDownClickNoPauseCommand) || Is(command, DropDownPresenceCommand)
                || Is(command, DropDownPartialPresenceCommand))
                return Exactly(cells, 2, command)
                    ?? (XmlBlank(target) ? "missing value field for " + command : null);
            if (Is(command, GridRowCountCommand))
            {
                string refusal = Exactly(cells, 4, command) ?? CompanyPageRefusal(cells[1], command);
                if (refusal != null) return refusal;
                long count = cells[3] == "0" ? 0 : PositiveOneBasedIndex(cells[3]);
                return count < 0 || count > int.MaxValue ? "malformed expRowCount field for " + command : null;
            }
            if (Is(command, GridClickByCoordCommand))
            {
                string gridShape = Exactly(cells, 5, command) ?? CompanyPageRefusal(cells[1], command);
                if (gridShape != null) return gridShape;
                if (string.IsNullOrEmpty(cells[2])) return "missing gridName field for " + command;
                if (PositiveOneBasedIndex(cells[3]) < 1) return "malformed rowNumber field for " + command;
                if (PositiveOneBasedIndex(cells[4]) < 1) return "malformed columnNumber field for " + command;
                return null;
            }
            if (Is(command, "EndSession") || Is(command, "ResetOperationTimeout")
                || Is(command, "SetVerificationPoint"))
                return Unused(target, command) ?? Exactly(cells, 2, command);
            if (Is(command, "EstablishSession") || Is(command, "Navigate") || Is(command, "ActivateTarget"))
                return Required(target, command) ?? Exactly(cells, 2, command);
            if (Is(command, "SetOperationTimeout"))
            {
                string shape = Unused(target, command) ?? Exactly(cells, 3, command);
                if (shape != null) return shape;
                return Milliseconds(cells[2]) < 0 ? "malformed Milliseconds field for SetOperationTimeout" : null;
            }
            if (Is(command, "ConfigureViewport")) return Unused(target, command) ?? Exactly(cells, 3, command);
            if (Is(command, "EnterText") || Is(command, "SelectOption") || Is(command, "ReplaceText"))
                return Required(target, command) ?? Exactly(cells, 3, command);
            if (Is(command, "VerifyProperty"))
            {
                string required = Required(target, command);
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
                        return XmlBlank(cells[3]) || XmlBlank(cells[4])
                            ? "blank probe field for VerifyProperty" : null;
                    if (PatternRule(cells[3]))
                    {
                        if (Is(cells[2], "childElementCount")) return "unsupported Property field for a pattern Rule";
                        return string.IsNullOrEmpty(cells[4]) ? "empty pattern field for VerifyProperty" : null;
                    }
                    return RuleOf(cells[3]).HasValue ? null : "unsupported Rule field";
                }
                string shape = Exactly(cells, 4, command);
                if (shape != null) return shape;
                return Is(cells[2], "text") || Is(cells[2], "value") ? null : "unsupported Property field";
            }
            if (Is(command, "ObserveValue") || Is(command, HGetAttributeCommand))
            {
                string shape = Required(target, command) ?? Exactly(cells, 3, command);
                if (shape != null) return shape;
                return string.IsNullOrEmpty(cells[2]) ? "missing Property field for ObserveValue" : null;
            }
            if (Is(command, "VerifyCollection") || Is(command, "VerifyCollectionMatches"))
            {
                string shape = Required(target, command);
                if (shape != null) return shape;
                if (cells.Length < 6 || (cells.Length - 4) % 2 != 0) return command + " needs KeyColumn, RowKey and Column/Expected pairs";
                if (string.IsNullOrEmpty(cells[2])) return "missing KeyColumn field";
                for (int at = 4; at < cells.Length; at += 2)
                {
                    if (string.IsNullOrEmpty(cells[at])) return "missing Column field";
                    for (int prior = 4; prior < at; prior += 2)
                        if (string.Equals(cells[prior], cells[at])) return "duplicate Column field";
                }
                if (Is(command, "VerifyCollectionMatches"))
                    for (int at = 5; at < cells.Length; at += 2)
                        //◆ Length alone tells "REGEX()" apart from a real pattern; no substring is built just
                        //◆  to check it here, and Translate below decodes the real one exactly once.
                        if (IsPatternCell(cells[at]) && cells[at].Length == PatternCellMinimumLength)
                            return "empty pattern field for VerifyCollectionMatches";
                return null;
            }
            if (Is(command, "WaitCondition"))
            {
                string shape = Required(target, command) ?? (cells.Length < 4 ? "missing field for WaitCondition" : null);
                if (shape != null) return shape;
                if (!Is(cells[2], "Neutral") && !Is(cells[2], "Verification")) return "malformed wait kind for WaitCondition";
                if (Is(cells[3], "visible/v1")) return Exactly(cells, 4, command);
                if (Is(cells[3], "text_equals/v1")) return Exactly(cells, 5, command);
                if (Is(cells[3], "text_matches/v1"))
                {
                    string waitShape = Exactly(cells, 5, command);
                    if (waitShape != null) return waitShape;
                    return string.IsNullOrEmpty(cells[4]) ? "empty pattern field for WaitCondition" : null;
                }
                return "unsupported Condition field";
            }
            return "unsupported command " + command;
        }

        //◆ Precondition: Refusal(row) is null. The row's typed line.
        internal static AuthoredLine Translate(ScriptRowRequest row)
        {
            ImmutableArray<string> cells = row.Cells;
            string command = cells[0];
            string authoredId = row.Row.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            //◆ Close has no Target cell to read (Refusal), so it is translated before any cells[1] access.
            if (Is(command, "Close"))
                return Line(row, authoredId, CommandIntent.EndSession, WaitIntent.NotAWait, null, "", "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, HResetPollingCommand))
                return Line(row, authoredId, CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, "", "", none, null, Selection(BrowserReadKind.None));
            string target = cells[1];
            if (Is(command, "SetOperationTimeout"))
            {
                TimeSpan setting = new TimeSpan(Milliseconds(cells[2]) * TimeSpan.TicksPerMillisecond);
                return Line(row, authoredId, CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, setting, target, "", none, null, Selection(BrowserReadKind.None));
            }
            if (Is(command, HSetPollingCommand))
            {
                long seconds = WholeSeconds(cells[1]);
                if (seconds == 0)
                    return Line(row, authoredId, CommandIntent.SetVerificationPoint, WaitIntent.NotAWait, null, "", "", none, null, Selection(BrowserReadKind.None));
                TimeSpan setting = new TimeSpan(seconds * TimeSpan.TicksPerSecond);
                return Line(row, authoredId, CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, setting, "", "", none, null, Selection(BrowserReadKind.None));
            }
            if (Is(command, "WaitCondition"))
            {
                WaitIntent wait = Is(cells[2], "Neutral") ? WaitIntent.Neutral : WaitIntent.Verification;
                BrowserReadKind kind = Is(cells[3], "visible/v1") ? BrowserReadKind.Visibility : BrowserReadKind.TextContent;
                ImmutableArray<bool> waitFlags = Is(cells[3], "text_matches/v1") ? ImmutableArray.Create(true) : default(ImmutableArray<bool>);
                return Line(row, authoredId, CommandIntent.WaitCondition, wait, null, target, cells[3], Tail(cells, 4), null, Selection(kind), waitFlags);
            }
            //◆ The probe shape polls like the legacy retry it replaces, so it asks for no single observation of
            //◆  its own; the execution's ambient verification point still makes it one read. It supplies no
            //◆  expected value and no rule: its expected result is the fixed true the browser box states.
            if (Is(command, "VerifyProperty") && cells.Length == 5 && ProbeKind(cells[2]).HasValue)
                return Line(row, authoredId, CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, target,
                    cells[2], ImmutableArray<string>.Empty, null,
                    new BrowserReadSelection(ProbeKind(cells[2]).Value, null, null,
                        ImmutableArray<string>.Empty, null, cells[3], cells[4]));
            if (Is(command, "VerifyProperty") && cells.Length == 5)
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.VerifyProperty,
                    WaitIntent.NotAWait, null, target, cells[2], Tail(cells, 4), row.Group, row.Page, row.Cells,
                    null, ObservedProperty(cells[2]), singleObservationRequested: true,
                    match: RuleOf(cells[3]).Value, negated: NegatedBy(cells[3]),
                    expectedPatternFlags: PatternRule(cells[3]) ? ImmutableArray.Create(true) : default(ImmutableArray<bool>));
            if (IsHVerifyAttribute(command))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.VerifyProperty,
                    WaitIntent.NotAWait, null, target, cells[2], ImmutableArray.Create(cells[3]), row.Group, row.Page, row.Cells,
                    null, ObservedProperty(cells[2]), singleObservationRequested: true,
                    match: HVerifyAttributeRule(command), negated: HVerifyAttributeNegated(command));
            if (Is(command, "VerifyProperty"))
                return Line(row, authoredId, CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, target, cells[2], Tail(cells, 3), null,
                    Selection(Is(cells[2], "text") ? BrowserReadKind.TextContent : BrowserReadKind.ControlValue));
            if (Is(command, "ObserveValue") || Is(command, HGetAttributeCommand))
                return Line(row, authoredId, CommandIntent.ObserveValue, WaitIntent.NotAWait, null, target, cells[2], none, null,
                    ObservedProperty(cells[2]));
            if (Is(command, "SetVerificationPoint"))
                return Line(row, authoredId, CommandIntent.SetVerificationPoint, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "VerifyCollection") || Is(command, "VerifyCollectionMatches"))
            {
                //◆ One shared row construction for the literal command and its pattern-decoding alias: the
                //◆  literal fast path hands its own Alternating result straight through, untouched and with
                //◆  no flags, exactly as before this alias existed; only VerifyCollectionMatches decodes.
                ImmutableArray<string> expectedRaw = Alternating(cells, 5);
                ImmutableArray<string> expectedValues = expectedRaw;
                ImmutableArray<bool> patternFlags = default(ImmutableArray<bool>);
                if (Is(command, "VerifyCollectionMatches"))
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
                return Line(row, authoredId, CommandIntent.VerifyCollection, WaitIntent.NotAWait, null, target, cells[3],
                    expectedValues, cells[3],
                    new BrowserReadSelection(BrowserReadKind.TableRow, cells[2], cells[3], Alternating(cells, 4)),
                    patternFlags);
            }
            if (Is(command, "ConfigureViewport"))
                return Line(row, authoredId, CommandIntent.ConfigureViewport, WaitIntent.NotAWait, null, target, cells[2], none, null, Selection(BrowserReadKind.None));
            if (Is(command, "EnterText"))
                return Line(row, authoredId, CommandIntent.EnterText, WaitIntent.NotAWait, null, target, cells[2], none, null, Selection(BrowserReadKind.None));
            if (Is(command, "ReplaceText"))
                return Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, target, cells[2], none, null, Selection(BrowserReadKind.None));
            if (Is(command, HWidgetPresenceCommand) || Is(command, HWidgetAbsenceCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]),
                    expectMatch: Is(command, HWidgetPresenceCommand));
            if (CompanyWidgetText(command))
            {
                string text = cells[3];
                int split = text.IndexOf(WidgetTextSlotSeparator, StringComparison.Ordinal);
                int textStart = split + WidgetTextSlotSeparator.Length;
                string expectedValue = split < 0 ? text : CopyText(text, 0, split);
                string expectedText = split < 0 ? text : CopyText(text, textStart, text.Length - textStart);
                bool partial = Is(command, WidgetTextPartialCommand) || Is(command, WidgetTextNotPartialCommand);
                bool expectMatch = Is(command, WidgetTextFullCommand) || Is(command, WidgetTextPartialCommand);
                return CompanyTargetCheck(row, authoredId, CompanyTargetMapping.BuildWidgetTextTarget(
                    cells[1], cells[2], cells[4], expectedValue, expectedText, partial), expectMatch);
            }
            if (Is(command, GridRowCountCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildGridRowCountTarget(cells[1], cells[2], cells[3]), expectMatch: true);
            if (Is(command, HWidgetClickCommand))
                return Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, HWidgetSetTextCommand))
                return Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), cells[4], none, null, Selection(BrowserReadKind.None));
            //◆ Same strict single-target ReplaceText as HWidgetElementIdentifiedBySetText, with an empty
            //◆  desired value, never a synthetic SetText row or an implicit first match.
            if (Is(command, HWidgetClearTextCommand))
                return Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, HWaitForAppearCommand) || Is(command, HWaitForGoneCommand))
                return CompanyWaitCheck(row, authoredId, CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]),
                    new TimeSpan(WholeSeconds(cells[4]) * TimeSpan.TicksPerSecond), negated: Is(command, HWaitForAppearCommand));
            if (Is(command, HWidgetStateCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildWidgetStateTarget(cells[1], cells[2], cells[3], cells[4]), expectMatch: true);
            if (Is(command, DropDownClickCommand) || Is(command, DropDownClickNoPauseCommand))
                return Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildDropDownValueTarget(target, partial: false), "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, DropDownClickPartialCommand))
                return Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildDropDownValueTarget(target, partial: true), "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, DropDownPresenceCommand) || Is(command, DropDownPartialPresenceCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildDropDownValueTarget(target, partial: Is(command, DropDownPartialPresenceCommand)),
                    expectMatch: true);
            if (Is(command, GridClickByCoordCommand))
                return Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildGridCellClickTarget(cells[1], cells[2], cells[3], cells[4]), "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "SelectOption"))
                return Line(row, authoredId, CommandIntent.SelectOption, WaitIntent.NotAWait, null, target, cells[2], none, null, Selection(BrowserReadKind.None));
            if (Is(command, "Navigate"))
                return Line(row, authoredId, CommandIntent.Navigate, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "ActivateTarget"))
                return Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "EstablishSession"))
                return Line(row, authoredId, CommandIntent.EstablishSession, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "EndSession"))
                return Line(row, authoredId, CommandIntent.EndSession, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            return Line(row, authoredId, CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
        }

        //◆ Precondition: Refusal(row) is null. True only for the one Login spelling this vertical supports --
        //◆  the caller routes it to TranslateLoginCourse and never to the single-line Translate above.
        internal static bool IsLoginCourse(ScriptRowRequest row)
        {
            return Is(row.Cells[0], LoginCommand);
        }

        //◆ Precondition: Refusal(row) is null and IsLoginCourse(row). One source row -> a finite, fixed
        //◆  course of real typed substeps (REQ-022's exact Command/OriginalFields/coordinates are the SAME
        //◆  on every line, from the existing Line(...) helper -- the row they each actually came from);
        //◆  intent/target/value alone identify the honest physical substep. The password cell stays verbatim
        //◆  in OriginalFields (approved fake-data scope) rather than a closed null slot.
        //◆ The fixed shape: navigate; three ReplaceText+ActivateTarget pairs on the new-login control ids;
        //◆  then one WaitCondition(Verification, toolbar visible) carrying its own 60 s OperationTimeout
        //◆  directly -- no SetOperationTimeout/ResetOperationTimeout frame and no global setting mutation
        //◆  anywhere in this course.
        internal static ImmutableArray<LoginCourseStep> TranslateLoginCourse(ScriptRowRequest row)
        {
            ImmutableArray<string> cells = row.Cells;
            string authoredId = row.Row.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string webAddress = cells[1];
            string clientName = cells[2];
            string userName = cells[3];
            string password = cells[4];
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            ImmutableArray<LoginCourseStep> steps = ImmutableArray.Create(
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.EstablishSession, WaitIntent.NotAWait, null, webAddress, "", none, null, Selection(BrowserReadKind.None)),
                    "EstablishSession"),
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, LoginCompanyIdTarget, clientName, none, null, Selection(BrowserReadKind.None)),
                    "ReplaceText(txtCompanyId)"),
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, LoginNextTarget, "", none, null, Selection(BrowserReadKind.None)),
                    "ActivateTarget(cmdLogin after client)"),
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, LoginUserNameTarget, userName, none, null, Selection(BrowserReadKind.None)),
                    "ReplaceText(txtNewUserName)"),
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, LoginNextTarget, "", none, null, Selection(BrowserReadKind.None)),
                    "ActivateTarget(cmdLogin after user)"),
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, LoginPasswordTarget, password, none, null, Selection(BrowserReadKind.None)),
                    "ReplaceText(txtNewUserPass)"),
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, LoginNextTarget, "", none, null, Selection(BrowserReadKind.None)),
                    "ActivateTarget(cmdLogin after password)"),
                new LoginCourseStep(
                    Line(row, authoredId, CommandIntent.WaitCondition, WaitIntent.Verification, LoginToolbarTimeout, LoginToolbarTarget, "visible/v1", none, null, Selection(BrowserReadKind.Visibility)),
                    "WaitCondition(feature toolbar visible)"));
            return steps;
        }

        //◆ The company LocatorBuilder's own precondition, mirrored here as a pre-dispatch refusal: nothing is
        //◆  sent, not even a browser call, exactly as the real source's hard StopTest("Invalid id usage
        //◆  detected") never reaches that element.
        private static string CompanyIdRefusal(ImmutableArray<string> cells, string command, int identifierAt = 3)
        {
            string refusal = CompanyPageRefusal(cells[1], command);
            if (refusal != null) return refusal;
            if (!string.IsNullOrEmpty(cells[identifierAt]) && string.IsNullOrEmpty(cells[2]))
                return "invalid id usage for " + command + " (identifier without type)";
            return null;
        }

        private static bool CompanyWidgetText(string command)
        {
            return Is(command, WidgetTextFullCommand) || Is(command, WidgetTextPartialCommand)
                || Is(command, WidgetTextNotFullCommand) || Is(command, WidgetTextNotPartialCommand);
        }

        //◆ A single literal applies to both branches. A pair supplies value first, then text.
        //◇ Empty pair branches could match a missing @value and are refused before evaluation.
        private static string CompanyWidgetTextRefusal(string text, string command)
        {
            if (XmlBlank(text)) return "missing text field for " + command;
            int split = text.IndexOf(WidgetTextSlotSeparator, StringComparison.Ordinal);
            if (split < 0) return null;
            int textStart = split + WidgetTextSlotSeparator.Length;
            if (text.IndexOf(WidgetTextSlotSeparator, textStart, StringComparison.Ordinal) >= 0
                || XmlBlank(CopyText(text, 0, split)) || XmlBlank(CopyText(text, textStart, text.Length - textStart)))
                return "expected two nonblank text slots for " + command;
            return null;
        }

        private static string CompanyPageRefusal(string pageName, string command)
        {
            if (string.IsNullOrEmpty(pageName)) return "missing pageName field for " + command;
            if (pageName == "*") return "missing literal id for " + command;
            if (pageName.StartsWith("EVR", StringComparison.Ordinal)) return "unsupported EVR alias for " + command;
            return null;
        }

        //◆ Both polarities use the current verification mode and stop on the first observed match to their condition.
        private static AuthoredLine CompanyTargetCheck(ScriptRowRequest row, string authoredId, string target,
            bool expectMatch)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.VerifyProperty,
                WaitIntent.NotAWait, null, target, "", ImmutableArray.Create("0"), row.Group, row.Page, row.Cells,
                null, Selection(BrowserReadKind.SelectorMatchCount), negated: expectMatch);
        }

        //◆ Gone keeps the equals-zero comparison (passes once the count returns to zero); Appear
        //◆  negates it (passes once the count is nonzero).
        private static AuthoredLine CompanyWaitCheck(ScriptRowRequest row, string authoredId, string target,
            TimeSpan timeout, bool negated)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.WaitCondition,
                WaitIntent.Neutral, timeout, target, "", ImmutableArray.Create("0"), row.Group, row.Page, row.Cells,
                null, Selection(BrowserReadKind.SelectorMatchCount), negated: negated);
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

        private static AuthoredLine Line(ScriptRowRequest row, string authoredId, CommandIntent intent, WaitIntent wait, TimeSpan? timeout, string target, string value, ImmutableArray<string> expected, string rowKey, BrowserReadSelection selection, ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>))
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], intent, wait, timeout, target, value, expected, row.Group, row.Page, row.Cells, rowKey, selection, expectedPatternFlags: expectedPatternFlags);
        }

        private static BrowserReadSelection Selection(BrowserReadKind kind)
        {
            return new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty);
        }

        //◆ The closed alias set of the Rule field: the one comparison that spelling names, and absent for every
        //◆ other text, which is what makes an unsupported spelling a refusal rather than a default. Matches and
        //◆ NotMatches ask for a pattern decision (PatternRule), not a different MatchRule; nothing here is
        //◆ trimmed, folded or defaulted.
        private static MatchRule? RuleOf(string field)
        {
            if (Is(field, "Equals") || Is(field, "NotEquals") || Is(field, "Matches") || Is(field, "NotMatches")) return MatchRule.OrdinalEquals;
            if (Is(field, "Contains") || Is(field, "NotContains")) return MatchRule.Contains;
            if (Is(field, "StartsWith")) return MatchRule.StartsWith;
            if (Is(field, "EqualsIgnoreCase")) return MatchRule.EqualsAsciiIgnoreCase;
            return null;
        }

        //◆ These spellings invert the result of their selected comparison.
        private static bool NegatedBy(string field)
        {
            return Is(field, "NotEquals") || Is(field, "NotContains") || Is(field, "NotMatches");
        }

        private static bool IsHVerifyAttribute(string command)
        {
            return Is(command, "HVerifyElementAttributeEquals") || Is(command, "HVerifyElementAttributeContains")
                || Is(command, "HVerifyElementAttributeStartsWith") || Is(command, "HVerifyElementAttributeEqualsIgnoreCase")
                || Is(command, "HVerifyElementAttributeNotEquals") || Is(command, "HVerifyElementAttributeNotContains");
        }

        private static MatchRule HVerifyAttributeRule(string command)
        {
            if (Is(command, "HVerifyElementAttributeContains") || Is(command, "HVerifyElementAttributeNotContains")) return MatchRule.Contains;
            if (Is(command, "HVerifyElementAttributeStartsWith")) return MatchRule.StartsWith;
            if (Is(command, "HVerifyElementAttributeEqualsIgnoreCase")) return MatchRule.EqualsAsciiIgnoreCase;
            return MatchRule.OrdinalEquals;
        }

        private static bool HVerifyAttributeNegated(string command)
        {
            return Is(command, "HVerifyElementAttributeNotEquals") || Is(command, "HVerifyElementAttributeNotContains");
        }

        //◆ Matches/NotMatches keep the OrdinalEquals rule above but ask for a pattern decision instead of a
        //◆  literal one; this names only that intent, not a new MatchRule member.
        private static bool PatternRule(string field)
        {
            return Is(field, "Matches") || Is(field, "NotMatches");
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
            return CopyText(cell, prefixLength, cell.Length - prefixLength - 1);
        }

        private static string CopyText(string text, int start, int length)
        {
            char[] buffer = new char[length];
            for (int at = 0; at < buffer.Length; at++) buffer[at] = text[start + at];
            return new string(buffer);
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
            if (Is(field, "selfOrChildValueOrTextFull/v1")) return BrowserReadKind.TextProbeFull;
            if (Is(field, "selfOrChildValueOrTextPartial/v1")) return BrowserReadKind.TextProbePartial;
            return null;
        }

        //◆ Nothing the predicate can ask for: empty, or only the four characters XML whitespace normalization
        //◆  collapses. Every other space, U+00A0 included, is real text here.
        private static bool XmlBlank(string field)
        {
            for (int at = 0; at < field.Length; at++)
            {
                char unit = field[at];
                if (unit != ' ' && unit != '\t' && unit != '\r' && unit != '\n') return false;
            }
            return true;
        }

        private static BrowserReadSelection ObservedProperty(string property)
        {
            if (Is(property, "textContent")) return Selection(BrowserReadKind.TextContent);
            if (Is(property, "value")) return Selection(BrowserReadKind.ControlValue);
            if (Is(property, "childElementCount")) return Selection(BrowserReadKind.ChildElementCount);
            return new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, property);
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

        private static bool Is(string cell, string spelling)
        {
            return string.Equals(cell, spelling);
        }

        private static string Exactly(ImmutableArray<string> cells, int count, string command)
        {
            if (cells.Length < count) return "missing field for " + command;
            return cells.Length > count ? "extra field for " + command : null;
        }

        private static string Required(string target, string command)
        {
            return string.IsNullOrEmpty(target) ? "missing Target field for " + command : null;
        }

        private static string Unused(string target, string command)
        {
            return string.IsNullOrEmpty(target) ? null : "unused Target field for " + command + " is not empty";
        }

        //◆ whole decimal digits at most bound; -1 for anything else (empty, a sign, a fraction,
        //◆  a separator, another digit form, or too large). Shared by Milliseconds and WholeSeconds,
        //◆  whose only difference is the bound.
        private static long Digits(string field, long bound)
        {
            if (string.IsNullOrEmpty(field)) return -1;
            long value = 0;
            for (int at = 0; at < field.Length; at++)
            {
                char digit = field[at];
                if (digit < '0' || digit > '9') return -1;
                long next = digit - '0';
                if (value > (bound - next) / 10) return -1;
                value = value * 10 + next;
            }
            return value;
        }

        //◆ the whole milliseconds of one or more invariant decimal digits whose ticks are representable;
        //◆  -1 for anything else, same discipline as Digits above (the long-standing bound here).
        private static long Milliseconds(string field)
        {
            return Digits(field, MaximumMilliseconds);
        }

        //◆ A strict positive one-based index: the first digit must be '1'-'9' (no sign, no leading
        //◆  zero, no fraction, not empty); -1 for anything else, same discipline as Milliseconds/
        //◆  PageLifecycle.CanonicalCount -- never a silently-clamped or truncated row/column number.
        private static long PositiveOneBasedIndex(string field)
        {
            if (string.IsNullOrEmpty(field)) return -1;
            if (field[0] < '1' || field[0] > '9') return -1;
            long value = 0;
            for (int at = 0; at < field.Length; at++)
            {
                char digit = field[at];
                if (digit < '0' || digit > '9') return -1;
                long next = digit - '0';
                if (value > (MaximumMilliseconds - next) / 10) return -1;
                value = value * 10 + next;
            }
            return value;
        }

        //◆ The legacy int domain: whole seconds, same discipline as Digits above with int.MaxValue
        //◆  as the bound.
        private static long WholeSeconds(string field)
        {
            return Digits(field, int.MaxValue);
        }

    }
}
