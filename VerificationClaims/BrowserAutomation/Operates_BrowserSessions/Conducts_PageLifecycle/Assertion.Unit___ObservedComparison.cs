//◆ Checks the four closed comparison rules, their recorded matcher names and per-observed-cell negation.
//◆ Best-known arts: equivalence partitions over a pure function; adversarial culture and zero-weight inputs.
//◇ Minimal sufficiency: the verdict rule is pure, so it is checked directly rather than through the protocol.
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class ObservedComparisonUnitTest
    {
        //◆ Each rule compares literal text over code units: no normalization, no trimming, no pattern meaning and
        //◆ no culture. An empty expected value is a legitimate value every rule answers exactly, and a null on
        //◆ either side is no text to compare and matches under no rule.
        //◇ The zero-weight soft hyphen is the discriminator against a culture-sensitive search, which treats it as
        //◇ ignorable and would report a match that is not there in the actual code units.
        [Fact]
        public void Matches_ComparesLiteralCodeUnitsPerRule_WithEmptyAndAbsentValuesKeptApart()
        {
            Assert.True(ObservedComparison.Matches(MatchRule.OrdinalEquals, "01 - Weekly", "01 - Weekly"));
            Assert.False(ObservedComparison.Matches(MatchRule.OrdinalEquals, "01 - Weekly ", "01 - Weekly"));
            Assert.False(ObservedComparison.Matches(MatchRule.OrdinalEquals, "01 - Weekly", "01"));

            Assert.True(ObservedComparison.Matches(MatchRule.StartsWith, "01 - Weekly", "01 -"));
            Assert.False(ObservedComparison.Matches(MatchRule.StartsWith, " 01 - Weekly", "01 -"));
            Assert.False(ObservedComparison.Matches(MatchRule.StartsWith, "01", "01 -"));

            Assert.True(ObservedComparison.Matches(MatchRule.Contains, "Delete import? Really", "Delete import?"));
            Assert.True(ObservedComparison.Matches(MatchRule.Contains, "Payroll.QuickEntry", "Payroll.QuickEntry"));
            //◆ The expected value is literal: a regex metacharacter is that character and nothing else.
            Assert.False(ObservedComparison.Matches(MatchRule.Contains, "PayrollXQuickEntry", "Payroll.QuickEntry"));
            Assert.False(ObservedComparison.Matches(MatchRule.Contains, "Delete impor", "Delete import?"));
            Assert.True(ObservedComparison.Matches(MatchRule.Contains, "aXb", "Xb"));
            Assert.False(ObservedComparison.Matches(MatchRule.Contains, "a­b", "ab"));

            foreach (MatchRule rule in new[] { MatchRule.Contains, MatchRule.StartsWith })
            {
                Assert.True(ObservedComparison.Matches(rule, "", ""));
                Assert.True(ObservedComparison.Matches(rule, "anything", ""));
            }
            Assert.True(ObservedComparison.Matches(MatchRule.OrdinalEquals, "", ""));
            Assert.False(ObservedComparison.Matches(MatchRule.OrdinalEquals, "x", ""));
            foreach (MatchRule rule in new[] { MatchRule.OrdinalEquals, MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase })
            {
                Assert.False(ObservedComparison.Matches(rule, null, ""));
                Assert.False(ObservedComparison.Matches(rule, "", null));
                Assert.False(ObservedComparison.Matches(rule, null, null));
            }
        }

        //◆ EqualsAsciiIgnoreCase folds A-Z against a-z and nothing else, so it answers the same on every host and
        //◆ in every culture: no other alphabet's case, no dotless i, no Kelvin sign and no expansion take part.
        //◇ These are exactly the three mutants an "obvious" implementation would be: a current-culture fold (which
        //◇ equates I with the dotless i), an invariant fold (which equates the Kelvin sign with k) and an
        //◇ ordinal-ignore-case comparison (which equates the accented pair).
        [Fact]
        public void Matches_FoldsAsciiLettersOnly_NotTheCurrentCultureOrAnyWiderCaseTable()
        {
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "DD", "dd"));
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "mM", "Mm"));
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "YYYY", "yyyy"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "dd ", "dd"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "ddd", "dd"));
            //◆ A current-culture Turkish fold would equate these; ASCII folding does not.
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "I", "ı"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "i", "İ"));
            //◆ An invariant fold maps the Kelvin sign onto k; ASCII folding leaves it alone.
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "K", "k"));
            //◆ An ordinal-ignore-case comparison equates these; ASCII folding does not.
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "Ä", "ä"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "ß", "SS"));
            //◆ The ASCII letters stay exact either way, and nothing outside A-Z/a-z is touched.
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "AÄz", "aÄZ"));
        }

        //◆ Negation is applied to each genuinely observed value, so it asserts that a value WAS read and does not
        //◆ satisfy the comparison. An Absent cell, an Unavailable cell and an Observed cell holding no text are
        //◆ matched under neither polarity, and a cell no expected value is paired with is matched under neither.
        //◇ This is the whole false green: negating the verdict instead would make a missing element, an unset
        //◇ attribute and an unreadable page all pass a "does not equal" check.
        [Fact]
        public void Compare_AppliesNegationPerObservedCell_SoAnUnreadValuePassesNeitherPolarity()
        {
            ImmutableArray<string> expected = ImmutableArray.Create("Payroll.QuickEntry");

            ImmutableArray<CommandDetail> positive = ObservedComparison.Compare(
                One(Disposition.Observed, "Payroll.QuickEntry"), expected, null, MatchRule.Contains, false);
            Assert.True(Cell(positive).Matched);
            Assert.Equal(ObservedComparison.ContainsMatcher, Cell(positive).Matcher);
            Assert.Equal("contains", ObservedComparison.ContainsMatcher);
            Assert.True(ObservedComparison.Satisfied(positive, expected));

            ImmutableArray<CommandDetail> negatedHit = ObservedComparison.Compare(
                One(Disposition.Observed, "Payroll.QuickEntry"), expected, null, MatchRule.Contains, true);
            Assert.False(Cell(negatedHit).Matched);
            Assert.Equal(ObservedComparison.NotContainsMatcher, Cell(negatedHit).Matcher);
            Assert.Equal("not-contains", ObservedComparison.NotContainsMatcher);
            Assert.False(ObservedComparison.Satisfied(negatedHit, expected));

            ImmutableArray<CommandDetail> negatedMiss = ObservedComparison.Compare(
                One(Disposition.Observed, "Something else"), expected, null, MatchRule.Contains, true);
            Assert.True(Cell(negatedMiss).Matched);
            Assert.True(ObservedComparison.Satisfied(negatedMiss, expected));

            //◆ An observed empty value is a value: it does not contain the expected text, so the negative holds.
            Assert.True(Cell(ObservedComparison.Compare(One(Disposition.Observed, ""), expected, null,
                MatchRule.Contains, true)).Matched);

            foreach (Disposition unread in new[] { Disposition.Absent, Disposition.Unavailable })
                foreach (bool negated in new[] { false, true })
                {
                    ImmutableArray<CommandDetail> none = ObservedComparison.Compare(One(unread, null), expected, null,
                        MatchRule.Contains, negated);
                    Assert.False(Cell(none).Matched);
                    Assert.False(ObservedComparison.Satisfied(none, expected));
                }
            //◆ The Observed tag alone is not a read value: a cell tagged Observed that carries no text is
            //◆ malformed, so it is matched under neither polarity and satisfies no row. Only text was read.
            foreach (bool negated in new[] { false, true })
            {
                ImmutableArray<CommandDetail> malformed = ObservedComparison.Compare(
                    One(Disposition.Observed, null), expected, null, MatchRule.Contains, negated);
                Assert.False(Cell(malformed).Matched);
                Assert.False(ObservedComparison.Satisfied(malformed, expected));
                Assert.Null(Cell(malformed).ProtectedObserved);
            }

            //◆ A null expected slot supplies no value to compare, under either polarity.
            foreach (bool negated in new[] { false, true })
            {
                ImmutableArray<string> absentExpected = ImmutableArray.Create((string)null);
                ImmutableArray<CommandDetail> unpaired = ObservedComparison.Compare(
                    One(Disposition.Observed, "Something else"), absentExpected, null, MatchRule.Contains, negated);
                Assert.False(Cell(unpaired).Matched);
                Assert.False(ObservedComparison.Satisfied(unpaired, absentExpected));
            }

            //◆ A missing target carries no cell at all, so neither polarity has anything to satisfy.
            ImmutableArray<CommandDetail> noCell = ObservedComparison.Compare(
                ImmutableArray.Create(new CommandDetail("#t", null, "target-missing", Disposition.Absent, null,
                    ImmutableArray<ComparisonCell>.Empty)), expected, null, MatchRule.Contains, true);
            Assert.False(ObservedComparison.Satisfied(noCell, expected));

            //◆ A second cell this row never asked about is unpaired, so it is matched under neither polarity and
            //◆ the row is not satisfied by it.
            foreach (bool negated in new[] { false, true })
            {
                var cells = ImmutableArray.Create(
                    new ComparisonCell(0, "value", null, Disposition.Observed, "Something else", null, false),
                    new ComparisonCell(0, "extra", null, Disposition.Observed, "Something else", null, false));
                ImmutableArray<CommandDetail> two = ObservedComparison.Compare(
                    ImmutableArray.Create(new CommandDetail("#t", null, "observe", Disposition.Observed, null,
                        cells)), expected, null, MatchRule.Contains, negated);
                Assert.False(two[0].Cells[1].Matched);
                Assert.False(ObservedComparison.Satisfied(two, expected));
            }
        }

        //◆ The four declared rules are the whole set: a code outside it is no comparison, so it matches nothing
        //◆ whatever the values. There is no fallback rule, so an undeclared code never inherits another rule's
        //◆ answer. Declared names that set, which is what lets a request boundary refuse the rest.
        //◆ Matching nothing still satisfies a NEGATED row, which is precisely why refusing an undeclared code
        //◆ before the operation runs is the protection, not this comparison's own answer (PageLifecycle.Valid).
        //◇ The expected answers here are written out literally rather than taken from the comparison itself, and
        //◇ the pairs chosen would each be TRUE under Contains, the rule an unguarded fall-through would have used.
        [Fact]
        public void Matches_DeclaresFourRulesOnly_AndAnyOtherCodeMatchesNothing()
        {
            foreach (MatchRule declared in new[] { MatchRule.OrdinalEquals, MatchRule.Contains,
                MatchRule.StartsWith, MatchRule.EqualsAsciiIgnoreCase })
                Assert.True(ObservedComparison.Declared(declared));
            foreach (MatchRule undeclared in new[] { (MatchRule)(-1), (MatchRule)4, (MatchRule)99 })
            {
                Assert.False(ObservedComparison.Declared(undeclared));
                Assert.False(ObservedComparison.Matches(undeclared, "Payroll.QuickEntry", "Payroll.QuickEntry"));
                Assert.False(ObservedComparison.Matches(undeclared, "a Delete import? b", "Delete import?"));
                Assert.False(ObservedComparison.Matches(undeclared, "anything", ""));
                foreach (bool negated in new[] { false, true })
                {
                    ImmutableArray<string> expected = ImmutableArray.Create("Payroll.QuickEntry");
                    ImmutableArray<CommandDetail> compared = ObservedComparison.Compare(
                        One(Disposition.Observed, "Payroll.QuickEntry"), expected, null, undeclared, negated);
                    Assert.Equal(negated, Cell(compared).Matched);
                    Assert.Equal(negated, ObservedComparison.Satisfied(compared, expected));
                }
            }
        }

        //◆ A row that states no rule keeps the comparison and the recorded matcher name it already had, so no
        //◆ existing operation's recorded cell changes with this amendment.
        [Fact]
        public void Compare_KeepsTheExistingOrdinalRuleAndMatcherName_WhenNoRuleIsStated()
        {
            ImmutableArray<string> expected = ImmutableArray.Create("ready");
            ImmutableArray<CommandDetail> compared = ObservedComparison.Compare(
                One(Disposition.Observed, "ready"), expected, null);
            Assert.True(Cell(compared).Matched);
            Assert.Equal(ObservedComparison.Matcher, Cell(compared).Matcher);
            Assert.Equal("ordinal-equals", ObservedComparison.Matcher);
            Assert.Equal("ready", Cell(compared).ProtectedExpected);
            Assert.False(Cell(ObservedComparison.Compare(One(Disposition.Observed, "loading"), expected, null)).Matched);
        }

        //◆ Both text probes take the fixed true this owner states, exactly as a visibility read does, and every
        //◆ other kind keeps the author's own values untouched. The fixed value is then actually applied: a probe
        //◆ cell reading "true" matches and one reading "false" does not, with no authored value supplied at all.
        //◇ The authored array here is deliberately nonempty and wrong for a probe, so a member that forwarded the
        //◇ author's values instead of stating the fixed one would fail rather than pass by coincidence.
        [Fact]
        public void Expected_StatesTheFixedTrueForBothTextProbes_AndLeavesEveryOtherKindsAuthoredValues()
        {
            ImmutableArray<string> authored = ImmutableArray.Create("Hello Mega");
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                var probe = new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "v", "t");
                Assert.Equal("true", Assert.Single(ObservedComparison.Expected(probe, authored)));
                Assert.Equal("true", Assert.Single(ObservedComparison.Expected(probe,
                    ImmutableArray<string>.Empty)));
                ImmutableArray<string> fixedTrue = ObservedComparison.Expected(probe,
                    ImmutableArray<string>.Empty);
                Assert.True(Cell(ObservedComparison.Compare(One(Disposition.Observed, "true"), fixedTrue, null)).Matched);
                Assert.False(Cell(ObservedComparison.Compare(One(Disposition.Observed, "false"), fixedTrue, null)).Matched);
                //◆ An unread cell satisfies the fixed value under no polarity either: a probe that never ran is
                //◆ not a probe that answered false.
                Assert.False(Cell(ObservedComparison.Compare(One(Disposition.Absent, null), fixedTrue, null)).Matched);
                Assert.False(Cell(ObservedComparison.Compare(One(Disposition.Unavailable, null), fixedTrue, null)).Matched);
            }
            var visibility = new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                ImmutableArray<string>.Empty);
            Assert.Equal("true", Assert.Single(ObservedComparison.Expected(visibility, authored)));
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextContent, BrowserReadKind.ControlValue,
                BrowserReadKind.Attribute, BrowserReadKind.ChildElementCount, BrowserReadKind.TableRow })
            {
                var other = new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty);
                Assert.Equal(authored, ObservedComparison.Expected(other, authored));
            }
        }

        //◆ A collection row may ask for partial literal matching, and in that mode an EMPTY authored cell still
        //◆ compares by equality: "contains nothing" holds of every value, so a blank cell would otherwise assert
        //◆ nothing at all. A nonempty cell in the same row is a real substring test, and a flagged cell is the
        //◆ pattern. A scalar row's blank cell is untouched by any of this.
        //◇ One row carries all four cases at once -- blank, nonempty literal, pattern, and an unread cell --
        //◇ because the whole point is that they coexist in one row and that one of them failing fails the row.
        //◇ The narrowing is asked for by the read's own typed selection, so every leg states which one it is:
        //◇ the table and the scalar are the two cases, and the recorded matcher is asserted beside the verdict
        //◇ because a cell that matched under a rule it does not name is the defect this distinction exists for.
        [Fact]
        public void Compare_KeepsABlankPartialCellAsEquality_BesideLiteralAndPatternCellsInOneRow()
        {
            ImmutableArray<string> expected = ImmutableArray.Create("", "ace Hop", "^[0-9]{2}$", "unread");
            ImmutableArray<bool> flags = ImmutableArray.Create(false, false, true, false);
            ImmutableArray<TextPatternDecision> decisions = ImmutableArray.Create(
                TextPatternDecision.Undecided, TextPatternDecision.Undecided,
                TextPatternDecision.Matched, TextPatternDecision.Undecided);

            //◆ An empty observed cell satisfies the blank one; a different value does not, which is exactly what
            //◆ Contains would have got wrong.
            ImmutableArray<CommandDetail> row = Row(new[] { "", "Grace Hopper", "88", null },
                new[] { Disposition.Observed, Disposition.Observed, Disposition.Observed, Disposition.Absent });
            ImmutableArray<CommandDetail> compared = ObservedComparison.Compare(row, expected, Table,
                MatchRule.Contains, false, flags, decisions);
            ImmutableArray<ComparisonCell> cells = Assert.Single(compared).Cells;
            Assert.True(cells[0].Matched);
            Assert.Equal(ObservedComparison.Matcher, cells[0].Matcher);
            Assert.True(cells[1].Matched);
            Assert.Equal(ObservedComparison.ContainsMatcher, cells[1].Matcher);
            Assert.True(cells[2].Matched);
            Assert.Equal(ObservedComparison.PatternMatcher, cells[2].Matcher);
            //◆ The unread cell matches under neither rule, so the row as a whole is not satisfied.
            Assert.False(cells[3].Matched);
            Assert.False(ObservedComparison.Satisfied(compared, expected));

            //◆ A nonempty observed value does NOT satisfy a blank partial cell.
            Assert.False(Assert.Single(ObservedComparison.Compare(
                Row(new[] { "x", "Grace Hopper", "88", "unread" },
                    new[] { Disposition.Observed, Disposition.Observed, Disposition.Observed, Disposition.Observed }),
                expected, Table, MatchRule.Contains, false, flags, decisions)).Cells[0].Matched);

            //◆ And an undecided pattern cell is not a mismatch: it matches under neither polarity, so a negated
            //◆ pattern can never pass on it.
            foreach (bool negated in new[] { false, true })
                Assert.False(Assert.Single(ObservedComparison.Compare(
                    Row(new[] { "", "Grace Hopper", "88", "unread" },
                        new[] { Disposition.Observed, Disposition.Observed, Disposition.Observed, Disposition.Observed }),
                    expected, Table, MatchRule.Contains, negated, flags,
                    ImmutableArray.Create(TextPatternDecision.Undecided, TextPatternDecision.Undecided,
                        TextPatternDecision.Undecided, TextPatternDecision.Undecided))).Cells[2].Matched);

            //◆ A scalar row is untouched: its blank expected value still compares by whatever rule it states,
            //◆ and with no flags at all the whole comparison is exactly what it was before patterns existed.
            ImmutableArray<CommandDetail> scalar = ObservedComparison.Compare(
                One(Disposition.Observed, ""), ImmutableArray.Create(""), Scalar);
            Assert.True(Cell(scalar).Matched);
            Assert.Equal(ObservedComparison.Matcher, Cell(scalar).Matcher);
            Assert.False(Cell(ObservedComparison.Compare(One(Disposition.Observed, "x"),
                ImmutableArray.Create(""), Scalar)).Matched);

            //◆ And a scalar row's blank Contains keeps the documented literal meaning: it holds of ANY value,
            //◆ including a nonempty one, and records the rule it actually applied rather than equality. This is
            //◆ the leg the table narrowing must not reach -- a legitimate authored input whose meaning stands.
            foreach (string observedText in new[] { "", "x" })
            {
                ImmutableArray<CommandDetail> blank = ObservedComparison.Compare(
                    One(Disposition.Observed, observedText), ImmutableArray.Create(""), Scalar,
                    MatchRule.Contains);
                Assert.True(Cell(blank).Matched);
                Assert.Equal(ObservedComparison.ContainsMatcher, Cell(blank).Matcher);
                //◆ Under the negated polarity it therefore holds of nothing, which is the same rule read back.
                ImmutableArray<CommandDetail> negatedBlank = ObservedComparison.Compare(
                    One(Disposition.Observed, observedText), ImmutableArray.Create(""), Scalar,
                    MatchRule.Contains, true);
                Assert.False(Cell(negatedBlank).Matched);
                Assert.Equal(ObservedComparison.NotContainsMatcher, Cell(negatedBlank).Matcher);
            }

            //◆ A comparison describing no read at all states its selection as null, deliberately, and narrows
            //◆ nothing. The parameter carries no default, so no caller can lose the table rule by omitting it.
            Assert.True(Cell(ObservedComparison.Compare(One(Disposition.Observed, "x"),
                ImmutableArray.Create(""), null, MatchRule.Contains)).Matched);
        }

        //◆ The two selections this comparison distinguishes, each stating only its kind, which is all the
        //◆ comparison reads of it.
        private static readonly BrowserReadSelection Table = new BrowserReadSelection(BrowserReadKind.TableRow,
            "key", "r1", ImmutableArray.Create("c0", "c1", "c2", "c3"));
        private static readonly BrowserReadSelection Scalar = new BrowserReadSelection(
            BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty);

        //◆ The paired observed values this owner's one pairing rule produces, which is what lets the Protocol
        //◆ evaluate only the pattern positions without a second pairing rule of its own.
        [Fact]
        public void PairedValues_AnswersTheObservedTextPerExpectedPosition_AndNullWhereNothingWasRead()
        {
            ImmutableArray<string> expected = ImmutableArray.Create("a", "b", "c");
            ImmutableArray<string> paired = ObservedComparison.PairedValues(
                Row(new[] { "one", null, "three" },
                    new[] { Disposition.Observed, Disposition.Absent, Disposition.Observed }), expected);
            Assert.Equal(3, paired.Length);
            Assert.Equal("one", paired[0]);
            Assert.Null(paired[1]);
            Assert.Equal("three", paired[2]);
            //◆ A position no cell reached is null, not an empty string, so the engine is never asked about it.
            Assert.Null(ObservedComparison.PairedValues(One(Disposition.Observed, "only"), expected)[1]);
            //◆ No expectation at all pairs nothing.
            Assert.Empty(ObservedComparison.PairedValues(One(Disposition.Observed, "only"),
                ImmutableArray<string>.Empty));
        }

        //◆ One detail carrying these cells in order, each with its own observation.
        private static ImmutableArray<CommandDetail> Row(string[] observed, Disposition[] observations)
        {
            var cells = new ComparisonCell[observed.Length];
            for (int at = 0; at < observed.Length; at++)
                cells[at] = new ComparisonCell(0, "c" + at, null, observations[at], observed[at], null, false);
            return ImmutableArray.Create(new CommandDetail("r1", null, "observe", Disposition.Observed, null,
                ImmutableArray.Create(cells)));
        }

        private static ImmutableArray<CommandDetail> One(Disposition observation, string observed)
        {
            var cell = new ComparisonCell(0, "value", null, observation, observed, null, false);
            return ImmutableArray.Create(new CommandDetail("#t", null, "observe", observation, null,
                ImmutableArray.Create(cell)));
        }

        private static ComparisonCell Cell(ImmutableArray<CommandDetail> compared)
        {
            return Assert.Single(Assert.Single(compared).Cells);
        }
    }
}
