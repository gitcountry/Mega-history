//◆ Scope: Compare provider observations with authored expectations in cell order.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    Only this owner compares and applies negation to each genuinely observed paired cell, in detail
    //◆               then cell order. Never invert a whole verdict; unread, missing and unpaired values satisfy neither
        //◆               polarity. An undeclared literal rule establishes neither polarity nor a matcher identity.
    internal static class ObservedComparison
    {
        internal const string Matcher = "ordinal-equals";
        internal const string ContainsMatcher = "contains";
        internal const string StartsWithMatcher = "starts-with";
        internal const string AsciiEqualsMatcher = "equals-ascii-ignore-case";
        internal const string NotMatcher = "not-ordinal-equals";
        internal const string NotContainsMatcher = "not-contains";
        internal const string NotStartsWithMatcher = "not-starts-with";
        internal const string NotAsciiEqualsMatcher = "not-equals-ascii-ignore-case";
        //◆ BoundInference:
        //◆   From:       PatternMatcher
        //◆   Warrants:   A pattern decided the cell, independent of the same spelling as literal.
        internal const string PatternMatcher = "pattern-matches";
        internal const string NotPatternMatcher = "not-pattern-matches";
        private static readonly ImmutableArray<string> Visible = ImmutableArray.Create("true");

        //◆ Invariant:    Null or undeclared rule matches nothing. Empty literal text under Contains or StartsWith
        //◆               matches any non-null text, subject to the table-cell rule.
        internal static bool Matches(MatchRule rule, string observed, string expected)
        {
            if (observed == null || expected == null) return false;
            if (rule == MatchRule.OrdinalEquals) return string.Equals(observed, expected);
            if (rule == MatchRule.StartsWith) return observed.StartsWith(expected, StringComparison.Ordinal);
            if (rule == MatchRule.Contains) return observed.IndexOf(expected, StringComparison.Ordinal) >= 0;
            if (rule == MatchRule.EqualsAsciiIgnoreCase) return AsciiEquals(observed, expected);
            return false;
        }

        internal static bool Declared(MatchRule rule)
        {
            return rule == MatchRule.OrdinalEquals || rule == MatchRule.Contains
                || rule == MatchRule.StartsWith || rule == MatchRule.EqualsAsciiIgnoreCase;
        }

        //◆ Invariant:    Only ASCII A–Z folds; all other code units and lengths must match exactly.
        private static bool AsciiEquals(string observed, string expected)
        {
            if (observed.Length != expected.Length) return false;
            for (int at = 0; at < observed.Length; at++)
                if (Folded(observed[at]) != Folded(expected[at])) return false;
            return true;
        }

        private static char Folded(char unit)
        {
            return unit >= 'A' && unit <= 'Z' ? (char)(unit - 'A' + 'a') : unit;
        }

        private static string MatcherOf(MatchRule rule, bool negated)
        {
            if (!Declared(rule)) return null;
            if (rule == MatchRule.Contains) return negated ? NotContainsMatcher : ContainsMatcher;
            if (rule == MatchRule.StartsWith) return negated ? NotStartsWithMatcher : StartsWithMatcher;
            if (rule == MatchRule.EqualsAsciiIgnoreCase)
                return negated ? NotAsciiEqualsMatcher : AsciiEqualsMatcher;
            return negated ? NotMatcher : Matcher;
        }

        private static string MatcherOfPattern(bool negated)
        {
            return negated ? NotPatternMatcher : PatternMatcher;
        }

        internal static ImmutableArray<string> Expected(BrowserReadSelection selection, ImmutableArray<string> authored)
        {
            return selection.Kind == BrowserReadKind.Visibility
                || selection.Kind == BrowserReadKind.TextProbeFull
                || selection.Kind == BrowserReadKind.TextProbePartial ? Visible : authored;
        }

        //◆ Invariant:    Preserve provider observations and the matcher actually applied. Pattern decisions come from
        //◆               Protocol by expectation index. A null selection keeps the authored literal rule.
        internal static ImmutableArray<CommandDetail> Compare(ImmutableArray<CommandDetail> observed,
            ImmutableArray<string> expected, BrowserReadSelection selection,
            MatchRule rule = MatchRule.OrdinalEquals, bool negated = false,
            ImmutableArray<bool> patternFlags = default(ImmutableArray<bool>),
            ImmutableArray<TextPatternDecision> patternDecisions = default(ImmutableArray<TextPatternDecision>))
        {
            if (observed.IsDefault) return ImmutableArray<CommandDetail>.Empty;
            if (expected.IsDefault || expected.Length == 0) return observed;
            var details = new CommandDetail[observed.Length];
            int paired = 0;
            for (int d = 0; d < observed.Length; d++)
            {
                CommandDetail detail = observed[d];
                if (detail == null || detail.Cells.IsDefault)
                {
                    details[d] = detail;
                    continue;
                }
                var cells = new ComparisonCell[detail.Cells.Length];
                for (int c = 0; c < detail.Cells.Length; c++)
                {
                    ComparisonCell cell = detail.Cells[c];
                    string wanted = paired < expected.Length ? expected[paired] : null;
                    bool read = paired < expected.Length && wanted != null && cell != null
                        && cell.Observation == Disposition.Observed && cell.ProtectedObserved != null;
                    bool pattern = Patterned(patternFlags, paired);
                    MatchRule applied = Literal(rule, wanted, selection);
                    bool held = pattern
                        ? Decided(patternDecisions, paired)
                        : read && Matches(applied, cell.ProtectedObserved, wanted);
                    bool settled = pattern ? Settled(patternDecisions, paired) : Declared(applied);
                    bool matched = read && settled && held != negated;
                    cells[c] = cell == null ? null : new ComparisonCell(cell.Row, cell.Column, wanted, cell.Observation, cell.ProtectedObserved, pattern ? MatcherOfPattern(negated) : MatcherOf(applied, negated), matched);
                    paired++;
                }
                details[d] = new CommandDetail(detail.Identity, detail.ParentIdentity, detail.Stage, detail.Observation, detail.Observed, ImmutableArray.Create(cells));
            }
            return ImmutableArray.Create(details);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair observed text here for Protocol pattern evaluation.
        //◇   Because:    Both branches use the same pairing and no observed text is copied.
        internal static ImmutableArray<string> PairedValues(ImmutableArray<CommandDetail> observed,
            ImmutableArray<string> expected)
        {
            if (expected.IsDefault || expected.Length == 0) return ImmutableArray<string>.Empty;
            var values = new string[expected.Length];
            if (observed.IsDefault) return ImmutableArray.Create(values);
            int paired = 0;
            for (int d = 0; d < observed.Length && paired < expected.Length; d++)
            {
                CommandDetail detail = observed[d];
                if (detail == null || detail.Cells.IsDefault) continue;
                for (int c = 0; c < detail.Cells.Length && paired < expected.Length; c++)
                {
                    ComparisonCell cell = detail.Cells[c];
                    values[paired] = cell != null && cell.Observation == Disposition.Observed
                        ? cell.ProtectedObserved : null;
                    paired++;
                }
            }
            return ImmutableArray.Create(values);
        }

        private static bool Patterned(ImmutableArray<bool> flags, int at)
        {
            return !flags.IsDefault && at < flags.Length && flags[at];
        }

        private static bool Settled(ImmutableArray<TextPatternDecision> decisions, int at)
        {
            return !decisions.IsDefault && at < decisions.Length
                && decisions[at] != TextPatternDecision.Undecided;
        }

        private static bool Decided(ImmutableArray<TextPatternDecision> decisions, int at)
        {
            return !decisions.IsDefault && at < decisions.Length
                && decisions[at] == TextPatternDecision.Matched;
        }

        //◆ Invariant:    A blank expected table cell under Contains uses ordinal equality. Scalar Contains remains
        //◆               literal.
        private static MatchRule Literal(MatchRule rule, string wanted, BrowserReadSelection selection)
        {
            return rule == MatchRule.Contains && wanted != null && wanted.Length == 0
                && selection != null && selection.Kind == BrowserReadKind.TableRow
                ? MatchRule.OrdinalEquals : rule;
        }

        //◆ BoundInference:
        //◆   From:       Qualified pure read
        //◆   Warrants:   One observed cell carries text, including empty, or an explicit absent attribute. A missing
        //◆               element cannot establish attribute absence.
        internal static bool Qualified(ImmutableArray<CommandDetail> observed, BrowserReadSelection selection)
        {
            if (observed.IsDefault || observed.Length != 1 || selection == null) return false;
            CommandDetail detail = observed[0];
            if (detail == null || detail.Cells.IsDefault || detail.Cells.Length != 1) return false;
            ComparisonCell cell = detail.Cells[0];
            if (cell == null) return false;
            if (cell.Observation == Disposition.Observed) return cell.ProtectedObserved != null;
            return cell.Observation == Disposition.Absent && selection.Kind == BrowserReadKind.Attribute;
        }

        internal static bool Satisfied(ImmutableArray<CommandDetail> compared, ImmutableArray<string> expected)
        {
            if (compared.IsDefault || expected.IsDefault) return false;
            if (expected.Length == 0) return false;
            int cells = 0;
            for (int d = 0; d < compared.Length; d++)
            {
                CommandDetail detail = compared[d];
                if (detail == null || detail.Cells.IsDefault) continue;
                for (int c = 0; c < detail.Cells.Length; c++)
                {
                    ComparisonCell cell = detail.Cells[c];
                    if (cell == null || !cell.Matched) return false;
                    cells++;
                }
            }
            return cells == expected.Length;
        }
    }
}
