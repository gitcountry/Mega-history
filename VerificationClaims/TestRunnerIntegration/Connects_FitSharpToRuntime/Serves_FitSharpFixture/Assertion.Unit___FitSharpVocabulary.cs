//◆ Scope: Checks Mega row translation and typed FitSharp answers.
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
            ScriptRowRequest row = Row(cells);
            Assert.Null(FitSharpVocabulary.Refusal(row));
            AuthoredLine line = FitSharpVocabulary.Translate(row);
            Assert.Equal(cells[1], line.Target);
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Compare EnterText and ReplaceText over identical fields.
            //◇   Because:    The intended discriminator is the distinct typed intent, not authored text or arity.
            AuthoredLine replaced = Crosses("ReplaceText", "#name", "Ada");
            Assert.Equal(CommandIntent.ReplaceText, replaced.Intent);
            Assert.Equal("Ada", replaced.ProtectedValue);
            Assert.Empty(replaced.ExpectedValues);
            Assert.Equal(BrowserReadKind.None, replaced.ReadSelection.Kind);
            Assert.Null(replaced.CollectionRowKey);
            Assert.Null(replaced.OperationTimeout);
            Assert.False(replaced.SingleObservationRequested);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give RequireVisibleWithin its own milliseconds cell.
        //◇   Because:    It keeps the existing verification visibility shape with a per-line timeout and absent
        //◇               expected values.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use three named reads and an independently chosen hostile attribute name.
        //◇   Because:    The aliases must avoid fallback. Fallback must preserve exact literal names and avoid
        //◇               consuming an expected value.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare Passed answers with empty and absent observed values, then vary status.
        //◇   Because:    Status alone governs the result, and the read's null and empty shapes stay distinct.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the five-cell closed property and rule mapping against four-cell text/value.
        //◇   Because:    Separate by arity. The five-cell form requests one observation with the chosen polarity, while
        //◇               the four-cell form keeps its original defaults.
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

            Assert.Equal("", Assert.Single(Crosses("VerifyProperty", "#f", "value", "Equals", "")
                .ExpectedValues));

            Refused("VerifyProperty", "#cell", "textContent", "equals", "x");
            Refused("VerifyProperty", "#cell", "textContent", "", "x");
            Refused("VerifyProperty", "#cell", "textContent", "=~/x/", "x");
            Refused("VerifyProperty", "#cell", "", "Equals", "x");
            Refused("VerifyProperty", "", "textContent", "Equals", "x");
            Refused("VerifyProperty", "#cell", "textContent", "Equals", "x", "extra");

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare literal and pattern controls across property, wait and collection forms.
        //◇   Because:    Pattern meaning is carried as flags without a new comparator. Collection REGEX(p) stays
        //◇               literal outside VerifyCollectionMatches. Empty patterns fail each pattern route.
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

            Assert.True(Crosses("VerifyCollectionMatches", "#grid", "Id", "row-3", "Name", "Ada")
                .ExpectedPatternFlags.IsDefault);

            Assert.Equal(new[] { "REGEX(a.c)" },
                Crosses("VerifyCollection", "#grid", "Id", "row-3", "Code", "REGEX(a.c)").ExpectedValues.ToArray());

            Refused("VerifyCollectionMatches", "#grid", "Id", "row-3", "Code", "REGEX()");
            Refused("VerifyCollectionMatches", "#grid", "row-3");
            Refused("VerifyCollectionMatches", "#grid", "Id", "row-3", "Name", "a", "orphan");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the two suffixed probe aliases and their bare attribute twins.
        //◇   Because:    Only the /v1 aliases select the five-cell probe with two distinct sides. The bare names still
        //◇               use attribute fallback, and the probe supplies no expected value, comparison or single-read
        //◇               request.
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
            Assert.Equal(new[] { "VerifyProperty", "xpath=//*[@id='t']", "selfOrChildValueOrTextFull/v1",
                "Submit", "Submit" }, full.OriginalFields);

            AuthoredLine partial = Crosses("VerifyProperty", "#t", "selfOrChildValueOrTextPartial/v1",
                " It's  A ", "b");
            Assert.Equal(BrowserReadKind.TextProbePartial, partial.ReadSelection.Kind);
            Assert.Equal(" It's  A ", partial.ReadSelection.ProbeValue);
            Assert.Equal("b", partial.ReadSelection.ProbeText);

            AuthoredLine named = Crosses("VerifyProperty", "#t", "selfOrChildValueOrTextFull", "Equals", "x");
            Assert.Equal(BrowserReadKind.Attribute, named.ReadSelection.Kind);
            Assert.Equal("selfOrChildValueOrTextFull", named.ReadSelection.AttributeName);
            Assert.Null(named.ReadSelection.ProbeValue);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Pair XML whitespace-only input with NBSP.
            //◇   Because:    Only XML whitespace normalizes away. The nonbreaking space remains a literal predicate
            //◇               side.
            foreach (string blank in new[] { "", " ", "\t", "\r\n", "  \t  " })
            {
                Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", blank, "b");
                Refused("VerifyProperty", "#t", "selfOrChildValueOrTextPartial/v1", "a", blank);
            }
            Assert.Equal(" ", Crosses("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", " ",
                " ").ReadSelection.ProbeValue);

            Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", "a");
            Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/v1", "a", "b", "c");
            Refused("VerifyProperty", "#t", "selfOrChildValueOrTextFull/V1", "a", "b");
            Refused("VerifyProperty", "#t", "selforchildvalueortextfull/v1", "a", "b");
            Refused("VerifyProperty", "", "selfOrChildValueOrTextFull/v1", "a", "b");
            Refused("ObserveValue", "#t", "selfOrChildValueOrTextFull/v1", "a", "b");
            Refused("WaitCondition", "#t", "Verification", "selfOrChildValueOrTextFull/v1", "a");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair the suffixed state alias and wait condition with the bare disabled attribute.
        //◇   Because:    Only the /v1 spellings select the live state, under equality polarity with an exact true or
        //◇               false. The bare name stays an attribute read, and ObserveValue never reads the state.
        [Fact]
        public void DisabledState_SelectsTheLiveStateFromItsSuffixedSpellings_UnderEqualityOnly_AndLeavesTheAttributeAlone()
        {
            AuthoredLine disabled = Crosses("VerifyProperty", "#submit", "disabledState/v1", "Equals", "true");
            Assert.Equal(CommandIntent.VerifyProperty, disabled.Intent);
            Assert.Equal("DisabledState", disabled.ReadSelection.Kind.ToString());
            Assert.Null(disabled.ReadSelection.AttributeName);
            Assert.Equal("disabledState/v1", disabled.ProtectedValue);
            Assert.Equal("true", Assert.Single(disabled.ExpectedValues));
            Assert.True(disabled.SingleObservationRequested);
            Assert.Equal(MatchRule.OrdinalEquals, disabled.Match);
            Assert.False(disabled.Negated);
            Assert.True(disabled.ExpectedPatternFlags.IsDefault);
            Assert.Null(disabled.CollectionRowKey);
            Assert.Null(disabled.OperationTimeout);

            AuthoredLine enabled = Crosses("VerifyProperty", "#submit", "disabledState/v1", "NotEquals", "false");
            Assert.Equal("DisabledState", enabled.ReadSelection.Kind.ToString());
            Assert.Equal(MatchRule.OrdinalEquals, enabled.Match);
            Assert.True(enabled.Negated);
            Assert.Equal("false", Assert.Single(enabled.ExpectedValues));

            AuthoredLine wait = Crosses("WaitCondition", "#submit", "Verification", "disabled_state_equals/v1", "false");
            Assert.Equal(CommandIntent.WaitCondition, wait.Intent);
            Assert.Equal(WaitIntent.Verification, wait.WaitIntent);
            Assert.Equal("DisabledState", wait.ReadSelection.Kind.ToString());
            Assert.Null(wait.ReadSelection.AttributeName);
            Assert.Equal("disabled_state_equals/v1", wait.ProtectedValue);
            Assert.Equal(new[] { "false" }, wait.ExpectedValues.ToArray());
            Assert.Null(wait.OperationTimeout);
            Assert.False(wait.Negated);
            Assert.True(wait.ExpectedPatternFlags.IsDefault);
            Assert.Equal(WaitIntent.Neutral,
                Crosses("WaitCondition", "#submit", "Neutral", "disabled_state_equals/v1", "true").WaitIntent);

            AuthoredLine attribute = Crosses("VerifyProperty", "#submit", "disabled", "Equals", "");
            Assert.Equal(BrowserReadKind.Attribute, attribute.ReadSelection.Kind);
            Assert.Equal("disabled", attribute.ReadSelection.AttributeName);
            Assert.Equal(BrowserReadKind.Attribute,
                Crosses("VerifyProperty", "#submit", "disabledState/V1", "Equals", "true").ReadSelection.Kind);
            Assert.Equal(BrowserReadKind.Attribute, Crosses("ObserveValue", "#submit", "disabled").ReadSelection.Kind);

            foreach (string rule in new[] { "Contains", "NotContains", "StartsWith", "EqualsIgnoreCase", "Matches",
                "NotMatches", "equals" })
                Refused("VerifyProperty", "#submit", "disabledState/v1", rule, "true");
            foreach (string state in new[] { "TRUE", "True", "FALSE", "1", "0", "", " true", "true ", "disabled" })
            {
                Refused("VerifyProperty", "#submit", "disabledState/v1", "Equals", state);
                Refused("WaitCondition", "#submit", "Verification", "disabled_state_equals/v1", state);
            }
            Refused("VerifyProperty", "#submit", "disabledState/v1", "true");
            Refused("VerifyProperty", "#submit", "disabledState/v1", "Equals", "true", "extra");
            Refused("VerifyProperty", "", "disabledState/v1", "Equals", "true");
            Refused("ObserveValue", "#submit", "disabledState/v1");
            Refused("WaitCondition", "#submit", "Verification", "disabled_state_equals/v1");
            Refused("WaitCondition", "#submit", "Verification", "disabled_state_equals/v1", "true", "extra");
            Refused("WaitCondition", "#submit", "Verification", "disabled_state_equals/V1", "true");
            Refused("WaitCondition", "", "Verification", "disabled_state_equals/v1", "true");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the keyed command a quoted selector and a pattern-shaped expectation.
        //◇   Because:    Its key cell is the author's selector text with no row key, and only VerifyCollectionMatches
        //◇               decodes REGEX(p), so both must cross unchanged.
        [Fact]
        public void KeyElementCollection_CarriesTheSelectorInsteadOfARowKey_AndRefusesTheWholeCellCommandsTwins()
        {
            AuthoredLine keyed = Crosses("VerifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada Lovelace\"",
                "Result", "Approved", "Hours", "REGEX(4.)");
            Assert.Equal(CommandIntent.VerifyCollection, keyed.Intent);
            Assert.Equal(WaitIntent.NotAWait, keyed.WaitIntent);
            Assert.Equal("text=\"Ada Lovelace\"", keyed.ProtectedValue);
            Assert.Null(keyed.CollectionRowKey);
            Assert.Equal(new[] { "Approved", "REGEX(4.)" }, keyed.ExpectedValues.ToArray());
            Assert.True(keyed.ExpectedPatternFlags.IsDefault);
            Assert.Equal(MatchRule.OrdinalEquals, keyed.Match);
            Assert.False(keyed.Negated);
            Assert.False(keyed.SingleObservationRequested);
            Assert.Null(keyed.OperationTimeout);
            Assert.Equal(BrowserReadKind.TableRow, keyed.ReadSelection.Kind);
            Assert.Equal("Employee", keyed.ReadSelection.KeyColumn);
            Assert.Null(keyed.ReadSelection.RowKey);
            Assert.Equal(new[] { "Result", "Hours" }, keyed.ReadSelection.Columns.ToArray());
            Assert.Null(keyed.ReadSelection.AttributeName);
            Assert.Equal("text=\"Ada Lovelace\"", keyed.ReadSelection.KeyElement);
            Assert.Null(Crosses("VerifyCollection", "#pay", "Employee", "text=\"Ada Lovelace\"", "Result", "Approved")
                .ReadSelection.KeyElement);
            Assert.Null(Crosses("VerifyCollectionMatches", "#pay", "Employee", "Ada", "Result", "REGEX(A.)")
                .ReadSelection.KeyElement);

            Refused("VerifyCollectionByKeyElement", "#pay", "Employee", "", "Result", "Approved");
            Refused("VerifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada\"");
            Refused("VerifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada\"", "Result");
            Refused("VerifyCollectionByKeyElement", "", "Employee", "text=\"Ada\"", "Result", "Approved");
            Refused("VerifyCollectionByKeyElement", "#pay", "", "text=\"Ada\"", "Result", "Approved");
            Refused("VerifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada\"", "", "Approved");
            Refused("VerifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada\"", "Result", "a", "orphan");
            Refused("VerifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada\"", "Result", "a", "Result", "b");
            Refused("verifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada\"", "Result", "Approved");
            Assert.Equal("VerifyCollectionByKeyElement needs KeyColumn, KeyElement and Column/Expected pairs",
                FitSharpVocabulary.Refusal(Row("VerifyCollectionByKeyElement", "#pay", "Employee", "text=\"Ada\"")));
            Assert.Equal("missing KeyElement field", FitSharpVocabulary.Refusal(
                Row("VerifyCollectionByKeyElement", "#pay", "Employee", "", "Result", "Approved")));
            Assert.Equal("VerifyCollection needs KeyColumn, RowKey and Column/Expected pairs",
                FitSharpVocabulary.Refusal(Row("VerifyCollection", "#pay", "Employee", "Ada")));
            Assert.Equal("VerifyCollectionMatches needs KeyColumn, RowKey and Column/Expected pairs",
                FitSharpVocabulary.Refusal(Row("VerifyCollectionMatches", "#pay", "Employee", "Ada", "Result")));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair the suffixed count alias and wait condition with the bare child count and a case twin.
        //◇   Because:    Only the /v1 spellings select the selector match count, under equality polarity with a
        //◇               canonical decimal count. Any other spelling stays an attribute read or is refused.
        [Fact]
        public void MatchCount_SelectsTheSelectorMatchCountFromItsSuffixedSpellings_AndRefusesPatternsAndNoncanonicalCounts()
        {
            AuthoredLine none = Crosses("VerifyProperty", "#rows tr", "matchCount/v1", "Equals", "0");
            Assert.Equal(CommandIntent.VerifyProperty, none.Intent);
            Assert.Equal(BrowserReadKind.SelectorMatchCount, none.ReadSelection.Kind);
            Assert.Null(none.ReadSelection.AttributeName);
            Assert.Equal("matchCount/v1", none.ProtectedValue);
            Assert.Equal("0", Assert.Single(none.ExpectedValues));
            Assert.True(none.SingleObservationRequested);
            Assert.Equal(MatchRule.OrdinalEquals, none.Match);
            Assert.False(none.Negated);
            Assert.True(none.ExpectedPatternFlags.IsDefault);

            AuthoredLine other = Crosses("VerifyProperty", "#rows tr", "matchCount/v1", "NotEquals", "2147483647");
            Assert.Equal(BrowserReadKind.SelectorMatchCount, other.ReadSelection.Kind);
            Assert.Equal(MatchRule.OrdinalEquals, other.Match);
            Assert.True(other.Negated);

            AuthoredLine wait = Crosses("WaitCondition", "#rows tr", "Verification", "match_count_equals/v1", "2");
            Assert.Equal(CommandIntent.WaitCondition, wait.Intent);
            Assert.Equal(WaitIntent.Verification, wait.WaitIntent);
            Assert.Equal(BrowserReadKind.SelectorMatchCount, wait.ReadSelection.Kind);
            Assert.Equal("match_count_equals/v1", wait.ProtectedValue);
            Assert.Equal(new[] { "2" }, wait.ExpectedValues.ToArray());
            Assert.Null(wait.OperationTimeout);
            Assert.False(wait.Negated);
            Assert.True(wait.ExpectedPatternFlags.IsDefault);
            Assert.Equal(WaitIntent.Neutral,
                Crosses("WaitCondition", "#rows tr", "Neutral", "match_count_equals/v1", "0").WaitIntent);

            Assert.Equal(BrowserReadKind.ChildElementCount,
                Crosses("VerifyProperty", "#rows", "childElementCount", "Equals", "2").ReadSelection.Kind);
            Assert.Equal(BrowserReadKind.Attribute,
                Crosses("VerifyProperty", "#rows", "matchCount/V1", "Equals", "2").ReadSelection.Kind);

            foreach (string rule in new[] { "Contains", "NotContains", "StartsWith", "EqualsIgnoreCase", "Matches",
                "NotMatches", "equals" })
                Refused("VerifyProperty", "#rows tr", "matchCount/v1", rule, "2");
            foreach (string count in new[] { "", " 2", "2 ", "02", "00", "+2", "-2", "2.0", "two", "2147483648" })
            {
                Refused("VerifyProperty", "#rows tr", "matchCount/v1", "Equals", count);
                Refused("WaitCondition", "#rows tr", "Verification", "match_count_equals/v1", count);
            }
            Refused("VerifyProperty", "#rows tr", "matchCount/v1", "2");
            Refused("VerifyProperty", "#rows tr", "matchCount/v1", "Equals", "2", "extra");
            Refused("VerifyProperty", "", "matchCount/v1", "Equals", "2");
            Refused("ObserveValue", "#rows tr", "matchCount/v1");
            Refused("WaitCondition", "#rows tr", "Verification", "match_count_equals/v1");
            Refused("WaitCondition", "#rows tr", "Verification", "match_count_equals/v1", "2", "extra");
            Refused("WaitCondition", "#rows tr", "Verification", "match_count_equals/V1", "2");
            Refused("WaitCondition", "", "Verification", "match_count_equals/v1", "2");
        }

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

    }

}
