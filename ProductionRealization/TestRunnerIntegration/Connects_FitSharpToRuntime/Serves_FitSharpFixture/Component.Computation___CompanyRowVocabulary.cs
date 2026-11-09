//◆ Recognizes, validates and translates every company-only fixture row spelling.
//◆ Best-known arts: anti-corruption layer; one-way dependency.
//◇ Minimal sufficiency: one company-row home; FitSharpVocabulary keeps generic dispatch/grammar/decoding.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal static class CompanyRowVocabulary
    {
        //◆ The one company Login spelling this vertical supports, and the fixed course it expands to: this
        //◆  name alone selects TranslateLoginCourse instead of the single-line Translate fast path.
        private const string LoginCommand = "LoginWithWebAddressClientNameUserNamePassword";
        private const string HResetPollingCommand = "HResetPollingTimeout";
        private const string HSetPollingCommand = "HSetPollingTimeout";
        private const string HGetAttributeCommand = "HGetElementAttributeAndAttributeName";
        private const string HWaitForAppearCommand = "HWaitForWidgetElementIdentifiedByAppearWithTimeout";
        private const string HWaitForGoneCommand = "HWaitForWidgetElementIdentifiedByGoneWithTimeout";
        private const string HWidgetClickCommand = "HWidgetClickOnElementIdentifiedBy";
        private const string HWidgetSetTextCommand = "HWidgetElementIdentifiedBySetText";
        private const string HWidgetClearTextCommand = "HWidgetElementIdentifiedByClearText";
        private const string HWidgetStateCommand = "HWidgetElementIdentifiedByStateIs";
        private const string HWidgetPresenceCommand = "HWidgetElementIsDisplayingByIdentifiers";
        private const string HWidgetAbsenceCommand = "HWidgetElementIsNotDisplayingByIdentifiers";
        private const string GridClickByCoordCommand = "HWidgetGridClickCellByRowNumberColumnNumber";
        private const string GridRowCountCommand = "HWidgetGridRowCountIs";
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
        //◆  Login argument.
        private static readonly TimeSpan LoginToolbarTimeout = TimeSpan.FromSeconds(60);

        //◆ True for exactly the command spellings this unit owns; FitSharpVocabulary checks this before
        //◆  delegating Refusal/Translate to here, and owns every other spelling itself.
        internal static bool Recognizes(string command)
        {
            return ScriptRowFields.Is(command, "Close") || ScriptRowFields.Is(command, HResetPollingCommand) || ScriptRowFields.Is(command, LoginCommand)
                || ScriptRowFields.Is(command, HWidgetClickCommand) || ScriptRowFields.Is(command, HWidgetPresenceCommand)
                || ScriptRowFields.Is(command, HWidgetAbsenceCommand) || ScriptRowFields.Is(command, HWidgetClearTextCommand)
                || ScriptRowFields.Is(command, HWidgetSetTextCommand) || ScriptRowFields.Is(command, HWidgetStateCommand)
                || ScriptRowFields.Is(command, GridRowCountCommand) || ScriptRowFields.Is(command, GridClickByCoordCommand)
                || CompanyWidgetText(command)
                || ScriptRowFields.Is(command, DropDownClickCommand) || ScriptRowFields.Is(command, DropDownClickPartialCommand)
                || ScriptRowFields.Is(command, DropDownClickNoPauseCommand) || ScriptRowFields.Is(command, DropDownPresenceCommand)
                || ScriptRowFields.Is(command, DropDownPartialPresenceCommand)
                || ScriptRowFields.Is(command, HSetPollingCommand) || ScriptRowFields.Is(command, HGetAttributeCommand)
                || ScriptRowFields.Is(command, HWaitForAppearCommand) || ScriptRowFields.Is(command, HWaitForGoneCommand);
        }

        //◆ Precondition: Recognizes(command); cells has already passed FitSharpVocabulary's own generic
        //◆  no-command-cell and no-missing-field checks, which run before this is ever reached (the order
        //◆  trap: this unit's own Target-bearing check below runs before FitSharpVocabulary's own).
        internal static string Refusal(ImmutableArray<string> cells, string command)
        {
            //◆ Close is the one supported command with no Target cell at all (A06): its own single raw
            //◆  cell, mapped to the existing generic EndSession. HResetPollingTimeout carries the same
            //◆  one-cell shape.
            if (ScriptRowFields.Is(command, "Close") || ScriptRowFields.Is(command, HResetPollingCommand)) return ScriptRowFields.Exactly(cells, 1, command);
            if (cells.Length < 2) return "missing Target field for " + command;
            string target = cells[1];
            if (ScriptRowFields.Is(command, LoginCommand))
                return ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 5, command);
            if (ScriptRowFields.Is(command, HWidgetClickCommand) || ScriptRowFields.Is(command, HWidgetPresenceCommand)
                || ScriptRowFields.Is(command, HWidgetAbsenceCommand) || ScriptRowFields.Is(command, HWidgetClearTextCommand))
                return ScriptRowFields.Exactly(cells, 4, command) ?? CompanyIdRefusal(cells, command);
            if (ScriptRowFields.Is(command, HWidgetSetTextCommand))
                return ScriptRowFields.Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
            if (ScriptRowFields.Is(command, HWidgetStateCommand))
            {
                string shape = ScriptRowFields.Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
                if (shape != null) return shape;
                return CompanyTargetMapping.StatePredicate(cells[4]) == null
                    ? "unsupported states field for " + command + ": " + cells[4] : null;
            }
            if (CompanyWidgetText(command))
            {
                string refusal = ScriptRowFields.Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command, identifierAt: 4);
                return refusal ?? CompanyWidgetTextRefusal(cells[3], command);
            }
            if (ScriptRowFields.Is(command, DropDownClickCommand) || ScriptRowFields.Is(command, DropDownClickPartialCommand)
                || ScriptRowFields.Is(command, DropDownClickNoPauseCommand) || ScriptRowFields.Is(command, DropDownPresenceCommand)
                || ScriptRowFields.Is(command, DropDownPartialPresenceCommand))
                return ScriptRowFields.Exactly(cells, 2, command)
                    ?? (ScriptRowFields.XmlBlank(target) ? "missing value field for " + command : null);
            //◆ 0 sets the verification point; any other representable value is the operation timeout. The
            //◆  runtime alone judges the range, so an over-bound value is its own visible failure.
            if (ScriptRowFields.Is(command, HSetPollingCommand))
                return ScriptRowFields.Exactly(cells, 2, command)
                    ?? (WholeSeconds(cells[1]) < 0 ? "malformed seconds field for " + command : null);
            //◆ 0 and a representable over-90 value are not malformed here; the existing OperationTimeout
            //◆  admission refuses them.
            if (ScriptRowFields.Is(command, HWaitForAppearCommand) || ScriptRowFields.Is(command, HWaitForGoneCommand))
            {
                string shape = ScriptRowFields.Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
                if (shape != null) return shape;
                return WholeSeconds(cells[4]) < 0 ? "malformed seconds field for " + command : null;
            }
            if (ScriptRowFields.Is(command, HGetAttributeCommand))
            {
                string shape = ScriptRowFields.Required(target, command) ?? ScriptRowFields.Exactly(cells, 3, command);
                if (shape != null) return shape;
                return string.IsNullOrEmpty(cells[2]) ? "missing Property field for ObserveValue" : null;
            }
            if (ScriptRowFields.Is(command, GridRowCountCommand))
            {
                string refusal = ScriptRowFields.Exactly(cells, 4, command) ?? CompanyPageRefusal(cells[1], command);
                if (refusal != null) return refusal;
                long count = cells[3] == "0" ? 0 : PositiveOneBasedIndex(cells[3]);
                return count < 0 || count > int.MaxValue ? "malformed expRowCount field for " + command : null;
            }
            //◆ Is(command, GridClickByCoordCommand): every other Recognizes() spelling is handled above.
            string gridShape = ScriptRowFields.Exactly(cells, 5, command) ?? CompanyPageRefusal(cells[1], command);
            if (gridShape != null) return gridShape;
            if (string.IsNullOrEmpty(cells[2])) return "missing gridName field for " + command;
            if (PositiveOneBasedIndex(cells[3]) < 1) return "malformed rowNumber field for " + command;
            if (PositiveOneBasedIndex(cells[4]) < 1) return "malformed columnNumber field for " + command;
            return null;
        }

        //◆ Precondition: Refusal(...) is null for this row. Never reached for the Login spelling: FixtureEndpoint
        //◆  routes it to the bounded course (TranslateLoginCourse) instead of this single-line dispatch.
        internal static AuthoredLine Translate(ScriptRowRequest row, string authoredId, string command,
            ImmutableArray<string> cells)
        {
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            BrowserReadSelection noRead = new BrowserReadSelection(BrowserReadKind.None, null, null, none);
            //◆ Close has no Target cell to read (Refusal), so it is translated before any cells[1] access.
            if (ScriptRowFields.Is(command, "Close"))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.EndSession, WaitIntent.NotAWait, null,
                    "", "", none, row.Group, row.Page, row.Cells, null, noRead);
            if (ScriptRowFields.Is(command, HResetPollingCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null,
                    "", "", none, row.Group, row.Page, row.Cells, null, noRead);
            if (ScriptRowFields.Is(command, HWaitForAppearCommand) || ScriptRowFields.Is(command, HWaitForGoneCommand))
                return CompanyWaitCheck(row, authoredId, CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]),
                    new TimeSpan(WholeSeconds(cells[4]) * TimeSpan.TicksPerSecond), negated: ScriptRowFields.Is(command, HWaitForAppearCommand));
            if (ScriptRowFields.Is(command, HWidgetPresenceCommand) || ScriptRowFields.Is(command, HWidgetAbsenceCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]),
                    expectMatch: ScriptRowFields.Is(command, HWidgetPresenceCommand));
            if (ScriptRowFields.Is(command, GridRowCountCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildGridRowCountTarget(cells[1], cells[2], cells[3]), expectMatch: true);
            if (ScriptRowFields.Is(command, HWidgetClickCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), "", none, row.Group, row.Page, row.Cells,
                    null, noRead);
            if (ScriptRowFields.Is(command, HWidgetSetTextCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ReplaceText, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), cells[4], none, row.Group, row.Page, row.Cells,
                    null, noRead);
            //◆ Same strict single-target ReplaceText as HWidgetElementIdentifiedBySetText, with an empty
            //◆  desired value, never a synthetic SetText row or an implicit first match.
            if (ScriptRowFields.Is(command, HWidgetClearTextCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ReplaceText, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), "", none, row.Group, row.Page, row.Cells,
                    null, noRead);
            if (ScriptRowFields.Is(command, HWidgetStateCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildWidgetStateTarget(cells[1], cells[2], cells[3], cells[4]), expectMatch: true);
            if (CompanyWidgetText(command))
            {
                string text = cells[3];
                int split = text.IndexOf(WidgetTextSlotSeparator, StringComparison.Ordinal);
                int textStart = split + WidgetTextSlotSeparator.Length;
                string expectedValue = split < 0 ? text : ScriptRowFields.CopyText(text, 0, split);
                string expectedText = split < 0 ? text : ScriptRowFields.CopyText(text, textStart, text.Length - textStart);
                bool partial = ScriptRowFields.Is(command, WidgetTextPartialCommand) || ScriptRowFields.Is(command, WidgetTextNotPartialCommand);
                bool expectMatch = ScriptRowFields.Is(command, WidgetTextFullCommand) || ScriptRowFields.Is(command, WidgetTextPartialCommand);
                return CompanyTargetCheck(row, authoredId, CompanyTargetMapping.BuildWidgetTextTarget(
                    cells[1], cells[2], cells[4], expectedValue, expectedText, partial), expectMatch);
            }
            if (ScriptRowFields.Is(command, DropDownClickCommand) || ScriptRowFields.Is(command, DropDownClickNoPauseCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildDropDownValueTarget(cells[1], partial: false), "", none, row.Group, row.Page, row.Cells,
                    null, noRead);
            if (ScriptRowFields.Is(command, DropDownClickPartialCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildDropDownValueTarget(cells[1], partial: true), "", none, row.Group, row.Page, row.Cells,
                    null, noRead);
            if (ScriptRowFields.Is(command, DropDownPresenceCommand) || ScriptRowFields.Is(command, DropDownPartialPresenceCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildDropDownValueTarget(cells[1], partial: ScriptRowFields.Is(command, DropDownPartialPresenceCommand)),
                    expectMatch: true);
            if (ScriptRowFields.Is(command, HSetPollingCommand))
            {
                long seconds = WholeSeconds(cells[1]);
                if (seconds == 0)
                    return new AuthoredLine(authoredId, row.Row, command, CommandIntent.SetVerificationPoint, WaitIntent.NotAWait, null,
                        "", "", none, row.Group, row.Page, row.Cells, null, noRead);
                TimeSpan setting = new TimeSpan(seconds * TimeSpan.TicksPerSecond);
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, setting,
                    "", "", none, row.Group, row.Page, row.Cells, null, noRead);
            }
            if (ScriptRowFields.Is(command, HGetAttributeCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ObserveValue, WaitIntent.NotAWait, null,
                    cells[1], cells[2], none, row.Group, row.Page, row.Cells, null, ScriptRowFields.ObservedProperty(cells[2]));
            //◆ Is(command, GridClickByCoordCommand): every other Recognizes() spelling that reaches Translate
            //◆  is handled above.
            return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                CompanyTargetMapping.BuildGridCellClickTarget(cells[1], cells[2], cells[3], cells[4]), "", none, row.Group, row.Page, row.Cells,
                null, noRead);
        }

        //◆ Precondition: Refusal(row) is null. True only for the one Login spelling this vertical supports --
        //◆  the caller routes it to TranslateLoginCourse and never to the single-line Translate above.
        internal static bool IsLoginCourse(ScriptRowRequest row)
        {
            return ScriptRowFields.Is(row.Cells[0], LoginCommand);
        }

        //◆ Precondition: Refusal(row) is null and IsLoginCourse(row). One source row -> a finite, fixed
        //◆  course of real typed substeps (REQ-022's exact Command/OriginalFields/coordinates are the SAME
        //◆  on every line, from the shared ScriptRowFields.Line -- the row they each actually came from);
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
            BrowserReadSelection noRead = ScriptRowFields.Selection(BrowserReadKind.None);
            ImmutableArray<LoginCourseStep> steps = ImmutableArray.Create(
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.EstablishSession, WaitIntent.NotAWait, null, webAddress, "", none, null, noRead),
                    "EstablishSession"),
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, LoginCompanyIdTarget, clientName, none, null, noRead),
                    "ReplaceText(txtCompanyId)"),
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, LoginNextTarget, "", none, null, noRead),
                    "ActivateTarget(cmdLogin after client)"),
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, LoginUserNameTarget, userName, none, null, noRead),
                    "ReplaceText(txtNewUserName)"),
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, LoginNextTarget, "", none, null, noRead),
                    "ActivateTarget(cmdLogin after user)"),
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.ReplaceText, WaitIntent.NotAWait, null, LoginPasswordTarget, password, none, null, noRead),
                    "ReplaceText(txtNewUserPass)"),
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, LoginNextTarget, "", none, null, noRead),
                    "ActivateTarget(cmdLogin after password)"),
                new LoginCourseStep(
                    ScriptRowFields.Line(row, authoredId, CommandIntent.WaitCondition, WaitIntent.Verification, LoginToolbarTimeout, LoginToolbarTarget, "visible/v1", none, null, ScriptRowFields.Selection(BrowserReadKind.Visibility)),
                    "WaitCondition(feature toolbar visible)"));
            return steps;
        }

        private static bool CompanyWidgetText(string command)
        {
            return ScriptRowFields.Is(command, WidgetTextFullCommand) || ScriptRowFields.Is(command, WidgetTextPartialCommand)
                || ScriptRowFields.Is(command, WidgetTextNotFullCommand) || ScriptRowFields.Is(command, WidgetTextNotPartialCommand);
        }

        //◆ A single literal applies to both branches. A pair supplies value first, then text.
        //◇ Empty pair branches could match a missing @value and are refused before evaluation.
        private static string CompanyWidgetTextRefusal(string text, string command)
        {
            if (ScriptRowFields.XmlBlank(text)) return "missing text field for " + command;
            int split = text.IndexOf(WidgetTextSlotSeparator, StringComparison.Ordinal);
            if (split < 0) return null;
            int textStart = split + WidgetTextSlotSeparator.Length;
            if (text.IndexOf(WidgetTextSlotSeparator, textStart, StringComparison.Ordinal) >= 0
                || ScriptRowFields.XmlBlank(ScriptRowFields.CopyText(text, 0, split))
                || ScriptRowFields.XmlBlank(ScriptRowFields.CopyText(text, textStart, text.Length - textStart)))
                return "expected two nonblank text slots for " + command;
            return null;
        }

        //◆ Both polarities use the current verification mode and stop on the first observed match to their
        //◆  condition. Shared by every company target-presence row this unit owns.
        private static AuthoredLine CompanyTargetCheck(ScriptRowRequest row, string authoredId, string target,
            bool expectMatch)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.VerifyProperty,
                WaitIntent.NotAWait, null, target, "", ImmutableArray.Create("0"), row.Group, row.Page, row.Cells,
                null, new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null, ImmutableArray<string>.Empty),
                negated: expectMatch);
        }

        //◆ Gone keeps the equals-zero comparison (passes once the count returns to zero); Appear negates
        //◆  it (passes once the count is nonzero).
        private static AuthoredLine CompanyWaitCheck(ScriptRowRequest row, string authoredId, string target,
            TimeSpan timeout, bool negated)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.WaitCondition,
                WaitIntent.Neutral, timeout, target, "", ImmutableArray.Create("0"), row.Group, row.Page, row.Cells,
                null, new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null, ImmutableArray<string>.Empty),
                negated: negated);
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

        private static string CompanyPageRefusal(string pageName, string command)
        {
            if (string.IsNullOrEmpty(pageName)) return "missing pageName field for " + command;
            if (pageName == "*") return "missing literal id for " + command;
            if (pageName.StartsWith("EVR", StringComparison.Ordinal)) return "unsupported EVR alias for " + command;
            return null;
        }

        //◆ Preserve the grid coordinate ceiling independently of the timeout fields.
        private const long MaximumRowOrColumn = long.MaxValue / TimeSpan.TicksPerMillisecond;

        //◆ A positive one-based index starts with '1'-'9'. Invalid or overflowing fields return -1.
        private static long PositiveOneBasedIndex(string field)
        {
            return !string.IsNullOrEmpty(field) && field[0] >= '1' && field[0] <= '9'
                ? ScriptRowFields.Digits(field, MaximumRowOrColumn) : -1;
        }

        //◆ This unit's own alias-specific wrapper: only HSetPollingTimeout and the HWaitForAppear/Gone family
        //◆  need a whole-seconds reading, so ScriptRowFields keeps just the shared Digits primitive.
        private static long WholeSeconds(string field)
        {
            return ScriptRowFields.Digits(field, int.MaxValue);
        }
    }
}
