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

        //◆ The one applied comparison. Neither argument is a pattern and neither is normalized, trimmed or
        //◆  case-folded except exactly as EqualsAsciiIgnoreCase states; the two searching rules are the
        //◆  framework's own, asked for ordinally by name.
        //◆ A null expected or observed value matches nothing under any rule: it is no text to compare, not an
        //◆  empty one. An empty expected value is legitimate and every rule answers it exactly: equality only
        //◆  against another empty value, Contains and StartsWith against any value at all. This function is
        //◆  the rule it is given and narrows nothing; the one place a stated rule is narrowed before reaching
        //◆  it is Literal below, which says exactly when, and the matcher a cell records is that same rule.
        //◆ Every declared rule has its own branch and ANY other code matches nothing. There is no fallback rule,
        //◆  so an undeclared code is never quietly read as one of these and no later member could inherit
        //◆  another's comparison; a caller refuses such a code before it reaches an operation at all.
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

        //◆ The two text probes supply the same fixed true a visibility read does: each answers one boolean
        //◆  cell, so the authored row carries no expected value and this owner states the only one there is.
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

        //◆ each cell keeps the provider's row, column, observation and observed text and gains its paired
        //◆  expected value (null when unpaired), the matcher this comparison actually applied and Matched: a
        //◆  genuinely Observed cell whose own text satisfies the supplied rule, or, under the negated polarity,
        //◆  one whose text does not. A missing (default) detail list compares as empty.
        //◆ An Absent or Unavailable cell is matched under NEITHER polarity, and neither is an unpaired cell or an
        //◆  Observed cell holding no text: a negative check is an assertion about a value that was read, not about
        //◆  the absence of one.
        //◆ A read the author gave no expectation for is not compared at all: its cells keep the provider's own
        //◆  observation with no matcher and no match claim, so a pure getter never carries a comparison it never made.
        //◆ patternFlags, when supplied, marks by position which expected values are patterns; patternDecisions
        //◆  carries this operation's already-taken decision for each of those positions. The engine is the
        //◆  Protocol's to call: this owner keeps the one pairing law and reads a decision rather than making it.
        //◆  An Undecided position is not a mismatch, so it matches under NEITHER polarity -- the same rule an
        //◆  unread cell already has, which is what stops an unestablished reading becoming a negated pass.
        //◆ selection is the read's own typed selection, which Literal needs to tell a collection row from a
        //◆  scalar one. It is REQUIRED and takes no default: a caller that omitted it would silently lose the
        //◆  collection row's blank-cell rule, and losing a rule by omission is the one mistake this signature
        //◆  can prevent. A null states, deliberately, that no read is being described and nothing is narrowed.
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

        //◆ Whether this expected position was authored as a pattern. A default or short vector marks nothing,
        //◆  which is every row written before patterns existed.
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

        //◆ A partial COLLECTION row compares an EMPTY authored cell by equality: "contains nothing" holds of
        //◆  every value, so a blank cell in a partial table row would otherwise assert nothing at all. This is
        //◆  the one place a row's stated rule is narrowed, and only for a table row's own empty cell.
        //◆ A scalar row is NOT narrowed: there an empty expected value under Contains keeps the documented
        //◆  meaning stated above, matching any value at all, because that is a legitimate authored input whose
        //◆  meaning this slice was not granted leave to change.
        //◆ Contains is the ONLY partial rule a collection row admits -- the caller refuses every other rule and
        //◆  the negated polarity on one -- so there is no second blank to narrow here and none is guessed at.
        private static MatchRule Literal(MatchRule rule, string wanted, BrowserReadSelection selection)
        {
            return rule == MatchRule.Contains && wanted != null && wanted.Length == 0
                && selection != null && selection.Kind == BrowserReadKind.TableRow
                ? MatchRule.OrdinalEquals : rule;
        }

        //◆ Whether a pure read actually observed the one value it asked for. It has no authored expectation, so
        //◆  its own shape decides: exactly one detail holding exactly one cell, and that cell either Observed --
        //◆  any string, the empty one included -- or, for an Attribute read alone, Absent, which the provider
        //◆  reports only for a real element whose named attribute is not set.
        //◆ A missing element carries no cell, so it never qualifies here, and no absence is inferred from a
        //◆  detail list that is missing, empty, longer than one, or carries a cell this read did not ask for.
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
