//◆ Declares owed typed authored meaning, timeout and classification rules.
//◆ Best-known arts: equivalence partitions; independent literal digest oracle.
//◇ Minimal sufficiency: One pure preparation step needs no runner, record files or browser.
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
            ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>))
        {
            return new AuthoredLine(authoredId, row, command, intent, wait, operationTimeout, target,
                protectedValue, expectedValues ?? ImmutableArray<string>.Empty, group, page,
                originalFields ?? ImmutableArray<string>.Empty, collectionRowKey,
                readSelection ?? BrowserReadSelection.None, singleObservationRequested, match, negated,
                expectedPatternFlags);
        }

        //◆ A pattern vector states one entry per expected value and marks at least one of them. Any other
        //◆ present vector is refused HERE, so nothing of it is dispatched -- and the refused vector is still
        //◆ frozen into the meaning verbatim, exactly as a refused timeout's requested number is, because the
        //◆ record's job is to say what was asked for and what was refused.
        //◇ The all-literal vector is the one that matters beyond tidiness: it is well-framed everywhere -- the
        //◇ wire carries it and the record frames it -- so nothing downstream will stop it. This rule is the
        //◇ only thing between it and a dispatched read that marks no pattern at all. The record's own half of
        //◇ that claim, that the refused vector still reads back verbatim, is asserted in RecordCourseUnitTest.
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

            //◆ No vector at all is the ordinary literal line, which this rule says nothing about.
            Assert.Equal(RefusalExplanation.None, AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty, expectedValues: one, singleObservationRequested: true),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false).Refusal);

            //◆ Present but empty, all literal, too short and too long are each refused -- and each is still
            //◆ frozen exactly as stated, so the record can hold the refused shape.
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

        private static ProtectedCommandMeaning Meaning(
            string authoredId = "A1", int row = 1, CommandIntent intent = CommandIntent.VerifyCollection,
            string originalCommand = "VerifyCollection", string originalTarget = "#table", string group = "G1",
            string sessionId = "S1", string protectedInputDigest = "digest-1",
            WaitIntent waitIntent = WaitIntent.NotAWait, string page = "P1",
            ImmutableArray<string>? originalFields = null, string collectionRowKey = "Row1",
            TimeSpan? effectiveTimeout = null, string timeoutSource = "Src1",
            BrowserReadSelection readSelection = null, bool singleObservation = false,
            MatchRule match = MatchRule.OrdinalEquals, bool negated = false)
        {
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group,
                sessionId, protectedInputDigest, waitIntent, page,
                originalFields ?? ImmutableArray.Create("F1", "F2"), collectionRowKey,
                effectiveTimeout ?? TimeSpan.FromSeconds(10), timeoutSource,
                readSelection ?? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "Row1",
                    ImmutableArray.Create("C1", "C2")), singleObservation, match, negated);
        }

        //◆ Typed intent and current session are explicit inputs; original command spelling/fields remain exact.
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
            //◆ Session comes from the current-session parameter, never from the line itself.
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

        //◆ Keep legal intent/wait combinations, selectors, column order, missing/null collections and
        //◆ targeted-input cases.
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

            //◆ A counted wait is classified by its WaitIntent and nothing else, exactly as every other wait
            //◆ shape is: Neutral is neutral and Verification is continuation-permitted, over the same authored
            //◆ count. What an expiry means for the caller is therefore this line's own WaitIntent, decided here;
            //◆ the browser box carries no wait intent and reports only that the wait expired.
            //◇ Asserted over a count because the classification rule reads the intent pair and never the read
            //◇ kind: a later change that made it kind-sensitive would fail here rather than silently reclassify
            //◇ the converted company waits.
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
                //◆ A wait is not frozen single by its own shape or by the ambient point, so a counted wait
                //◆ polls: that is what lets the browser box observe a changing number at all.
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

            //◆ An ordinary targeted action has no wait and no read selector; its collections are empty, never
            //◆ null/default.
            CommandPreparation enterText = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EnterText, target: "#field", protectedValue: "typed"),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(WaitIntent.NotAWait, enterText.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.None, enterText.Meaning.ReadSelection.Kind);
            Assert.False(enterText.Meaning.ReadSelection.Columns.IsDefault);
            Assert.Empty(enterText.Meaning.ReadSelection.Columns);
            Assert.False(enterText.Meaning.OriginalFields.IsDefault);
            Assert.Equal(EffectiveClassification.Blocking, enterText.Classification);

            //◆ A replacement is an acting line like the typing it is built from: Blocking, no wait, no read
            //◆ selector, and not frozen single. A page whose field could not be replaced does not go on.
            CommandPreparation replaceText = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ReplaceText, target: "#field", protectedValue: "typed"),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(EffectiveClassification.Blocking, replaceText.Classification);
            Assert.Equal(CommandIntent.ReplaceText, replaceText.Meaning.Intent);
            Assert.Equal(BrowserReadKind.None, replaceText.Meaning.ReadSelection.Kind);
            Assert.False(replaceText.Meaning.SingleObservation);
            //◆ The ambient verification point reaches verifications alone, so it does not make an acting
            //◆ replacement observe once.
            Assert.False(AuthoredCommandRules.Prepare(
                Line(CommandIntent.ReplaceText, target: "#field", protectedValue: "typed"),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: true).Meaning.SingleObservation);
        }

        //◆ Use independently justified literals for ordinary values, timeout settings and session-line empty
        //◆ payload.
        [Fact]
        public void Prepare_DigestsOnlyConsumedValuesInCanonicalOrder()
        {
            //◆ Independently derived from the shared ValueDigest documented encoding (SHA-256 over int32-LE
            //◆ count, then per value a presence byte and, when present, int32-LE UTF-16 length plus raw
            //◆ UTF-16LE code units), computed by hand outside this production code -- never by calling
            //◆ AuthoredCommandRules/ValueDigest to derive its own expectation.
            const string ConsumedValuesDigest = "a6570934b8102ebfeab8f9f9067ebedcb01bf6cb9d8c8909740f229bf1c3c9e7";
            //◆ The one-element array [""] (an unused but present ProtectedValue) and the zero-element empty
            //◆ sequence are different canonical byte layouts under the shared ValueDigest encoding (a leading
            //◆ int32-LE count of 1 versus 0); both literals below are independently derived from that
            //◆ documented encoding, never by calling production code to derive its own expectation.
            const string EmptyPayloadDigest = "c1a55026080627649a9e5f2226e3ce91f2c1b7959d429a312a0c96339108b6c9";
            const string EmptySequenceDigest = "df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119";

            CommandPreparation consumed = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty, protectedValue: "pw-Alpha1",
                    expectedValues: ImmutableArray.Create("cellX", "cellY")),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(ConsumedValuesDigest, consumed.Meaning.ProtectedInputDigest);

            //◆ EstablishSession/EndSession consume no authored value at all -- Conducts_PageLifecycle's own
            //◆ OperationBinding digests the empty sequence for both, regardless of whatever ProtectedValue
            //◆ the line happens to author (proved with a nonempty, genuinely unused value below).
            foreach (CommandIntent sessionIntent in new[] { CommandIntent.EstablishSession, CommandIntent.EndSession })
            {
                CommandPreparation sessionLine = AuthoredCommandRules.Prepare(
                    Line(sessionIntent, protectedValue: ""), "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
                Assert.Equal(EmptySequenceDigest, sessionLine.Meaning.ProtectedInputDigest);

                CommandPreparation sessionLineWithUnusedValue = AuthoredCommandRules.Prepare(
                    Line(sessionIntent, protectedValue: "remember-me"), "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
                Assert.Equal(EmptySequenceDigest, sessionLineWithUnusedValue.Meaning.ProtectedInputDigest);
            }

            //◆ The numeric timeout setting is never folded into the digest, only ProtectedValue/ExpectedValues;
            //◆ SetOperationTimeout is not a session intent, so its present-but-empty ProtectedValue still
            //◆ digests as the one-element empty-payload sequence, not the session's empty sequence.
            CommandPreparation timeoutLine = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromSeconds(5),
                    protectedValue: ""),
                "s", TimeSpan.FromSeconds(10), "src", currentPoint: false);
            Assert.Equal(EmptyPayloadDigest, timeoutLine.Meaning.ProtectedInputDigest);
        }

        //◆ 100ms and90s are legal endpoints;99ms/90001ms refuse; reset uses the documented default.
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

            //◆ Reset restores exactly the documented 10-second default, never the caller's differing ambient
            //◆ value.
            CommandPreparation reset = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ResetOperationTimeout),
                "s", TimeSpan.FromSeconds(5), "src", currentPoint: false);
            Assert.Equal(TimeSpan.FromSeconds(10), reset.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.None, reset.Refusal);
        }

        //◆ A verification wait that states its own operation timeout freezes exactly that value as this command's
        //◆ effective timeout, with its own line as the winning source -- the same provenance an authored setting
        //◆ gets -- and is judged by the same inclusive 100 ms to 90 s range, a value outside it staying in the
        //◆ frozen meaning while the preparation is refused.
        //◆ Nothing else changes meaning: a neutral wait, and every other intent, keep the ambient setting and the
        //◆ ambient source whatever their line carries, so no previously accepted input is refused now and no
        //◆ previously ambient line moves onto its own number.
        //◇ Both halves matter. The source is what shows the value was admitted as THIS line's own rather than
        //◇ coincidentally equal to the ambient one, and the unchanged intents are what show the rule is narrow:
        //◇ a condition that admitted any present timeout, or any wait, fails one of them.
        [Fact]
        public void Prepare_FreezesAVerificationWaitsOwnStatedTimeout_AndLeavesEveryOtherInputAmbient()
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
            //◆ It stays a wait, and it is still continuation-permitted: only its budget came from its own line.
            Assert.Equal(CommandIntent.WaitCondition, stated.Meaning.Intent);
            Assert.Equal(WaitIntent.Verification, stated.Meaning.WaitIntent);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, stated.Classification);

            //◆ Both ends of the range are accepted, and either side of them is refused with the requested number
            //◆ still frozen, exactly as a refused authored setting's is.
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

            //◆ A verification wait stating nothing keeps the ambient setting and the ambient source.
            CommandPreparation silent = AuthoredCommandRules.Prepare(With(waiting, null), "s",
                TimeSpan.FromSeconds(5), "ambient-src", currentPoint: false);
            Assert.Equal(TimeSpan.FromSeconds(5), silent.Meaning.EffectiveTimeout);
            Assert.Equal("ambient-src", silent.Meaning.TimeoutSource);
            Assert.Equal(RefusalExplanation.None, silent.Refusal);

            //◆ A neutral wait, and every other intent, keep the ambient setting even while carrying one -- the
            //◆ retained meaning of every authored input that existed before this rule.
            foreach (AuthoredLine ambient in new[]
            {
                Line(CommandIntent.WaitCondition, WaitIntent.Neutral, TimeSpan.FromSeconds(60),
                    authoredId: "23", target: "#toolbar", protectedValue: "visible/v1",
                    readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                        ImmutableArray<string>.Empty)),
                Line(CommandIntent.ActivateTarget, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "24"),
                Line(CommandIntent.EnterText, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "25"),
                Line(CommandIntent.ReplaceText, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "26"),
                Line(CommandIntent.Navigate, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "27"),
                Line(CommandIntent.ObserveValue, operationTimeout: TimeSpan.FromSeconds(60), authoredId: "28",
                    protectedValue: "text",
                    readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty)),
                //◆ Out of range on an intent that does not admit one is not refused either: that line's
                //◆ carried number has never meant anything, and this rule does not give it a meaning.
                Line(CommandIntent.ActivateTarget, operationTimeout: TimeSpan.Zero, authoredId: "29")
            })
            {
                CommandPreparation kept = AuthoredCommandRules.Prepare(ambient, "s", TimeSpan.FromSeconds(5),
                    "ambient-src", currentPoint: false);
                Assert.Equal(TimeSpan.FromSeconds(5), kept.Meaning.EffectiveTimeout);
                Assert.Equal("ambient-src", kept.Meaning.TimeoutSource);
                Assert.Equal(RefusalExplanation.None, kept.Refusal);
            }

            //◆ A stated override is part of the frozen meaning, so a re-ask stating a different one is a
            //◆ different request and never re-drives the accepted operation.
            Assert.False(AuthoredCommandRules.SameRequest(stated.Meaning,
                AuthoredCommandRules.Prepare(With(waiting, TimeSpan.FromSeconds(30)), "s",
                    TimeSpan.FromSeconds(5), "ambient-src", currentPoint: false).Meaning));
        }

        //◆ A neutral selector-count wait can set its own cut and invert the count without becoming a verification.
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

        //◆ The same authored line with one stated operation timeout, or none; nothing else about it moves.
        private static AuthoredLine With(AuthoredLine line, TimeSpan? stated)
        {
            return new AuthoredLine(line.AuthoredId, line.Row, line.Command, line.Intent, line.WaitIntent,
                stated, line.Target, line.ProtectedValue, line.ExpectedValues, line.Group, line.Page,
                line.OriginalFields, line.CollectionRowKey, line.ReadSelection,
                line.SingleObservationRequested, line.Match, line.Negated);
        }

        //◆ An EstablishSession line creates the session it will own and selects none, so its frozen meaning binds
        //◆ the canonical empty session whatever the execution's current session is; every other intent, the
        //◆ authored end of that same session included, consumes the actually selected one.
        //◇ Conducts_PageLifecycle builds its establishment's own OperationBinding with an empty session id, so a
        //◇ prior id or a null here could never match the receiver that must authorise that effect.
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
            //◆ Only the consumed session meaning is canonical; the authored fields stay exactly as authored.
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

        //◆ A changed session/selector/input/order/classification meaning cannot become an exact existing
        //◆ request.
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
            //◆ Column/field order is part of the frozen meaning, not just set membership.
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
            //◆ The attribute name and the single-observation rule are frozen meaning too, so a re-ask that
            //◆ changed either is a different request and never re-drives the accepted one.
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
            //◆ Both probe sides are frozen meaning as well: the predicate a row asked for is part of what makes
            //◆ it that row, and the input digest covers only the consumed value and expected values, so without
            //◆ this a re-ask probing for different text would re-drive the accepted operation.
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
            //◆ The two sides are not interchangeable: swapping them is a different predicate, not the same one.
            Assert.False(AuthoredCommandRules.SameRequest(probing,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null,
                    ImmutableArray<string>.Empty, null, "t", "v"))));
            //◆ And neither is the partial predicate the full one.
            Assert.False(AuthoredCommandRules.SameRequest(probing,
                Meaning(readSelection: new BrowserReadSelection(BrowserReadKind.TextProbePartial, null, null,
                    ImmutableArray<string>.Empty, null, "v", "t"))));
            //◆ The comparison and its polarity are frozen meaning too: two rows alike in every other field but
            //◆ one of these are different requests, so neither re-drives the other's accepted proposal.
            foreach (MatchRule rule in new[] { MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase })
                Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(match: rule)));
            Assert.False(AuthoredCommandRules.SameRequest(accepted, Meaning(negated: true)));
            Assert.False(AuthoredCommandRules.SameRequest(Meaning(match: MatchRule.Contains),
                Meaning(match: MatchRule.Contains, negated: true)));
            Assert.True(AuthoredCommandRules.SameRequest(Meaning(match: MatchRule.Contains, negated: true),
                Meaning(match: MatchRule.Contains, negated: true)));
        }

        //◆ The verification inputs are admitted on VerifyProperty alone. Every other operation accepts only their
        //◆ defaults: a line carrying a requested single observation, another comparison rule or the negated
        //◆ polarity elsewhere is refused, and its requested values still cross into the frozen meaning for the
        //◆ record exactly as a refused timeout's number does.
        //◆ The frozen single-observation rule is the line's own request OR the execution's ambient point, so a
        //◆ converted check observes once with no point set, and the point keeps covering a collection.
        //◇ Each pair differs only in the intent or in the one input, so an admission that leaked to another
        //◆ operation, or a request that never reached the frozen meaning, shows here.
        [Fact]
        public void Prepare_AdmitsTheVerificationInputsOnAPropertyVerificationAlone_AndRefusesThemElsewhere()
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
            //◆ The budget and its source are untouched by any of the three.
            Assert.Equal(TimeSpan.FromSeconds(7), verifying.Meaning.EffectiveTimeout);
            Assert.Equal("ambient", verifying.Meaning.TimeoutSource);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verifying.Classification);

            //◆ The request alone makes it single, with no ambient point anywhere.
            Assert.True(AuthoredCommandRules.Prepare(Line(CommandIntent.VerifyProperty,
                expectedValues: ImmutableArray.Create("x"), readSelection: text,
                singleObservationRequested: true), "s", TimeSpan.FromSeconds(7), "ambient",
                currentPoint: false).Meaning.SingleObservation);
            //◆ And the ambient point alone still makes a property or collection verification single.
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
                //◆ The defaults are admitted on every operation, so nothing ordinary is refused by this rule.
                Assert.Equal(RefusalExplanation.None, AuthoredCommandRules.Prepare(Line(other,
                    operationTimeout: TimeSpan.FromSeconds(1)), "s", TimeSpan.FromSeconds(7), "ambient",
                    currentPoint: true).Refusal);
            }

            //◆ A refused line's own requested comparison still crosses into the frozen meaning, so the record
            //◆ shows what was asked for rather than a substituted default.
            ProtectedCommandMeaning refused = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ActivateTarget, match: MatchRule.StartsWith, negated: true), "s",
                TimeSpan.FromSeconds(7), "ambient", currentPoint: false).Meaning;
            Assert.Equal(MatchRule.StartsWith, refused.Match);
            Assert.True(refused.Negated);
            //◆ It is still not single: the request is admitted on a property verification only.
            Assert.False(AuthoredCommandRules.Prepare(
                Line(CommandIntent.ActivateTarget, singleObservationRequested: true), "s",
                TimeSpan.FromSeconds(7), "ambient", currentPoint: false).Meaning.SingleObservation);
        }

        //◆ The verification point is an authored setting that leaves the budget alone: its line keeps the ambient
        //◆ timeout and the source that won it, and it is refused by nothing of its own. A valid timeout set or a
        //◆ reset carries its own number and source, as before.
        //◆ Under that ambient point only VerifyProperty and VerifyCollection freeze the single-observation rule; a
        //◆ wait, an act, Navigate, End and the setting rows themselves are unchanged by it. A pure read is single
        //◆ by its own intent whether the point stands or not.
        //◇ Each pair differs only in the ambient point, so a mode derived from a zero budget, or applied to every
        //◇ intent, would show here.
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
                //◆ The budget the row runs under is untouched by the rule.
                Assert.Equal(TimeSpan.FromSeconds(7), single.Meaning.EffectiveTimeout);
                Assert.Equal("ambient", single.Meaning.TimeoutSource);
            }

            foreach (CommandIntent unaffected in new[] { CommandIntent.WaitCondition, CommandIntent.EnterText,
                CommandIntent.ActivateTarget, CommandIntent.SelectOption, CommandIntent.Navigate,
                CommandIntent.ConfigureViewport, CommandIntent.EstablishSession, CommandIntent.EndSession,
                CommandIntent.SetVerificationPoint, CommandIntent.ResetOperationTimeout })
                Assert.False(AuthoredCommandRules.Prepare(Line(unaffected), "s", TimeSpan.FromSeconds(7),
                    "ambient", currentPoint: true).Meaning.SingleObservation);

            //◆ A pure read observes once by intent, whatever the ambient point, and is continuation-permitted so
            //◆ its own failures count toward the existing soft limit.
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

            //◆ REQ-021's bound is untouched: a zero operation timeout is still refused, so the point is never
            //◆ reached by setting a budget to zero.
            Assert.Equal(RefusalExplanation.Invalid, AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.Zero, target: ""), "s",
                TimeSpan.FromSeconds(7), "ambient", currentPoint: true).Refusal);
        }
    }
}
