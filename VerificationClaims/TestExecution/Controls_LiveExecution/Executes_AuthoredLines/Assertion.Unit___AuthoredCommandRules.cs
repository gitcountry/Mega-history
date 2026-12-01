//◆ Scope: Checks prepared authored meaning, timeout and classification before admission.
using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class AuthoredCommandRulesTest
    {
        private static AuthoredLine Line(
            CommandIntent intent,
            WaitIntent wait = WaitIntent.NotAWait,
            TimeSpan? operationTimeout = null,
            string target = "target-1",
            string protectedValue = "",
            ImmutableArray<string>? expectedValues = null,
            string authoredId = "1",
            int row = 1,
            string command = "Command",
            string group = "group-1",
            string page = "page-1",
            ImmutableArray<string>? originalFields = null,
            string collectionRowKey = null,
            BrowserReadSelection readSelection = null,
            bool singleObservationRequested = false,
            MatchRule match = MatchRule.OrdinalEquals,
            bool negated = false,
            ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>),
            ExpectedRequest expectedRequest = null)
        {
            return new AuthoredLine(authoredId, row, command, intent, wait, operationTimeout, target,
                protectedValue, expectedValues ?? ImmutableArray<string>.Empty, group, page,
                originalFields ?? ImmutableArray<string>.Empty, collectionRowKey,
                readSelection ?? BrowserReadSelection.None, singleObservationRequested, match, negated,
                expectedPatternFlags, expectedRequest);
        }

        //◆ BoundInference:
        //◆   From:       Empty, all-literal and overlong pattern vectors.
        //◆   Warrants:   Preparation refuses each and preserves the exact frozen input, including the well-framed
        //◆               all-literal vector.
        //◆   LeavesOpen: Provider dispatch and durable readback. RecordCourse tests readback separately.
        [Fact]
        public void Prepare_RefusesAnyPatternVectorThatIsNotOneMarkedEntryPerExpectedValue_AndStillFreezesIt()
        {
            ImmutableArray<string> one = ImmutableArray.Create("^OT-[0-9]+$");
            AuthoredLine good = Line(CommandIntent.VerifyProperty, expectedValues: one,
                singleObservationRequested: true, expectedPatternFlags: ImmutableArray.Create(true));
            CommandPreparation admitted = AuthoredCommandRules.Prepare(good, "s",
                TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(RefusalExplanation.None, admitted.Refusal);
            Assert.Equal(new[] { true }, admitted.Meaning.ExpectedPatternFlags);

            Assert.Equal(RefusalExplanation.None, AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty, expectedValues: one, singleObservationRequested: true),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false).Refusal);

            foreach (ImmutableArray<bool> unusable in new[]
            {
                ImmutableArray<bool>.Empty,
                ImmutableArray.Create(false),
                ImmutableArray.Create(true, true)
            })
            {
                CommandPreparation refused = AuthoredCommandRules.Prepare(
                    Line(CommandIntent.VerifyProperty, expectedValues: one, singleObservationRequested: true,
                        expectedPatternFlags: unusable),
                    "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
                Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
                Assert.False(refused.Meaning.ExpectedPatternFlags.IsDefault);
                Assert.Equal(unusable.ToArray(), refused.Meaning.ExpectedPatternFlags);
            }
        }

        [Fact]
        public void Prepare_OnlyAdmitsTheExactCurrentFocusKeyAndMatchingAccessibleIntent()
        {
            AuthoredLine CorrectPress(string key, string target = null, params string[] extra)
            {
                return Line(CommandIntent.PressKey, command: "Press", target: target, protectedValue: key,
                    originalFields: ImmutableArray.Create("Press", key).AddRange(extra));
            }

            CommandPreparation Prepare(AuthoredLine line) =>
                AuthoredCommandRules.Prepare(line, "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);

            CommandPreparation valid = Prepare(CorrectPress("Tab"));
            Assert.Equal(RefusalExplanation.None, valid.Refusal);
            Assert.Equal(EffectiveClassification.Blocking, valid.Classification);
            Assert.NotEqual(valid.Meaning.ProtectedInputDigest, Prepare(CorrectPress("Enter")).Meaning.ProtectedInputDigest);
            Assert.Equal(RefusalExplanation.Invalid, Prepare(CorrectPress("Tab", "#target")).Refusal);
            Assert.Equal(RefusalExplanation.Invalid, Prepare(CorrectPress("tab")).Refusal);
            Assert.Equal(RefusalExplanation.Invalid, Prepare(CorrectPress("Tab", null, "unconsumed")).Refusal);
            Assert.Equal(RefusalExplanation.Invalid, Prepare(Line(CommandIntent.ActivateTarget, command: "Type",
                target: "Employee", protectedValue: "Ada",
                originalFields: ImmutableArray.Create("Type", "Employee", "Ada"))).Refusal);
        }

        private static ProtectedCommandMeaning Meaning(
            string authoredId = "A1", int row = 1, CommandIntent intent = CommandIntent.VerifyCollection,
            string originalCommand = "VerifyCollection", string originalTarget = "#table", string group = "G1",
            string sessionId = "S1", string protectedInputDigest = "digest-1",
            WaitIntent waitIntent = WaitIntent.NotAWait, string page = "P1",
            ImmutableArray<string>? originalFields = null, string collectionRowKey = "Row1",
            TimeSpan? effectiveTimeout = null, string timeoutSource = "Src1",
            BrowserReadSelection readSelection = null, bool singleObservation = false,
            MatchRule match = MatchRule.OrdinalEquals, bool negated = false, ExpectedRequest expectedRequest = null)
        {
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group,
                sessionId, protectedInputDigest, waitIntent, page,
                originalFields ?? ImmutableArray.Create("F1", "F2"), collectionRowKey,
                effectiveTimeout ?? TimeSpan.FromSeconds(10), timeoutSource,
                readSelection ?? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "Row1",
                    ImmutableArray.Create("C1", "C2")), singleObservation, match, negated,
                expectedRequest: expectedRequest);
        }

        //◆ BoundInference:
        //◆   From:       Typed intent and explicitly supplied current session.
        //◆   Warrants:   Prepared meaning uses those inputs while preserving authored spelling and fields.
        [Fact]
        public void Prepare_PreservesVerbatimFieldsAndActualCurrentSession()
        {
            ImmutableArray<string> originalFields = ImmutableArray.Create("EnterText", "#field", "hunter2");
            AuthoredLine line = Line(CommandIntent.EnterText, authoredId: "7", row: 7, command: "EnterText",
                target: "#field", protectedValue: "hunter2", group: "GroupA", page: "PageA",
                originalFields: originalFields, collectionRowKey: null);

            CommandPreparation prepared = AuthoredCommandRules.Prepare(line, "session-42",
                TimeSpan.FromSeconds(10), "ambient-src", currentPoint: false);

            Assert.Equal("7", prepared.Meaning.AuthoredId);
            Assert.Equal(7, prepared.Meaning.Row);
            Assert.Equal(CommandIntent.EnterText, prepared.Meaning.Intent);
            Assert.Equal("EnterText", prepared.Meaning.OriginalCommand);
            Assert.Equal("#field", prepared.Meaning.OriginalTarget);
            Assert.Equal("GroupA", prepared.Meaning.Group);
            Assert.Equal("session-42", prepared.Meaning.SessionId);
            Assert.Equal("PageA", prepared.Meaning.Page);
            Assert.True(originalFields.SequenceEqual(prepared.Meaning.OriginalFields));
            Assert.Null(prepared.Meaning.CollectionRowKey);
            Assert.Equal(WaitIntent.NotAWait, prepared.Meaning.WaitIntent);
            Assert.Equal(TimeSpan.FromSeconds(10), prepared.Meaning.EffectiveTimeout);
            Assert.Equal("ambient-src", prepared.Meaning.TimeoutSource);
            Assert.Equal(RefusalExplanation.None, prepared.Refusal);
            Assert.Equal(EffectiveClassification.Blocking, prepared.Classification);
        }

        //◆ BoundInference:
        //◆   From:       Typed intent, wait, read selection and collection partitions.
        //◆   Warrants:   The preparation rules admit and classify the declared combinations.
        [Fact]
        public void Prepare_ValidatesTypedIntentWaitAndReadSelectionPartitions()
        {
            CommandPreparation neutralWait = AuthoredCommandRules.Prepare(
                Line(CommandIntent.WaitCondition, wait: WaitIntent.Neutral,
                    readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                        ImmutableArray<string>.Empty)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(WaitIntent.Neutral, neutralWait.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.Visibility, neutralWait.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.Neutral, neutralWait.Classification);

            CommandPreparation verificationWait = AuthoredCommandRules.Prepare(
                Line(CommandIntent.WaitCondition, wait: WaitIntent.Verification,
                    expectedValues: ImmutableArray.Create("Expected1"),
                    readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(WaitIntent.Verification, verificationWait.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.TextContent, verificationWait.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verificationWait.Classification);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Exercise both wait intents over the same counted shape.
            //◇   Because:    Changing shape must not silently reclassify neutral and verification waits.
            foreach (WaitIntent intent in new[] { WaitIntent.Neutral, WaitIntent.Verification })
            {
                CommandPreparation countedWait = AuthoredCommandRules.Prepare(
                    Line(CommandIntent.WaitCondition, wait: intent,
                        expectedValues: ImmutableArray.Create("0"),
                        readSelection: new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                            ImmutableArray<string>.Empty)),
                    "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
                Assert.Equal(intent, countedWait.Meaning.WaitIntent);
                Assert.Equal(BrowserReadKind.SelectorMatchCount, countedWait.Meaning.ReadSelection.Kind);
                Assert.Equal(intent == WaitIntent.Neutral
                    ? EffectiveClassification.Neutral : EffectiveClassification.ContinuationPermitted,
                    countedWait.Classification);
                Assert.Equal(RefusalExplanation.None, countedWait.Refusal);
                //◆ Invariant:    A counted wait keeps polling even with the ambient verification point.
                Assert.False(countedWait.Meaning.SingleObservation);
                Assert.False(AuthoredCommandRules.Prepare(
                    Line(CommandIntent.WaitCondition, wait: intent,
                        expectedValues: ImmutableArray.Create("0"),
                        readSelection: new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                            ImmutableArray<string>.Empty)),
                    "s", TimeSpan.FromSeconds(10), "src", currentPoint: true).Meaning.SingleObservation);
            }

            CommandPreparation verifyText = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty, expectedValues: ImmutableArray.Create("ExpectedA", "ExpectedB"),
                    readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(WaitIntent.NotAWait, verifyText.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.TextContent, verifyText.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verifyText.Classification);

            CommandPreparation verifyValue = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty,
                    readSelection: new BrowserReadSelection(BrowserReadKind.ControlValue, null, null,
                        ImmutableArray<string>.Empty)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(BrowserReadKind.ControlValue, verifyValue.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verifyValue.Classification);

            ImmutableArray<string> columnsInAuthoredOrder = ImmutableArray.Create("Col1", "Col2");
            CommandPreparation verifyCollection = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyCollection, expectedValues: ImmutableArray.Create("E1", "E2"),
                    collectionRowKey: "42",
                    readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "42",
                        columnsInAuthoredOrder)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(BrowserReadKind.TableRow, verifyCollection.Meaning.ReadSelection.Kind);
            Assert.Equal("Id", verifyCollection.Meaning.ReadSelection.KeyColumn);
            Assert.Equal("42", verifyCollection.Meaning.ReadSelection.RowKey);
            Assert.True(columnsInAuthoredOrder.SequenceEqual(verifyCollection.Meaning.ReadSelection.Columns));
            Assert.Equal("42", verifyCollection.Meaning.CollectionRowKey);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verifyCollection.Classification);

            CommandPreparation enterText = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EnterText, target: "#field", protectedValue: "typed"),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(WaitIntent.NotAWait, enterText.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.None, enterText.Meaning.ReadSelection.Kind);
            Assert.False(enterText.Meaning.ReadSelection.Columns.IsDefault);
            Assert.Empty(enterText.Meaning.ReadSelection.Columns);
            Assert.False(enterText.Meaning.OriginalFields.IsDefault);
            Assert.Equal(EffectiveClassification.Blocking, enterText.Classification);

            CommandPreparation replaceText = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ReplaceText, target: "#field", protectedValue: "typed"),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(EffectiveClassification.Blocking, replaceText.Classification);
            Assert.Equal(CommandIntent.ReplaceText, replaceText.Meaning.Intent);
            Assert.Equal(BrowserReadKind.None, replaceText.Meaning.ReadSelection.Kind);
            Assert.False(replaceText.Meaning.SingleObservation);
            Assert.False(AuthoredCommandRules.Prepare(
                Line(CommandIntent.ReplaceText, target: "#field", protectedValue: "typed"),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: true).Meaning.SingleObservation);
        }

        //◆ BoundInference:
        //◆   From:       Independent expected digest literals.
        //◆   Warrants:   Canonical consumed input order for ordinary values and empty session payload.
        [Fact]
        public void Prepare_DigestsOnlyConsumedValuesInCanonicalOrder()
        {
            //◇ CiteReliedOnFact:
            //◇   Source:     ValueDigest.Of's documented canonical byte encoding.
            //◇   Fact:       The expected literals were calculated outside the production code.
            const string ConsumedValuesDigest = "a6570934b8102ebfeab8f9f9067ebedcb01bf6cb9d8c8909740f229bf1c3c9e7";
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Keep the one-element empty string and zero-element sequence controls.
            //◇   Because:    Their leading counts differ, so an unused value cannot pass as the canonical session
            //◇               digest.
            const string EmptyPayloadDigest = "c1a55026080627649a9e5f2226e3ce91f2c1b7959d429a312a0c96339108b6c9";
            const string EmptySequenceDigest = "df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119";

            CommandPreparation consumed = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty, protectedValue: "pw-Alpha1",
                    expectedValues: ImmutableArray.Create("cellX", "cellY")),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(ConsumedValuesDigest, consumed.Meaning.ProtectedInputDigest);

            //◆ Invariant:    Omitted profiles and EndSession consume no value. A named profile is one consumed value.
            foreach (CommandIntent sessionIntent in new[] { CommandIntent.EstablishSession, CommandIntent.EndSession })
            {
                CommandPreparation sessionLine = AuthoredCommandRules.Prepare(
                    Line(sessionIntent, protectedValue: ""), "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
                Assert.Equal(EmptySequenceDigest, sessionLine.Meaning.ProtectedInputDigest);

            }
            Assert.Equal(EmptySequenceDigest, AuthoredCommandRules.Prepare(
                Line(CommandIntent.EndSession, protectedValue: "unused"), "s", TimeSpan.FromSeconds(10),
                "src", currentPoint: false).Meaning.ProtectedInputDigest);
            Assert.Equal(EmptySequenceDigest, AuthoredCommandRules.Prepare(
                Line(CommandIntent.EstablishSession, protectedValue: null), "s", TimeSpan.FromSeconds(10),
                "src", currentPoint: false).Meaning.ProtectedInputDigest);
            //◇ CiteReliedOnFact:
            //◇   Source:     Independent SHA-256 of count 1, present string, six UTF-16LE characters sample.
            //◇   Fact:       010000000106000000730061006d0070006c006500 hashes to the literal below.
            Assert.Equal("4d3d962ea9604d93c4f2f75175b27576320d39d483e3b429f1894e7feb884b0b",
                AuthoredCommandRules.Prepare(Line(CommandIntent.EstablishSession, protectedValue: "sample"),
                    "s", TimeSpan.FromSeconds(10), "src", currentPoint: false).Meaning.ProtectedInputDigest);

            //◆ Invariant:    Numeric timeout is outside the digest. A non-session empty ProtectedValue remains one
            //◆               element.
            CommandPreparation timeoutLine = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromSeconds(5),
                    protectedValue: ""),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(EmptyPayloadDigest, timeoutLine.Meaning.ProtectedInputDigest);
        }

        [Fact]
        public void Prepare_EnforcesTimeoutBoundsAndResetUsingFrozenDefaults()
        {
            CommandPreparation atMinimum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromMilliseconds(100)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(TimeSpan.FromMilliseconds(100), atMinimum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.None, atMinimum.Refusal);

            CommandPreparation atMaximum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromSeconds(90)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(TimeSpan.FromSeconds(90), atMaximum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.None, atMaximum.Refusal);

            CommandPreparation belowMinimum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromMilliseconds(99)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(TimeSpan.FromMilliseconds(99), belowMinimum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.Invalid, belowMinimum.Refusal);

            CommandPreparation aboveMaximum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromMilliseconds(90001)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(TimeSpan.FromMilliseconds(90001), aboveMaximum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.Invalid, aboveMaximum.Refusal);

            CommandPreparation reset = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ResetOperationTimeout),
                "s", TimeSpan.FromSeconds(5), "src", currentPoint: false);
            Assert.Equal(TimeSpan.FromSeconds(10), reset.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.None, reset.Refusal);
        }

        //◆ BoundInference:
        //◆   From:       A stated verification timeout compared with a distinct ambient value.
        //◆   Warrants:   The accepted line's budget and source are local, with the same inclusive bounds. A refused
        //◆               value stays frozen. Neutral visibility and unrelated intents keep ambient meaning.
        [Fact]
        public void Prepare_FreezesTheVerificationWaitTimeout_AndKeepsAmbientForUnrelatedLines()
        {
            AuthoredLine waiting = Line(CommandIntent.WaitCondition, WaitIntent.Verification,
                TimeSpan.FromSeconds(60), authoredId: "22", command: "WaitCondition", target: "#toolbar",
                protectedValue: "visible/v1",
                readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                    ImmutableArray<string>.Empty));
            CommandPreparation stated = AuthoredCommandRules.Prepare(waiting, "s", TimeSpan.FromSeconds(5),
                "ambient-src", currentPoint: false);
            Assert.Equal(TimeSpan.FromSeconds(60), stated.Meaning.EffectiveTimeout);
            Assert.Equal("22", stated.Meaning.TimeoutSource);
            Assert.Equal(RefusalExplanation.None, stated.Refusal);
            Assert.Equal(CommandIntent.WaitCondition, stated.Meaning.Intent);
            Assert.Equal(WaitIntent.Verification, stated.Meaning.WaitIntent);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, stated.Classification);

            foreach (TimeSpan accepted in new[] { TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(90) })
            {
                CommandPreparation edge = AuthoredCommandRules.Prepare(With(waiting, accepted), "s",
                    TimeSpan.FromSeconds(5), "ambient-src", currentPoint: false);
                Assert.Equal(accepted, edge.Meaning.EffectiveTimeout);
                Assert.Equal(RefusalExplanation.None, edge.Refusal);
            }
            foreach (TimeSpan rejected in new[] { TimeSpan.FromMilliseconds(99), TimeSpan.FromSeconds(91),
                TimeSpan.Zero })
            {
                CommandPreparation outside = AuthoredCommandRules.Prepare(With(waiting, rejected), "s",
                    TimeSpan.FromSeconds(5), "ambient-src", currentPoint: false);
                Assert.Equal(rejected, outside.Meaning.EffectiveTimeout);
                Assert.Equal("22", outside.Meaning.TimeoutSource);
                Assert.Equal(RefusalExplanation.Invalid, outside.Refusal);
            }

            CommandPreparation silent = AuthoredCommandRules.Prepare(With(waiting, null), "s",
                TimeSpan.FromSeconds(5), "ambient-src", currentPoint: false);
            Assert.Equal(TimeSpan.FromSeconds(5), silent.Meaning.EffectiveTimeout);
            Assert.Equal("ambient-src", silent.Meaning.TimeoutSource);
            Assert.Equal(RefusalExplanation.None, silent.Refusal);

            foreach (AuthoredLine ambient in new[]
            {
                Line(CommandIntent.WaitCondition, WaitIntent.Neutral, TimeSpan.FromSeconds(60),
                    authoredId: "23", target: "#toolbar", protectedValue: "visible/v1",
                    readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                        ImmutableArray<string>.Empty)),
                Line(CommandIntent.EnterText, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "25"),
                Line(CommandIntent.Navigate, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "27"),
                Line(CommandIntent.ObserveValue, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "28",
                    protectedValue: "text",
                    readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty)),
                //◆ Invariant:    An out-of-range value on an intent with no local override remains unused rather than
                //◆               refusing.
                Line(CommandIntent.ObserveValue, operationTimeout: TimeSpan.Zero, authoredId: "29")
            })
            {
                CommandPreparation kept = AuthoredCommandRules.Prepare(ambient, "s", TimeSpan.FromSeconds(5),
                    "ambient-src", currentPoint: false);
                Assert.Equal(TimeSpan.FromSeconds(5), kept.Meaning.EffectiveTimeout);
                Assert.Equal("ambient-src", kept.Meaning.TimeoutSource);
                Assert.Equal(RefusalExplanation.None, kept.Refusal);
            }

            //◆ Invariant:    A changed local timeout changes exact frozen request meaning.
            Assert.False(AuthoredCommandRules.SameRequest(stated.Meaning,
                AuthoredCommandRules.Prepare(With(waiting, TimeSpan.FromSeconds(30)), "s",
                    TimeSpan.FromSeconds(5), "ambient-src", currentPoint: false).Meaning));
        }

        [Fact]
        public void Prepare_UsesAValidLineTimeoutForEachLoginEffect_AndKeepsOtherShapesAmbient()
        {
            TimeSpan ambient = TimeSpan.FromSeconds(10);
            foreach (CommandIntent intent in new[]
            {
                CommandIntent.EstablishSession, CommandIntent.ReplaceText, CommandIntent.ActivateTarget
            })
            {
                foreach (int milliseconds in new[] { 99, 100, 30000, 90000, 90001 })
                {
                    TimeSpan stated = TimeSpan.FromMilliseconds(milliseconds);
                    AuthoredLine line = Line(intent, operationTimeout: stated, authoredId: "login");
                    bool outsideRange = milliseconds < 100 || milliseconds > 90000;
                    CommandPreparation prepared = AuthoredCommandRules.Prepare(line, "s", ambient, "ambient", false);
                    Assert.Equal(stated, prepared.Meaning.EffectiveTimeout);
                    Assert.Equal("login", prepared.Meaning.TimeoutSource);
                    Assert.Equal(outsideRange, AuthoredCommandRules.TimeoutOverrideRefused(line));
                    Assert.Equal(outsideRange ? RefusalExplanation.Invalid : RefusalExplanation.None,
                        prepared.Refusal);
                }

                foreach (AuthoredLine line in new[]
                {
                    Line(intent),
                    Line(intent, wait: WaitIntent.Verification, operationTimeout: TimeSpan.FromSeconds(30))
                })
                {
                    CommandPreparation prepared = AuthoredCommandRules.Prepare(line, "s", ambient, "ambient", false);
                    Assert.Equal(ambient, prepared.Meaning.EffectiveTimeout);
                    Assert.Equal("ambient", prepared.Meaning.TimeoutSource);
                }
            }
        }

        //◆ BoundInference:
        //◆   From:       A neutral selector-count wait with its own cut and polarity.
        //◆   Warrants:   Local budget and inverted comparison without reclassification.
        [Fact]
        public void Prepare_AdmitsACountWaitsPolarityAndKeepsItsNeutralTimeoutLocal()
        {
            var count = new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty);
            TimeSpan ambient = TimeSpan.FromSeconds(7);
            TimeSpan stated = TimeSpan.FromSeconds(1);
            foreach (bool negated in new[] { false, true })
            {
                AuthoredLine wait = Line(CommandIntent.WaitCondition, WaitIntent.Neutral, stated,
                    authoredId: "41", expectedValues: ImmutableArray.Create("0"), readSelection: count,
                    negated: negated);
                CommandPreparation prepared = AuthoredCommandRules.Prepare(wait, "s", ambient, "ambient",
                    currentPoint: true);
                Assert.Equal(RefusalExplanation.None, prepared.Refusal);
                Assert.Equal(EffectiveClassification.Neutral, prepared.Classification);
                Assert.Equal(stated, prepared.Meaning.EffectiveTimeout);
                Assert.Equal("41", prepared.Meaning.TimeoutSource);
                Assert.Equal(negated, prepared.Meaning.Negated);
                Assert.False(prepared.Meaning.SingleObservation);

                CommandPreparation withoutOverride = AuthoredCommandRules.Prepare(With(wait, null), "s", ambient,
                    "ambient", currentPoint: false);
                Assert.Equal(RefusalExplanation.None, withoutOverride.Refusal);
                Assert.Equal(ambient, withoutOverride.Meaning.EffectiveTimeout);
                Assert.Equal("ambient", withoutOverride.Meaning.TimeoutSource);

                foreach (TimeSpan outside in new[] { TimeSpan.Zero, TimeSpan.FromSeconds(91) })
                {
                    AuthoredLine bad = With(wait, outside);
                    CommandPreparation refused = AuthoredCommandRules.Prepare(bad, "s", ambient, "ambient",
                        currentPoint: false);
                    Assert.True(AuthoredCommandRules.TimeoutOverrideRefused(bad));
                    Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
                    Assert.Equal(outside, refused.Meaning.EffectiveTimeout);
                    Assert.Equal("41", refused.Meaning.TimeoutSource);
                }
            }

            CommandPreparation verification = AuthoredCommandRules.Prepare(
                Line(CommandIntent.WaitCondition, WaitIntent.Verification, stated,
                    expectedValues: ImmutableArray.Create("0"), readSelection: count, negated: true),
                "s", ambient, "ambient", currentPoint: false);
            Assert.Equal(RefusalExplanation.None, verification.Refusal);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verification.Classification);

            foreach (AuthoredLine unrelated in new[]
            {
                Line(CommandIntent.ObserveValue, readSelection: count, negated: true),
                Line(CommandIntent.WaitCondition, WaitIntent.Neutral, stated,
                    readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                        ImmutableArray<string>.Empty), negated: true),
                Line(CommandIntent.WaitCondition, WaitIntent.Neutral, stated, readSelection: count,
                    singleObservationRequested: true),
                Line(CommandIntent.WaitCondition, WaitIntent.Neutral, stated, readSelection: count,
                    match: MatchRule.Contains)
            })
                Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(unrelated, "s", ambient,
                    "ambient", currentPoint: false).Refusal);
        }

        private static AuthoredLine With(AuthoredLine line, TimeSpan? stated)
        {
            return new AuthoredLine(line.AuthoredId, line.Row, line.Command, line.Intent, line.WaitIntent,
                stated, line.Target, line.ProtectedValue, line.ExpectedValues, line.Group, line.Page,
                line.OriginalFields, line.CollectionRowKey, line.ReadSelection,
                line.SingleObservationRequested, line.Match, line.Negated);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare establishment against an already active session and authored ending.
        //◇   Because:    Only establishment uses the canonical empty session binding expected at issuance.
        [Fact]
        public void Prepare_BindsTheCanonicalEmptySessionForAnEstablishmentOnly()
        {
            CommandPreparation freshHost = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EstablishSession, command: "EstablishSession",
                    target: "https://start.example"), null, TimeSpan.FromSeconds(10), "product-default", currentPoint: false);
            Assert.Equal("", freshHost.Meaning.SessionId);

            CommandPreparation afterEarlierSession = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EstablishSession, command: "EstablishSession",
                    target: "https://start.example"), "S1", TimeSpan.FromSeconds(10), "product-default", currentPoint: false);
            Assert.Equal("", afterEarlierSession.Meaning.SessionId);
            Assert.Equal("https://start.example", afterEarlierSession.Meaning.OriginalTarget);
            Assert.Equal("EstablishSession", afterEarlierSession.Meaning.OriginalCommand);

            CommandPreparation ending = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EndSession, command: "EndSession", target: ""), "S1",
                TimeSpan.FromSeconds(10), "product-default", currentPoint: false);
            Assert.Equal("S1", ending.Meaning.SessionId);

            CommandPreparation acting = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EnterText, command: "EnterText", target: "#field", protectedValue: "typed"),
                "S1", TimeSpan.FromSeconds(10), "product-default", currentPoint: false);
            Assert.Equal("S1", acting.Meaning.SessionId);
        }

        //◆ BoundInference:
        //◆   From:       Single-field changes to frozen request meaning.
        //◆   Warrants:   An equal request cannot ignore a changed session, selector, input, order or classification.
        [Fact]
        public void SameRequest_DistinguishesEveryFrozenMeaningField()
        {
            ProtectedCommandMeaning accepted = Meaning();
            ProtectedCommandMeaning identicalDistinctInstance = Meaning();
            Assert.NotSame(accepted, identicalDistinctInstance);
            Assert.True(AuthoredCommandRules.SameRequest(accepted, identicalDistinctInstance));

            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(authoredId: "A2")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(row: 2)));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(intent: CommandIntent.VerifyProperty)));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(originalCommand: "Other")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(originalTarget: "#other")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(group: "G2")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(sessionId: "S2")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(protectedInputDigest: "digest-2")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(waitIntent: WaitIntent.Verification)));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(page: "P2")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(originalFields: ImmutableArray.Create("F1", "F3"))));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(originalFields: ImmutableArray.Create("F2", "F1"))));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(collectionRowKey: "Row2")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(effectiveTimeout: TimeSpan.FromSeconds(11))));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(timeoutSource: "Src2")));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, "Key", "Row1",
                    ImmutableArray.Create("C1", "C2")))));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "OtherKey", "Row1",
                    ImmutableArray.Create("C1", "C2")))));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "OtherRow",
                    ImmutableArray.Create("C1", "C2")))));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "Row1",
                    ImmutableArray.Create("C2", "C1")))));
            ProtectedCommandMeaning keyed = Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TableRow,
                "Key", null, ImmutableArray.Create("C1", "C2"), keyElement: "text=\"Ada\""));
            Assert.True(AuthoredCommandRules.SameRequest(keyed,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Key", null,
                    ImmutableArray.Create("C1", "C2"), keyElement: "text=\"Ada\""))));
            Assert.False(AuthoredCommandRules.SameRequest(keyed,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Key", null,
                    ImmutableArray.Create("C1", "C2"), keyElement: "text=\"Grace\""))));
            Assert.False(AuthoredCommandRules.SameRequest(keyed,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Key", null,
                    ImmutableArray.Create("C1", "C2")))));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(singleObservation: true)));
            Assert.False(AuthoredCommandRules.SameRequest(accepted,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                    ImmutableArray<string>.Empty, "data-a"))));
            ProtectedCommandMeaning named = Meaning(readSelection: new BrowserReadSelection(
                BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, "data-a"));
            Assert.False(AuthoredCommandRules.SameRequest(named,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                    ImmutableArray<string>.Empty, "data-b"))));
            Assert.True(AuthoredCommandRules.SameRequest(named,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                    ImmutableArray<string>.Empty, "data-a"))));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Vary each predicate side independently of consumed value digest.
            //◇   Because:    The same digest must not equate different requested predicates.
            ProtectedCommandMeaning probing = Meaning(readSelection: new BrowserReadSelection(
                BrowserReadKind.TextProbeFull, null, null, ImmutableArray<string>.Empty, null, "v", "t"));
            Assert.True(AuthoredCommandRules.SameRequest(probing,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null,
                    ImmutableArray<string>.Empty, null, "v", "t"))));
            Assert.False(AuthoredCommandRules.SameRequest(probing,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null,
                    ImmutableArray<string>.Empty, null, "other", "t"))));
            Assert.False(AuthoredCommandRules.SameRequest(probing,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null,
                    ImmutableArray<string>.Empty, null, "v", "other"))));
            Assert.False(AuthoredCommandRules.SameRequest(probing,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null,
                    ImmutableArray<string>.Empty, null, "t", "v"))));
            Assert.False(AuthoredCommandRules.SameRequest(probing,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextProbePartial, null, null,
                    ImmutableArray<string>.Empty, null, "v", "t"))));
            foreach (MatchRule rule in new[] { MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase })
                Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(match: rule)));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(negated: true)));
            Assert.False(AuthoredCommandRules.SameRequest(Meaning(match: MatchRule.Contains),
                Meaning(match: MatchRule.Contains, negated: true)));
            Assert.True(AuthoredCommandRules.SameRequest(Meaning(match: MatchRule.Contains, negated: true),
                Meaning(match: MatchRule.Contains, negated: true)));
        }

        private static ExpectedRequest Declared(string method = "POST", string origin = "http://127.0.0.1:4100",
            string path = "/api/save", int status = 201, int closeMilliseconds = 1500)
        {
            return new ExpectedRequest(method, origin, path, status, TimeSpan.FromMilliseconds(closeMilliseconds));
        }

        //◆ BoundInference:
        //◆   From:       One request declaration varied in its intent, close point and fields.
        //◆   Warrants:   Preparation freezes it outside the input digest, refuses it on any other intent, at or
        //◆               beyond the line's frozen budget, or malformed, and an equal request compares every field.
        //◆   LeavesOpen: Browser and provider handling. Their own cases cover them.
        [Fact]
        public void Prepare_FreezesADeclaredRequestOnlyOnAnActivationInsideItsBudget_AndSameRequestComparesEveryField()
        {
            ExpectedRequest declared = Declared();
            CommandPreparation admitted = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ActivateTarget, expectedRequest: declared), "s", TimeSpan.FromSeconds(10), "src",
                currentPoint: false);
            Assert.Equal(RefusalExplanation.None, admitted.Refusal);
            Assert.Same(declared, admitted.Meaning.ExpectedRequest);
            Assert.Equal(EffectiveClassification.Blocking, admitted.Classification);
            CommandPreparation plain = AuthoredCommandRules.Prepare(Line(CommandIntent.ActivateTarget), "s",
                TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Null(plain.Meaning.ExpectedRequest);
            Assert.Equal(plain.Meaning.ProtectedInputDigest, admitted.Meaning.ProtectedInputDigest);
            Assert.Equal(RefusalExplanation.None, AuthoredCommandRules.Prepare(
                Line(CommandIntent.ActivateTarget, operationTimeout: TimeSpan.FromSeconds(20),
                    expectedRequest: Declared(closeMilliseconds: 15000)),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false).Refusal);
            Assert.Equal(RefusalExplanation.None, AuthoredCommandRules.Prepare(
                Line(CommandIntent.ActivateTarget, expectedRequest: Declared(closeMilliseconds: 1)), "s",
                TimeSpan.FromSeconds(10), "src", currentPoint: false).Refusal);

            foreach (ExpectedRequest outside in new[] { Declared(closeMilliseconds: 0), Declared(closeMilliseconds: -1),
                Declared(closeMilliseconds: 10000), Declared(closeMilliseconds: 10001), Declared(method: ""),
                Declared(method: null), Declared(origin: ""), Declared(path: null), Declared(status: 99),
                Declared(status: 600) })
            {
                CommandPreparation refused = AuthoredCommandRules.Prepare(
                    Line(CommandIntent.ActivateTarget, expectedRequest: outside), "s", TimeSpan.FromSeconds(10), "src",
                    currentPoint: false);
                Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
                Assert.Same(outside, refused.Meaning.ExpectedRequest);
            }
            foreach (CommandIntent intent in new[] { CommandIntent.EnterText, CommandIntent.SelectOption,
                CommandIntent.ReplaceText, CommandIntent.Navigate, CommandIntent.EstablishSession,
                CommandIntent.WaitCondition, CommandIntent.ConfigureViewport })
                Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(
                    Line(intent, wait: intent == CommandIntent.WaitCondition ? WaitIntent.Neutral : WaitIntent.NotAWait,
                        readSelection: intent == CommandIntent.WaitCondition
                            ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                                ImmutableArray<string>.Empty) : null,
                        expectedRequest: declared),
                    "s", TimeSpan.FromSeconds(10), "src", currentPoint: false).Refusal);

            ProtectedCommandMeaning accepted = Meaning(intent: CommandIntent.ActivateTarget, expectedRequest: declared);
            Assert.True(AuthoredCommandRules.SameRequest(accepted,
                Meaning(intent: CommandIntent.ActivateTarget, expectedRequest: Declared())));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(intent: CommandIntent.ActivateTarget)));
            Assert.False(AuthoredCommandRules.SameRequest(Meaning(intent: CommandIntent.ActivateTarget), accepted));
            foreach (ExpectedRequest other in new[] { Declared(method: "PUT"), Declared(origin: "http://127.0.0.1:4101"),
                Declared(path: "/api/save/"), Declared(status: 200), Declared(closeMilliseconds: 1501) })
                Assert.False(AuthoredCommandRules.SameRequest(accepted,
                    Meaning(intent: CommandIntent.ActivateTarget, expectedRequest: other)));
        }

        private static ExpectedRequest WithBody(params string[] paths)
        {
            return new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/search", 200,
                TimeSpan.FromMilliseconds(1500), ImmutableArray.Create(paths));
        }

        private static CommandPreparation PreparedBody(ExpectedRequest declared, params string[] literals)
        {
            return AuthoredCommandRules.Prepare(Line(CommandIntent.ActivateTarget,
                    expectedValues: ImmutableArray.Create(literals), expectedRequest: declared),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
        }

        //◆ BoundInference:
        //◆   From:       One declaration with two body paths and their two protected values, varied in one path,
        //◆               value or order, and malformed paths or values on an otherwise admitted activation.
        //◆   Warrants:   Paths are frozen meaning and values are digested protected input, so either distinguishes
        //◆               otherwise equal requests while no value reaches the meaning. A malformed set is refused
        //◆               while staying in the frozen meaning.
        [Fact]
        public void Prepare_FreezesBodyPathsAndDigestsTheirValues_RefusesAMalformedSet_AndSameRequestComparesBoth()
        {
            ExpectedRequest declared = WithBody("filters.status", "page");
            CommandPreparation admitted = PreparedBody(declared, "\"open\"", "2");
            Assert.Equal(RefusalExplanation.None, admitted.Refusal);
            Assert.Same(declared, admitted.Meaning.ExpectedRequest);
            Assert.Equal(new[] { "filters.status", "page" }, admitted.Meaning.ExpectedRequest.BodyFields.ToArray());
            CommandPreparation otherValue = PreparedBody(WithBody("filters.status", "page"), "\"open\"", "3");
            Assert.Equal(RefusalExplanation.None, otherValue.Refusal);
            Assert.NotEqual(admitted.Meaning.ProtectedInputDigest, otherValue.Meaning.ProtectedInputDigest);
            Assert.True(AuthoredCommandRules.SameRequest(admitted.Meaning,
                PreparedBody(WithBody("filters.status", "page"), "\"open\"", "2").Meaning));
            Assert.False(AuthoredCommandRules.SameRequest(admitted.Meaning, otherValue.Meaning));

            string[] tooMany = Enumerable.Range(0, ExpectedRequest.MaximumBodyFields + 1).Select(n => "f" + n)
                .ToArray();
            var malformed = new[]
            {
                PreparedBody(WithBody("page", "page"), "1", "2"),
                PreparedBody(WithBody(tooMany), tooMany.Select(p => "1").ToArray()),
                PreparedBody(WithBody(""), "1"),
                PreparedBody(WithBody((string)null), "1"),
                PreparedBody(WithBody("a..b"), "1"),
                PreparedBody(WithBody("a b"), "1"),
                PreparedBody(WithBody(new string('p', ExpectedRequest.MaximumPathLength + 1)), "1"),
                PreparedBody(WithBody("page"), ""),
                PreparedBody(WithBody("page"), (string)null),
                PreparedBody(WithBody("page"), new string('1', ExpectedRequest.MaximumLiteralLength + 1)),
                PreparedBody(WithBody("page")),
                PreparedBody(WithBody("page"), "1", "2"),
                PreparedBody(WithBody(), "1"),
                PreparedBody(null, "1"),
            };
            for (int at = 0; at < malformed.Length; at++)
                Assert.True(RefusalExplanation.Invalid == malformed[at].Refusal, "case " + at);

            ProtectedCommandMeaning accepted = Meaning(intent: CommandIntent.ActivateTarget, expectedRequest: declared);
            Assert.True(AuthoredCommandRules.SameRequest(accepted, Meaning(intent: CommandIntent.ActivateTarget,
                expectedRequest: WithBody("filters.status", "page"))));
            foreach (ExpectedRequest other in new[] { WithBody("filters.status"), WithBody("page", "filters.status"),
                WithBody("filters.status", "pages"), WithBody() })
                Assert.False(AuthoredCommandRules.SameRequest(accepted,
                    Meaning(intent: CommandIntent.ActivateTarget, expectedRequest: other)));
        }

        //◆ BoundInference:
        //◆   From:       One status check and its twin that differs only in its expected status.
        //◆   Warrants:   Preparation lets a failed check continue, keeps the ambient budget, digests the expected
        //◆               status and refuses a request declaration on the check.
        [Fact]
        public void Prepare_ClassifiesTheStatusCheckAsContinuable_AndDigestsItsExpectedStatus()
        {
            CommandPreparation ok = AuthoredCommandRules.Prepare(Line(CommandIntent.CheckHttpStatus,
                target: "/api/health", expectedValues: ImmutableArray.Create("200")), "s", TimeSpan.FromSeconds(10),
                "src", currentPoint: true);
            Assert.Equal(RefusalExplanation.None, ok.Refusal);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, ok.Classification);
            Assert.Equal(TimeSpan.FromSeconds(10), ok.Meaning.EffectiveTimeout);
            Assert.Equal("src", ok.Meaning.TimeoutSource);
            Assert.False(ok.Meaning.SingleObservation);
            Assert.Equal("s", ok.Meaning.SessionId);
            CommandPreparation other = AuthoredCommandRules.Prepare(Line(CommandIntent.CheckHttpStatus,
                target: "/api/health", expectedValues: ImmutableArray.Create("404")), "s", TimeSpan.FromSeconds(10),
                "src", currentPoint: true);
            Assert.NotEqual(ok.Meaning.ProtectedInputDigest, other.Meaning.ProtectedInputDigest);
            Assert.False(AuthoredCommandRules.SameRequest(ok.Meaning, other.Meaning));
            Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(Line(CommandIntent.CheckHttpStatus,
                target: "/api/health", expectedValues: ImmutableArray.Create("200"), expectedRequest: Declared()), "s",
                TimeSpan.FromSeconds(10), "src", currentPoint: false).Refusal);
        }

        [Fact]
        public void Prepare_RebuildsPublicSendFields_AndKeepsPrivateInputsDistinctForReplay()
        {
            const string body = "{\"only-private\":1}";
            CommandPreparation Prepare(ServerRequestMethod method, string value, string path = "/api/save")
            {
                var line = new AuthoredLine("send", 2, "SendRequest", CommandIntent.SendRequest, WaitIntent.NotAWait,
                    null, path, value, ImmutableArray<string>.Empty, "group", "page",
                    ImmutableArray.Create("SendRequest", "unsafe incoming fields", path, value), null,
                    BrowserReadSelection.None, serverMethod: method);
                return AuthoredCommandRules.Prepare(line, "s", TimeSpan.FromSeconds(10), "ambient", currentPoint: false);
            }

            CommandPreparation first = Prepare(ServerRequestMethod.Post, body);
            Assert.Equal(RefusalExplanation.None, first.Refusal);
            Assert.Equal(EffectiveClassification.Blocking, first.Classification);
            Assert.Equal(new[] { "SendRequest", "POST", "/api/save", "[body withheld]" }, first.Meaning.OriginalFields);
            Assert.True(AuthoredCommandRules.SameRequest(first.Meaning, Prepare(ServerRequestMethod.Post, body).Meaning));
            Assert.False(AuthoredCommandRules.SameRequest(first.Meaning, Prepare(ServerRequestMethod.Put, body).Meaning));
            Assert.False(AuthoredCommandRules.SameRequest(first.Meaning, Prepare(ServerRequestMethod.Post, "{}").Meaning));
            CommandPreparation refused = Prepare(ServerRequestMethod.Post, body, "/api/save?sensitive=example");
            Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
            Assert.Null(refused.Meaning.OriginalTarget);
            Assert.DoesNotContain(refused.Meaning.OriginalFields, field => field.Contains("sensitive") || field.Contains("only-private"));
        }

        //◆ BoundInference:
        //◆   From:       Property-verification twins that vary one input or ambient point.
        //◆   Warrants:   Only supported input affects preparation. Refused input remains frozen, and either the
        //◆               explicit request or the ambient point may select a single observation.
        [Fact]
        public void Prepare_AdmitsPropertyVerificationInputs_AndRefusesThemOnUnrelatedLines()
        {
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            CommandPreparation verifying = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty, expectedValues: ImmutableArray.Create("Payroll.QuickEntry"),
                    readSelection: text, singleObservationRequested: true, match: MatchRule.Contains,
                    negated: true), "s", TimeSpan.FromSeconds(7), "ambient", currentPoint: false);
            Assert.Equal(RefusalExplanation.None, verifying.Refusal);
            Assert.True(verifying.Meaning.SingleObservation);
            Assert.Equal(MatchRule.Contains, verifying.Meaning.Match);
            Assert.True(verifying.Meaning.Negated);
            Assert.Equal(TimeSpan.FromSeconds(7), verifying.Meaning.EffectiveTimeout);
            Assert.Equal("ambient", verifying.Meaning.TimeoutSource);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verifying.Classification);

            Assert.True(AuthoredCommandRules.Prepare(Line(CommandIntent.VerifyProperty,
                expectedValues: ImmutableArray.Create("x"), readSelection: text,
                singleObservationRequested: true), "s", TimeSpan.FromSeconds(7), "ambient",
                currentPoint: false).Meaning.SingleObservation);
            Assert.True(AuthoredCommandRules.Prepare(Line(CommandIntent.VerifyCollection), "s",
                TimeSpan.FromSeconds(7), "ambient", currentPoint: true).Meaning.SingleObservation);
            Assert.False(AuthoredCommandRules.Prepare(Line(CommandIntent.VerifyProperty,
                expectedValues: ImmutableArray.Create("x"), readSelection: text), "s", TimeSpan.FromSeconds(7),
                "ambient", currentPoint: false).Meaning.SingleObservation);

            foreach (CommandIntent other in new[] { CommandIntent.VerifyCollection, CommandIntent.WaitCondition,
                CommandIntent.ObserveValue, CommandIntent.EnterText, CommandIntent.ActivateTarget,
                CommandIntent.SelectOption, CommandIntent.Navigate, CommandIntent.ConfigureViewport,
                CommandIntent.EstablishSession, CommandIntent.EndSession, CommandIntent.SetOperationTimeout,
                CommandIntent.ResetOperationTimeout, CommandIntent.SetVerificationPoint })
            {
                Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(Line(other,
                    operationTimeout: TimeSpan.FromSeconds(1), singleObservationRequested: true), "s",
                    TimeSpan.FromSeconds(7), "ambient", currentPoint: false).Refusal);
                Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(Line(other,
                    operationTimeout: TimeSpan.FromSeconds(1), match: MatchRule.Contains), "s",
                    TimeSpan.FromSeconds(7), "ambient", currentPoint: false).Refusal);
                Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(Line(other,
                    operationTimeout: TimeSpan.FromSeconds(1), negated: true), "s", TimeSpan.FromSeconds(7),
                    "ambient", currentPoint: false).Refusal);
                Assert.Equal(RefusalExplanation.None, AuthoredCommandRules.Prepare(Line(other,
                    operationTimeout: TimeSpan.FromSeconds(1)), "s", TimeSpan.FromSeconds(7), "ambient",
                    currentPoint: true).Refusal);
            }

            ProtectedCommandMeaning refused = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ActivateTarget, match: MatchRule.StartsWith, negated: true), "s",
                TimeSpan.FromSeconds(7), "ambient", currentPoint: false).Meaning;
            Assert.Equal(MatchRule.StartsWith, refused.Match);
            Assert.True(refused.Negated);
            Assert.False(AuthoredCommandRules.Prepare(
                Line(CommandIntent.ActivateTarget, singleObservationRequested: true), "s",
                TimeSpan.FromSeconds(7), "ambient", currentPoint: false).Meaning.SingleObservation);
        }

        //◆ BoundInference:
        //◆   From:       Equal requests with and without the ambient verification point.
        //◆   Warrants:   Only property and collection verification use the point. Pure reads observe once by intent.
        //◆               The setting does not change the budget or winning source.
        [Fact]
        public void Prepare_FreezesTheVerificationPointOnlyWhereItApplies_AndNeverAsABudget()
        {
            CommandPreparation point = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetVerificationPoint, target: ""), "s", TimeSpan.FromSeconds(7), "ambient",
                currentPoint: false);
            Assert.Equal(RefusalExplanation.None, point.Refusal);
            Assert.Equal(TimeSpan.FromSeconds(7), point.Meaning.EffectiveTimeout);
            Assert.Equal("ambient", point.Meaning.TimeoutSource);
            Assert.False(point.Meaning.SingleObservation);
            Assert.Equal(EffectiveClassification.Blocking, point.Classification);

            foreach (CommandIntent verification in new[] { CommandIntent.VerifyProperty,
                CommandIntent.VerifyCollection })
            {
                Assert.False(AuthoredCommandRules.Prepare(Line(verification), "s", TimeSpan.FromSeconds(7),
                    "ambient", currentPoint: false).Meaning.SingleObservation);
                CommandPreparation single = AuthoredCommandRules.Prepare(Line(verification), "s",
                    TimeSpan.FromSeconds(7), "ambient", currentPoint: true);
                Assert.True(single.Meaning.SingleObservation);
                Assert.Equal(TimeSpan.FromSeconds(7), single.Meaning.EffectiveTimeout);
                Assert.Equal("ambient", single.Meaning.TimeoutSource);
            }

            foreach (CommandIntent unaffected in new[] { CommandIntent.WaitCondition, CommandIntent.EnterText,
                CommandIntent.ActivateTarget, CommandIntent.SelectOption, CommandIntent.Navigate,
                CommandIntent.ConfigureViewport, CommandIntent.EstablishSession, CommandIntent.EndSession,
                CommandIntent.SetVerificationPoint, CommandIntent.ResetOperationTimeout })
                Assert.False(AuthoredCommandRules.Prepare(Line(unaffected), "s", TimeSpan.FromSeconds(7),
                    "ambient", currentPoint: true).Meaning.SingleObservation);

            foreach (bool ambient in new[] { false, true })
            {
                CommandPreparation getter = AuthoredCommandRules.Prepare(
                    Line(CommandIntent.ObserveValue, readSelection: new BrowserReadSelection(
                        BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, "data-testid")),
                    "s", TimeSpan.FromSeconds(7), "ambient", currentPoint: ambient);
                Assert.True(getter.Meaning.SingleObservation);
                Assert.Equal(EffectiveClassification.ContinuationPermitted, getter.Classification);
                Assert.Equal("data-testid", getter.Meaning.ReadSelection.AttributeName);
                Assert.Equal(TimeSpan.FromSeconds(7), getter.Meaning.EffectiveTimeout);
            }

            //◆ Invariant:    Zero operation timeout still refuses under REQ-021. The point is independent of that
            //◆               budget.
            Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.Zero, target: ""), "s",
                TimeSpan.FromSeconds(7), "ambient", currentPoint: true).Refusal);
        }
    }
}
