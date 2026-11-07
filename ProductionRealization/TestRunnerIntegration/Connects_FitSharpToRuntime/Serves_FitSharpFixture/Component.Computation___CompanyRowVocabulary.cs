//◆ Recognizes, validates and translates the company TestId/grid row family.
//◆ Best-known arts: anti-corruption layer; one-way delegation from the generic vocabulary.
//◇ Minimal sufficiency: the one fan-out-prone company group (Click/Presence/Absence/ClearText/SetText/
//◇  State/Grid), not every PFBN-spelled row.
//◆ Outward PFBN spellings whose target meaning is CompanyTargetMapping's. FitSharpVocabulary calls
//◆  here one-way for these spellings and for the shared target/wait count-check construction every
//◆  company row -- moved here or not -- still uses; nothing here calls back into it.
//◇ HWaitForWidgetElementIdentifiedByAppear/GoneWithTimeout, the dropdown family and the widget-text
//◇  family stay with FitSharpVocabulary: their own refusal already depends on its generic
//◇  whole-seconds/blank-text primitives, and moving them would force either a call back into
//◇  FitSharpVocabulary (the one-way dependency this seam exists to keep) or a second copy of those
//◇  primitives -- trading one kind of change pressure for another, which the accepted disposition
//◇  asks this slice to avoid.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal static class CompanyRowVocabulary
    {
        private const string HWidgetClickCommand = "HWidgetClickOnElementIdentifiedBy";
        private const string HWidgetSetTextCommand = "HWidgetElementIdentifiedBySetText";
        private const string HWidgetClearTextCommand = "HWidgetElementIdentifiedByClearText";
        private const string HWidgetStateCommand = "HWidgetElementIdentifiedByStateIs";
        private const string HWidgetPresenceCommand = "HWidgetElementIsDisplayingByIdentifiers";
        private const string HWidgetAbsenceCommand = "HWidgetElementIsNotDisplayingByIdentifiers";
        private const string GridClickByCoordCommand = "HWidgetGridClickCellByRowNumberColumnNumber";
        private const string GridRowCountCommand = "HWidgetGridRowCountIs";

        //◆ True for exactly the command spellings this unit owns; FitSharpVocabulary checks this before
        //◆  delegating Refusal/Translate to here, and owns every other spelling itself.
        internal static bool Recognizes(string command)
        {
            return Is(command, HWidgetClickCommand) || Is(command, HWidgetPresenceCommand)
                || Is(command, HWidgetAbsenceCommand) || Is(command, HWidgetClearTextCommand)
                || Is(command, HWidgetSetTextCommand) || Is(command, HWidgetStateCommand)
                || Is(command, GridRowCountCommand) || Is(command, GridClickByCoordCommand);
        }

        //◆ Precondition: Recognizes(command); cells has already passed FitSharpVocabulary's own generic
        //◆  null-cell and cells.Length >= 2 checks. Same wording and shape this group used before it
        //◆  moved here.
        internal static string Refusal(ImmutableArray<string> cells, string command)
        {
            if (Is(command, HWidgetClickCommand) || Is(command, HWidgetPresenceCommand)
                || Is(command, HWidgetAbsenceCommand) || Is(command, HWidgetClearTextCommand))
                return Exactly(cells, 4, command) ?? CompanyIdRefusal(cells, command);
            if (Is(command, HWidgetSetTextCommand))
                return Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
            if (Is(command, HWidgetStateCommand))
            {
                string shape = Exactly(cells, 5, command) ?? CompanyIdRefusal(cells, command);
                if (shape != null) return shape;
                return CompanyTargetMapping.StatePredicate(cells[4]) == null
                    ? "unsupported states field for " + command + ": " + cells[4] : null;
            }
            if (Is(command, GridRowCountCommand))
            {
                string refusal = Exactly(cells, 4, command) ?? CompanyPageRefusal(cells[1], command);
                if (refusal != null) return refusal;
                long count = cells[3] == "0" ? 0 : PositiveOneBasedIndex(cells[3]);
                return count < 0 || count > int.MaxValue ? "malformed expRowCount field for " + command : null;
            }
            //◆ Is(command, GridClickByCoordCommand): Recognizes admits no other spelling here.
            string gridShape = Exactly(cells, 5, command) ?? CompanyPageRefusal(cells[1], command);
            if (gridShape != null) return gridShape;
            if (string.IsNullOrEmpty(cells[2])) return "missing gridName field for " + command;
            if (PositiveOneBasedIndex(cells[3]) < 1) return "malformed rowNumber field for " + command;
            if (PositiveOneBasedIndex(cells[4]) < 1) return "malformed columnNumber field for " + command;
            return null;
        }

        //◆ Precondition: Refusal(...) is null for this row.
        internal static AuthoredLine Translate(ScriptRowRequest row, string authoredId, string command,
            ImmutableArray<string> cells)
        {
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            BrowserReadSelection noRead = new BrowserReadSelection(BrowserReadKind.None, null, null, none);
            if (Is(command, HWidgetPresenceCommand) || Is(command, HWidgetAbsenceCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]),
                    expectMatch: Is(command, HWidgetPresenceCommand));
            if (Is(command, GridRowCountCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildGridRowCountTarget(cells[1], cells[2], cells[3]), expectMatch: true);
            if (Is(command, HWidgetClickCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), "", none, row.Group, row.Page, row.Cells,
                    null, noRead);
            if (Is(command, HWidgetSetTextCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ReplaceText, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), cells[4], none, row.Group, row.Page, row.Cells,
                    null, noRead);
            //◆ Same strict single-target ReplaceText as HWidgetElementIdentifiedBySetText, with an empty
            //◆  desired value, never a synthetic SetText row or an implicit first match.
            if (Is(command, HWidgetClearTextCommand))
                return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ReplaceText, WaitIntent.NotAWait, null,
                    CompanyTargetMapping.BuildTestIdTarget(cells[1], cells[2], cells[3]), "", none, row.Group, row.Page, row.Cells,
                    null, noRead);
            if (Is(command, HWidgetStateCommand))
                return CompanyTargetCheck(row, authoredId,
                    CompanyTargetMapping.BuildWidgetStateTarget(cells[1], cells[2], cells[3], cells[4]), expectMatch: true);
            //◆ Is(command, GridClickByCoordCommand): Recognizes admits no other spelling here.
            return new AuthoredLine(authoredId, row.Row, command, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                CompanyTargetMapping.BuildGridCellClickTarget(cells[1], cells[2], cells[3], cells[4]), "", none, row.Group, row.Page, row.Cells,
                null, noRead);
        }

        //◆ Both polarities use the current verification mode and stop on the first observed match to their
        //◆  condition. Shared with FitSharpVocabulary's own remaining company target rows (widget text,
        //◆  dropdown presence) under the same one-way call.
        internal static AuthoredLine CompanyTargetCheck(ScriptRowRequest row, string authoredId, string target,
            bool expectMatch)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.VerifyProperty,
                WaitIntent.NotAWait, null, target, "", ImmutableArray.Create("0"), row.Group, row.Page, row.Cells,
                null, new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null, ImmutableArray<string>.Empty),
                negated: expectMatch);
        }

        //◆ Gone keeps the equals-zero comparison (passes once the count returns to zero); Appear negates
        //◆  it (passes once the count is nonzero). Shared with FitSharpVocabulary's own
        //◆  HWaitForWidgetElementIdentifiedByAppear/GoneWithTimeout, which stays there (needs its generic
        //◆  whole-seconds parser) but still reaches this one construction.
        internal static AuthoredLine CompanyWaitCheck(ScriptRowRequest row, string authoredId, string target,
            TimeSpan timeout, bool negated)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], CommandIntent.WaitCondition,
                WaitIntent.Neutral, timeout, target, "", ImmutableArray.Create("0"), row.Group, row.Page, row.Cells,
                null, new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null, ImmutableArray<string>.Empty),
                negated: negated);
        }

        //◆ The company LocatorBuilder's own precondition, mirrored here as a pre-dispatch refusal: nothing is
        //◆  sent, not even a browser call, exactly as the real source's hard StopTest("Invalid id usage
        //◆  detected") never reaches that element. Shared with FitSharpVocabulary's own remaining
        //◆  widget-text family under the same one-way call.
        internal static string CompanyIdRefusal(ImmutableArray<string> cells, string command, int identifierAt = 3)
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

        //◆ A strict positive one-based index: the first digit must be '1'-'9' (no sign, no leading zero,
        //◆  no fraction, not empty); -1 for anything else, never a silently-clamped or truncated
        //◆  row/column number. The overflow bound is this unit's own: any sufficiently large one guards
        //◆  the same accumulation, so it is not a cross-file reference to FitSharpVocabulary's bound.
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
                if (value > (MaximumRowOrColumn - next) / 10) return -1;
                value = value * 10 + next;
            }
            return value;
        }

        private const long MaximumRowOrColumn = long.MaxValue / TimeSpan.TicksPerMillisecond;

        //◆ Same trivial shape checks FitSharpVocabulary also uses, kept as this unit's own so it needs no
        //◆  reference back to it (one-way dependency): a string-equality test and an arity count, neither
        //◆  carrying any company or generic grammar of its own.
        private static bool Is(string cell, string spelling)
        {
            return string.Equals(cell, spelling);
        }

        private static string Exactly(ImmutableArray<string> cells, int count, string command)
        {
            if (cells.Length < count) return "missing field for " + command;
            return cells.Length > count ? "extra field for " + command : null;
        }
    }
}
