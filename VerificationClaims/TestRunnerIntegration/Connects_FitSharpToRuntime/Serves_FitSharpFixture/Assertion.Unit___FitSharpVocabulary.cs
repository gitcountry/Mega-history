//◆ Checks authored row/trace mapping and independently written malformed/missing/extra twins.
//◆ Best-known arts: table-driven grammar tests; independent outward examples.
//◇ Minimal sufficiency: no channel or product execution required.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    public sealed class FitSharpVocabularyUnitTest
    {
        [Fact]
        public void BrowserReads_RefuseUnknownOrEmptyQualifiers_InsteadOfReadingUnrelatedValues()
        {
            Refused("VerifyProperty", "#field", "not-a-property", "actual value");
            Refused("VerifyProperty", "#field", "", "actual value");
            Refused("WaitCondition", "#field", "Neutral", "hidden");
            Refused("WaitCondition", "#field", "Neutral", "");
            Crosses("VerifyProperty", "#field", "text", "");
            Crosses("VerifyProperty", "#field", "value", "actual value");
        }

        private static ScriptRowRequest Row(params string[] cells)
        {
            return new ScriptRowRequest(7, ImmutableArray.Create(cells), "group-g", "page-p", TimeSpan.FromSeconds(5));
        }

        private static AuthoredLine Crosses(params string[] cells)
        {
            AuthoredLine line = CrossesMapped(cells);
            Assert.Equal(cells[1], line.Target);
            return line;
        }

        //◆ Same raw-cell/coordinate preservation as Crosses, for a row whose own Target is computed from
        //◆  several raw cells rather than copied from cells[1] (the company id aliases): the caller checks
        //◆  Target against its own expected mapping instead.
        private static AuthoredLine CrossesMapped(params string[] cells)
        {
            ScriptRowRequest row = Row(cells);
            Assert.Null(FitSharpVocabulary.Refusal(row));
            AuthoredLine line = FitSharpVocabulary.Translate(row);
            Assert.Equal("7", line.AuthoredId);
            Assert.Equal(7, line.Row);
            Assert.Equal(cells[0], line.Command);
            Assert.Equal(cells, line.OriginalFields.ToArray());
            Assert.Equal("group-g", line.Group);
            Assert.Equal("page-p", line.Page);
            return line;
        }

        private static void Refused(params string[] cells)
        {
            Assert.NotNull(FitSharpVocabulary.Refusal(Row(cells)));
        }

        private static void NoValues(AuthoredLine line, CommandIntent intent)
        {
            Assert.Equal(intent, line.Intent);
            Assert.Equal(WaitIntent.NotAWait, line.WaitIntent);
            Assert.Null(line.OperationTimeout);
            Assert.Equal("", line.ProtectedValue);
            Assert.Empty(line.ExpectedValues);
            Assert.Null(line.CollectionRowKey);
        }

        [Fact]
        public void TwoCellRows_CrossWithNoConsumedValue_AndTheirMissingAndExtraTwinsAreRefused()
        {
            NoValues(Crosses("EstablishSession", "https://start.example/"), CommandIntent.EstablishSession);
            NoValues(Crosses("EndSession", ""), CommandIntent.EndSession);
            NoValues(Crosses("ResetOperationTimeout", ""), CommandIntent.ResetOperationTimeout);
            NoValues(Crosses("Navigate", "https://app.example/page"), CommandIntent.Navigate);
            NoValues(Crosses("ActivateTarget", "#save"), CommandIntent.ActivateTarget);
            Refused("EstablishSession");
            Refused("EstablishSession", "");
            Refused("EstablishSession", "https://start.example/", "extra");
            Refused("EndSession");
            Refused("EndSession", "", "extra");
            Refused("EndSession", "session-1");
            Refused("ResetOperationTimeout");
            Refused("ResetOperationTimeout", "", "500");
            Refused("ResetOperationTimeout", "#unused");
            Refused("ActivateTarget", "#save", "extra");
            Refused("Navigate", "");
            Refused("Navigate", "https://app.example/page", "extra");
            Refused("ActivateTarget");
        }

        [Fact]
        public void ValueRows_CrossTheirValueAsTheProtectedValue_AndTheirTwinsAreRefused()
        {
            AuthoredLine text = Crosses("EnterText", "#name", "Ada");
            Assert.Equal(CommandIntent.EnterText, text.Intent);
            Assert.Equal("Ada", text.ProtectedValue);
            Assert.Empty(text.ExpectedValues);
            AuthoredLine option = Crosses("SelectOption", "#kind", "B");
            Assert.Equal(CommandIntent.SelectOption, option.Intent);
            Assert.Equal("B", option.ProtectedValue);
            AuthoredLine viewport = Crosses("ConfigureViewport", "", "1280x720");
            Assert.Equal(CommandIntent.ConfigureViewport, viewport.Intent);
            Assert.Equal("1280x720", viewport.ProtectedValue);
            Assert.Null(viewport.OperationTimeout);
            Refused("EnterText", "#name");
            Refused("EnterText", "", "Ada");
            Refused("EnterText", "#name", "Ada", "extra");
            Refused("SelectOption", "#kind");
            Refused("SelectOption", "", "B");
            Refused("SelectOption", "#kind", "B", "extra");
            Refused("ConfigureViewport", "");
            Refused("ConfigureViewport", "#unused", "1280x720");
            Refused("ConfigureViewport", "", "1280x720", "extra");
            //◆ A replacement is its own intent on the same three cells, and it does NOT change what EnterText
            //◆ means: the two spellings cross as two different intents over identical authored input, which is
            //◆ exactly the distinction the browser box then acts on.
            AuthoredLine replaced = Crosses("ReplaceText", "#name", "Ada");
            Assert.Equal(CommandIntent.ReplaceText, replaced.Intent);
            Assert.Equal("Ada", replaced.ProtectedValue);
            Assert.Empty(replaced.ExpectedValues);
            Assert.Equal(BrowserReadKind.None, replaced.ReadSelection.Kind);
            Assert.Null(replaced.CollectionRowKey);
            Assert.Null(replaced.OperationTimeout);
            Assert.False(replaced.SingleObservationRequested);
            //◆ An empty replacement value is legitimate: it means an emptied field, not a missing cell.
            Assert.Equal("", Crosses("ReplaceText", "#name", "").ProtectedValue);
            Refused("ReplaceText", "#name");
            Refused("ReplaceText", "", "Ada");
            Refused("ReplaceText", "#name", "Ada", "extra");
            Refused("replaceText", "#name", "Ada");
        }

        [Fact]
        public void Verifications_CrossTheirAddressAndExpectedValuesInOrder_AndTheirTwinsAreRefused()
        {
            AuthoredLine property = Crosses("VerifyProperty", "#total", "text", "42");
            Assert.Equal(CommandIntent.VerifyProperty, property.Intent);
            Assert.Equal("text", property.ProtectedValue);
            Assert.Equal(new[] { "42" }, property.ExpectedValues.ToArray());
            AuthoredLine collection = Crosses("VerifyCollection", "#grid", "Id", "row-3", "Name", "a", "Total", "b", "Kind", "c");
            Assert.Equal(CommandIntent.VerifyCollection, collection.Intent);
            Assert.Equal("row-3", collection.ProtectedValue);
            Assert.Equal("row-3", collection.CollectionRowKey);
            Assert.Equal(new[] { "a", "b", "c" }, collection.ExpectedValues.ToArray());
            Assert.Equal(BrowserReadKind.TableRow, collection.ReadSelection.Kind);
            Assert.Equal("Id", collection.ReadSelection.KeyColumn);
            Assert.Equal("row-3", collection.ReadSelection.RowKey);
            Assert.Equal(new[] { "Name", "Total", "Kind" }, collection.ReadSelection.Columns.ToArray());
            Assert.Equal("", Crosses("VerifyCollection", "#grid", "Id", "", "Name", "").ReadSelection.RowKey);
            Refused("VerifyProperty", "#total", "text");
            Refused("VerifyProperty", "#total", "text", "42", "43");
            Refused("VerifyProperty", "", "text", "42");
            Refused("VerifyCollection", "#grid", "row-3");
            Refused("VerifyCollection", "", "row-3", "a");
            Refused("VerifyCollection", "#grid", "Id", "row-3", "Name", "a", "orphan");
            Refused("VerifyCollection", "#grid", "", "row-3", "Name", "a");
            Refused("VerifyCollection", "#grid", "Id", "row-3", "", "a");
            Refused("VerifyCollection", "#grid", "Id", "row-3", "Name", "a", "Name", "b");
        }

        [Fact]
        public void WaitCondition_TakesExactlyNeutralOrVerification_ThenItsCondition_AndRefusesAnyOtherKind()
        {
            AuthoredLine neutral = Crosses("WaitCondition", "#spinner", "Neutral", "visible/v1");
            Assert.Equal(CommandIntent.WaitCondition, neutral.Intent);
            Assert.Equal(WaitIntent.Neutral, neutral.WaitIntent);
            Assert.Equal("visible/v1", neutral.ProtectedValue);
            Assert.Equal(BrowserReadKind.Visibility, neutral.ReadSelection.Kind);
            Assert.Empty(neutral.ExpectedValues);
            AuthoredLine verification = Crosses("WaitCondition", "#status", "Verification", "text_equals/v1", "Done");
            Assert.Equal(WaitIntent.Verification, verification.WaitIntent);
            Assert.Equal(new[] { "Done" }, verification.ExpectedValues.ToArray());
            Assert.Equal(BrowserReadKind.TextContent, verification.ReadSelection.Kind);
            Refused("WaitCondition", "#status", "Verification", "visible/v1", "extra");
            Refused("WaitCondition", "#status", "Verification", "text_equals/v1");
            Refused("WaitCondition", "#status", "Verification", "text_equals/v1", "a", "extra");
            Refused("WaitCondition", "#spinner", "neutral", "hidden");
            Refused("WaitCondition", "#spinner", "NotAWait", "hidden");
            Refused("WaitCondition", "#spinner", "1", "hidden");
            Refused("WaitCondition", "#spinner", "Neutral");
            Refused("WaitCondition", "", "Neutral", "hidden");
        }

        [Fact]
        public void SetOperationTimeout_NormalizesWholeMilliseconds_PassesOutOfRangeSettingsUnchanged_AndRefusesMalformedOnes()
        {
            AuthoredLine set = Crosses("SetOperationTimeout", "", "1500");
            Assert.Equal(CommandIntent.SetOperationTimeout, set.Intent);
            Assert.Equal(TimeSpan.FromMilliseconds(1500), set.OperationTimeout);
            Assert.Equal("", set.ProtectedValue);
            Assert.Empty(set.ExpectedValues);
            Assert.Equal(TimeSpan.FromMilliseconds(100), Crosses("SetOperationTimeout", "", "100").OperationTimeout);
            Assert.Equal(TimeSpan.FromSeconds(90), Crosses("SetOperationTimeout", "", "90000").OperationTimeout);
            Assert.Equal(TimeSpan.FromMilliseconds(99), Crosses("SetOperationTimeout", "", "99").OperationTimeout);
            Assert.Equal(TimeSpan.FromMilliseconds(90001), Crosses("SetOperationTimeout", "", "90001").OperationTimeout);
            Assert.Equal(TimeSpan.Zero, Crosses("SetOperationTimeout", "", "0").OperationTimeout);
            Refused("SetOperationTimeout", "", "-1");
            Refused("SetOperationTimeout", "", "+5");
            Refused("SetOperationTimeout", "", "1.5");
            Refused("SetOperationTimeout", "", "1,500");
            Refused("SetOperationTimeout", "", " 5");
            Refused("SetOperationTimeout", "", "");
            Refused("SetOperationTimeout", "", "٣");
            Refused("SetOperationTimeout", "", "99999999999999999999");
            Refused("SetOperationTimeout", "", "922337203685478");
            Refused("SetOperationTimeout", "#unused", "500");
            Refused("SetOperationTimeout", "");
            Refused("SetOperationTimeout", "", "500", "extra");
            Assert.Equal(TimeSpan.FromTicks(922337203685477L * TimeSpan.TicksPerMillisecond), Crosses("SetOperationTimeout", "", "922337203685477").OperationTimeout);
        }

        //◆ RequireVisibleWithin crosses to the existing WaitCondition/Verification/visible/v1 shape, but with
        //◆ this line's own OperationTimeout from its own Milliseconds cell -- reusing SetOperationTimeout's
        //◆ parser, never a new one -- and carries no ExpectedValues (visible/v1 admits none).
        [Fact]
        public void RequireVisibleWithin_CrossesToWaitConditionVerificationVisible_WithItsOwnTimeout_AndRefusesMalformedOrWrongArity()
        {
            AuthoredLine line = Crosses("RequireVisibleWithin", "#toolbar", "1500");
            Assert.Equal(CommandIntent.WaitCondition, line.Intent);
            Assert.Equal(WaitIntent.Verification, line.WaitIntent);
            Assert.Equal(TimeSpan.FromMilliseconds(1500), line.OperationTimeout);
            Assert.Equal("visible/v1", line.ProtectedValue);
            Assert.Equal(BrowserReadKind.Visibility, line.ReadSelection.Kind);
            Assert.Empty(line.ExpectedValues);
            Assert.Equal(TimeSpan.FromMilliseconds(100), Crosses("RequireVisibleWithin", "#toolbar", "100").OperationTimeout);
            Assert.Equal(TimeSpan.FromSeconds(90), Crosses("RequireVisibleWithin", "#toolbar", "90000").OperationTimeout);
            Refused("RequireVisibleWithin", "#toolbar");
            Refused("RequireVisibleWithin", "", "1500");
            Refused("RequireVisibleWithin", "#toolbar", "1500", "extra");
            Refused("RequireVisibleWithin", "#toolbar", "-1");
            Refused("RequireVisibleWithin", "#toolbar", "1.5");
            Refused("RequireVisibleWithin", "#toolbar", "");
            Refused("RequireVisibleWithin", "#toolbar", "99999999999999999999");
        }

        //◆ The pure read's Property field is a closed alias set: three named spellings select their own read kind
        //◆ and carry no attribute name, and every other spelling is the DOM attribute of exactly that name. The
        //◆ row consumes its Property as the protected value and no expected value at all.
        //◇ "textContent" and "value" are the two the measured rows use most, and they must NOT become attribute
        //◇ reads of those names; "childElementCount" must not become one either. The hostile spelling shows the
        //◇ fallback is a name, not an expression, and no spelling is trimmed, folded or defaulted.
        [Fact]
        public void ObserveValue_SelectsItsReadKindFromAClosedPropertyAliasSet_AndCarriesNoExpectedValue()
        {
            AuthoredLine text = Crosses("ObserveValue", "#cell", "textContent");
            Assert.Equal(CommandIntent.ObserveValue, text.Intent);
            Assert.Equal(BrowserReadKind.TextContent, text.ReadSelection.Kind);
            Assert.Null(text.ReadSelection.AttributeName);
            Assert.Equal("textContent", text.ProtectedValue);
            Assert.Empty(text.ExpectedValues);
            Assert.Null(text.CollectionRowKey);
            Assert.Null(text.OperationTimeout);

            AuthoredLine control = Crosses("ObserveValue", "#field", "value");
            Assert.Equal(BrowserReadKind.ControlValue, control.ReadSelection.Kind);
            Assert.Null(control.ReadSelection.AttributeName);

            AuthoredLine count = Crosses("ObserveValue", "#host", "childElementCount");
            Assert.Equal(BrowserReadKind.ChildElementCount, count.ReadSelection.Kind);
            Assert.Null(count.ReadSelection.AttributeName);

            foreach (string attribute in new[] { "data-testid", "aria-label", "role", "placeholder",
                "aria-readonly", "aria-invalid", "TextContent", "textcontent", " textContent", "data-x']" })
            {
                AuthoredLine named = Crosses("ObserveValue", "#cell", attribute);
                Assert.Equal(BrowserReadKind.Attribute, named.ReadSelection.Kind);
                Assert.Equal(attribute, named.ReadSelection.AttributeName);
                Assert.Equal(attribute, named.ProtectedValue);
                Assert.Empty(named.ExpectedValues);
            }

            Refused("ObserveValue", "#cell");
            Refused("ObserveValue", "#cell", "");
            Refused("ObserveValue", "", "textContent");
            Refused("ObserveValue", "#cell", "textContent", "extra");
        }

        //◆ The row answer carries the runtime's own observed value, present only with Passed: the outcome stays in
        //◆ Status, so a null value is never a result of its own.
        [Fact]
        public void Answer_CarriesTheObservedValueOnlyWithPassed_KeepingEmptyAndAbsentApart()
        {
            Assert.Equal("x y", FitSharpVocabulary.Answer(new LineAnswer(LineStatus.Passed, null,
                ContinuationKind.Continue, null, TerminalPersistence.NotApplicable, "x y")).ObservedValue);
            Assert.Equal("", FitSharpVocabulary.Answer(new LineAnswer(LineStatus.Passed, null,
                ContinuationKind.Continue, null, TerminalPersistence.NotApplicable, "")).ObservedValue);
            Assert.Null(FitSharpVocabulary.Answer(new LineAnswer(LineStatus.Passed, null,
                ContinuationKind.Continue, null, TerminalPersistence.NotApplicable)).ObservedValue);
            foreach (LineStatus status in new[] { LineStatus.FailedContinue, LineStatus.FailedStop,
                LineStatus.Neutral, LineStatus.Refused, LineStatus.Expired, LineStatus.Cancelled,
                LineStatus.Unestablished })
                Assert.Null(FitSharpVocabulary.Answer(new LineAnswer(status, null, ContinuationKind.Continue,
                    null, TerminalPersistence.NotApplicable, "never")).ObservedValue);
            Assert.Null(FitSharpVocabulary.Answer(null).ObservedValue);
        }

        //◆ The five-cell property verification selects its read from the same closed Property alias set the pure
        //◆ read uses, names its comparison from the closed Rule set, consumes exactly one expected value, and asks
        //◆ to be decided on one observation. The six Rule spellings are the only comparisons that cross.
        //◆ The existing four-cell text|value shape is untouched and keeps its own defaults, so the two shapes are
        //◆ told apart by their cell count alone and neither is trimmed or padded into the other.
        //◇ These are the exact migrated shapes the measured check rows need: a plain equals, an anchored
        //◇ case-insensitive equals, a substring, a prefix and the two negated calls.
        [Fact]
        public void VerifyProperty_TakesItsPropertyAndRuleFromClosedSets_AndLeavesTheFourCellShapeAlone()
        {
            AuthoredLine equals = Crosses("VerifyProperty", "#cell", "textContent", "Equals", "More actions");
            Assert.Equal(CommandIntent.VerifyProperty, equals.Intent);
            Assert.Equal(BrowserReadKind.TextContent, equals.ReadSelection.Kind);
            Assert.Null(equals.ReadSelection.AttributeName);
            Assert.Equal("textContent", equals.ProtectedValue);
            Assert.Equal("More actions", Assert.Single(equals.ExpectedValues));
            Assert.True(equals.SingleObservationRequested);
            Assert.Equal(MatchRule.OrdinalEquals, equals.Match);
            Assert.False(equals.Negated);
            Assert.Null(equals.CollectionRowKey);
            Assert.Null(equals.OperationTimeout);

            AuthoredLine attribute = Crosses("VerifyProperty", "#cell", "aria-label", "Equals", "More actions");
            Assert.Equal(BrowserReadKind.Attribute, attribute.ReadSelection.Kind);
            Assert.Equal("aria-label", attribute.ReadSelection.AttributeName);
            Assert.Equal(BrowserReadKind.ControlValue,
                Crosses("VerifyProperty", "#f", "value", "StartsWith", "01 -").ReadSelection.Kind);
            Assert.Equal(BrowserReadKind.ChildElementCount,
                Crosses("VerifyProperty", "#h", "childElementCount", "Equals", "2").ReadSelection.Kind);

            var spellings = new[] { "Equals", "Contains", "StartsWith", "EqualsIgnoreCase", "NotEquals",
                "NotContains" };
            var rules = new[] { MatchRule.OrdinalEquals, MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase, MatchRule.OrdinalEquals, MatchRule.Contains };
            var negated = new[] { false, false, false, false, true, true };
            for (int at = 0; at < spellings.Length; at++)
            {
                AuthoredLine line = Crosses("VerifyProperty", "#cell", "value", spellings[at], "Payroll");
                Assert.Equal(rules[at], line.Match);
                Assert.Equal(negated[at], line.Negated);
                Assert.True(line.SingleObservationRequested);
            }

            //◆ An empty expected value is a legitimate value this shape carries.
            Assert.Equal("", Assert.Single(Crosses("VerifyProperty", "#f", "value", "Equals", "")
                .ExpectedValues));

            Refused("VerifyProperty", "#cell", "textContent", "equals", "x");
            Refused("VerifyProperty", "#cell", "textContent", "", "x");
            Refused("VerifyProperty", "#cell", "textContent", "=~/x/", "x");
            Refused("VerifyProperty", "#cell", "", "Equals", "x");
            Refused("VerifyProperty", "", "textContent", "Equals", "x");
            Refused("VerifyProperty", "#cell", "textContent", "Equals", "x", "extra");

            //◆ The four-cell shape is exactly what it was: its own two property spellings, its ordinary
            //◆ comparison, no requested single observation and no polarity.
            AuthoredLine existing = Crosses("VerifyProperty", "#field", "text", "actual value");
            Assert.Equal(BrowserReadKind.TextContent, existing.ReadSelection.Kind);
            Assert.False(existing.SingleObservationRequested);
            Assert.Equal(MatchRule.OrdinalEquals, existing.Match);
            Assert.False(existing.Negated);
            Assert.Equal(BrowserReadKind.ControlValue,
                Crosses("VerifyProperty", "#field", "value", "actual").ReadSelection.Kind);
            Refused("VerifyProperty", "#field", "textContent", "actual value");
            Refused("VerifyProperty", "#field", "text");
        }

        //◆ Matches/NotMatches ask for a pattern decision over the same closed Property set and OrdinalEquals
        //◆ rule as Equals/NotEquals, flagged by ExpectedPatternFlags=[true] rather than a new MatchRule or Rule
        //◆ grammar; the pattern text itself is the untouched Expected cell. A text wait's own Condition has the
        //◆ same bare-pattern positive-only alias, text_matches/v1. VerifyCollectionMatches admits the legacy
        //◆ REGEX(p) spelling per Expected cell on the identical VerifyCollection shape; plain VerifyCollection
        //◆ never reads that spelling. An empty actual pattern is refused on every one of the three paths.
        [Fact]
        public void PatternPaths_CrossWithTheirOwnFlagsOnTheExistingShapes_AndRefuseEmptyOrIncompatiblePatterns()
        {
            AuthoredLine matches = Crosses("VerifyProperty", "#cell", "textContent", "Matches", "a.c");
            Assert.Equal(CommandIntent.VerifyProperty, matches.Intent);
            Assert.Equal(MatchRule.OrdinalEquals, matches.Match);
            Assert.False(matches.Negated);
            Assert.Equal(new[] { true }, matches.ExpectedPatternFlags.ToArray());
            Assert.Equal("a.c", Assert.Single(matches.ExpectedValues));
            Assert.True(matches.SingleObservationRequested);

            AuthoredLine notMatches = Crosses("VerifyProperty", "#cell", "value", "NotMatches", "a.c");
            Assert.Equal(MatchRule.OrdinalEquals, notMatches.Match);
            Assert.True(notMatches.Negated);
            Assert.Equal(new[] { true }, notMatches.ExpectedPatternFlags.ToArray());

            //◆ Every literal Rule, and the existing four-cell shape, still carry no pattern flags at all.
            Assert.True(Crosses("VerifyProperty", "#cell", "textContent", "Equals", "x").ExpectedPatternFlags.IsDefault);
            Assert.True(Crosses("VerifyProperty", "#field", "text", "actual value").ExpectedPatternFlags.IsDefault);

            Refused("VerifyProperty", "#cell", "textContent", "Matches", "");
            Refused("VerifyProperty", "#cell", "textContent", "NotMatches", "");
            Refused("VerifyProperty", "#cell", "childElementCount", "Matches", "[0-9]+");
            Refused("VerifyProperty", "#cell", "childElementCount", "NotMatches", "[0-9]+");

            AuthoredLine wait = Crosses("WaitCondition", "#status", "Verification", "text_matches/v1", "Do.e");
            Assert.Equal(CommandIntent.WaitCondition, wait.Intent);
            Assert.Equal(WaitIntent.Verification, wait.WaitIntent);
            Assert.Equal(BrowserReadKind.TextContent, wait.ReadSelection.Kind);
            Assert.Equal(new[] { "Do.e" }, wait.ExpectedValues.ToArray());
            Assert.Equal(new[] { true }, wait.ExpectedPatternFlags.ToArray());
            Assert.True(Crosses("WaitCondition", "#spinner", "Neutral", "visible/v1").ExpectedPatternFlags.IsDefault);
            Assert.True(Crosses("WaitCondition", "#status", "Verification", "text_equals/v1", "Done")
                .ExpectedPatternFlags.IsDefault);
            Refused("WaitCondition", "#status", "Verification", "text_matches/v1", "");
            Refused("WaitCondition", "#status", "Verification", "text_matches/v1");
            Refused("WaitCondition", "#status", "Verification", "text_matches/v1", "a", "extra");

            AuthoredLine mixed = Crosses("VerifyCollectionMatches", "#grid", "Id", "row-3",
                "Name", "Ada", "Note", "", "Code", "REGEX(a.c)");
            Assert.Equal(CommandIntent.VerifyCollection, mixed.Intent);
            Assert.Equal(new[] { "Ada", "", "a.c" }, mixed.ExpectedValues.ToArray());
            Assert.Equal(new[] { false, false, true }, mixed.ExpectedPatternFlags.ToArray());

            //◆ No REGEX cell at all: the flags vector stays absent, same as plain VerifyCollection.
            Assert.True(Crosses("VerifyCollectionMatches", "#grid", "Id", "row-3", "Name", "Ada")
                .ExpectedPatternFlags.IsDefault);

            //◆ Plain VerifyCollection never reads the REGEX(...) spelling: it crosses as the literal text.
            Assert.Equal(new[] { "REGEX(a.c)" },
                Crosses("VerifyCollection", "#grid", "Id", "row-3", "Code", "REGEX(a.c)").ExpectedValues.ToArray());

            Refused("VerifyCollectionMatches", "#grid", "Id", "row-3", "Code", "REGEX()");
            Refused("VerifyCollectionMatches", "#grid", "row-3");
            Refused("VerifyCollectionMatches", "#grid", "Id", "row-3", "Name", "a", "orphan");
        }

        //◆ The text-probe shape: also five cells, told from the comparing shape by its Property cell alone, with
        //◆ the last two cells the predicate's two sides rather than a Rule and an Expected value. Each side is
        //◆ carried verbatim, the row consumes no expected value, states no comparison and asks for no single
        //◆ observation, and the two aliases are the only spellings that select it.
        //◇ The /v1 suffix is what keeps these from being read as attribute names: the same two words without it
        //◇ must still reach the attribute fallback, which is checked here rather than assumed.
        [Fact]
        public void TextProbe_SelectsItsKindFromTwoClosedAliases_CarriesBothSidesVerbatim_AndCompareNothing()
        {
            AuthoredLine full = Crosses("VerifyProperty", "xpath=//*[@id='t']",
                "selfOrChildValueOrTextFull/v1", "Submit", "Submit");
            Assert.Equal(CommandIntent.VerifyProperty, full.Intent);
            Assert.Equal(BrowserReadKind.TextProbeFull, full.ReadSelection.Kind);
            Assert.Equal("Submit", full.ReadSelection.ProbeValue);
            Assert.Equal("Submit", full.ReadSelection.ProbeText);
            Assert.Null(full.ReadSelection.AttributeName);
            Assert.Equal("selfOrChildValueOrTextFull/v1", full.ProtectedValue);
            Assert.Empty(full.ExpectedValues);
            Assert.False(full.SingleObservationRequested);
            Assert.Equal(MatchRule.OrdinalEquals, full.Match);
            Assert.False(full.Negated);
            Assert.Null(full.CollectionRowKey);
            //◆ The row's own authored cells are retained whole, so the company row keeps its original identity.
            Assert.Equal(new[] { "VerifyProperty", "xpath=//*[@id='t']", "selfOrChildValueOrTextFull/v1",
                "Submit", "Submit" }, full.OriginalFields);

            //◆ The two sides are independent and verbatim: A::B's halves do not become one another, and nothing
            //◆ here trims, folds, quotes or normalizes either.
            AuthoredLine partial = Crosses("VerifyProperty", "#t", "selfOrChildValueOrTextPartial/v1",
                " It's  A ", "b");
            Assert.Equal(BrowserReadKind.TextProbePartial, partial.ReadSelection.Kind);
            Assert.Equal(" It's  A ", partial.ReadSelection.ProbeValue);
            Assert.Equal("b", partial.ReadSelection.ProbeText);

            //◆ Only these two spellings select the shape; without the suffix they are attribute names, which is
            //◆ what keeps the existing closed Property set and its fallback intact.
            AuthoredLine named = Crosses("VerifyProperty", "#t", "selfOrChildValueOrTextFull", "Equals", "x");
            Assert.Equal(BrowserReadKind.Attribute, named.ReadSelection.Kind);
            Assert.Equal("selfOrChildValueOrTextFull", named.ReadSelection.AttributeName);
            Assert.Null(named.ReadSelection.ProbeValue);

            //◆ A side with nothing the predicate can ask for is refused, and XML whitespace is what counts as
            //◆ nothing: a non-breaking space is real text and crosses.
            foreach (string blank in new[] { "", " ", "\t", "\r\n", "  \t  " })
            {
                Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", blank, "b");
                Refused("VerifyProperty", "#t", "selfOrChildValueOrTextPartial/v1", "a", blank);
            }
            Assert.Equal(" ", Crosses("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", " ",
                " ").ReadSelection.ProbeValue);

            //◆ Neither alias is a Rule, a case-variant spelling or a shape of another arity, and no other
            //◆ command admits it: nothing is trimmed or padded into this shape.
            Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", "a");
            Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", "a", "b", "c");
            Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/V1", "a", "b");
            Refused("VerifyProperty", "#t", "selforchildvalueortextfull/v1", "a", "b");
            Refused("VerifyProperty", "", "selfOrChildValueOrTextFull/v1", "a", "b");
            Refused("ObserveValue", "#t", "selfOrChildValueOrTextFull/v1", "a", "b");
            Refused("WaitCondition", "#t", "Verification", "selfOrChildValueOrTextFull/v1", "a");
        }

        //◆ The verification point is a two-cell setting row with no target and no value of its own, and it carries
        //◆ no read selection: it is an authored setting, not a read.
        [Fact]
        public void SetVerificationPoint_CrossesAsATwoCellSettingWithNoTargetValueOrRead()
        {
            AuthoredLine point = Crosses("SetVerificationPoint", "");
            NoValues(point, CommandIntent.SetVerificationPoint);
            Assert.Equal(BrowserReadKind.None, point.ReadSelection.Kind);
            Assert.Null(point.ReadSelection.AttributeName);
            Refused("SetVerificationPoint");
            Refused("SetVerificationPoint", "#unused");
            Refused("SetVerificationPoint", "", "0");
            Refused("SetVerificationPoint", "", "extra");
        }

        [Fact]
        public void OnlyExactCurrentSpellingsCross_NoAliasNumericFormOrMissingCell()
        {
            Refused("navigate", "https://app.example/page");
            Refused("NAVIGATE", "https://app.example/page");
            Refused("Navigate ", "https://app.example/page");
            Refused("2", "https://app.example/page");
            Refused("Click", "#save");
            Refused("Navigate", null);
            Refused();
            Assert.NotNull(FitSharpVocabulary.Refusal(new ScriptRowRequest(1, default(ImmutableArray<string>), null, null, TimeSpan.Zero)));
            Assert.NotNull(FitSharpVocabulary.Refusal(null));
        }

        [Fact]
        public void Answer_KeepsTypedStatusAndPassedMeaning_AndStopsUnestablished()
        {
            var statuses = new[] { LineStatus.Passed, LineStatus.FailedContinue, LineStatus.FailedStop, LineStatus.Neutral, LineStatus.Terminal, LineStatus.Refused, LineStatus.Expired, LineStatus.Cancelled, LineStatus.Unestablished };
            var mapped = new[] { ScriptRowStatus.Passed, ScriptRowStatus.FailedContinue, ScriptRowStatus.FailedStop, ScriptRowStatus.Neutral, ScriptRowStatus.Terminal, ScriptRowStatus.Refused, ScriptRowStatus.Expired, ScriptRowStatus.Cancelled, ScriptRowStatus.Unestablished };
            var names = new[] { "Passed", "FailedContinue", "FailedStop", "Neutral", "Terminal", "Refused", "Expired", "Cancelled", "Unestablished" };
            for (int at = 0; at < statuses.Length; at++)
            {
                foreach (ContinuationKind continuation in new[] { ContinuationKind.Continue, ContinuationKind.Stop })
                {
                    ScriptRowAnswer answer = FitSharpVocabulary.Answer(new LineAnswer(statuses[at], "why", continuation, null, TerminalPersistence.NotApplicable));
                    Assert.Equal(mapped[at], answer.Status);
                    Assert.Equal(statuses[at] == LineStatus.Passed, answer.Passed);
                    Assert.Equal(statuses[at] != LineStatus.Unestablished && continuation == ContinuationKind.Continue, answer.ContinueScript);
                    Assert.Equal(names[at] + ": why", answer.Message);
                }
            }
            ScriptRowAnswer none = FitSharpVocabulary.Answer(null);
            Assert.Equal(ScriptRowStatus.Unestablished, none.Status);
            Assert.False(none.Passed);
            Assert.False(none.ContinueScript);
            Assert.StartsWith("Unestablished: ", none.Message);
        }

        [Fact]
        public void RowAnswer_UsesOneClosedStatus_AndUnknownOrUnestablishedCannotPassOrContinue()
        {
            Assert.Equal(ScriptRowStatus.Unestablished, default(ScriptRowStatus));
            var known = new[] { ScriptRowStatus.Unestablished, ScriptRowStatus.Passed, ScriptRowStatus.FailedContinue, ScriptRowStatus.FailedStop, ScriptRowStatus.Neutral, ScriptRowStatus.Terminal, ScriptRowStatus.Refused, ScriptRowStatus.Expired, ScriptRowStatus.Cancelled };
            foreach (ScriptRowStatus status in known)
                foreach (bool continuation in new[] { false, true })
                {
                    var answer = new ScriptRowAnswer(status, continuation, "Passed: opaque diagnostic");
                    Assert.Equal(status, answer.Status);
                    Assert.Equal(status == ScriptRowStatus.Passed, answer.Passed);
                    Assert.Equal(status != ScriptRowStatus.Unestablished && continuation, answer.ContinueScript);
                    Assert.Equal("Passed: opaque diagnostic", answer.Message);
                }
            foreach (ScriptRowStatus unknown in new[] { (ScriptRowStatus)(-1), (ScriptRowStatus)9, (ScriptRowStatus)int.MaxValue })
            {
                var answer = new ScriptRowAnswer(unknown, true, "Neutral: opaque diagnostic");
                Assert.Equal(ScriptRowStatus.Unestablished, answer.Status);
                Assert.False(answer.Passed);
                Assert.False(answer.ContinueScript);
            }
        }

        [Fact]
        public void Answer_DoesNotInferStatusFromMessageOrContinuation_AndUnknownRuntimeKindsStop()
        {
            ScriptRowAnswer neutral = FitSharpVocabulary.Answer(new LineAnswer(LineStatus.Neutral, "Passed: misleading", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            Assert.Equal(ScriptRowStatus.Neutral, neutral.Status);
            Assert.False(neutral.Passed);
            Assert.True(neutral.ContinueScript);
            Assert.Equal("Neutral: Passed: misleading", neutral.Message);
            ScriptRowAnswer passed = FitSharpVocabulary.Answer(new LineAnswer(LineStatus.Passed, "Refused: diagnostic", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable));
            Assert.Equal(ScriptRowStatus.Passed, passed.Status);
            Assert.True(passed.Passed);
            Assert.False(passed.ContinueScript);
            Assert.Equal("Passed: Refused: diagnostic", passed.Message);
            foreach (LineStatus unknown in new[] { (LineStatus)(-1), (LineStatus)9, (LineStatus)int.MaxValue })
            {
                ScriptRowAnswer answer = FitSharpVocabulary.Answer(new LineAnswer(unknown, "Neutral: misleading", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
                Assert.Equal(ScriptRowStatus.Unestablished, answer.Status);
                Assert.False(answer.Passed);
                Assert.False(answer.ContinueScript);
                Assert.Equal("Unestablished: Neutral: misleading", answer.Message);
            }
        }

        [Fact]
        public void CompanyIdAliases_ResolveLiteralAndBlankGridIds_AndRefuseUnsupportedAliases()
        {
            const string click = "HWidgetClickOnElementIdentifiedBy";
            AuthoredLine literal = CrossesMapped(click, "*raw/save", "Button", "save");
            Assert.Equal(CrossesMapped(click, "raw/save", "", "").Target, literal.Target);
            Assert.Equal(new[] { click, "*raw/save", "Button", "save" }, literal.OriginalFields.ToArray());

            const string presence = "HWidgetElementIsDisplayingByIdentifiers";
            AuthoredLine grid = CrossesMapped(presence, "PayrollGrid", "Grid", "");
            Assert.Equal(CrossesMapped(click, "PayrollGrid", "", "").Target, grid.Target);
            Assert.Equal(new[] { presence, "PayrollGrid", "Grid", "" }, grid.OriginalFields.ToArray());
            Refused(click, "*", "Button", "save");
            Refused(presence, "EVRPayroll", "Button", "save");
            Refused("HWidgetGridClickCellByRowNumberColumnNumber", "EVRPayroll", "Grid", "1", "1");
        }

        [Fact]
        public void GridRowCount_CrossesAsAQualifiedTableCheck_AndRefusesMalformedCounts()
        {
            const string command = "HWidgetGridRowCountIs";
            AuthoredLine line = CrossesMapped(command, "Payroll", "History", "0");
            Assert.Equal(CommandIntent.VerifyProperty, line.Intent);
            Assert.Equal(BrowserReadKind.SelectorMatchCount, line.ReadSelection.Kind);
            Assert.True(line.Negated);
            Assert.False(line.SingleObservationRequested);
            Assert.Equal(new[] { "0" }, line.ExpectedValues.ToArray());
            Assert.Equal(new[] { command, "Payroll", "History", "0" }, line.OriginalFields.ToArray());
            Assert.Contains("[count(./tbody/tr[not(contains(@class,'placeholder'))])=0]", line.Target);
            foreach (string invalid in new[] { "", "-1", "+1", "00", "01", " 1", "1.0", "2147483648" })
                Refused(command, "Payroll", "History", invalid);
            Refused(command, "", "History", "0");
            Refused(command, "Payroll", "History");
            Refused(command, "Payroll", "History", "0", "extra");
        }

        [Fact]
        public void CompanyTextAliases_KeepLiteralSlotsAndOppositePolarity_AndRefuseMalformedCalls()
        {
            const string full = "HWidgetElementIsDisplayingTextByIdentifiers";
            const string partial = "HWidgetElementIsDisplayingPartialTextByIdentifiers";
            const string notFull = "HWidgetElementIsNotDisplayingTextByIdentifiers";
            const string notPartial = "HWidgetElementIsNotDisplayingPartialTextByIdentifiers";
            string[] commands = { full, partial, notFull, notPartial };
            foreach (string member in commands)
            {
                AuthoredLine line = CrossesMapped(member, "Payroll", "Row", "Alpha::Beta", "current");
                Assert.Equal(CommandIntent.VerifyProperty, line.Intent);
                Assert.Equal(BrowserReadKind.SelectorMatchCount, line.ReadSelection.Kind);
                Assert.False(line.SingleObservationRequested);
                Assert.Equal(member == full || member == partial, line.Negated);
                Assert.Equal(new[] { member, "Payroll", "Row", "Alpha::Beta", "current" }, line.OriginalFields.ToArray());
                Assert.Contains("Payroll-Row-current", line.Target);
                Assert.Contains("normalize-space(@value)", line.Target);
                Assert.Contains("normalize-space(.)", line.Target);
                Assert.Contains("'Alpha'", line.Target);
                Assert.Contains("'Beta'", line.Target);
                Assert.Equal(member == partial || member == notPartial, line.Target.Contains("contains(translate("));
                foreach (string bad in new[] { "", " ", "first::", "::second", "first::second::third" })
                    Refused(member, "Payroll", "Row", bad, "current");
                Refused(member, "Payroll", "", "Alpha", "current");
                Refused(member, "Payroll", "Row", "Alpha");
            }
        }

        [Fact]
        public void CompanyPresenceAliases_CrossAsOppositeCountChecks_UsingTheCurrentVerificationMode()
        {
            AssertCompanyCount("HWidgetElementIsDisplayingByIdentifiers", presence: true);
            AssertCompanyCount("HWidgetElementIsNotDisplayingByIdentifiers", presence: false);
        }

        private static void AssertCompanyCount(string command, bool presence)
        {
            AuthoredLine line = CrossesMapped(command, "Roster", "Row", "save");
            Assert.Equal(CommandIntent.VerifyProperty, line.Intent);
            Assert.Equal(WaitIntent.NotAWait, line.WaitIntent);
            Assert.Equal(BrowserReadKind.SelectorMatchCount, line.ReadSelection.Kind);
            Assert.Equal(MatchRule.OrdinalEquals, line.Match);
            Assert.Equal(presence, line.Negated);
            Assert.False(line.SingleObservationRequested);
            Assert.Equal(new[] { "0" }, line.ExpectedValues.ToArray());
            Assert.Equal(new[] { command, "Roster", "Row", "save" }, line.OriginalFields.ToArray());
            Assert.Equal(CrossesMapped("HWidgetClickOnElementIdentifiedBy", "Roster", "Row", "save").Target,
                line.Target);
            Refused(command, "Roster", "", "save");
            Refused(command, "Roster", "Row");
            Refused(command, "Roster", "Row", "save", "extra");
        }

        [Fact]
        public void CompanyWaitAliases_CrossAsAnAmbientSelectorCountWait_WithNegationForAppear_AndRefuseMalformedSeconds()
        {
            AssertCompanyWait("HWaitForWidgetElementIdentifiedByAppearWithTimeout", appear: true);
            AssertCompanyWait("HWaitForWidgetElementIdentifiedByGoneWithTimeout", appear: false);
        }

        private static void AssertCompanyWait(string command, bool appear)
        {
            AuthoredLine line = CrossesMapped(command, "Roster", "Row", "save", "5");
            Assert.Equal(CommandIntent.WaitCondition, line.Intent);
            Assert.Equal(WaitIntent.Neutral, line.WaitIntent);
            Assert.Equal(TimeSpan.FromSeconds(5), line.OperationTimeout);
            Assert.Equal(BrowserReadKind.SelectorMatchCount, line.ReadSelection.Kind);
            Assert.Equal(MatchRule.OrdinalEquals, line.Match);
            Assert.Equal(appear, line.Negated);
            Assert.False(line.SingleObservationRequested);
            Assert.Equal(new[] { "0" }, line.ExpectedValues.ToArray());
            Assert.Equal(new[] { command, "Roster", "Row", "save", "5" }, line.OriginalFields.ToArray());
            Assert.Equal(CrossesMapped("HWidgetClickOnElementIdentifiedBy", "Roster", "Row", "save").Target,
                line.Target);
            //◆ 0 and a representable over-90 value are not malformed here; the existing OperationTimeout
            //◆  admission refuses them later (root-disposition), same as SetOperationTimeout's own bound.
            Assert.Equal(TimeSpan.Zero, CrossesMapped(command, "Roster", "Row", "save", "0").OperationTimeout);
            Assert.Equal(TimeSpan.FromSeconds(91), CrossesMapped(command, "Roster", "Row", "save", "91").OperationTimeout);
            Assert.Equal(TimeSpan.FromSeconds(int.MaxValue),
                CrossesMapped(command, "Roster", "Row", "save", "2147483647").OperationTimeout);
            Refused(command, "Roster", "", "save", "5");
            Refused(command, "Roster", "Row", "save");
            Refused(command, "Roster", "Row", "save", "5", "extra");
            Refused(command, "", "Row", "save", "5");
            Refused(command, "Roster", "Row", "save", "-1");
            Refused(command, "Roster", "Row", "save", "+5");
            Refused(command, "Roster", "Row", "save", "1.5");
            Refused(command, "Roster", "Row", "save", "");
            Refused(command, "Roster", "Row", "save", " 5");
            Refused(command, "Roster", "Row", "save", "2147483648");
        }

        [Fact]
        public void CompanyStateAlias_CrossesAsANonzeroCountOverTheStateAugmentedTarget_AndRefusesUnknownOrBlankTokens()
        {
            const string command = "HWidgetElementIdentifiedByStateIs";
            AuthoredLine single = CrossesMapped(command, "Roster", "Row", "save", "Enabled");
            Assert.Equal(CommandIntent.VerifyProperty, single.Intent);
            Assert.Equal(WaitIntent.NotAWait, single.WaitIntent);
            Assert.Equal(BrowserReadKind.SelectorMatchCount, single.ReadSelection.Kind);
            Assert.Equal(MatchRule.OrdinalEquals, single.Match);
            //◆ CompanyTargetCheck's expectMatch:true, same as presence: a qualifying (nonzero) match passes.
            Assert.True(single.Negated);
            Assert.False(single.SingleObservationRequested);
            Assert.Equal(new[] { "0" }, single.ExpectedValues.ToArray());
            Assert.Equal(new[] { command, "Roster", "Row", "save", "Enabled" }, single.OriginalFields.ToArray());
            Assert.Equal(CrossesMapped("HWidgetClickOnElementIdentifiedBy", "Roster", "Row", "save").Target
                + "/self::*[not(descendant-or-self::*[@*[name()='disabled'] or contains(@aria-disabled, 'true') or contains(@class,'disabled')])]",
                single.Target);

            //◆ Only this one compound is evidenced in the retained plain rows; it is its own closed key,
            //◆  never a parsed-and-composed "::" join.
            AuthoredLine compound = CrossesMapped(command, "Roster", "Row", "save", "Enabled::Unchecked");
            Assert.Equal(CrossesMapped("HWidgetClickOnElementIdentifiedBy", "Roster", "Row", "save").Target
                + "/self::*[not(descendant-or-self::*[@*[name()='disabled'] or contains(@aria-disabled, 'true') or contains(@class,'disabled')])"
                + " and descendant-or-self::*[contains(@checkedstate,'unchecked') or contains(@aria-checked, 'false') or contains(@class,'borderUnchecked') or contains(@class,'unchecked')]]",
                compound.Target);

            Assert.Contains("descendant-or-self::*[@*[name()='disabled']",
                CrossesMapped(command, "Roster", "Row", "save", "Disabled").Target);
            Assert.Contains("descendant-or-self::*[@*[contains(.,'read-only')]]",
                CrossesMapped(command, "Roster", "Row", "save", "Readonly").Target);

            //◆ Checked is not an offered token: retained evidence defines it only as the absence of an
            //◆  explicit Unchecked marker, so it is refused here rather than certifying an unmarked widget.
            Refused(command, "Roster", "Row", "save", "Checked");
            Refused(command, "Roster", "Row", "save", "Enabled::Checked");
            Refused(command, "Roster", "Row", "save", "Hidden");
            Refused(command, "Roster", "Row", "save", "enabled");
            Refused(command, "Roster", "Row", "save", "");
            Refused(command, "Roster", "Row", "save", "Enabled::");
            //◆ Repeated, reordered or otherwise unevidenced compounds: receiving census needed before any
            //◆  of these become their own closed key.
            Refused(command, "Roster", "Row", "save", "Enabled::Enabled");
            Refused(command, "Roster", "Row", "save", "Unchecked::Enabled");
            Refused(command, "Roster", "Row", "save", "Enabled::Readonly");
            Refused(command, "Roster", "", "save", "Enabled");
            Refused(command, "", "Row", "save", "Enabled");
            Refused(command, "Roster", "Row", "save");
            Refused(command, "Roster", "Row", "save", "Enabled", "extra");
        }

        //◆ The nine PFBN spellings PfbnCalls used to replace with an internal command name (ObserveValue,
        //◆  VerifyProperty, SetVerificationPoint, SetOperationTimeout, ResetOperationTimeout) before the
        //◆  vocabulary ever saw the authored row (REQ-022). Each now crosses as its own exact raw spelling and
        //◆  cells, and resolves here to the same typed meaning that internal name already carried.
        [Fact]
        public void NinePfbnRawSpellings_CrossAsTheirOwnExactCommand_AndResolveToTheirPriorTypedMeaning()
        {
            AuthoredLine read = Crosses("HGetElementAttributeAndAttributeName", "#status", "textContent");
            Assert.Equal(CommandIntent.ObserveValue, read.Intent);
            Assert.Equal(new[] { "HGetElementAttributeAndAttributeName", "#status", "textContent" },
                read.OriginalFields.ToArray());
            Refused("HGetElementAttributeAndAttributeName", "", "textContent");
            Refused("HGetElementAttributeAndAttributeName", "#status", "");
            Refused("HGetElementAttributeAndAttributeName", "#status", "textContent", "extra");

            AssertVerifyAttribute("HVerifyElementAttributeEquals", MatchRule.OrdinalEquals, negated: false);
            AssertVerifyAttribute("HVerifyElementAttributeContains", MatchRule.Contains, negated: false);
            AssertVerifyAttribute("HVerifyElementAttributeStartsWith", MatchRule.StartsWith, negated: false);
            AssertVerifyAttribute("HVerifyElementAttributeEqualsIgnoreCase", MatchRule.EqualsAsciiIgnoreCase, negated: false);
            AssertVerifyAttribute("HVerifyElementAttributeNotEquals", MatchRule.OrdinalEquals, negated: true);
            AssertVerifyAttribute("HVerifyElementAttributeNotContains", MatchRule.Contains, negated: true);

            //◆ Leading zero identity: "007" and "7" convert to the exact same effective duration.
            AuthoredLine point = CrossesMapped("HSetPollingTimeout", "0");
            Assert.Equal(CommandIntent.SetVerificationPoint, point.Intent);
            Assert.Equal("", point.Target);
            Assert.Equal(new[] { "HSetPollingTimeout", "0" }, point.OriginalFields.ToArray());
            AuthoredLine sevenSeconds = CrossesMapped("HSetPollingTimeout", "7");
            Assert.Equal(CommandIntent.SetOperationTimeout, sevenSeconds.Intent);
            Assert.Equal(TimeSpan.FromSeconds(7), sevenSeconds.OperationTimeout);
            AuthoredLine leadingZero = CrossesMapped("HSetPollingTimeout", "007");
            Assert.Equal(sevenSeconds.OperationTimeout, leadingZero.OperationTimeout);
            Assert.Equal(new[] { "HSetPollingTimeout", "007" }, leadingZero.OriginalFields.ToArray());
            Refused("HSetPollingTimeout", "");
            Refused("HSetPollingTimeout", "-1");
            Refused("HSetPollingTimeout", "1.5");
            Refused("HSetPollingTimeout");
            Refused("HSetPollingTimeout", "7", "extra");

            AuthoredLine reset = CrossesMapped("HResetPollingTimeout");
            Assert.Equal(CommandIntent.ResetOperationTimeout, reset.Intent);
            Assert.Equal("", reset.Target);
            Assert.Equal(new[] { "HResetPollingTimeout" }, reset.OriginalFields.ToArray());
            Refused("HResetPollingTimeout", "extra");
        }

        private static void AssertVerifyAttribute(string command, MatchRule rule, bool negated)
        {
            AuthoredLine verify = Crosses(command, "#status", "textContent", "Ready");
            Assert.Equal(CommandIntent.VerifyProperty, verify.Intent);
            Assert.Equal(rule, verify.Match);
            Assert.Equal(negated, verify.Negated);
            Assert.True(verify.SingleObservationRequested);
            Assert.Equal(new[] { "Ready" }, verify.ExpectedValues.ToArray());
            Assert.Equal(new[] { command, "#status", "textContent", "Ready" }, verify.OriginalFields.ToArray());
            Refused(command, "", "textContent", "Ready");
            Refused(command, "#status", "", "Ready");
            Refused(command, "#status", "textContent", "Ready", "extra");
        }

        [Fact]
        public void CompanyIdAliases_CrossToTheMappedTarget_PreserveTheirRawCellsVerbatim_AndRefuseInvalidIdUsage()
        {
            AuthoredLine click = CrossesMapped("HWidgetClickOnElementIdentifiedBy", "ListPage", "Row", "save-3");
            Assert.Equal(CommandIntent.ActivateTarget, click.Intent);
            Assert.Equal("//*[(@testId='ListPage-Row-save-3' or @data-testid='ListPage-Row-save-3' or @data-automation-id='ListPage-Row-save-3' or @id='ListPage-Row-save-3') and " +
                "not(ancestor-or-self::*[@hidden or (contains(@class, 'idden') and (not(contains(@class, 'scrollbar-hidden')) or " +
                "contains(substring-before(@class, 'scrollbar-hidden'), 'idden') or contains(substring-after(@class, 'scrollbar-hidden'), 'idden')))])]",
                click.Target);
            Assert.Equal("", click.ProtectedValue);
            Assert.Equal(new[] { "HWidgetClickOnElementIdentifiedBy", "ListPage", "Row", "save-3" }, click.OriginalFields.ToArray());
            AuthoredLine setText = CrossesMapped("HWidgetElementIdentifiedBySetText", "ListPage", "", "", "Ada");
            Assert.Equal(CommandIntent.ReplaceText, setText.Intent);
            Assert.Equal("//*[(@testId='ListPage' or @data-testid='ListPage' or @data-automation-id='ListPage' or @id='ListPage') and " +
                "not(ancestor-or-self::*[@hidden or (contains(@class, 'idden') and (not(contains(@class, 'scrollbar-hidden')) or " +
                "contains(substring-before(@class, 'scrollbar-hidden'), 'idden') or contains(substring-after(@class, 'scrollbar-hidden'), 'idden')))])]",
                setText.Target);
            Assert.Equal("Ada", setText.ProtectedValue);
            //◆ Same company target mapping as HWidgetElementIdentifiedBySetText, routed to the same
            //◆  CommandIntent.ReplaceText, but with an empty ProtectedValue: the owned clear, never a
            //◆  synthetic SetText row.
            AuthoredLine clearText = CrossesMapped("HWidgetElementIdentifiedByClearText", "ListPage", "", "");
            Assert.Equal(CommandIntent.ReplaceText, clearText.Intent);
            Assert.Equal(setText.Target, clearText.Target);
            Assert.Equal("", clearText.ProtectedValue);
            Refused("HWidgetClickOnElementIdentifiedBy", "", "Row", "save-3");
            Refused("HWidgetClickOnElementIdentifiedBy", "ListPage", "", "save-3");
            Refused("HWidgetClickOnElementIdentifiedBy", "ListPage", "Row");
            Refused("HWidgetClickOnElementIdentifiedBy", "ListPage", "Row", "save-3", "extra");
            Refused("HWidgetElementIdentifiedBySetText", "", "Row", "save-3", "Ada");
            Refused("HWidgetElementIdentifiedBySetText", "ListPage", "", "save-3", "Ada");
            Refused("HWidgetElementIdentifiedBySetText", "ListPage", "Row", "save-3");
            Refused("HWidgetElementIdentifiedByClearText", "", "Row", "save-3");
            Refused("HWidgetElementIdentifiedByClearText", "ListPage", "", "save-3");
            Refused("HWidgetElementIdentifiedByClearText", "ListPage", "Row");
            Refused("HWidgetElementIdentifiedByClearText", "ListPage", "Row", "save-3", "extra");
        }

        [Fact]
        public void CompanyTargetMapping_QuotesAnIdCarryingAQuoteCharacter_InsteadOfReproducingTheOriginalBug()
        {
            Assert.Equal("//*[(@testId='Pay' or @data-testid='Pay' or @data-automation-id='Pay' or @id='Pay') and " +
                "not(ancestor-or-self::*[@hidden or (contains(@class, 'idden') and (not(contains(@class, 'scrollbar-hidden')) or " +
                "contains(substring-before(@class, 'scrollbar-hidden'), 'idden') or contains(substring-after(@class, 'scrollbar-hidden'), 'idden')))])]",
                CompanyTargetMapping.BuildTestIdTarget("Pay", "", ""));
            //◆ One quote character alone switches to the other XPath delimiter -- still one plain literal.
            string singleQuoted = CompanyTargetMapping.BuildTestIdTarget("O'Brien", "", "");
            Assert.Contains("@id=\"O'Brien\"", singleQuoted);
            Assert.DoesNotContain("'O'Brien'", singleQuoted);
            //◆ Both quote characters present forces the concat() split, never a literal with an unescaped delimiter.
            string both = CompanyTargetMapping.BuildTestIdTarget("O'Br\"ien", "", "");
            Assert.Contains("concat('O', \"'\", 'Br\"ien')", both);
        }

        //◆ Independent expected XPath, typed out here rather than produced by calling the function under
        //◆  test: the real CommonLocators.cs shape (role=menu|listbox, descendant-or-self, ASCII translate
        //◆  on both sides) minus its legacy outer [1], which strict live uniqueness replaces.
        [Fact]
        public void CompanyTargetMapping_BuildsTheDropDownPredicate_FoldingBothSidesInXPath_WithNoFirstMatch()
        {
            const string scope = "//*[@role='menu' or @role='listbox']//li[descendant-or-self::*[";
            const string fold = "translate(normalize-space(.), 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz')";
            Assert.Equal(scope + fold + " = translate('ReGULar HOurs', 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz')]]",
                CompanyTargetMapping.BuildDropDownValueTarget("ReGULar HOurs", partial: false));
            Assert.Equal(scope + "contains(" + fold + ", translate('overtime-9', 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz'))]]",
                CompanyTargetMapping.BuildDropDownValueTarget("overtime-9", partial: true));
            Assert.DoesNotContain("[1]", CompanyTargetMapping.BuildDropDownValueTarget("anything", partial: false));
            //◆ No NotHidden guard in this slice: the real PFBN locator carries none, and this is frozen here.
            Assert.DoesNotContain("hidden", CompanyTargetMapping.BuildDropDownValueTarget("anything", partial: false));
            //◆ Quote-safety reuses the existing XPathLiteral: a value carrying one quote switches delimiter,
            //◆  preserved as real data, never stripped or separately case-folded in C#.
            string quoted = CompanyTargetMapping.BuildDropDownValueTarget("O'Brien Rate", partial: false);
            Assert.Contains("translate(\"O'Brien Rate\", ", quoted);
            Assert.DoesNotContain("'O'Brien Rate'", quoted);
        }

        [Fact]
        public void DropDownClickCommands_CrossToTheMappedPredicate_ShareTheNoPauseMapping_AndRefuseBlankValues()
        {
            AuthoredLine full = CrossesMapped("HDropDownClickOnValue", "ReGULar HOurs");
            Assert.Equal(CommandIntent.ActivateTarget, full.Intent);
            Assert.Equal(CompanyTargetMapping.BuildDropDownValueTarget("ReGULar HOurs", partial: false), full.Target);
            Assert.Equal("", full.ProtectedValue);
            Assert.Equal(new[] { "HDropDownClickOnValue", "ReGULar HOurs" }, full.OriginalFields.ToArray());

            AuthoredLine noPause = CrossesMapped("HDropDownClickOnValueNoBuiltInPause", "ReGULar HOurs");
            Assert.Equal(CommandIntent.ActivateTarget, noPause.Intent);
            //◆ Shares the exact same mapping as the plain full-value command for the same raw value.
            Assert.Equal(full.Target, noPause.Target);

            AuthoredLine partial = CrossesMapped("HDropDownClickOnPartialValue", "overtime-9");
            Assert.Equal(CommandIntent.ActivateTarget, partial.Intent);
            Assert.Equal(CompanyTargetMapping.BuildDropDownValueTarget("overtime-9", partial: true), partial.Target);
            Assert.NotEqual(full.Target, partial.Target);

            //◆ NBSP (U+00A0) is real text, not XML whitespace: it crosses rather than being refused as blank.
            AuthoredLine nbsp = CrossesMapped("HDropDownClickOnValue", " ");
            Assert.Equal(CompanyTargetMapping.BuildDropDownValueTarget(" ", partial: false), nbsp.Target);

            foreach (string command in new[]
                { "HDropDownClickOnValue", "HDropDownClickOnPartialValue", "HDropDownClickOnValueNoBuiltInPause" })
            {
                Refused(command);
                Refused(command, "");
                Refused(command, " ");
                Refused(command, "\t\r\n");
                Refused(command, "value", "extra");
                Refused(command.ToLowerInvariant(), "value");
            }
        }

        [Fact]
        public void DropDownPresenceAliases_CrossAsANonzeroCountOverTheSameMappedPredicate_AndRefuseBlankValues()
        {
            AuthoredLine full = CrossesMapped("HDropDownElementIsDisplayingByValue", "ReGULar HOurs");
            Assert.Equal(CommandIntent.VerifyProperty, full.Intent);
            Assert.Equal(BrowserReadKind.SelectorMatchCount, full.ReadSelection.Kind);
            Assert.Equal(MatchRule.OrdinalEquals, full.Match);
            Assert.True(full.Negated);
            Assert.False(full.SingleObservationRequested);
            Assert.Equal(new[] { "0" }, full.ExpectedValues.ToArray());
            Assert.Equal(new[] { "HDropDownElementIsDisplayingByValue", "ReGULar HOurs" }, full.OriginalFields.ToArray());
            //◆ Exact same predicate the click command maps, never a second locator for the same value.
            Assert.Equal(CrossesMapped("HDropDownClickOnValue", "ReGULar HOurs").Target, full.Target);

            AuthoredLine partial = CrossesMapped("HDropDownElementIsDisplayingByPartialValue", "overtime-9");
            Assert.Equal(CommandIntent.VerifyProperty, partial.Intent);
            Assert.True(partial.Negated);
            Assert.Equal(CrossesMapped("HDropDownClickOnPartialValue", "overtime-9").Target, partial.Target);
            Assert.NotEqual(full.Target, partial.Target);

            foreach (string command in new[]
                { "HDropDownElementIsDisplayingByValue", "HDropDownElementIsDisplayingByPartialValue" })
            {
                Refused(command);
                Refused(command, "");
                Refused(command, " ");
                Refused(command, "value", "extra");
            }
        }

        [Fact]
        public void LoginCourse_RequiresExactlyFiveCellsAndANonEmptyWebAddress()
        {
            Refused("LoginWithWebAddressClientNameUserNamePassword", "", "acme", "ada", "secret");
            Refused("LoginWithWebAddressClientNameUserNamePassword", "https://login.example/", "acme", "ada");
            Refused("LoginWithWebAddressClientNameUserNamePassword", "https://login.example/", "acme", "ada", "secret", "extra");
            ScriptRowRequest row = Row("LoginWithWebAddressClientNameUserNamePassword", "https://login.example/", "acme", "ada", "secret");
            Assert.Null(FitSharpVocabulary.Refusal(row));
            Assert.True(CompanyRowVocabulary.IsLoginCourse(row));
            Assert.False(CompanyRowVocabulary.IsLoginCourse(Row("EstablishSession", "https://login.example/")));
        }

        [Fact]
        public void LoginCourse_ExpandsToTheFixedSubsteps_WithTheSameRawRowOnEveryLine_AndThe60sOnlyOnTheWait()
        {
            ScriptRowRequest row = Row("LoginWithWebAddressClientNameUserNamePassword", "https://login.example/", "acme", "ada", "s3cr3t");
            ImmutableArray<LoginCourseStep> steps = CompanyRowVocabulary.TranslateLoginCourse(row);
            Assert.Equal(8, steps.Length);
            string[] rawCells = { "LoginWithWebAddressClientNameUserNamePassword", "https://login.example/", "acme", "ada", "s3cr3t" };
            foreach (LoginCourseStep step in steps)
            {
                Assert.Equal("LoginWithWebAddressClientNameUserNamePassword", step.Line.Command);
                Assert.Equal(rawCells, step.Line.OriginalFields.ToArray());
                Assert.Equal(row.Row, step.Line.Row);
            }
            AuthoredLine establish = steps[0].Line;
            Assert.Equal(CommandIntent.EstablishSession, establish.Intent);
            Assert.Equal("https://login.example/", establish.Target);
            Assert.Null(establish.OperationTimeout);
            AuthoredLine client = steps[1].Line;
            Assert.Equal(CommandIntent.ReplaceText, client.Intent);
            Assert.Equal("#txtCompanyId", client.Target);
            Assert.Equal("acme", client.ProtectedValue);
            Assert.Equal(CommandIntent.ActivateTarget, steps[2].Line.Intent);
            Assert.Equal("#MainContent_loginUI_cmdLogin", steps[2].Line.Target);
            AuthoredLine user = steps[3].Line;
            Assert.Equal(CommandIntent.ReplaceText, user.Intent);
            Assert.Equal("#txtNewUserName", user.Target);
            Assert.Equal("ada", user.ProtectedValue);
            Assert.Equal(CommandIntent.ActivateTarget, steps[4].Line.Intent);
            AuthoredLine password = steps[5].Line;
            Assert.Equal(CommandIntent.ReplaceText, password.Intent);
            Assert.Equal("#txtNewUserPass", password.Target);
            //◆ Approved fake-data scope keeps this verbatim: no null slot.
            Assert.Equal("s3cr3t", password.ProtectedValue);
            Assert.Equal(CommandIntent.ActivateTarget, steps[6].Line.Intent);
            //◆ No SetOperationTimeout/ResetOperationTimeout step at all -- only the wait itself carries a
            //◆  timeout, and no other step in this course does.
            Assert.DoesNotContain(steps, step => step.Line.Intent == CommandIntent.SetOperationTimeout);
            Assert.DoesNotContain(steps, step => step.Line.Intent == CommandIntent.ResetOperationTimeout);
            for (int at = 0; at < steps.Length - 1; at++) Assert.Null(steps[at].Line.OperationTimeout);
            AuthoredLine wait = steps[7].Line;
            Assert.Equal(CommandIntent.WaitCondition, wait.Intent);
            Assert.Equal(WaitIntent.Verification, wait.WaitIntent);
            Assert.Equal(TimeSpan.FromSeconds(60), wait.OperationTimeout);
            Assert.Equal(BrowserReadKind.Visibility, wait.ReadSelection.Kind);
            //◆ The pinned Playwright CSS :visible union, chained to its own first match: a positive
            //◆  first-visible witness for this read only, never reused to hide a duplicate action target.
            Assert.Equal("css=[id*='Client_FeatureToolbar_0']:visible, #DAYFORCE_GLOBAL_HEADER:visible >> nth=0", wait.Target);
            Assert.Empty(wait.ExpectedValues);
        }

        [Fact]
        public void Close_CrossesAsTypedEndSession_PreservingItsOwnOneCellOriginalRow()
        {
            ScriptRowRequest row = Row("Close");
            Assert.Null(FitSharpVocabulary.Refusal(row));
            AuthoredLine close = FitSharpVocabulary.Translate(row);
            NoValues(close, CommandIntent.EndSession);
            Assert.Equal("Close", close.Command);
            Assert.Equal("", close.Target);
            Assert.Equal(new[] { "Close" }, close.OriginalFields.ToArray());
            Refused("Close", "extra");
            Refused("Close", "");
        }

        //◆ Independent expected value: the full composed target, re-typed from CommonLocators.cs' own
        //◆  Grid.row/Grid.column/Waits["LoadingCell"]/Grid.cellGetClickable literals (minus cellGetClickable's
        //◆  trailing [1]) rather than produced by calling the function under test. Root's final ruling: one
        //◆  supported table relation (self::table | table, positively unique), direct (not descendant)
        //◆  tbody/tr/td coordinates, and a whole-cell [not(.//table)] gate -- a cell carrying any nested
        //◆  table dispatches no click and offers no bare-cell fallback, rather than a per-candidate
        //◆  nearest-ancestor ownership count.
        [Fact]
        public void CompanyTargetMapping_BuildsTheGridCellClickTarget_AsTheUnionOfOneClickableOrTheBareCell()
        {
            const string notHidden = "not(ancestor-or-self::*[@hidden or (contains(@class, 'idden') and " +
                "(not(contains(@class, 'scrollbar-hidden')) or " +
                "contains(substring-before(@class, 'scrollbar-hidden'), 'idden') or " +
                "contains(substring-after(@class, 'scrollbar-hidden'), 'idden')))])";
            const string grid = "//*[(@testId='Page-Grid-Grid1' or @data-testid='Page-Grid-Grid1' or " +
                "@data-automation-id='Page-Grid-Grid1' or @id='Page-Grid-Grid1') and " + notHidden + "]";
            const string table = "(" + grid + "/self::table | " + grid + "/table)";
            const string cell = table +
                "/tbody/tr[not(contains(@class,'placeholder'))][2]" +
                "/td[not(contains(@class,'show-in-sm-cell'))][3]" +
                "[count(" + grid + ")=1]" +
                "[count(" + table + ")=1]" +
                "[not(" + grid + "//*[@*[contains(.,'loading-cell')]])]" +
                "[not(.//table)]";
            const string clickable = cell + "/descendant-or-self::*[@*[contains(.,'lickable') or " +
                "contains(.,'moreVert') or contains(.,'LinkButton') or contains(.,'input') or " +
                "contains(.,'checkbox-base-module__evrCheckbox')] or self::button or @type='button']";
            const string expected = "(" + clickable + "[count(" + clickable + ")=1]) | (" +
                cell + "[count(" + clickable + ")=0])";
            Assert.Equal(expected, CompanyTargetMapping.BuildGridCellClickTarget("Page", "Grid1", "2", "3"));
            //◆ No trailing [1] anywhere: a genuine tie must be able to resolve to zero, never a guessed first.
            Assert.DoesNotContain("'][1]", CompanyTargetMapping.BuildGridCellClickTarget("Page", "Grid1", "2", "3"));
        }

        [Fact]
        public void GridClickByCoordCommand_CrossesToTheMappedTarget_AndRefusesNonPositiveOrMalformedIndices()
        {
            AuthoredLine click = CrossesMapped("HWidgetGridClickCellByRowNumberColumnNumber", "Page", "Grid1", "2", "3");
            Assert.Equal(CommandIntent.ActivateTarget, click.Intent);
            Assert.Equal(CompanyTargetMapping.BuildGridCellClickTarget("Page", "Grid1", "2", "3"), click.Target);
            Assert.Equal("", click.ProtectedValue);
            Assert.Equal(new[] { "HWidgetGridClickCellByRowNumberColumnNumber", "Page", "Grid1", "2", "3" },
                click.OriginalFields.ToArray());

            const string command = "HWidgetGridClickCellByRowNumberColumnNumber";
            Refused(command, "", "Grid1", "2", "3");
            Refused(command, "Page", "", "2", "3");
            Refused(command, "Page", "Grid1", "0", "3");
            Refused(command, "Page", "Grid1", "2", "0");
            Refused(command, "Page", "Grid1", "-1", "3");
            Refused(command, "Page", "Grid1", "01", "3");
            Refused(command, "Page", "Grid1", "1.5", "3");
            Refused(command, "Page", "Grid1", "", "3");
            Refused(command, "Page", "Grid1", "2");
            Refused(command, "Page", "Grid1", "2", "3", "extra");
        }
    }

}
