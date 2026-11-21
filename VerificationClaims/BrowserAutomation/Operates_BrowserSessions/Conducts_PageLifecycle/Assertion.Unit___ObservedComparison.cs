//◆ Scope: Check literal matcher rules, recorded identities and per-observation negation.
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class ObservedComparisonUnitTest
    {
        //◆ Scope: An undeclared literal rule establishes neither polarity nor an invented matcher identity.
        [Fact]
        public void Compare_AnUndeclaredLiteralRuleEstablishesNeitherPolarityNorAMatcherIdentity()
        {
            var expected = ImmutableArray.Create("wanted");
            foreach (bool negated in new[] { true, false })
            {
                ImmutableArray<CommandDetail> answer = ObservedComparison.Compare(
                    One(Disposition.Observed, "other"), expected, null, (MatchRule)37, negated);
                Assert.False(Cell(answer).Matched);
                Assert.Null(Cell(answer).Matcher);
                Assert.False(ObservedComparison.Satisfied(answer, expected));
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a soft hyphen in the literal probe.
        //◇   Because:    A culture-sensitive search can ignore its code unit and incorrectly match.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use dotless i, Kelvin and accented-letter probes.
        //◇   Because:    They distinguish current-culture, invariant and ordinal-ignore-case folds from ASCII-only
        //◇               folding.
        [Fact]
        public void Matches_FoldsAsciiLettersOnly_NotTheCurrentCultureOrAnyWiderCaseTable()
        {
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "DD", "dd"));
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "mM", "Mm"));
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "YYYY", "yyyy"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "dd ", "dd"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "ddd", "dd"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "I", "ı"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "i", "İ"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "K", "k"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "Ä", "ä"));
            Assert.False(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "ß", "SS"));
            Assert.True(ObservedComparison.Matches(MatchRule.EqualsAsciiIgnoreCase, "AÄz", "aÄZ"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Include absent, unavailable, unread and unpaired cells.
        //◇   Because:    Inverting a whole verdict would let a missing observation pass.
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
            foreach (bool negated in new[] { false, true })
            {
                ImmutableArray<CommandDetail> malformed = ObservedComparison.Compare(
                    One(Disposition.Observed, null), expected, null, MatchRule.Contains, negated);
                Assert.False(Cell(malformed).Matched);
                Assert.False(ObservedComparison.Satisfied(malformed, expected));
                Assert.Null(Cell(malformed).ProtectedObserved);
            }

            foreach (bool negated in new[] { false, true })
            {
                ImmutableArray<string> absentExpected = ImmutableArray.Create((string)null);
                ImmutableArray<CommandDetail> unpaired = ObservedComparison.Compare(
                    One(Disposition.Observed, "Something else"), absentExpected, null, MatchRule.Contains, negated);
                Assert.False(Cell(unpaired).Matched);
                Assert.False(ObservedComparison.Satisfied(unpaired, absentExpected));
            }

            ImmutableArray<CommandDetail> noCell = ObservedComparison.Compare(
                ImmutableArray.Create(new CommandDetail("#t", null, "target-missing", Disposition.Absent, null,
                    ImmutableArray<ComparisonCell>.Empty)), expected, null, MatchRule.Contains, true);
            Assert.False(ObservedComparison.Satisfied(noCell, expected));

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Choose observed pairs that would satisfy Contains.
        //◇   Because:    They distinguish an undeclared rule from a fall-through rule. Request admission owns rejection
        //◇               before a negated comparison.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pass a deliberately wrong nonempty authored expectation to the pure comparison.
        //◇   Because:    Forwarding that value instead of the probe’s fixed true would fail.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Place blank, partial literal, pattern and unread cells together.
        //◇   Because:    The row must preserve different matcher meanings per cell. A blank table cell cannot use
        //◇               Contains, while a scalar blank still can.
        [Fact]
        public void Compare_KeepsABlankPartialCellAsEquality_BesideLiteralAndPatternCellsInOneRow()
        {
            ImmutableArray<string> expected = ImmutableArray.Create("", "ace Hop", "^[0-9]{2}$", "unread");
            ImmutableArray<bool> flags = ImmutableArray.Create(false, false, true, false);
            ImmutableArray<TextPatternDecision> decisions = ImmutableArray.Create(
                TextPatternDecision.Undecided, TextPatternDecision.Undecided,
                TextPatternDecision.Matched, TextPatternDecision.Undecided);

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
            Assert.False(cells[3].Matched);
            Assert.False(ObservedComparison.Satisfied(compared, expected));

            Assert.False(Assert.Single(ObservedComparison.Compare(
                Row(new[] { "x", "Grace Hopper", "88", "unread" },
                    new[] { Disposition.Observed, Disposition.Observed, Disposition.Observed, Disposition.Observed }),
                expected, Table, MatchRule.Contains, false, flags, decisions)).Cells[0].Matched);

            foreach (bool negated in new[] { false, true })
                Assert.False(Assert.Single(ObservedComparison.Compare(
                    Row(new[] { "", "Grace Hopper", "88", "unread" },
                        new[] { Disposition.Observed, Disposition.Observed, Disposition.Observed, Disposition.Observed }),
                    expected, Table, MatchRule.Contains, negated, flags,
                    ImmutableArray.Create(TextPatternDecision.Undecided, TextPatternDecision.Undecided,
                        TextPatternDecision.Undecided, TextPatternDecision.Undecided))).Cells[2].Matched);

            ImmutableArray<CommandDetail> scalar = ObservedComparison.Compare(
                One(Disposition.Observed, ""), ImmutableArray.Create(""), Scalar);
            Assert.True(Cell(scalar).Matched);
            Assert.Equal(ObservedComparison.Matcher, Cell(scalar).Matcher);
            Assert.False(Cell(ObservedComparison.Compare(One(Disposition.Observed, "x"),
                ImmutableArray.Create(""), Scalar)).Matched);

            foreach (string observedText in new[] { "", "x" })
            {
                ImmutableArray<CommandDetail> blank = ObservedComparison.Compare(
                    One(Disposition.Observed, observedText), ImmutableArray.Create(""), Scalar,
                    MatchRule.Contains);
                Assert.True(Cell(blank).Matched);
                Assert.Equal(ObservedComparison.ContainsMatcher, Cell(blank).Matcher);
                ImmutableArray<CommandDetail> negatedBlank = ObservedComparison.Compare(
                    One(Disposition.Observed, observedText), ImmutableArray.Create(""), Scalar,
                    MatchRule.Contains, true);
                Assert.False(Cell(negatedBlank).Matched);
                Assert.Equal(ObservedComparison.NotContainsMatcher, Cell(negatedBlank).Matcher);
            }

            Assert.True(Cell(ObservedComparison.Compare(One(Disposition.Observed, "x"),
                ImmutableArray.Create(""), null, MatchRule.Contains)).Matched);
        }

        private static readonly BrowserReadSelection Table = new BrowserReadSelection(BrowserReadKind.TableRow,
            "key", "r1", ImmutableArray.Create("c0", "c1", "c2", "c3"));
        private static readonly BrowserReadSelection Scalar = new BrowserReadSelection(
            BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty);

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Assert pairing separately.
        //◇   Because:    Protocol’s pattern evaluation must reuse this position order rather than define a second
        //◇               pairing.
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
            Assert.Null(ObservedComparison.PairedValues(One(Disposition.Observed, "only"), expected)[1]);
            Assert.Empty(ObservedComparison.PairedValues(One(Disposition.Observed, "only"),
                ImmutableArray<string>.Empty));
        }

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
