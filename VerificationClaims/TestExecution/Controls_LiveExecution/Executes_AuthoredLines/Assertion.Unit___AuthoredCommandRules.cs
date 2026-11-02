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
            BrowserReadSelection readSelection = null)
        {
            return new AuthoredLine(authoredId, row, command, intent, wait, operationTimeout, target,
                protectedValue, expectedValues ?? ImmutableArray<string>.Empty, group, page,
                originalFields ?? ImmutableArray<string>.Empty, collectionRowKey,
                readSelection ?? BrowserReadSelection.None);
        }

        private static ProtectedCommandMeaning Meaning(
            string authoredId = "A1", int row = 1, CommandIntent intent = CommandIntent.VerifyCollection,
            string originalCommand = "VerifyCollection", string originalTarget = "#table", string group = "G1",
            string sessionId = "S1", string protectedInputDigest = "digest-1",
            WaitIntent waitIntent = WaitIntent.NotAWait, string page = "P1",
            ImmutableArray<string>? originalFields = null, string collectionRowKey = "Row1",
            TimeSpan? effectiveTimeout = null, string timeoutSource = "Src1",
            BrowserReadSelection readSelection = null)
        {
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group,
                sessionId, protectedInputDigest, waitIntent, page,
                originalFields ?? ImmutableArray.Create("F1", "F2"), collectionRowKey,
                effectiveTimeout ?? TimeSpan.FromSeconds(10), timeoutSource,
                readSelection ?? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "Row1",
                    ImmutableArray.Create("C1", "C2")));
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
                TimeSpan.FromSeconds(10), "ambient-src");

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
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(WaitIntent.Neutral, neutralWait.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.Visibility, neutralWait.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.Neutral, neutralWait.Classification);

            CommandPreparation verificationWait = AuthoredCommandRules.Prepare(
                Line(CommandIntent.WaitCondition, wait: WaitIntent.Verification,
                    expectedValues: ImmutableArray.Create("Expected1"),
                    readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty)),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(WaitIntent.Verification, verificationWait.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.TextContent, verificationWait.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verificationWait.Classification);

            CommandPreparation verifyText = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty, expectedValues: ImmutableArray.Create("ExpectedA", "ExpectedB"),
                    readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                        ImmutableArray<string>.Empty)),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(WaitIntent.NotAWait, verifyText.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.TextContent, verifyText.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verifyText.Classification);

            CommandPreparation verifyValue = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyProperty,
                    readSelection: new BrowserReadSelection(BrowserReadKind.ControlValue, null, null,
                        ImmutableArray<string>.Empty)),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(BrowserReadKind.ControlValue, verifyValue.Meaning.ReadSelection.Kind);
            Assert.Equal(EffectiveClassification.ContinuationPermitted, verifyValue.Classification);

            ImmutableArray<string> columnsInAuthoredOrder = ImmutableArray.Create("Col1", "Col2");
            CommandPreparation verifyCollection = AuthoredCommandRules.Prepare(
                Line(CommandIntent.VerifyCollection, expectedValues: ImmutableArray.Create("E1", "E2"),
                    collectionRowKey: "42",
                    readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "42",
                        columnsInAuthoredOrder)),
                "s", TimeSpan.FromSeconds(10), "src");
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
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(WaitIntent.NotAWait, enterText.Meaning.WaitIntent);
            Assert.Equal(BrowserReadKind.None, enterText.Meaning.ReadSelection.Kind);
            Assert.False(enterText.Meaning.ReadSelection.Columns.IsDefault);
            Assert.Empty(enterText.Meaning.ReadSelection.Columns);
            Assert.False(enterText.Meaning.OriginalFields.IsDefault);
            Assert.Equal(EffectiveClassification.Blocking, enterText.Classification);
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
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(ConsumedValuesDigest, consumed.Meaning.ProtectedInputDigest);

            //◆ EstablishSession/EndSession consume no authored value at all -- Conducts_PageLifecycle's own
            //◆ OperationBinding digests the empty sequence for both, regardless of whatever ProtectedValue
            //◆ the line happens to author (proved with a nonempty, genuinely unused value below).
            foreach (CommandIntent sessionIntent in new[] { CommandIntent.EstablishSession, CommandIntent.EndSession })
            {
                CommandPreparation sessionLine = AuthoredCommandRules.Prepare(
                    Line(sessionIntent, protectedValue: ""), "s", TimeSpan.FromSeconds(10), "src");
                Assert.Equal(EmptySequenceDigest, sessionLine.Meaning.ProtectedInputDigest);

                CommandPreparation sessionLineWithUnusedValue = AuthoredCommandRules.Prepare(
                    Line(sessionIntent, protectedValue: "remember-me"), "s", TimeSpan.FromSeconds(10), "src");
                Assert.Equal(EmptySequenceDigest, sessionLineWithUnusedValue.Meaning.ProtectedInputDigest);
            }

            //◆ The numeric timeout setting is never folded into the digest, only ProtectedValue/ExpectedValues;
            //◆ SetOperationTimeout is not a session intent, so its present-but-empty ProtectedValue still
            //◆ digests as the one-element empty-payload sequence, not the session's empty sequence.
            CommandPreparation timeoutLine = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromSeconds(5),
                    protectedValue: ""),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(EmptyPayloadDigest, timeoutLine.Meaning.ProtectedInputDigest);
        }

        //◆ 100ms and90s are legal endpoints;99ms/90001ms refuse; reset uses the documented default.
        [Fact]
        public void Prepare_EnforcesTimeoutBoundsAndResetUsingFrozenDefaults()
        {
            CommandPreparation atMinimum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromMilliseconds(100)),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(TimeSpan.FromMilliseconds(100), atMinimum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.None, atMinimum.Refusal);

            CommandPreparation atMaximum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromSeconds(90)),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(TimeSpan.FromSeconds(90), atMaximum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.None, atMaximum.Refusal);

            CommandPreparation belowMinimum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromMilliseconds(99)),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(TimeSpan.FromMilliseconds(99), belowMinimum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.Invalid, belowMinimum.Refusal);

            CommandPreparation aboveMaximum = AuthoredCommandRules.Prepare(
                Line(CommandIntent.SetOperationTimeout, operationTimeout: TimeSpan.FromMilliseconds(90001)),
                "s", TimeSpan.FromSeconds(10), "src");
            Assert.Equal(TimeSpan.FromMilliseconds(90001), aboveMaximum.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.Invalid, aboveMaximum.Refusal);

            //◆ Reset restores exactly the documented 10-second default, never the caller's differing ambient
            //◆ value.
            CommandPreparation reset = AuthoredCommandRules.Prepare(
                Line(CommandIntent.ResetOperationTimeout),
                "s", TimeSpan.FromSeconds(5), "src");
            Assert.Equal(TimeSpan.FromSeconds(10), reset.Meaning.EffectiveTimeout);
            Assert.Equal(RefusalExplanation.None, reset.Refusal);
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
                    target: "https://start.example"), null, TimeSpan.FromSeconds(10), "product-default");
            Assert.Equal("", freshHost.Meaning.SessionId);

            CommandPreparation afterEarlierSession = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EstablishSession, command: "EstablishSession",
                    target: "https://start.example"), "S1", TimeSpan.FromSeconds(10), "product-default");
            Assert.Equal("", afterEarlierSession.Meaning.SessionId);
            //◆ Only the consumed session meaning is canonical; the authored fields stay exactly as authored.
            Assert.Equal("https://start.example", afterEarlierSession.Meaning.OriginalTarget);
            Assert.Equal("EstablishSession", afterEarlierSession.Meaning.OriginalCommand);

            CommandPreparation ending = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EndSession, command: "EndSession", target: ""), "S1",
                TimeSpan.FromSeconds(10), "product-default");
            Assert.Equal("S1", ending.Meaning.SessionId);

            CommandPreparation acting = AuthoredCommandRules.Prepare(
                Line(CommandIntent.EnterText, command: "EnterText", target: "#field", protectedValue: "typed"),
                "S1", TimeSpan.FromSeconds(10), "product-default");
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
        }
    }
}
