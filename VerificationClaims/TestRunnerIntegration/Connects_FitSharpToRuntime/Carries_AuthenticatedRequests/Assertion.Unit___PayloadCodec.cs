//◆ Checks this channel's exact wire grammar bytes, null/present shape, bounds and malformed/trailing refusal.
//◆ Best-known arts: independent golden vectors; adversarial decoder tests.
//◇ Minimal sufficiency: literal wire expectations, not encoder-generated decisive answers.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class PayloadCodecUnitTest
    {
        private static readonly IPayloadCodec Codec = new PayloadCodec(4096);
        private static readonly MonotonicCut SenderCut = new MonotonicCut(111, TimeSpan.FromSeconds(1));
        private static readonly MonotonicCut ReceiverCut = new MonotonicCut(999, TimeSpan.FromSeconds(7));

        [Fact]
        public void Execute_ReadSelectionKeepsEveryFieldAndPresence_AndRefusesMalformedTailBeforeAllocation()
        {
            var selections = new[] { null, BrowserReadSelection.None,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TableRow, " Key \uD800", "", ImmutableArray.Create("Second", "First")),
                new BrowserReadSelection(BrowserReadKind.TableRow, "", null, default(ImmutableArray<string>)),
                new BrowserReadSelection(BrowserReadKind.ChildElementCount, null, null, ImmutableArray<string>.Empty),
                //◇ An absent, an empty and a surrogate-bearing attribute name discriminate the new field's own
                //◇ presence framing from a kind that simply carries none.
                new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, ""),
                new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, " a𐀀-x ") };
            foreach (BrowserReadSelection read in selections)
            {
                var line = new AuthoredLine("a", 1, "same", CommandIntent.VerifyCollection, WaitIntent.NotAWait, null, "#table", "same", ImmutableArray.Create("b", "a"), "g", "p", ImmutableArray.Create("same", "raw"), "", read);
                ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "not-on-wire", line));
                ExecuteRequest found = Codec.DecodeExecute(bytes, "actual-frame-id");
                Assert.NotNull(found);
                Assert.Equal(line.OriginalFields.ToArray(), found.Line.OriginalFields.ToArray());
                if (read == null) Assert.Null(found.Line.ReadSelection);
                else
                {
                    Assert.Equal(read.Kind, found.Line.ReadSelection.Kind);
                    Assert.Equal(read.KeyColumn, found.Line.ReadSelection.KeyColumn);
                    Assert.Equal(read.RowKey, found.Line.ReadSelection.RowKey);
                    Assert.Equal(read.Columns.IsDefault, found.Line.ReadSelection.Columns.IsDefault);
                    if (!read.Columns.IsDefault) Assert.Equal(read.Columns.ToArray(), found.Line.ReadSelection.Columns.ToArray());
                    Assert.Equal(read.AttributeName, found.Line.ReadSelection.AttributeName);
                }
                Assert.False(found.Line.SingleObservationRequested);
                Assert.Equal(MatchRule.OrdinalEquals, found.Line.Match);
                Assert.False(found.Line.Negated);
                Assert.Equal(bytes.Length, new PayloadCodec(bytes.Length).EncodeExecute(new ExecuteRequest(null, "id", line)).Length);
                Assert.True(new PayloadCodec(bytes.Length - 1).EncodeExecute(new ExecuteRequest(null, "id", line)).IsDefault);
            }
            byte[] vector = PayloadVectors.ExecuteTimeout;
            //◇ The selection's own tail -- presence byte, kind, key column, row key, columns and attribute name --
            //◇ followed by this version's three verification inputs and its own trailing pattern-flags
            //◇ presence byte, which are the payload's last seven bytes.
            int selection = vector.Length - 28;
            Assert.Null(Codec.DecodeExecute(Changed(vector, selection, 2), "id"));
            //◆ The kind bound reaches SelectorMatchCount (9). The same far-above reserved code refused
            //◆  everywhere else in this file is outside it too, and stays outside however many kinds are
            //◆  later declared.
            Assert.Null(Codec.DecodeExecute(Changed(vector, selection + 1, UndeclaredKindCode), "id"));
            byte[] oversizedColumns = (byte[])vector.Clone();
            Array.Copy(BitConverter.GetBytes(int.MaxValue), 0, oversizedColumns, oversizedColumns.Length - 15, 4);
            Assert.Null(Codec.DecodeExecute(Of(oversizedColumns), "id"));
            byte[] oversized = (byte[])vector.Clone();
            Array.Copy(BitConverter.GetBytes(int.MaxValue), 0, oversized, oversized.Length - 11, 4);
            Assert.Null(Codec.DecodeExecute(Of(oversized), "id"));
            for (int length = selection; length < vector.Length; length++) Assert.Null(Codec.DecodeExecute(Cut(vector, length), "id"));
            Assert.Null(Codec.DecodeExecute(Extended(vector), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(vector, 0, 1), "id"));
        }

        private static ImmutableArray<byte> Of(byte[] bytes)
        {
            return ImmutableArray.Create(bytes);
        }

        //◆ One property verification carrying these expected values and this pattern vector.
        private static AuthoredLine Flagged(ImmutableArray<string> expected, ImmutableArray<bool> flags)
        {
            return new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t",
                "p", expected, null, null, default(ImmutableArray<string>), null,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                true, MatchRule.OrdinalEquals, false, flags);
        }

        private static ImmutableArray<byte> Changed(byte[] bytes, int at, byte value)
        {
            byte[] copy = (byte[])bytes.Clone();
            copy[at] = value;
            return ImmutableArray.Create(copy);
        }

        private static ImmutableArray<byte> Cut(byte[] bytes, int length)
        {
            byte[] copy = new byte[length];
            Array.Copy(bytes, copy, length);
            return ImmutableArray.Create(copy);
        }

        private static ImmutableArray<byte> Extended(byte[] bytes)
        {
            byte[] copy = new byte[bytes.Length + 1];
            Array.Copy(bytes, copy, bytes.Length);
            return ImmutableArray.Create(copy);
        }

        private static RunActivationRequest Activation(bool acknowledged)
        {
            var predecessor = new RunnerPredecessor(PredecessorStanding.Unreleased, "p", null, null, acknowledged, null);
            return new RunActivationRequest("i", null, false, TimeSpan.Zero, true, 5, null, predecessor, SenderCut);
        }

        [Fact]
        public void EncodeActivate_WritesEveryFieldButTheCut_WithTheAcknowledgementAsAnExplicitByte()
        {
            Assert.Equal(PayloadVectors.ActivateAcknowledged, Codec.EncodeActivate(Activation(true)).ToArray());
            Assert.Equal(PayloadVectors.ActivateUnacknowledged, Codec.EncodeActivate(Activation(false)).ToArray());
        }

        [Fact]
        public void DecodeActivate_ReadsTrueAndFalseAcknowledgementUnchanged_AndTakesTheReceiversCut()
        {
            RunActivationRequest acknowledged = Codec.DecodeActivate(Of(PayloadVectors.ActivateAcknowledged), ReceiverCut);
            Assert.True(acknowledged.Predecessor.ActivationAcknowledged);
            Assert.Equal(PredecessorStanding.Unreleased, acknowledged.Predecessor.Standing);
            Assert.Equal("p", acknowledged.Predecessor.InvocationId);
            Assert.Null(acknowledged.Predecessor.Execution);
            Assert.Null(acknowledged.Predecessor.ReportedTerminalIdentity);
            Assert.Null(acknowledged.Predecessor.Host);
            Assert.Equal("i", acknowledged.InvocationId);
            Assert.Null(acknowledged.ExternalReferences);
            Assert.False(acknowledged.DurationOverridden);
            Assert.True(acknowledged.SoftMaximumOverridden);
            Assert.Equal(5, acknowledged.SoftMaximum);
            Assert.Null(acknowledged.Runner);
            Assert.Equal(ReceiverCut.EntryTimestamp, acknowledged.Cut.EntryTimestamp);
            Assert.Equal(ReceiverCut.Bound, acknowledged.Cut.Bound);
            Assert.False(Codec.DecodeActivate(Of(PayloadVectors.ActivateUnacknowledged), ReceiverCut).Predecessor.ActivationAcknowledged);
        }

        [Fact]
        public void DecodeActivate_RefusesAMissingOrTruncatedAcknowledgement_NeverDefaultingItToFalse()
        {
            Assert.Null(Codec.DecodeActivate(Cut(PayloadVectors.ActivateAcknowledged, PayloadVectors.ActivateAcknowledgementOffset), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Cut(PayloadVectors.ActivateUnacknowledged, PayloadVectors.ActivateAcknowledgementOffset), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, PayloadVectors.ActivateAcknowledgementOffset, 0x02), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Cut(PayloadVectors.ActivateAcknowledged, PayloadVectors.ActivateAcknowledged.Length - 1), ReceiverCut));
        }

        [Fact]
        public void Decode_RefusesAnotherVersion_AnotherTag_TrailingBytes_AndAMissingPayload()
        {
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, 0, 0x01), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, 0, 0x02), ReceiverCut));
            //◆ The version immediately before this one is refused at the head like any other: this channel
            //◆ retains no older grammar, so a peer stating 5 is not read with its own layout and not reinterpreted
            //◆ under this one. One above is refused for the same reason.
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, 0, 0x04), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, 0, 0x05), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, 0, 0x07), ReceiverCut));
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteProbeFull, 0, 0x04), "r"));
            Assert.Null(Codec.DecodeActivate(Of(PayloadVectors.ExecuteTimeout), ReceiverCut));
            Assert.Null(Codec.DecodeExecute(Of(PayloadVectors.ActivateAcknowledged), "r"));
            Assert.Null(Codec.DecodeActivate(Extended(PayloadVectors.ActivateAcknowledged), ReceiverCut));
            Assert.Null(Codec.DecodeEnd(Extended(PayloadVectors.EndR), "r", ReceiverCut));
            Assert.Null(Codec.DecodeEnd(default(ImmutableArray<byte>), "r", ReceiverCut));
            Assert.Null(Codec.DecodeEnd(ImmutableArray<byte>.Empty, "r", ReceiverCut));
        }

        [Fact]
        public void Execute_CarriesTheTypedLine_WithOperationTimeoutPresentOrNull_AndTheFramesRequestId()
        {
            var line = new AuthoredLine("a", 7, "c", CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, TimeSpan.FromMilliseconds(1500), null, "", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            Assert.Equal(PayloadVectors.ExecuteTimeout, Codec.EncodeExecute(new ExecuteRequest(null, "not-on-wire", line)).ToArray());
            ExecuteRequest decoded = Codec.DecodeExecute(Of(PayloadVectors.ExecuteTimeout), "r9");
            Assert.Equal("r9", decoded.RequestId);
            Assert.Null(decoded.Binding);
            Assert.Equal("a", decoded.Line.AuthoredId);
            Assert.Equal(7, decoded.Line.Row);
            Assert.Equal("c", decoded.Line.Command);
            Assert.Equal(CommandIntent.SetOperationTimeout, decoded.Line.Intent);
            Assert.Equal(WaitIntent.NotAWait, decoded.Line.WaitIntent);
            Assert.Equal(TimeSpan.FromMilliseconds(1500), decoded.Line.OperationTimeout);
            Assert.Null(decoded.Line.Target);
            Assert.Equal("", decoded.Line.ProtectedValue);
            Assert.False(decoded.Line.ExpectedValues.IsDefault);
            Assert.Empty(decoded.Line.ExpectedValues);
            Assert.True(decoded.Line.OriginalFields.IsDefault);
            Assert.Null(decoded.Line.CollectionRowKey);
            Assert.Null(Codec.DecodeExecute(Of(PayloadVectors.ExecuteNoTimeout), "r9").Line.OperationTimeout);
        }

        //◆ A code this schema's intent bound does not admit is no intent at all, and a sender may not write one
        //◆ either: the encoder refuses the same range it admits.
        //◇ The sentinel is deliberately far above the bound rather than one past it. It was "one past" before,
        //◇ at the then-maximum, and appending a member made that exact value legal, so the control stopped
        //◇ controlling anything. 255 is reserved by no member and cannot be legalised by an append this schema
        //◇ would survive: a one-byte intent code is written as an int32, so the low byte alone states it.
        private const byte UndeclaredIntentCode = 0xFF;

        //◆ The same kind of sentinel for the read selection's kind bound, and for the same reason: reserved by no
        //◆  member, far above the bound rather than one past it, so appending a kind cannot legalise it.
        private const byte UndeclaredKindCode = 0xFF;

        [Fact]
        public void DecodeExecute_RefusesAnUndeclaredIntent_AndALineTruncatedBeforeItsTimeout()
        {
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteTimeout, PayloadVectors.ExecuteIntentOffset, UndeclaredIntentCode), "r"));
            Assert.Null(Codec.DecodeExecute(Cut(PayloadVectors.ExecuteNoTimeout, PayloadVectors.ExecuteIntentOffset + 8), "r"));
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteNoTimeout, PayloadVectors.ExecuteIntentOffset + 8, 0x02), "r"));
            var undeclared = new AuthoredLine("a", 1, "c", (CommandIntent)UndeclaredIntentCode, WaitIntent.NotAWait, null, "#t", "", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", undeclared)).IsDefault);
            //◆ The last code this schema DOES admit still crosses, so the refusal above is the bound's own and
            //◆ not a refusal of every high code: a control that refused the bound itself would be wrong here.
            var admitted = new AuthoredLine("a", 1, "c", CommandIntent.ReplaceText, WaitIntent.NotAWait, null, "#t", "", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            ImmutableArray<byte> carried = Codec.EncodeExecute(new ExecuteRequest(null, "id", admitted));
            Assert.False(carried.IsDefault);
            Assert.Equal(CommandIntent.ReplaceText, Codec.DecodeExecute(carried, "id").Line.Intent);
        }

        //◆ The two appended intents and the attribute read cross this version whole: the getter's own intent, its
        //◆ Attribute kind and the attribute name arrive exactly as written, and the engine's own point intent is
        //◆ carried rather than refused at the bound.
        //◇ The hand-written vector, not an encoder round trip, is what shows the field's actual place in the
        //◇ frame; the encoder comparison then shows the writer agrees with it.
        [Fact]
        public void Execute_CarriesTheAppendedIntentsAndTheAttributeReadAtTheirExactPlaces()
        {
            var attribute = new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, "data-x");
            var line = new AuthoredLine("a", 7, "c", CommandIntent.ObserveValue, WaitIntent.NotAWait, null, "#t", "data-x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, attribute);
            Assert.Equal(PayloadVectors.ExecuteObserveAttribute, Codec.EncodeExecute(new ExecuteRequest(null, "not-on-wire", line)).ToArray());
            ExecuteRequest decoded = Codec.DecodeExecute(Of(PayloadVectors.ExecuteObserveAttribute), "r9");
            Assert.Equal(CommandIntent.ObserveValue, decoded.Line.Intent);
            Assert.Equal(BrowserReadKind.Attribute, decoded.Line.ReadSelection.Kind);
            Assert.Equal("data-x", decoded.Line.ReadSelection.AttributeName);
            var point = new AuthoredLine("a", 1, "c", CommandIntent.SetVerificationPoint, WaitIntent.NotAWait, null, "", "", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            ImmutableArray<byte> carried = Codec.EncodeExecute(new ExecuteRequest(null, "id", point));
            Assert.False(carried.IsDefault);
            Assert.Equal(CommandIntent.SetVerificationPoint, Codec.DecodeExecute(carried, "id").Line.Intent);

            //◆ The replacing intent crosses too, and adds no field: its whole input is the target and the value
            //◆ every acting line already carries, so a replacing line encodes to exactly a typing line's length
            //◆ with one differing intent code. The first code above it is refused on both sides.
            var replacing = new AuthoredLine("a", 7, "c", CommandIntent.ReplaceText, WaitIntent.NotAWait, null, "#f", "x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            var typing = new AuthoredLine("a", 7, "c", CommandIntent.EnterText, WaitIntent.NotAWait, null, "#f", "x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            ImmutableArray<byte> replaced = Codec.EncodeExecute(new ExecuteRequest(null, "id", replacing));
            ImmutableArray<byte> typed = Codec.EncodeExecute(new ExecuteRequest(null, "id", typing));
            Assert.False(replaced.IsDefault);
            Assert.Equal(typed.Length, replaced.Length);
            Assert.Equal(CommandIntent.ReplaceText, Codec.DecodeExecute(replaced, "id").Line.Intent);
            Assert.Equal(CommandIntent.EnterText, Codec.DecodeExecute(typed, "id").Line.Intent);
            var beyondIntent = new AuthoredLine("a", 7, "c", (CommandIntent)15, WaitIntent.NotAWait, null, "#f", "x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", beyondIntent)).IsDefault);
            Assert.Null(Codec.DecodeExecute(Changed(replaced.ToArray(), PayloadVectors.ExecuteIntentOffset, 15),
                "id"));
        }

        //◆ The three verification inputs cross this version at their own exact places and nondefault values, and
        //◆ the Match code is bounded at EqualsAsciiIgnoreCase on both sides: a sender cannot write a rule its
        //◆ receiver must refuse, and a received code outside the set is no Execute request at all.
        //◇ The hand-written vector, not an encoder round trip, is what pins where the fields sit; the encoder
        //◇ comparison then shows the writer agrees with it. Each corrupted or truncated field is checked at its
        //◇ own offset from the end, so a field silently dropped or reordered would show here.
        [Fact]
        public void Execute_CarriesTheVerificationInputsAtTheirExactPlaces_AndBoundsTheRuleOnBothSides()
        {
            var attribute = new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, "value");
            var line = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "value", ImmutableArray.Create("x"), null, null, default(ImmutableArray<string>), null, attribute, true, MatchRule.Contains, true);
            Assert.Equal(PayloadVectors.ExecuteVerifyNotContains, Codec.EncodeExecute(new ExecuteRequest(null, "not-on-wire", line)).ToArray());
            AuthoredLine decoded = Codec.DecodeExecute(Of(PayloadVectors.ExecuteVerifyNotContains), "r9").Line;
            Assert.Equal(CommandIntent.VerifyProperty, decoded.Intent);
            Assert.True(decoded.SingleObservationRequested);
            Assert.Equal(MatchRule.Contains, decoded.Match);
            Assert.True(decoded.Negated);
            Assert.Equal("x", Assert.Single(decoded.ExpectedValues));
            Assert.Equal("value", decoded.ReadSelection.AttributeName);

            //◆ Every rule crosses, and every one of the four is read back as itself.
            foreach (MatchRule rule in new[] { MatchRule.OrdinalEquals, MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase })
            {
                var each = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "value", ImmutableArray.Create("x"), null, null, default(ImmutableArray<string>), null, attribute, true, rule, false);
                ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", each));
                Assert.False(bytes.IsDefault);
                Assert.Equal(rule, Codec.DecodeExecute(bytes, "id").Line.Match);
            }

            byte[] vector = PayloadVectors.ExecuteVerifyNotContains;
            //◆ A rule code outside the declared set is refused, and so is a noncanonical flag byte.
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - PayloadVectors.ExecuteMatchFromEnd, 4), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - PayloadVectors.ExecuteMatchFromEnd, 0xFF), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - 2, 2), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - 7, 2), "id"));
            //◆ Any truncation inside those seven bytes is no request either.
            for (int length = vector.Length - 7; length < vector.Length; length++)
                Assert.Null(Codec.DecodeExecute(Cut(vector, length), "id"));
            //◆ The writer refuses the same range it admits, so an undeclared rule never reaches the wire.
            var undeclared = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "value", ImmutableArray.Create("x"), null, null, default(ImmutableArray<string>), null, attribute, true, (MatchRule)4, false);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", undeclared)).IsDefault);
        }

        //◆ The pattern-flags tail crosses this version PRESENT, independently of the encoder: two distinct
        //◆ expected values with mixed flags, so the decode assertion shows each flag lands on its own value by
        //◆ content and position, not by coincidence of a single-value vector. No count is serialized beside
        //◆ the two flags: the expected-values count already written for ExpectedValues is the only count on
        //◆ this wire.
        //◇ The hand-written vector, not an encoder round trip, is what pins the presence byte and both flags
        //◇ at their own place; the encoder comparison then shows the writer agrees with it.
        //◇ ExecuteVerifyNotContains is this vector's own byte-for-byte base through the Negated byte, so the
        //◇ exact length delta between the two hand-written vectors -- twelve bytes, not sixteen -- is itself an
        //◇ independent proof that no count precedes or follows the flags; a malformed/truncated present-flags
        //◇ tail is already proved independently of any one vector's identity in
        //◇ Execute_CarriesBothProbeTextsOnlyForAProbeKind_AndRefusesAMissingTruncatedOrWrongKindedOne, so it is
        //◇ not repeated here.
        [Fact]
        public void Execute_CarriesAPresentPatternVectorWithMixedFlagsInExpectedOrder_AndNoSerializedCount()
        {
            var attribute = new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, "value");
            var line = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "value",
                ImmutableArray.Create("^a$", "b"), null, null, default(ImmutableArray<string>), null, attribute, true,
                MatchRule.Contains, true, ImmutableArray.Create(true, false));
            Assert.Equal(PayloadVectors.ExecuteVerifyPatternPair,
                Codec.EncodeExecute(new ExecuteRequest(null, "not-on-wire", line)).ToArray());
            Assert.Equal(PayloadVectors.ExecuteVerifyNotContains.Length + 12, PayloadVectors.ExecuteVerifyPatternPair.Length);
            Assert.Equal(0x01, PayloadVectors.ExecuteVerifyPatternPair[PayloadVectors.ExecuteVerifyPatternPairPresenceOffset]);
            AuthoredLine decoded = Codec.DecodeExecute(Of(PayloadVectors.ExecuteVerifyPatternPair), "r9").Line;
            Assert.Equal(new[] { "^a$", "b" }, decoded.ExpectedValues);
            Assert.False(decoded.ExpectedPatternFlags.IsDefault);
            Assert.Equal(new[] { true, false }, decoded.ExpectedPatternFlags);
        }

        //◆ The two probe texts cross this version at their own exact places, and ONLY where the selection's own
        //◆ kind is a probe: the hand-written probe vector carries them after a null attribute name, while the
        //◆ kind-5 vector written before this version existed still decodes whole, which is what shows no probe
        //◆ text is sought for an older kind. Both probe kinds cross, the kind above them is refused, and a probe
        //◆ side that is missing or truncated is no request rather than a defaulted null.
        //◇ The vector, not an encoder round trip, pins the two fields' place; the encoder comparison then shows
        //◇ the writer agrees. Each refusal is checked at this vector's own recorded probe offset, so a field
        //◇ silently dropped, reordered or made unconditional would show here.
        [Fact]
        public void Execute_CarriesBothProbeTextsOnlyForAProbeKind_AndRefusesAMissingTruncatedOrWrongKindedOne()
        {
            var probe = new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null,
                ImmutableArray<string>.Empty, null, "v", "t");
            var line = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, probe);
            Assert.Equal(PayloadVectors.ExecuteProbeFull, Codec.EncodeExecute(new ExecuteRequest(null, "not-on-wire", line)).ToArray());
            BrowserReadSelection decoded = Codec.DecodeExecute(Of(PayloadVectors.ExecuteProbeFull), "r9").Line.ReadSelection;
            Assert.Equal(BrowserReadKind.TextProbeFull, decoded.Kind);
            Assert.Equal("v", decoded.ProbeValue);
            Assert.Equal("t", decoded.ProbeText);
            Assert.Null(decoded.AttributeName);

            //◆ A kind-5 selection carries neither text and still decodes with nothing left over, so the two
            //◆ fields are conditional in fact and not merely unused.
            BrowserReadSelection older = Codec.DecodeExecute(Of(PayloadVectors.ExecuteObserveAttribute), "r9").Line.ReadSelection;
            Assert.Equal(BrowserReadKind.Attribute, older.Kind);
            Assert.Null(older.ProbeValue);
            Assert.Null(older.ProbeText);

            //◆ The pattern vector crosses this version as one presence flag and then exactly one flag per
            //◆ expected value, with no count beside them: the expected values already carry the one count, so a
            //◆ two-value line's present vector is exactly two bytes longer than its absent one.
            var twoValues = ImmutableArray.Create("^a$", "b");
            AuthoredLine flagged = Flagged(twoValues, ImmutableArray.Create(true, false));
            AuthoredLine plain = Flagged(twoValues, default(ImmutableArray<bool>));
            ImmutableArray<byte> flaggedBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", flagged));
            ImmutableArray<byte> plainBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", plain));
            Assert.False(flaggedBytes.IsDefault);
            Assert.Equal(plainBytes.Length + 2, flaggedBytes.Length);
            AuthoredLine flaggedBack = Codec.DecodeExecute(flaggedBytes, "id").Line;
            Assert.Equal(new[] { true, false }, flaggedBack.ExpectedPatternFlags);
            Assert.Equal<string>(twoValues, flaggedBack.ExpectedValues);
            //◆ A line stating no pattern reads back all-literal, and its own last byte is the absent presence
            //◆ flag: nothing of a pattern is sought in it.
            Assert.True(Codec.DecodeExecute(plainBytes, "id").Line.ExpectedPatternFlags.IsDefault);
            Assert.Equal(0, plainBytes[plainBytes.Length - 1]);

            //◆ A noncanonical flag byte is no request, and so is a vector truncated inside itself.
            byte[] corrupt = flaggedBytes.ToArray();
            corrupt[corrupt.Length - 1] = 2;
            Assert.Null(Codec.DecodeExecute(Of(corrupt), "id"));
            corrupt = flaggedBytes.ToArray();
            corrupt[corrupt.Length - 3] = 2;
            Assert.Null(Codec.DecodeExecute(Of(corrupt), "id"));
            for (int length = flaggedBytes.Length - 3; length < flaggedBytes.Length; length++)
                Assert.Null(Codec.DecodeExecute(Cut(flaggedBytes.ToArray(), length), "id"));
            //◆ Claiming a vector where none follows is a truncated request, not an empty vector.
            byte[] claimed = plainBytes.ToArray();
            claimed[claimed.Length - 1] = 1;
            Assert.Null(Codec.DecodeExecute(Of(claimed), "id"));

            //◆ The writer refuses a vector whose length disagrees with the expected values rather than writing
            //◆ a shape its own reader would have to reject.
            foreach (ImmutableArray<bool> wrong in new[]
            {
                ImmutableArray.Create(true), ImmutableArray.Create(true, false, true),
                ImmutableArray<bool>.Empty
            })
                Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id",
                    Flagged(twoValues, wrong))).IsDefault);

            //◆ A line with NO expected value can state no vector at all, on either side. A present vector there
            //◆ would mark no position: it says nothing, and it is the one shape the record cannot frame, so it
            //◆ is kept out of the system here rather than admitted and then recorded unreadably.
            //◇ The probe line above has no expected value and its own exact vector ends with the absent
            //◇ presence flag, so flipping that single last byte is this shape precisely, at an offset fixed by
            //◇ the layout rather than searched for.
            var noValues = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null,
                "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, probe,
                expectedPatternFlags: ImmutableArray<bool>.Empty);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", noValues)).IsDefault);
            Assert.Equal(0, PayloadVectors.ExecuteProbeFull[PayloadVectors.ExecuteProbeFull.Length - 1]);
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteProbeFull,
                PayloadVectors.ExecuteProbeFull.Length - 1, 0x01), "r9"));

            //◆ The appended selector-count kind crosses this version and adds no field: a counting selection
            //◆ carries not one byte more than any other non-probe kind, so it encodes to the same length as the
            //◆ attribute vector's selection shape and differs from it only in the kind code.
            var countingLine = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray.Create("3"), null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null, ImmutableArray<string>.Empty));
            var textLine = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray.Create("3"), null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty));
            ImmutableArray<byte> countingBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", countingLine));
            ImmutableArray<byte> textBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", textLine));
            Assert.False(countingBytes.IsDefault);
            Assert.Equal(textBytes.Length, countingBytes.Length);
            BrowserReadSelection countedBack = Codec.DecodeExecute(countingBytes, "id").Line.ReadSelection;
            Assert.Equal(BrowserReadKind.SelectorMatchCount, countedBack.Kind);
            Assert.Null(countedBack.AttributeName);
            Assert.Null(countedBack.ProbeValue);
            Assert.Null(countedBack.ProbeText);
            Assert.Equal("3", Assert.Single(Codec.DecodeExecute(countingBytes, "id").Line.ExpectedValues));

            //◆ Both probe kinds cross and are read back as themselves; the first code above them is refused.
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                var each = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "it's", " x"));
                ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", each));
                Assert.False(bytes.IsDefault);
                BrowserReadSelection back = Codec.DecodeExecute(bytes, "id").Line.ReadSelection;
                Assert.Equal(kind, back.Kind);
                //◆ Neither side is quoted, folded or normalized on this wire: an apostrophe and a non-breaking
                //◆ space arrive as the exact code units they were written as.
                Assert.Equal("it's", back.ProbeValue);
                Assert.Equal(" x", back.ProbeText);
            }
            //◆ A code this schema's kind bound does not admit is refused on both sides, and the bound's own last
            //◆ admitted code still crosses, so the refusal is the bound's and not a refusal of every high code.
            //◇ The sentinel is far above the bound, not one past it: it WAS one past, at the then-maximum, and
            //◇ appending a kind made that exact value legal, so the control stopped controlling anything.
            var beyond = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, new BrowserReadSelection((BrowserReadKind)UndeclaredKindCode, null, null, ImmutableArray<string>.Empty));
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", beyond)).IsDefault);
            //◇ The probe vector's own recorded kind offset is used for the decode half, because that offset is
            //◇ fixed by a hand-written vector rather than by whatever an encoder happened to lay out.
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteProbeFull,
                PayloadVectors.ExecuteProbeValueOffset - 20, UndeclaredKindCode), "id"));

            //◆ The writer refuses a probe kind missing either side, so a half predicate never reaches the wire.
            foreach (BrowserReadSelection half in new[]
            {
                new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null, ImmutableArray<string>.Empty, null, null, "t"),
                new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null, ImmutableArray<string>.Empty, null, "v", null)
            })
            {
                var lacking = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, half);
                Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", lacking)).IsDefault);
            }

            byte[] vector = PayloadVectors.ExecuteProbeFull;
            //◆ A null count where a probe side must be is refused, not read as an absent side. Only the count's
            //◆ own four bytes are disturbed, so every other field of the frame still stands.
            byte[] absent = (byte[])vector.Clone();
            for (int at = 0; at < 4; at++) absent[PayloadVectors.ExecuteProbeValueOffset + at] = 0xFF;
            Assert.Null(Codec.DecodeExecute(Of(absent), "id"));
            //◆ Any truncation from the first probe count onward is no request either.
            for (int length = PayloadVectors.ExecuteProbeValueOffset; length < vector.Length; length++)
                Assert.Null(Codec.DecodeExecute(Cut(vector, length), "id"));
            //◆ Turning this selection's kind back to an older one makes its two probe texts the bytes of the
            //◆ fields that follow a selection, so the frame is refused rather than read as an older-kinded
            //◆ selection carrying two ignored fields.
            Assert.Null(Codec.DecodeExecute(Changed(vector, PayloadVectors.ExecuteProbeValueOffset - 20,
                (byte)BrowserReadKind.Attribute), "id"));
        }

        [Fact]
        public void End_CarriesTheBindingAndTheCompletionWitness_AndTakesTheFramesRequestIdAndTheReceiversCut()
        {
            var binding = new ExecutionBinding(new StorageRoot("r"), "e1", "a1");
            Assert.Equal(PayloadVectors.EndR, Codec.EncodeEnd(new EndRequest(binding, "not-on-wire", SenderCut, false)).ToArray());
            EndRequest decoded = Codec.DecodeEnd(Of(PayloadVectors.EndR), "r4", ReceiverCut);
            Assert.Equal("r", decoded.Binding.Root.Identity);
            Assert.Equal("e1", decoded.Binding.ExecutionId);
            Assert.Equal("a1", decoded.Binding.ActivationId);
            Assert.Equal("r4", decoded.RequestId);
            Assert.Equal(ReceiverCut.EntryTimestamp, decoded.Cut.EntryTimestamp);
            Assert.False(decoded.SupportedCompletionFailed);
        }

        //◆ The witness is a canonical required flag: exactly 0 or exactly 1, nothing else, in a payload of exactly
        //◆ the declared length. 0 is the sender's observed no-failure and decodes to false; 1 decodes to true;
        //◆ every other byte, an omitted flag and a trailing byte establish no End request at all, so an absent or
        //◆ malformed statement is never read as either answer.
        //◆ Distinguishing: the six payloads differ only at the witness position or in length, so a decode that
        //◆ accepted any nonzero byte as true, or that defaulted a missing flag, would show here.
        [Fact]
        public void End_CarriesTheCompletionWitnessAsACanonicalFlag_AndRefusesEveryOtherByteOrLength()
        {
            var binding = new ExecutionBinding(new StorageRoot("r"), "e1", "a1");
            Assert.Equal(PayloadVectors.EndRFailed,
                Codec.EncodeEnd(new EndRequest(binding, "not-on-wire", SenderCut, true)).ToArray());
            Assert.False(Codec.DecodeEnd(Of(PayloadVectors.EndR), "r4", ReceiverCut).SupportedCompletionFailed);
            Assert.True(Codec.DecodeEnd(Of(PayloadVectors.EndRFailed), "r4", ReceiverCut).SupportedCompletionFailed);
            //◆ A noncanonical byte is malformed, never a reported failure.
            Assert.Null(Codec.DecodeEnd(Changed(PayloadVectors.EndR, PayloadVectors.EndWitnessOffset, 0x02), "r",
                ReceiverCut));
            Assert.Null(Codec.DecodeEnd(Changed(PayloadVectors.EndR, PayloadVectors.EndWitnessOffset, 0xFF), "r",
                ReceiverCut));
            //◆ Omitted, and one byte beyond the declared length: neither is an End request.
            Assert.Null(Codec.DecodeEnd(Cut(PayloadVectors.EndR, PayloadVectors.EndWitnessOffset), "r",
                ReceiverCut));
            Assert.Null(Codec.DecodeEnd(Extended(PayloadVectors.EndR), "r", ReceiverCut));
        }

        [Fact]
        public void LineAnswer_CarriesUnestablishedByItsExactValue_AndRefusesAnUndeclaredStatus()
        {
            var answer = new LineAnswer(LineStatus.Unestablished, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            Assert.Equal(PayloadVectors.LineUnestablished, Codec.EncodeLineAnswer(answer).ToArray());
            LineAnswer decoded = Codec.DecodeLineAnswer(Of(PayloadVectors.LineUnestablished));
            Assert.Equal(LineStatus.Unestablished, decoded.Status);
            Assert.Equal(ContinuationKind.Stop, decoded.Continuation);
            Assert.Null(decoded.Terminal);
            Assert.Equal(TerminalPersistence.NotApplicable, decoded.Persistence);
            Assert.Null(decoded.ObservedValue);
            Assert.Null(Codec.DecodeLineAnswer(Changed(PayloadVectors.LineUnestablished, 2, 0x09)));
        }

        //◆ The answer's observed value crosses as its own framed text, so an absent value and a present empty one
        //◆ stay distinct over this wire and neither is read as the other.
        //◇ Empty against null is the one discrimination a length-framed text can get wrong, and it is exactly the
        //◇ difference between a read that observed "" and an attribute the element does not set.
        [Fact]
        public void LineAnswer_KeepsAnAbsentObservedValueDistinctFromAnEmptyOne()
        {
            var empty = new LineAnswer(LineStatus.Passed, null, ContinuationKind.Continue, null, TerminalPersistence.NotApplicable, "");
            Assert.Equal(PayloadVectors.LinePassedEmptyValue, Codec.EncodeLineAnswer(empty).ToArray());
            Assert.Equal("", Codec.DecodeLineAnswer(Of(PayloadVectors.LinePassedEmptyValue)).ObservedValue);
            var absent = new LineAnswer(LineStatus.Passed, null, ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
            Assert.Null(Codec.DecodeLineAnswer(Codec.EncodeLineAnswer(absent)).ObservedValue);
            var text = new LineAnswer(LineStatus.Passed, null, ContinuationKind.Continue, null, TerminalPersistence.NotApplicable, " 𐀀 x ");
            Assert.Equal(" 𐀀 x ", Codec.DecodeLineAnswer(Codec.EncodeLineAnswer(text)).ObservedValue);
            Assert.Null(Codec.DecodeLineAnswer(Cut(PayloadVectors.LinePassedEmptyValue, PayloadVectors.LinePassedEmptyValue.Length - 1)));
            Assert.Null(Codec.DecodeLineAnswer(Extended(PayloadVectors.LinePassedEmptyValue)));
        }

        [Fact]
        public void ActivationAnswer_KeepsAnAbsentPolicyDistinctFromAPresentUnavailablePolicy()
        {
            Assert.Null(Codec.DecodeActivationAnswer(Of(PayloadVectors.ActivationPolicyAbsent)).Policy);
            RunActivationAnswer unavailable = Codec.DecodeActivationAnswer(Of(PayloadVectors.ActivationPolicyUnavailable));
            Assert.Equal(FrozenPolicyKind.Unavailable, unavailable.Policy);
            Assert.Equal(RunActivationStatus.Failed, unavailable.Status);
            Assert.Equal(PayloadVectors.ActivationPolicyAbsent, Codec.EncodeActivationAnswer(new RunActivationAnswer(RunActivationStatus.Activated, null, null, RefusalExplanation.None)).ToArray());
            Assert.Equal(PayloadVectors.ActivationPolicyUnavailable, Codec.EncodeActivationAnswer(new RunActivationAnswer(RunActivationStatus.Failed, null, FrozenPolicyKind.Unavailable, RefusalExplanation.None)).ToArray());
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationPolicyAbsent, 7, 0x02)));
        }

        [Fact]
        public void ActivationAnswer_RoundTripsAnAbsentAndAPresentBinding_AndRefusesEveryMalformedShape()
        {
            RunActivationAnswer none = Codec.DecodeActivationAnswer(Of(PayloadVectors.ActivationNoBinding));
            Assert.Equal(RunActivationStatus.Refused, none.Status);
            Assert.Null(none.Binding);
            Assert.Null(none.Policy);
            Assert.Equal(RefusalExplanation.Conflict, none.Refusal);
            Assert.Equal(PayloadVectors.ActivationNoBinding, Codec.EncodeActivationAnswer(none).ToArray());

            RunActivationAnswer bound = Codec.DecodeActivationAnswer(Of(PayloadVectors.ActivationWithBinding));
            Assert.Equal(RunActivationStatus.Uncertain, bound.Status);
            Assert.Equal("r", bound.Binding.Root.Identity);
            Assert.Equal("e", bound.Binding.ExecutionId);
            Assert.Equal("a", bound.Binding.ActivationId);
            Assert.Equal(FrozenPolicyKind.Resolved, bound.Policy);
            Assert.Equal(RefusalExplanation.None, bound.Refusal);
            Assert.Equal(PayloadVectors.ActivationWithBinding, Codec.EncodeActivationAnswer(bound).ToArray());

            RunActivationAnswer rootless = Codec.DecodeActivationAnswer(Codec.EncodeActivationAnswer(new RunActivationAnswer(RunActivationStatus.Failed, new ExecutionBinding(null, "e", "a"), null, RefusalExplanation.None)));
            Assert.Null(rootless.Binding.Root);
            Assert.Equal("e", rootless.Binding.ExecutionId);
            Assert.Null(rootless.Policy);

            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationNoBinding, PayloadVectors.ActivationBindingFlagOffset, 0x02)));
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationBindingFlagOffset, 0x02)));
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationRootFlagOffset, 0x02)));
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationPolicyFlagOffset, 0x02)));
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationExecutionTextOffset + 1, 0x7F)));
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationExecutionTextOffset + 3, 0x80)));
            //◆ One above the status ceiling this schema admits. The ceiling is the enum's last member, so it
            //◆ moves with an appended member and the sentinel moves with it.
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationNoBinding, 2, 0x0A)));
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationNoBinding, 8, 0xFF)));
            Assert.Null(Codec.DecodeActivationAnswer(Cut(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationRootFlagOffset + 1)));
            Assert.Null(Codec.DecodeActivationAnswer(Cut(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationWithBinding.Length - 1)));
            Assert.Null(Codec.DecodeActivationAnswer(Extended(PayloadVectors.ActivationWithBinding)));
            Assert.Null(Codec.DecodeActivationAnswer(Extended(PayloadVectors.ActivationNoBinding)));
            Assert.True(Codec.EncodeActivationAnswer(new RunActivationAnswer((RunActivationStatus)10, null, null, RefusalExplanation.None)).IsDefault);
        }

        //◆ The retryable predecessor-writer answer travels as the ordinary activation answer with its own
        //◆ status code and NOTHING else: absent binding, absent policy, refusal None. The wire layout and every
        //◆ existing code are unchanged, so only the admitted ceiling moved.
        //◇ The expectation is a literal vector rather than an encoder round trip, so an appended member that
        //◇ shifted an existing code or added a field would fail here instead of agreeing with itself.
        [Fact]
        public void ActivationAnswer_CarriesThePredecessorWriterBusyStatusWithNoBindingPolicyOrRefusal()
        {
            byte[] busy = { 0x06, 0x81, 0x09, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
            RunActivationAnswer decoded = Codec.DecodeActivationAnswer(Of(busy));
            Assert.Equal(RunActivationStatus.PredecessorWriterBusy, decoded.Status);
            Assert.Null(decoded.Binding);
            Assert.Null(decoded.Policy);
            Assert.Equal(RefusalExplanation.None, decoded.Refusal);
            Assert.Equal(busy, Codec.EncodeActivationAnswer(decoded).ToArray());
            Assert.Equal(busy, Codec.EncodeActivationAnswer(new RunActivationAnswer(
                RunActivationStatus.PredecessorWriterBusy, null, null, RefusalExplanation.None)).ToArray());
            //◆ Its own frame is the same length as every other null-binding activation answer, so no field was
            //◆ added for it.
            Assert.Equal(PayloadVectors.ActivationNoBinding.Length, busy.Length);
        }

        [Fact]
        public void ReplyKindOf_TellsAResultFromATimeoutNotice_AndRefusesUnknownTagsAndVersions()
        {
            Assert.Equal(ReplyPayloadKind.Result, Codec.ReplyKindOf(Of(PayloadVectors.LineUnestablished)));
            Assert.Equal(ReplyPayloadKind.Result, Codec.ReplyKindOf(Of(PayloadVectors.ActivationPolicyAbsent)));
            Assert.Equal(ReplyPayloadKind.Result, Codec.ReplyKindOf(Of(PayloadVectors.EndOwedTerminalOwed)));
            Assert.Equal(ReplyPayloadKind.Result, Codec.ReplyKindOf(Of(PayloadVectors.ReleasedEmpty)));
            Assert.Equal(ReplyPayloadKind.Timeout, Codec.ReplyKindOf(Of(PayloadVectors.TimeoutUnconfirmed)));
            Assert.Null(Codec.ReplyKindOf(Changed(PayloadVectors.LineUnestablished, 1, 0x85)));
            Assert.Null(Codec.ReplyKindOf(Changed(PayloadVectors.LineUnestablished, 0, 0x01)));
            Assert.Null(Codec.ReplyKindOf(Changed(PayloadVectors.LineUnestablished, 0, 0x02)));
            Assert.Null(Codec.ReplyKindOf(Of(PayloadVectors.EndR)));
            Assert.Null(Codec.ReplyKindOf(default(ImmutableArray<byte>)));
            Assert.Null(Codec.DecodeLineAnswer(Of(PayloadVectors.TimeoutUnconfirmed)));
        }

        [Fact]
        public void TimeoutNotice_RoundsTheLiteralVector_AndCarriesAFullTerminalSnapshotUnchanged()
        {
            TimeoutNotice notice = Codec.DecodeTimeout(Of(PayloadVectors.TimeoutUnconfirmed));
            Assert.Null(notice.Lapsed);
            Assert.Equal(StopStanding.Requested, notice.Stop);
            Assert.Equal(TerminalPersistence.Unconfirmed, notice.Persistence);
            Assert.Null(notice.Terminal);
            Assert.Equal(PayloadVectors.TimeoutUnconfirmed, Codec.EncodeTimeout(new TimeoutNotice(null, StopStanding.Requested, TerminalPersistence.Unconfirmed, null)).ToArray());
            var observed = new ObservationTime("domain-1", true, 42, 43, Disposition.Observed, new DateTimeOffset(2026, 10, 26, 1, 2, 3, TimeSpan.FromHours(2)), new DateTimeOffset(2026, 10, 26, 1, 2, 4, TimeSpan.FromHours(2)), TimeShape.Interval, TimeSpan.FromTicks(10));
            var terminal = new TerminalSnapshot("t-1", TerminalOutcome.Failed, 9, 12, observed, new TerminalBasis(BasisKind.Lifecycle, "f-3"));
            TimeoutNotice full = Codec.DecodeTimeout(Codec.EncodeTimeout(new TimeoutNotice(observed, StopStanding.Observed, TerminalPersistence.Durable, terminal)));
            Assert.Equal("t-1", full.Terminal.Identity);
            Assert.Equal(TerminalOutcome.Failed, full.Terminal.Outcome);
            Assert.Equal(9, full.Terminal.AdmittedThroughSequence);
            Assert.Equal(12, full.Terminal.Revision);
            Assert.Equal(BasisKind.Lifecycle, full.Terminal.Basis.Kind);
            Assert.Equal("f-3", full.Terminal.Basis.FactId);
            Assert.Equal("domain-1", full.Lapsed.ClockDomain);
            Assert.Equal(43, full.Lapsed.ReceiptTick);
            Assert.Equal(observed.UtcBefore, full.Lapsed.UtcBefore);
            Assert.Equal(TimeSpan.FromHours(2), full.Lapsed.UtcAfter.Offset);
            Assert.Equal(TimeShape.Interval, full.Lapsed.Shape);
        }

        [Fact]
        public void EndAndReleaseAnswers_CarryStatusTerminalAndBlockers_KeepingMissingBlockersDistinctFromEmpty()
        {
            EndAnswer end = Codec.DecodeEndAnswer(Of(PayloadVectors.EndOwedTerminalOwed));
            Assert.Equal(EndStatus.Owed, end.Status);
            Assert.Null(end.Terminal);
            Assert.True(end.ReleaseOwed);
            Assert.Equal(new[] { ReleaseBlocker.TerminalOwed }, end.Blockers.ToArray());
            Assert.Equal(PayloadVectors.EndOwedTerminalOwed, Codec.EncodeEndAnswer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray.Create(ReleaseBlocker.TerminalOwed), null)).ToArray());
            ReleaseAnswer released = Codec.DecodeReleaseAnswer(Of(PayloadVectors.ReleasedEmpty));
            Assert.Equal(ReleaseStatus.Released, released.Status);
            Assert.False(released.Blockers.IsDefault);
            Assert.Empty(released.Blockers);
            Assert.True(Codec.DecodeReleaseAnswer(Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed, default(ImmutableArray<ReleaseBlocker>), null))).Blockers.IsDefault);
            Assert.Null(Codec.DecodeEndAnswer(Changed(PayloadVectors.EndOwedTerminalOwed, 12, 0x0A)));
        }

        [Fact]
        public void Activate_RoundsEveryPopulatedField_IncludingNestedProcessScopeAndBinding()
        {
            var host = new ProcessRef(77, new DateTimeOffset(2026, 10, 25, 9, 0, 0, TimeSpan.Zero), new OwnedScope("s-1", OwnedScopeKind.SharedWorker));
            var predecessor = new RunnerPredecessor(PredecessorStanding.Unreleased, "p-1", new ExecutionBinding(new StorageRoot("root"), "e-1", "a-1"), "t-9", true, host);
            var request = new RunActivationRequest("i-1", new ExternalReferences("run", null, "att"), true, TimeSpan.FromSeconds(90), false, 0, new ProcessRef(55, new DateTimeOffset(2026, 10, 25, 8, 0, 0, TimeSpan.Zero), null), predecessor, SenderCut);
            RunActivationRequest decoded = Codec.DecodeActivate(Codec.EncodeActivate(request), ReceiverCut);
            Assert.Equal("i-1", decoded.InvocationId);
            Assert.Equal("run", decoded.ExternalReferences.Run);
            Assert.Null(decoded.ExternalReferences.Test);
            Assert.Equal("att", decoded.ExternalReferences.Attempt);
            Assert.True(decoded.DurationOverridden);
            Assert.Equal(TimeSpan.FromSeconds(90), decoded.Duration);
            Assert.Equal(55, decoded.Runner.Pid);
            Assert.Equal(request.Runner.StartTime.UtcTicks, decoded.Runner.StartTime.UtcTicks);
            Assert.Null(decoded.Runner.Scope);
            Assert.Equal("e-1", decoded.Predecessor.Execution.ExecutionId);
            Assert.Equal("root", decoded.Predecessor.Execution.Root.Identity);
            Assert.Equal("t-9", decoded.Predecessor.ReportedTerminalIdentity);
            Assert.Equal(77, decoded.Predecessor.Host.Pid);
            Assert.Equal("s-1", decoded.Predecessor.Host.Scope.ScopeId);
            Assert.Equal(OwnedScopeKind.SharedWorker, decoded.Predecessor.Host.Scope.Kind);
            Assert.Equal(ReceiverCut.EntryTimestamp, decoded.Cut.EntryTimestamp);
        }

        private static ImmutableArray<byte> Replaced(byte[] bytes, int at, byte[] replacement)
        {
            byte[] copy = (byte[])bytes.Clone();
            Array.Copy(replacement, 0, copy, at, replacement.Length);
            return ImmutableArray.Create(copy);
        }

        private static readonly DateTimeOffset AtPlusOne = new DateTimeOffset(0x900000000L, TimeSpan.FromHours(1));

        [Fact]
        public void AwaitRelease_WritesTheBindingThenTheTerminalIdentity_AndRefusesATruncatedIdentity()
        {
            var binding = new ExecutionBinding(new StorageRoot("r"), "e1", "a1");
            Assert.Equal(PayloadVectors.AwaitReleaseT, Codec.EncodeAwaitRelease(new AwaitReleaseRequest(binding, "t", SenderCut)).ToArray());
            AwaitReleaseRequest decoded = Codec.DecodeAwaitRelease(Of(PayloadVectors.AwaitReleaseT), ReceiverCut);
            Assert.Equal("r", decoded.Binding.Root.Identity);
            Assert.Equal("e1", decoded.Binding.ExecutionId);
            Assert.Equal("a1", decoded.Binding.ActivationId);
            Assert.Equal("t", decoded.TerminalIdentity);
            Assert.Equal(ReceiverCut.EntryTimestamp, decoded.Cut.EntryTimestamp);
            Assert.Null(Codec.DecodeAwaitRelease(Cut(PayloadVectors.AwaitReleaseT, PayloadVectors.AwaitReleaseTerminalIdentityOffset), ReceiverCut));
            Assert.Null(Codec.DecodeAwaitRelease(Cut(PayloadVectors.AwaitReleaseT, PayloadVectors.AwaitReleaseT.Length - 1), ReceiverCut));
        }

        [Fact]
        public void TimeoutNotice_WritesEveryNestedShapeInTheFixedOrder_OfTheHandWrittenVector()
        {
            var lapsed = new ObservationTime("d", true, 3, 4, Disposition.Unavailable, AtPlusOne, new DateTimeOffset(0xA00000000L, TimeSpan.Zero), TimeShape.Interval, TimeSpan.FromTicks(5));
            var terminal = new TerminalSnapshot("t", TerminalOutcome.Interrupted, 6, 7, null, new TerminalBasis(BasisKind.Lifecycle, "f"));
            Assert.Equal(PayloadVectors.TimeoutFull, Codec.EncodeTimeout(new TimeoutNotice(lapsed, StopStanding.Observed, TerminalPersistence.Durable, terminal)).ToArray());
            TimeoutNotice decoded = Codec.DecodeTimeout(Of(PayloadVectors.TimeoutFull));
            Assert.Equal("d", decoded.Lapsed.ClockDomain);
            Assert.True(decoded.Lapsed.SourceKnown);
            Assert.Equal(3, decoded.Lapsed.SourceTick);
            Assert.Equal(4, decoded.Lapsed.ReceiptTick);
            Assert.Equal(Disposition.Unavailable, decoded.Lapsed.UtcDisposition);
            Assert.Equal(0x900000000L, decoded.Lapsed.UtcBefore.Ticks);
            Assert.Equal(TimeSpan.FromHours(1), decoded.Lapsed.UtcBefore.Offset);
            Assert.Equal(0xA00000000L, decoded.Lapsed.UtcAfter.Ticks);
            Assert.Equal(TimeSpan.Zero, decoded.Lapsed.UtcAfter.Offset);
            Assert.Equal(TimeShape.Interval, decoded.Lapsed.Shape);
            Assert.Equal(TimeSpan.FromTicks(5), decoded.Lapsed.Precision);
            Assert.Equal(StopStanding.Observed, decoded.Stop);
            Assert.Equal(TerminalPersistence.Durable, decoded.Persistence);
            Assert.Equal("t", decoded.Terminal.Identity);
            Assert.Equal(TerminalOutcome.Interrupted, decoded.Terminal.Outcome);
            Assert.Equal(6, decoded.Terminal.AdmittedThroughSequence);
            Assert.Equal(7, decoded.Terminal.Revision);
            Assert.Null(decoded.Terminal.Observed);
            Assert.Equal(BasisKind.Lifecycle, decoded.Terminal.Basis.Kind);
            Assert.Equal("f", decoded.Terminal.Basis.FactId);
        }

        [Fact]
        public void Activate_WritesEveryNestedRequestShapeInTheFixedOrder_OfTheHandWrittenVector()
        {
            var runner = new ProcessRef(42, AtPlusOne, new OwnedScope("s", OwnedScopeKind.SharedWorker));
            var predecessor = new RunnerPredecessor(PredecessorStanding.Unreleased, "p", new ExecutionBinding(null, "e", null), "t", true, null);
            var request = new RunActivationRequest("i", new ExternalReferences("a", null, "b"), true, TimeSpan.FromTicks(8), false, 0, runner, predecessor, SenderCut);
            Assert.Equal(PayloadVectors.ActivateFull, Codec.EncodeActivate(request).ToArray());
            RunActivationRequest decoded = Codec.DecodeActivate(Of(PayloadVectors.ActivateFull), ReceiverCut);
            Assert.Equal("a", decoded.ExternalReferences.Run);
            Assert.Null(decoded.ExternalReferences.Test);
            Assert.Equal("b", decoded.ExternalReferences.Attempt);
            Assert.Equal(TimeSpan.FromTicks(8), decoded.Duration);
            Assert.Equal(42, decoded.Runner.Pid);
            Assert.Equal(0x900000000L, decoded.Runner.StartTime.Ticks);
            Assert.Equal(TimeSpan.FromHours(1), decoded.Runner.StartTime.Offset);
            Assert.Equal("s", decoded.Runner.Scope.ScopeId);
            Assert.Equal(OwnedScopeKind.SharedWorker, decoded.Runner.Scope.Kind);
            Assert.Null(decoded.Predecessor.Execution.Root);
            Assert.Equal("e", decoded.Predecessor.Execution.ExecutionId);
            Assert.Null(decoded.Predecessor.Execution.ActivationId);
            Assert.Equal("t", decoded.Predecessor.ReportedTerminalIdentity);
            Assert.Null(decoded.Predecessor.Host);
        }

        //◆ Limit: this proves the decoder refuses these offsets, not which guard refuses them.
        //◇ The DateTimeOffset constructor admits exactly the offsets version 3 admits (whole minutes within +-14 h)
        //◇ and throws ArgumentException otherwise, which the decoder catches, so no byte input reaches ReadMoment's
        //◇ own check alone; that check is redundant with the constructor and no case can discriminate it.
        [Fact]
        public void DecodeActivate_RefusesAnOffsetThatIsNotWholeMinutes_OrBeyondFourteenHours()
        {
            int at = PayloadVectors.ActivateFullRunnerOffsetAt;
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateFull, at, 0x01), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Replaced(PayloadVectors.ActivateFull, at, new byte[] { 0x00, 0x18, 0x82, 0xBA, 0x7D, 0x00, 0x00, 0x00 }), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Replaced(PayloadVectors.ActivateFull, at, new byte[] { 0x00, 0xE8, 0x7D, 0x45, 0x82, 0xFF, 0xFF, 0xFF }), ReceiverCut));
        }

        [Fact]
        public void Encode_AnswersNoPayloadForAnUndeclaredEnumValue_TheSameRangeTheDecoderAdmits()
        {
            Assert.True(Codec.EncodeLineAnswer(new LineAnswer((LineStatus)9, "m", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable)).IsDefault);
            Assert.True(Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray.Create((ReleaseBlocker)(-1)), null)).IsDefault);
            var scoped = new ProcessRef(42, AtPlusOne, new OwnedScope("s", (OwnedScopeKind)2));
            Assert.True(Codec.EncodeActivate(new RunActivationRequest("i", null, false, TimeSpan.Zero, false, 0, scoped, null, SenderCut)).IsDefault);
        }

        [Fact]
        public void Encode_AnswersNoPayload_NeverAnEmptyOne_ForANullValue()
        {
            Assert.True(Codec.EncodeActivate(null).IsDefault);
            Assert.True(Codec.EncodeExecute(null).IsDefault);
            Assert.True(Codec.EncodeEnd(null).IsDefault);
            Assert.True(Codec.EncodeAwaitRelease(null).IsDefault);
            Assert.True(Codec.EncodeActivationAnswer(null).IsDefault);
            Assert.True(Codec.EncodeLineAnswer(null).IsDefault);
            Assert.True(Codec.EncodeEndAnswer(null).IsDefault);
            Assert.True(Codec.EncodeReleaseAnswer(null).IsDefault);
            Assert.True(Codec.EncodeTimeout(null).IsDefault);
        }

        [Fact]
        public void Encode_FillsTheCeilingExactly_AndAnswersNoPayloadOneByteOverIt()
        {
            int length = PayloadVectors.ActivateAcknowledged.Length;
            Assert.Equal(PayloadVectors.ActivateAcknowledged, new PayloadCodec(length).EncodeActivate(Activation(true)).ToArray());
            Assert.True(new PayloadCodec(length - 1).EncodeActivate(Activation(true)).IsDefault);
            var answer = new LineAnswer(LineStatus.Refused, new string('x', 3000), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            Assert.True(Codec.EncodeLineAnswer(answer).IsDefault);
        }

        [Fact]
        public void Decode_RefusesAPayloadOverTheCeiling_AndACountLargerThanTheRemainingBytes()
        {
            int length = PayloadVectors.ActivateAcknowledged.Length;
            Assert.NotNull(new PayloadCodec(length).DecodeActivate(Of(PayloadVectors.ActivateAcknowledged), ReceiverCut));
            Assert.Null(new PayloadCodec(length - 1).DecodeActivate(Of(PayloadVectors.ActivateAcknowledged), ReceiverCut));
            Assert.Null(Codec.DecodeEnd(Changed(PayloadVectors.EndR, 7, 0x7F), "r", ReceiverCut));
            Assert.Null(Codec.DecodeEndAnswer(Changed(PayloadVectors.EndOwedTerminalOwed, 11, 0x7F)));
            Assert.Null(Codec.DecodeEnd(Changed(PayloadVectors.EndR, 4, 0xFE), "r", ReceiverCut));
        }

        [Fact]
        public void ReplyKindOf_ClassifiesTheHeaderOnly_SoTheStrictDecodeStillRefusesAMalformedOrOtherTypedBody()
        {
            Assert.Equal(ReplyPayloadKind.Result, Codec.ReplyKindOf(Cut(PayloadVectors.LineUnestablished, 2)));
            Assert.Null(Codec.DecodeLineAnswer(Cut(PayloadVectors.LineUnestablished, 2)));
            Assert.Equal(ReplyPayloadKind.Result, Codec.ReplyKindOf(Of(PayloadVectors.ActivationPolicyAbsent)));
            Assert.Null(Codec.DecodeLineAnswer(Of(PayloadVectors.ActivationPolicyAbsent)));
            Assert.Equal(ReplyPayloadKind.Timeout, Codec.ReplyKindOf(Cut(PayloadVectors.TimeoutUnconfirmed, 3)));
            Assert.Null(Codec.DecodeTimeout(Cut(PayloadVectors.TimeoutUnconfirmed, 3)));
        }
    }
}
