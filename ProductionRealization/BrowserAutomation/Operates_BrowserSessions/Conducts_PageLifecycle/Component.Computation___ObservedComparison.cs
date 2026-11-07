//◆ Compares provider observations with authored expectations in cell order, under one closed rule set.
//◆ Best-known arts: pure functions; explicit comparison policy.
//◇ Minimal sufficiency: four measured literal rules over code units; no pattern engine or provider-side policy.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ the provider observes and never compares; this is the one place a comparison happens. Cells are taken
    //◆  in the provider's detail-then-cell order and paired with ExpectedValues by position.
    //◆ This owner also holds the one negation. A caller never negates a verdict: an operation that asserts a
    //◆  comparison does NOT hold states that polarity here, and it is applied to each genuinely observed value.
    //◆  Negating the whole verdict instead would turn "nothing was observed" into a pass, so a missing target, an
    //◆  attribute that is not set and an unreadable page would each satisfy a negative check.
    internal static class ObservedComparison
    {
        //◆ The matcher name a cell records for each rule and polarity, so a recorded comparison says which rule
        //◆  actually decided it. Matcher stays the ordinal-equality name, which is what every operation that
        //◆  states no rule still records.
        internal const string Matcher = "ordinal-equals";
        internal const string ContainsMatcher = "contains";
        internal const string StartsWithMatcher = "starts-with";
        internal const string AsciiEqualsMatcher = "equals-ascii-ignore-case";
        internal const string NotMatcher = "not-ordinal-equals";
        internal const string NotContainsMatcher = "not-contains";
        internal const string NotStartsWithMatcher = "not-starts-with";
        internal const string NotAsciiEqualsMatcher = "not-equals-ascii-ignore-case";
        //◆ A pattern cell records that a pattern decided it, not which literal rule it would have used: the
        //◆  authored spelling alone cannot say whether it was read as a pattern, so the recorded matcher does.
        internal const string PatternMatcher = "pattern-matches";
        internal const string NotPatternMatcher = "not-pattern-matches";
        private static readonly ImmutableArray<string> Visible = ImmutableArray.Create("true");

        //◆ Null text or an undeclared rule matches nothing. Empty expected text is literal and matches any
        //◆  non-null text under Contains or StartsWith. Literal chooses the separate table-cell rule.
        internal static bool Matches(MatchRule rule, string observed, string expected)
        {
            if (observed == null || expected == null) return false;
            if (rule == MatchRule.OrdinalEquals) return string.Equals(observed, expected);
            if (rule == MatchRule.StartsWith) return observed.StartsWith(expected, StringComparison.Ordinal);
            if (rule == MatchRule.Contains) return observed.IndexOf(expected, StringComparison.Ordinal) >= 0;
            if (rule == MatchRule.EqualsAsciiIgnoreCase) return AsciiEquals(observed, expected);
            return false;
        }

        //◆ Whether a rule code is one this comparison declares, so a request carrying any other is refused
        //◆  before it reaches an operation. A value outside the closed set is no comparison, not a default one.
        internal static bool Declared(MatchRule rule)
        {
            return rule == MatchRule.OrdinalEquals || rule == MatchRule.Contains
                || rule == MatchRule.StartsWith || rule == MatchRule.EqualsAsciiIgnoreCase;
        }

        //◆ Equal length and every code unit equal after folding A-Z to a-z and nothing else, so no other
        //◆  alphabet's case, no dotless i and no single-character expansion takes part.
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

        //◆ One literal name per rule and polarity, so a recorded cell says which comparison decided it without
        //◆  a reader composing the name from two fields.
        private static string MatcherOf(MatchRule rule, bool negated)
        {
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

        //◆ Visibility and both text probes use the owner's fixed true expectation.
        internal static ImmutableArray<string> Expected(BrowserReadSelection selection, ImmutableArray<string> authored)
        {
            return selection.Kind == BrowserReadKind.Visibility
                || selection.Kind == BrowserReadKind.TextProbeFull
                || selection.Kind == BrowserReadKind.TextProbePartial ? Visible : authored;
        }

        //◆ Preserve the provider observations and record the rule actually applied to each paired cell.
        //◆ No expectations means no comparison. Unread, unpaired and undecided cells satisfy neither polarity.
        //◆ Pattern decisions come from the Protocol and align by expectation index.
        //◇ Selection is explicit because omitting it would lose the table-cell rule. Null leaves the rule as authored.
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
                    bool matched = read && (!pattern || Settled(patternDecisions, paired)) && held != negated;
                    cells[c] = cell == null ? null : new ComparisonCell(cell.Row, cell.Column, wanted, cell.Observation, cell.ProtectedObserved, pattern ? MatcherOfPattern(negated) : MatcherOf(applied, negated), matched);
                    paired++;
                }
                details[d] = new CommandDetail(detail.Identity, detail.ParentIdentity, detail.Stage, detail.Observation, detail.Observed, ImmutableArray.Create(cells));
            }
            return ImmutableArray.Create(details);
        }

        //◆ The observed text paired to each expected value by this owner's one pairing rule -- cells in the
        //◆  provider's detail-then-cell order -- or null where that position is unpaired or carries no read
        //◆  text. The Protocol asks for this so it can evaluate only the pattern positions, without a second
        //◆  pairing rule anywhere and without copying any observed text.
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

        //◆ Whether this pattern position's own decision was settled at all, and whether it held. An absent
        //◆  decision is Undecided by construction, so a missing vector can never read as a match.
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

        //◆ A blank expected table cell under Contains uses ordinal equality. Scalar rows keep Contains.
        //◇ Literal containment of an empty string would let every observed table cell pass.
        private static MatchRule Literal(MatchRule rule, string wanted, BrowserReadSelection selection)
        {
            return rule == MatchRule.Contains && wanted != null && wanted.Length == 0
                && selection != null && selection.Kind == BrowserReadKind.TableRow
                ? MatchRule.OrdinalEquals : rule;
        }

        //◆ A pure read needs one cell with observed text, including empty text, or an explicit absent attribute.
        //◆ A missing element has no cell and cannot establish absence of its attribute.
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

        //◆ Every expected value is paired with a matched cell and no cell is unpaired. Visibility's
        //◆  fixed expected true is supplied by Expected, never inferred from the presence of a detail.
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
