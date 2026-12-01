//◆ Scope: Checks wire bytes, null/present shapes, bounds and malformed or trailing payload refusal.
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
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Exercise absent, empty and surrogate-bearing attribute names.
                //◇   Because:    The cases distinguish the name's presence framing from a kind that carries no name.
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
            //◇ CiteReliedOnFact:
            //◇   Source:     The independently framed selection tail.
            //◇   Fact:       Presence, kind, key column, row key, columns and attribute name precede the last seven
            //◇               bytes of verification inputs and pattern-flag presence.
            int selection = vector.Length - 28;
            Assert.Null(Codec.DecodeExecute(Changed(vector, selection, 2), "id"));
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Change the header to the version immediately below and above the current one.
            //◇   Because:    The codec refuses either instead of interpreting a different layout or using defaults.
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, 0, 0x0A), ReceiverCut));
            Assert.Null(Codec.DecodeActivate(Changed(PayloadVectors.ActivateAcknowledged, 0, 0x0C), ReceiverCut));
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteProbeFull, 0, 0x0A), "r"));
            Assert.Null(Codec.DecodeActivate(Of(PayloadVectors.ExecuteTimeout), ReceiverCut));
            Assert.Null(Codec.DecodeExecute(Of(PayloadVectors.ActivateAcknowledged), "r"));
            Assert.Null(Codec.DecodeActivate(Extended(PayloadVectors.ActivateAcknowledged), ReceiverCut));
            Assert.Null(Codec.DecodeEnd(Extended(PayloadVectors.EndR), "r", ReceiverCut));
            Assert.Null(Codec.DecodeEnd(default(ImmutableArray<byte>), "r", ReceiverCut));
            Assert.Null(Codec.DecodeEnd(ImmutableArray<byte>.Empty, "r", ReceiverCut));
        }

        [Fact]
        public void Execute_ConciseCommandUsesTheExistingWordAndTargetFields()
        {
            var fields = ImmutableArray.Create("Choose", "Time Mode", "Pay Date Range");
            var line = new AuthoredLine("a", 1, fields[0], CommandIntent.SelectOption, WaitIntent.NotAWait,
                null, fields[1], fields[2], ImmutableArray<string>.Empty, null, null, fields, null, BrowserReadSelection.None);
            ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "sent", line));
            Assert.Equal(11, bytes[0]);
            AuthoredLine received = Codec.DecodeExecute(bytes, "received").Line;
            Assert.Equal("Choose", received.Command);
            Assert.Equal("Time Mode", received.Target);
            Assert.Equal(AccessibleRole.Combobox, AccessibleCommand.FromWord(received.Command).Role);
            Assert.Equal(fields.ToArray(), received.OriginalFields.ToArray());
        }

        [Fact]
        public void Execute_ProfileNameCrossesCurrentVersion_AndOlderPayloadsAreRefused()
        {
            var line = new AuthoredLine("a", 1, "EstablishSession", CommandIntent.EstablishSession,
                WaitIntent.NotAWait, null, "https://start.example/", "sample", ImmutableArray<string>.Empty,
                null, null, ImmutableArray.Create("EstablishSession", "https://start.example/", "sample"),
                null, BrowserReadSelection.None);
            ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "sent", line));
            Assert.Equal(11, bytes[0]);
            ExecuteRequest received = Codec.DecodeExecute(bytes, "received");
            Assert.Equal("sample", received.Line.ProtectedValue);
            Assert.Equal(line.OriginalFields.ToArray(), received.Line.OriginalFields.ToArray());
            Assert.Null(Codec.DecodeExecute(Changed(bytes.ToArray(), 0, 10), "received"));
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use an intent sentinel far above the bound and check both directions.
        //◇   Because:    The previous one-past value became legal after an append. 255 currently fits the low byte of
        //◇               the int32 and remains outside the declared range.
        private const byte UndeclaredIntentCode = 0xFF;

        private const byte UndeclaredKindCode = 0xFF;

        [Fact]
        public void DecodeExecute_RefusesAnUndeclaredIntent_AndALineTruncatedBeforeItsTimeout()
        {
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteTimeout, PayloadVectors.ExecuteIntentOffset, UndeclaredIntentCode), "r"));
            Assert.Null(Codec.DecodeExecute(Cut(PayloadVectors.ExecuteNoTimeout, PayloadVectors.ExecuteIntentOffset + 8), "r"));
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteNoTimeout, PayloadVectors.ExecuteIntentOffset + 8, 0x02), "r"));
            var undeclared = new AuthoredLine("a", 1, "c", (CommandIntent)UndeclaredIntentCode, WaitIntent.NotAWait, null, "#t", "", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", undeclared)).IsDefault);
            var admitted = new AuthoredLine("a", 1, "c", CommandIntent.ReplaceText, WaitIntent.NotAWait, null, "#t", "", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            ImmutableArray<byte> carried = Codec.EncodeExecute(new ExecuteRequest(null, "id", admitted));
            Assert.False(carried.IsDefault);
            Assert.Equal(CommandIntent.ReplaceText, Codec.DecodeExecute(carried, "id").Line.Intent);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the independent literal vectors for the point intent and attribute read.
        //◇   Because:    They distinguish admitted high intents and the exact position of the attribute field. The
        //◇               encoder must match the independent decode control.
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

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Compare ReplaceText, the status check and the typing intent with otherwise identical
            //◇               input.
            //◇   Because:    Each admitted intent changes only its code and length remains equal. The status check's
            //◇               code is the replacing code plus one. A code above all declared intents refuses.
            var replacing = new AuthoredLine("a", 7, "c", CommandIntent.ReplaceText, WaitIntent.NotAWait, null, "#f", "x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            var typing = new AuthoredLine("a", 7, "c", CommandIntent.EnterText, WaitIntent.NotAWait, null, "#f", "x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            var checking = new AuthoredLine("a", 7, "c", CommandIntent.CheckHttpStatus, WaitIntent.NotAWait, null, "#f", "x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            ImmutableArray<byte> replaced = Codec.EncodeExecute(new ExecuteRequest(null, "id", replacing));
            ImmutableArray<byte> typed = Codec.EncodeExecute(new ExecuteRequest(null, "id", typing));
            ImmutableArray<byte> checkedStatus = Codec.EncodeExecute(new ExecuteRequest(null, "id", checking));
            Assert.False(replaced.IsDefault);
            Assert.False(checkedStatus.IsDefault);
            Assert.Equal(typed.Length, replaced.Length);
            Assert.Equal(typed.Length, checkedStatus.Length);
            Assert.Equal(CommandIntent.ReplaceText, Codec.DecodeExecute(replaced, "id").Line.Intent);
            Assert.Equal(CommandIntent.EnterText, Codec.DecodeExecute(typed, "id").Line.Intent);
            ExecuteRequest checkDecoded = Codec.DecodeExecute(checkedStatus, "id");
            Assert.NotNull(checkDecoded);
            Assert.Equal(CommandIntent.CheckHttpStatus, checkDecoded.Line.Intent);
            ExecuteRequest codeDecoded = Codec.DecodeExecute(Changed(replaced.ToArray(),
                PayloadVectors.ExecuteIntentOffset, 15), "id");
            Assert.NotNull(codeDecoded);
            Assert.Equal(CommandIntent.CheckHttpStatus, codeDecoded.Line.Intent);
            var press = new AuthoredLine("a", 7, "Press", CommandIntent.PressKey, WaitIntent.NotAWait, null,
                null, "Tab", ImmutableArray<string>.Empty, null, null, ImmutableArray.Create("Press", "Tab"),
                null, BrowserReadSelection.None);
            Assert.Equal(19, (int)press.Intent);
            AuthoredLine decodedPress = Codec.DecodeExecute(Codec.EncodeExecute(new ExecuteRequest(null, "id", press)), "id").Line;
            Assert.Equal(CommandIntent.PressKey, decodedPress.Intent);
            Assert.Null(decodedPress.Target);
            Assert.Equal("Tab", decodedPress.ProtectedValue);
            Assert.Equal(press.OriginalFields.ToArray(), decodedPress.OriginalFields.ToArray());

            var beyondIntent = new AuthoredLine("a", 7, "c", (CommandIntent)20, WaitIntent.NotAWait, null, "#f", "x", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, BrowserReadSelection.None);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", beyondIntent)).IsDefault);
            Assert.Null(Codec.DecodeExecute(Changed(replaced.ToArray(), PayloadVectors.ExecuteIntentOffset, 20),
                "id"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a literal with three nondefault verification inputs and corrupt their known offsets.
        //◇   Because:    Both directions must agree on field order, Match range and flag validity. An encoder-derived
        //◇               oracle could share the same bug.
        [Fact]
        public void Execute_ServerMethodCrossesOnlyForASend_AndRequiresAClosedNonemptyCode()
        {
            const string body = "{\"fixture\":1}";
            var send = new AuthoredLine("a", 2, "SendRequest", CommandIntent.SendRequest, WaitIntent.NotAWait,
                null, "/api/save", body, ImmutableArray<string>.Empty, null, null,
                ImmutableArray.Create("SendRequest", "POST", "/api/save", "[body withheld]"), null,
                BrowserReadSelection.None, serverMethod: ServerRequestMethod.Post);
            ImmutableArray<byte> payload = Codec.EncodeExecute(new ExecuteRequest(null, "id", send));
            Assert.False(payload.IsDefault);
            Assert.Equal(11, (int)payload[0]);
            AuthoredLine copy = Codec.DecodeExecute(payload, "id").Line;
            Assert.Equal(ServerRequestMethod.Post, copy.ServerMethod);
            Assert.Equal(body, copy.ProtectedValue);
            Assert.Equal(send.OriginalFields.ToArray(), copy.OriginalFields.ToArray());

            byte[] bytes = payload.ToArray();
            Assert.Null(Codec.DecodeExecute(Cut(bytes, bytes.Length - 4), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(bytes, bytes.Length - 4, 0), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(bytes, bytes.Length - 4, 7), "id"));
            var wrong = new AuthoredLine("b", 3, "CheckAnswer", CommandIntent.CheckAnswer, WaitIntent.NotAWait,
                null, null, "", ImmutableArray.Create("200"), null, null, default(ImmutableArray<string>), null,
                BrowserReadSelection.None, serverMethod: ServerRequestMethod.Post);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", wrong)).IsDefault);
        }

        [Fact]
        public void Execute_CarriesWaitTermsOnlyForWaitUntil_AndRefusesATruncatedRefresh()
        {
            var options = new WaitUntilOptions(TimeSpan.FromSeconds(110), "#failure", TimeSpan.FromSeconds(3));
            AuthoredLine Line(CommandIntent intent, WaitUntilOptions terms) => new AuthoredLine("a", 2, "WaitUntil",
                intent, WaitIntent.Verification, null, "#ready", "", ImmutableArray<string>.Empty, "g", "p",
                ImmutableArray.Create("WaitUntil", "#ready", "110000", "#failure", "3000"), null,
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                waitUntil: terms);

            ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", Line(CommandIntent.WaitUntil, options)));
            Assert.False(bytes.IsDefault);
            WaitUntilOptions copy = Codec.DecodeExecute(bytes, "id").Line.WaitUntil;
            Assert.Equal(options.Limit, copy.Limit);
            Assert.Equal(options.FailureTarget, copy.FailureTarget);
            Assert.Equal(options.RefreshInterval, copy.RefreshInterval);
            Assert.Null(Codec.DecodeExecute(Cut(bytes.ToArray(), bytes.Length - 1), "id"));
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", Line(CommandIntent.WaitCondition, options))).IsDefault);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", Line(CommandIntent.WaitUntil, null))).IsDefault);

            var zeroRefresh = new WaitUntilOptions(options.Limit, options.FailureTarget, TimeSpan.Zero);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", Line(CommandIntent.WaitUntil, zeroRefresh))).IsDefault);
        }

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

            foreach (MatchRule rule in new[] { MatchRule.OrdinalEquals, MatchRule.Contains, MatchRule.StartsWith,
                MatchRule.EqualsAsciiIgnoreCase })
            {
                var each = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "value", ImmutableArray.Create("x"), null, null, default(ImmutableArray<string>), null, attribute, true, rule, false);
                ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", each));
                Assert.False(bytes.IsDefault);
                Assert.Equal(rule, Codec.DecodeExecute(bytes, "id").Line.Match);
            }

            byte[] vector = PayloadVectors.ExecuteVerifyNotContains;
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - PayloadVectors.ExecuteMatchFromEnd, 4), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - PayloadVectors.ExecuteMatchFromEnd, 0xFF), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - 2, 2), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(vector, vector.Length - 7, 2), "id"));
            for (int length = vector.Length - 7; length < vector.Length; length++)
                Assert.Null(Codec.DecodeExecute(Cut(vector, length), "id"));
            var undeclared = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "value", ImmutableArray.Create("x"), null, null, default(ImmutableArray<string>), null, attribute, true, (MatchRule)4, false);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", undeclared)).IsDefault);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a literal two-value mixed pattern vector and compare its length with the independent
        //◇               non-pattern base.
        //◇   Because:    The expected-value texts add ten bytes and the flags two. The 12-byte delta leaves no separate
        //◇               count. Decode ties each flag to its own value and Encode must match.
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

        private static AuthoredLine Activation(ExpectedRequest declared, CommandIntent intent = CommandIntent.ActivateTarget)
        {
            return new AuthoredLine("a", 7, "c", intent, WaitIntent.NotAWait, null, "#save", "",
                ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null,
                BrowserReadSelection.None, expectedRequest: declared);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare a declared activation with the same line undeclared by an independently counted
        //◇               length, then corrupt and cut the tail.
        //◇   Because:    Only an activation carries the presence byte, so every other line and every existing vector
        //◇               keeps its bytes. Presence 1, three texts of 4, 21 and 9 code units, status 4, ticks 8 and an
        //◇               empty body-path count 4 give 96 bytes over the undeclared line's own presence byte.
        [Fact]
        public void Execute_CarriesADeclaredRequestOnlyBehindAnActivationsPresenceByte_AndRefusesItElsewhere()
        {
            var declared = new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                TimeSpan.FromMilliseconds(1500));
            ImmutableArray<byte> plain = Codec.EncodeExecute(new ExecuteRequest(null, "id", Activation(null)));
            ImmutableArray<byte> carried = Codec.EncodeExecute(new ExecuteRequest(null, "id", Activation(declared)));
            Assert.False(plain.IsDefault);
            Assert.False(carried.IsDefault);
            Assert.Equal(0x00, plain[plain.Length - 1]);
            Assert.Equal(plain.Length + 96, carried.Length);
            Assert.Equal(0x01, carried[plain.Length - 1]);
            Assert.Null(Codec.DecodeExecute(plain, "id").Line.ExpectedRequest);
            ExpectedRequest back = Codec.DecodeExecute(carried, "id").Line.ExpectedRequest;
            Assert.NotNull(back);
            Assert.Equal("POST", back.Method);
            Assert.Equal("http://127.0.0.1:4100", back.Origin);
            Assert.Equal("/api/save", back.Path);
            Assert.Equal(201, back.Status);
            Assert.Equal(TimeSpan.FromMilliseconds(1500), back.CloseAfter);

            byte[] bytes = carried.ToArray();
            Assert.Null(Codec.DecodeExecute(Changed(bytes, plain.Length - 1, 2), "id"));
            Assert.Null(Codec.DecodeExecute(Changed(plain.ToArray(), plain.Length - 1, 1), "id"));
            for (int length = plain.Length - 1; length < bytes.Length; length++)
                Assert.Null(Codec.DecodeExecute(Cut(bytes, length), "id"));
            Assert.Null(Codec.DecodeExecute(Extended(bytes), "id"));
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id",
                Activation(declared, CommandIntent.EnterText))).IsDefault);
            ImmutableArray<byte> typing = Codec.EncodeExecute(new ExecuteRequest(null, "id",
                Activation(null, CommandIntent.EnterText)));
            Assert.Equal(plain.Length - 1, typing.Length);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Carry two body paths beside their protected expected values, then damage the path count.
        //◇   Because:    The values ride the existing protected expected-value list, so only the paths extend the
        //◇               declaration; a count beyond the remaining bytes must refuse before allocation.
        [Fact]
        public void Execute_CarriesDeclaredBodyPathsInOrder_BesideTheirProtectedValues_AndRefusesADamagedPathCount()
        {
            var declared = new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                TimeSpan.FromMilliseconds(1500), ImmutableArray.Create("filters.status", "page"));
            var line = new AuthoredLine("a", 7, "c", CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, "#save",
                "", ImmutableArray.Create("\"open\"", "2"), null, null, default(ImmutableArray<string>), null,
                BrowserReadSelection.None, expectedRequest: declared);
            ImmutableArray<byte> carried = Codec.EncodeExecute(new ExecuteRequest(null, "id", line));
            Assert.Equal(11, carried[0]);
            AuthoredLine back = Codec.DecodeExecute(carried, "id").Line;
            Assert.Equal(new[] { "filters.status", "page" }, back.ExpectedRequest.BodyFields.ToArray());
            Assert.Equal(new[] { "\"open\"", "2" }, back.ExpectedValues.ToArray());
            Assert.Equal(201, back.ExpectedRequest.Status);

            byte[] bytes = carried.ToArray();
            byte[] path = System.Text.Encoding.Unicode.GetBytes("filters.status");
            int at = 0;
            while (at + path.Length <= bytes.Length && !path.Select((b, i) => bytes[at + i] == b).All(x => x)) at++;
            int count = at - 8;
            Assert.Equal(2, BitConverter.ToInt32(bytes, count));
            foreach (int damaged in new[] { -1, 3, int.MaxValue })
            {
                byte[] changed = (byte[])bytes.Clone();
                BitConverter.GetBytes(damaged).CopyTo(changed, count);
                Assert.Null(Codec.DecodeExecute(Of(changed), "id"));
            }
            Assert.Null(Codec.DecodeExecute(Changed(bytes, 0, 10), "id"));
        }

        [Fact]
        public void Execute_CarriesPatternFlagsForTheirExpectedPositions_AndRefusesMalformedVectors()
        {
            var probe = new BrowserReadSelection(BrowserReadKind.TextProbeFull, null, null,
                ImmutableArray<string>.Empty, null, "v", "t");
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Compare absent and present flags over the same two expected values.
            //◇   Because:    The present case is exactly two bytes longer. The expected-value count controls the flags.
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
            Assert.True(Codec.DecodeExecute(plainBytes, "id").Line.ExpectedPatternFlags.IsDefault);
            Assert.Equal(0, plainBytes[plainBytes.Length - 1]);

            byte[] corrupt = flaggedBytes.ToArray();
            corrupt[corrupt.Length - 1] = 2;
            Assert.Null(Codec.DecodeExecute(Of(corrupt), "id"));
            corrupt = flaggedBytes.ToArray();
            corrupt[corrupt.Length - 3] = 2;
            Assert.Null(Codec.DecodeExecute(Of(corrupt), "id"));
            for (int length = flaggedBytes.Length - 3; length < flaggedBytes.Length; length++)
                Assert.Null(Codec.DecodeExecute(Cut(flaggedBytes.ToArray(), length), "id"));
            byte[] claimed = plainBytes.ToArray();
            claimed[claimed.Length - 1] = 1;
            Assert.Null(Codec.DecodeExecute(Of(claimed), "id"));

            foreach (ImmutableArray<bool> wrong in new[]
            {
                ImmutableArray.Create(true), ImmutableArray.Create(true, false, true),
                ImmutableArray<bool>.Empty
            })
                Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id",
                    Flagged(twoValues, wrong))).IsDefault);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Flip the last presence byte of the literal no-expected-values probe.
            //◇   Because:    Both codec directions refuse a present vector with zero positions.
            var noValues = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null,
                "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, probe,
                expectedPatternFlags: ImmutableArray<bool>.Empty);
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", noValues)).IsDefault);
            Assert.Equal(0, PayloadVectors.ExecuteProbeFull[PayloadVectors.ExecuteProbeFull.Length - 1]);
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteProbeFull,
                PayloadVectors.ExecuteProbeFull.Length - 1, 0x01), "r9"));
        }

        [Fact]
        public void Execute_CarriesSelectorCountWithoutExtraFields()
        {
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Compare the selector-count selection with the same-shaped text-content selection.
            //◇   Because:    These selections differ only in kind code and add no field.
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
        }

        [Fact]
        public void Execute_CarriesBooleanStateReadsWithoutExtraFields_AndRefusesAnUnknownKind()
        {
            var textLine = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray.Create("3"), null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty));
            ImmutableArray<byte> textBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", textLine));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Round-trip the boolean states beside the text read, then refuse an unknown kind.
            //◇   Because:    The kind range is closed, and none of these states adds a field.
            Assert.Equal(10, (int)BrowserReadKind.DisabledState);
            Assert.Equal(11, (int)BrowserReadKind.FocusedState);
            Assert.Equal(12, (int)BrowserReadKind.CheckedState);
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.DisabledState, BrowserReadKind.FocusedState,
                BrowserReadKind.CheckedState })
            {
                var stateLine = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null,
                    "#t", "p", ImmutableArray.Create("3"), null, null, default(ImmutableArray<string>), null,
                    new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty));
                ImmutableArray<byte> stateBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", stateLine));
                Assert.False(stateBytes.IsDefault);
                Assert.Equal(textBytes.Length, stateBytes.Length);
                BrowserReadSelection stateBack = Codec.DecodeExecute(stateBytes, "id").Line.ReadSelection;
                Assert.Equal(kind, stateBack.Kind);
                Assert.Null(stateBack.AttributeName);
                Assert.Null(stateBack.ProbeValue);
            }
            var pastState = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray.Create("3"), null, null, default(ImmutableArray<string>), null, new BrowserReadSelection((BrowserReadKind)14, null, null, ImmutableArray<string>.Empty));
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", pastState)).IsDefault);
        }

        [Fact]
        public void Execute_CarriesTheSelectedOptionSelectorAndRefusesItsAbsence()
        {
            foreach (string option in new[] { "role=option[selected=true]", null })
            {
                var selection = new BrowserReadSelection(BrowserReadKind.SelectedOptionMatchCount, null, null,
                    ImmutableArray<string>.Empty, keyElement: option);
                var line = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null,
                    "#choice", "p", ImmutableArray.Create("1"), null, null, default(ImmutableArray<string>), null, selection);
                ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", line));
                Assert.Equal(option == null, bytes.IsDefault);
                if (option != null)
                {
                    Assert.Equal(13, (int)BrowserReadKind.SelectedOptionMatchCount);
                    Assert.Equal(option, Codec.DecodeExecute(bytes, "id").Line.ReadSelection.KeyElement);
                }
            }
        }

        [Fact]
        public void Execute_CarriesTheKeyElementForATableRowAndRefusesItForText()
        {
            var textLine = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray.Create("3"), null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty));
            ImmutableArray<byte> textBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", textLine));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Round-trip a row keyed by element, then refuse a key element on a text selection.
            //◇   Because:    Only a table row carries key element text.
            var keyedLine = new AuthoredLine("a", 7, "c", CommandIntent.VerifyCollection, WaitIntent.NotAWait, null, "#t", "k", ImmutableArray.Create("v"), null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(BrowserReadKind.TableRow, "Id", null, ImmutableArray.Create("Name"), keyElement: "text=\"Ada\""));
            ImmutableArray<byte> keyedBytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", keyedLine));
            Assert.False(keyedBytes.IsDefault);
            BrowserReadSelection keyedBack = Codec.DecodeExecute(keyedBytes, "id").Line.ReadSelection;
            Assert.Equal(BrowserReadKind.TableRow, keyedBack.Kind);
            Assert.Equal("Id", keyedBack.KeyColumn);
            Assert.Null(keyedBack.RowKey);
            Assert.Equal("text=\"Ada\"", keyedBack.KeyElement);
            Assert.Equal(new[] { "Name" }, keyedBack.Columns.ToArray());
            Assert.Null(Codec.DecodeExecute(textBytes, "id").Line.ReadSelection.KeyElement);
            var misplacedKey = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray.Create("3"), null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty, keyElement: "k"));
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", misplacedKey)).IsDefault);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare independent probe and attribute vectors, corrupting the probe's known offsets.
        //◇   Because:    Probe texts follow the attribute slot only for probe kinds. A dropped, reordered,
        //◇               unconditional, missing or truncated field changes the expected decode.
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

            BrowserReadSelection attribute = Codec.DecodeExecute(Of(PayloadVectors.ExecuteObserveAttribute), "r9").Line.ReadSelection;
            Assert.Equal(BrowserReadKind.Attribute, attribute.Kind);
            Assert.Null(attribute.ProbeValue);
            Assert.Null(attribute.ProbeText);

            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                var each = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, "it's", " x"));
                ImmutableArray<byte> bytes = Codec.EncodeExecute(new ExecuteRequest(null, "id", each));
                Assert.False(bytes.IsDefault);
                BrowserReadSelection back = Codec.DecodeExecute(bytes, "id").Line.ReadSelection;
                Assert.Equal(kind, back.Kind);
                Assert.Equal("it's", back.ProbeValue);
                Assert.Equal(" x", back.ProbeText);
            }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Pair a sentinel far above the kind bound with its current last admitted value.
            //◇   Because:    The control distinguishes a real range check from refusal of every high value. The older
            //◇               one-past sentinel became legal when a kind was appended.
            var beyond = new AuthoredLine("a", 7, "c", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#t", "p", ImmutableArray<string>.Empty, null, null, default(ImmutableArray<string>), null, new BrowserReadSelection((BrowserReadKind)UndeclaredKindCode, null, null, ImmutableArray<string>.Empty));
            Assert.True(Codec.EncodeExecute(new ExecuteRequest(null, "id", beyond)).IsDefault);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the literal vector's recorded kind offset.
            //◇   Because:    The decoder control stays independent of encoder field placement.
            Assert.Null(Codec.DecodeExecute(Changed(PayloadVectors.ExecuteProbeFull,
                PayloadVectors.ExecuteProbeValueOffset - 20, UndeclaredKindCode), "id"));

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
            byte[] absent = (byte[])vector.Clone();
            for (int at = 0; at < 4; at++) absent[PayloadVectors.ExecuteProbeValueOffset + at] = 0xFF;
            Assert.Null(Codec.DecodeExecute(Of(absent), "id"));
            for (int length = PayloadVectors.ExecuteProbeValueOffset; length < vector.Length; length++)
                Assert.Null(Codec.DecodeExecute(Cut(vector, length), "id"));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Change the probe's kind to an ordinary attribute without changing its bytes.
            //◇   Because:    The displaced probe texts must cause refusal rather than becoming silently ignored fields.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Vary only the required End witness byte and the frame length.
        //◇   Because:    Literal 0 and 1 must preserve distinct End requests. Refuse noncanonical, missing and extra
        //◇               bytes instead of defaulting the failure witness.
        [Fact]
        public void End_CarriesTheCompletionWitnessAsACanonicalFlag_AndRefusesEveryOtherByteOrLength()
        {
            var binding = new ExecutionBinding(new StorageRoot("r"), "e1", "a1");
            Assert.Equal(PayloadVectors.EndRFailed,
                Codec.EncodeEnd(new EndRequest(binding, "not-on-wire", SenderCut, true)).ToArray());
            Assert.False(Codec.DecodeEnd(Of(PayloadVectors.EndR), "r4", ReceiverCut).SupportedCompletionFailed);
            Assert.True(Codec.DecodeEnd(Of(PayloadVectors.EndRFailed), "r4", ReceiverCut).SupportedCompletionFailed);
            Assert.Null(Codec.DecodeEnd(Changed(PayloadVectors.EndR, PayloadVectors.EndWitnessOffset, 0x02), "r",
                ReceiverCut));
            Assert.Null(Codec.DecodeEnd(Changed(PayloadVectors.EndR, PayloadVectors.EndWitnessOffset, 0xFF), "r",
                ReceiverCut));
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare an absent observed value with a present empty one.
        //◇   Because:    The wire must distinguish an unset attribute from an observation of empty text.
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
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationNoBinding, 2, 0x0A)));
            Assert.Null(Codec.DecodeActivationAnswer(Changed(PayloadVectors.ActivationNoBinding, 8, 0xFF)));
            Assert.Null(Codec.DecodeActivationAnswer(Cut(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationRootFlagOffset + 1)));
            Assert.Null(Codec.DecodeActivationAnswer(Cut(PayloadVectors.ActivationWithBinding, PayloadVectors.ActivationWithBinding.Length - 1)));
            Assert.Null(Codec.DecodeActivationAnswer(Extended(PayloadVectors.ActivationWithBinding)));
            Assert.Null(Codec.DecodeActivationAnswer(Extended(PayloadVectors.ActivationNoBinding)));
            Assert.True(Codec.EncodeActivationAnswer(new RunActivationAnswer((RunActivationStatus)10, null, null, RefusalExplanation.None)).IsDefault);
        }

        [Fact]
        public void ActivationAnswer_CarriesThePredecessorWriterBusyStatusWithNoBindingPolicyOrRefusal()
        {
            byte[] busy = { 0x0B, 0x81, 0x09, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
            RunActivationAnswer decoded = Codec.DecodeActivationAnswer(Of(busy));
            Assert.Equal(RunActivationStatus.PredecessorWriterBusy, decoded.Status);
            Assert.Null(decoded.Binding);
            Assert.Null(decoded.Policy);
            Assert.Equal(RefusalExplanation.None, decoded.Refusal);
            Assert.Equal(busy, Codec.EncodeActivationAnswer(decoded).ToArray());
            Assert.Equal(busy, Codec.EncodeActivationAnswer(new RunActivationAnswer(
                RunActivationStatus.PredecessorWriterBusy, null, null, RefusalExplanation.None)).ToArray());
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
            Assert.Null(released.Terminal);
            Assert.False(released.Blockers.IsDefault);
            Assert.Empty(released.Blockers);
            Assert.True(Codec.DecodeReleaseAnswer(Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed, default(ImmutableArray<ReleaseBlocker>), null))).Blockers.IsDefault);
            Assert.Null(Codec.DecodeEndAnswer(Changed(PayloadVectors.EndOwedTerminalOwed, 12, 0x0A)));
        }

        [Fact]
        public void ReleaseAnswer_RoundTripsTheAcceptedTerminal_AndRefusesThePreviousWireVersion()
        {
            var terminal = new TerminalSnapshot("release-terminal", TerminalOutcome.Interrupted, 6, 7, null,
                new TerminalBasis(BasisKind.Lifecycle, "release-basis"));
            ImmutableArray<byte> payload = Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Released,
                ImmutableArray<ReleaseBlocker>.Empty, null, terminal));
            ReleaseAnswer released = Codec.DecodeReleaseAnswer(payload);
            Assert.NotNull(released);
            Assert.NotNull(released.Terminal);
            Assert.Equal(terminal.Identity, released.Terminal.Identity);
            Assert.Equal(terminal.Outcome, released.Terminal.Outcome);
            Assert.Equal(terminal.Revision, released.Terminal.Revision);
            Assert.Equal(terminal.AdmittedThroughSequence, released.Terminal.AdmittedThroughSequence);
            Assert.Equal(terminal.Basis.Kind, released.Terminal.Basis.Kind);
            Assert.Equal(terminal.Basis.FactId, released.Terminal.Basis.FactId);
            Assert.Null(Codec.DecodeReleaseAnswer(Changed(payload.ToArray(), 0, 10)));
            ReleaseAnswer owed = Codec.DecodeReleaseAnswer(Codec.EncodeReleaseAnswer(
                new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray<ReleaseBlocker>.Empty, null)));
            Assert.Null(owed.Terminal);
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

        //◆ Scope:
        //◆   Covers:     Refusal of the invalid wire offsets.
        //◆   Excludes:   Which guard rejected them.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the proof at decoder refusal.
        //◇   Because:    DateTimeOffset already rejects nonminute offsets and offsets outside ±14 hours, so the same
        //◇               invalid bytes cannot isolate ReadMoment's check.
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
