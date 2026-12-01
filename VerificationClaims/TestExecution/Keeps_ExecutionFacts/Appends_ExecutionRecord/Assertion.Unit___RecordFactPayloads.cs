//◆ Scope: Checks command, lifecycle and evidence payload encoding, decoding and the codes this layout admits.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    public sealed class RecordFactPayloadsTest
    {

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Round-trip a keyed and a whole-cell table row through the current builder and decoder.
        //◇   Because:    Only a table row carries the key element, and a keyed row carries no RowKey.
        [Fact]
        public void KeyElement_RoundTripsForATableRow_AndTheWriterRefusesItOnAnyOtherKind()
        {
            var arrangement = new RecordCourseArrangement("format-key-element");
            arrangement.Run(() =>
            {
                foreach (string rowKey in new[] { null, "row-3" })
                {
                    string keyElement = rowKey == null ? "text=\"Ada\"" : null;
                    CommandAdmission admission = arrangement.CollectingAdmission("adm-key", 1L, "#grid",
                        new BrowserReadSelection(BrowserReadKind.TableRow, "Id", rowKey, ImmutableArray.Create("Name"),
                            keyElement: keyElement));
                    RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(Built(admission), 1L);
                    Assert.True(decoded.Valid);
                    BrowserReadSelection back = decoded.Fact.Command.Admission.Meaning.ReadSelection;
                    Assert.Equal(BrowserReadKind.TableRow, back.Kind);
                    Assert.Equal("Id", back.KeyColumn);
                    Assert.Equal(rowKey, back.RowKey);
                    Assert.Equal(keyElement, back.KeyElement);
                    Assert.Equal(new[] { "Name" }, back.Columns);
                }
                CommandAdmission misplaced = arrangement.CollectingAdmission("adm-bad", 1L, "#grid",
                    new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, "id",
                        keyElement: "text=\"Ada\""));
                Assert.Throws<InvalidDataException>(() => Built(misplaced));
            });
        }

        //◆ Scope:
        //◆   Covers:     A read-selection kind code above this layout's own range, written past the encoder and
        //◆               refused by the decoder.
        //◆   Excludes:   Which kinds the browser owner may author.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Author the illegal code through a Value rather than by splicing bytes.
        //◇   Because:    The encoder writes the kind unchecked, so the Value supplies the exact out-of-range code
        //◇               without this case reimplementing the payload layout to find its offset.
        [Fact]
        public void DecodeCommand_RefusesAReadSelectionKindCodeBeyondThisLayoutsRange()
        {
            var arrangement = new RecordCourseArrangement("format-kind-bound");
            arrangement.Run(() =>
            {
                CommandAdmission admitted = arrangement.CollectingAdmission("adm-kind", 1L, "#grid",
                    new BrowserReadSelection(BrowserReadKind.FocusedState, null, null,
                        ImmutableArray<string>.Empty));
                Assert.True(RecordFactPayloads.DecodeCommand(Built(admitted), 1L).Valid);

                CommandAdmission checkedState = arrangement.CollectingAdmission("adm-checked", 1L, "#choice",
                    new BrowserReadSelection(BrowserReadKind.CheckedState, null, null,
                        ImmutableArray<string>.Empty));
                RecordedCommandDecode checkedBack = RecordFactPayloads.DecodeCommand(Built(checkedState), 1L);
                Assert.True(checkedBack.Valid);
                Assert.Equal(BrowserReadKind.CheckedState, checkedBack.Fact.Command.Admission.Meaning.ReadSelection.Kind);

                const string option = "role=option[selected=true]";
                CommandAdmission choice = arrangement.CollectingAdmission("adm-choice", 1L, "#choice",
                    new BrowserReadSelection(BrowserReadKind.SelectedOptionMatchCount, null, null,
                        ImmutableArray<string>.Empty, keyElement: option));
                RecordedCommandDecode choiceBack = RecordFactPayloads.DecodeCommand(Built(choice), 1L);
                Assert.True(choiceBack.Valid);
                Assert.Equal(option, choiceBack.Fact.Command.Admission.Meaning.ReadSelection.KeyElement);

                CommandAdmission beyond = arrangement.CollectingAdmission("adm-kind", 1L, "#grid",
                    new BrowserReadSelection((BrowserReadKind)14, null, null,
                        ImmutableArray<string>.Empty));
                ImmutableArray<byte> written = Built(beyond);
                Assert.Equal(Built(admitted).Length, written.Length);
                Assert.False(RecordFactPayloads.DecodeCommand(written, 1L).Valid);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Round-trip a declared and an undeclared activation, then cut the declared tail and write a
        //◇               declaration on another intent.
        //◇   Because:    Only an activation carries the declaration's presence byte, so every other recorded meaning
        //◇               keeps its bytes, and a declaration can never ride a line that cannot honor it.
        [Fact]
        public void ExpectedRequest_RoundTripsOnAnActivation_AndTheWriterRefusesItOnAnyOtherIntent()
        {
            var arrangement = new RecordCourseArrangement("format-expected-request");
            arrangement.Run(() =>
            {
                var declared = new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                    TimeSpan.FromMilliseconds(1500));
                ImmutableArray<byte> carried = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", declared));
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(carried, 1L);
                Assert.True(decoded.Valid);
                ExpectedRequest back = decoded.Fact.Command.Admission.Meaning.ExpectedRequest;
                Assert.NotNull(back);
                Assert.Equal("POST", back.Method);
                Assert.Equal("http://127.0.0.1:4100", back.Origin);
                Assert.Equal("/api/save", back.Path);
                Assert.Equal(201, back.Status);
                Assert.Equal(TimeSpan.FromMilliseconds(1500), back.CloseAfter);
                Assert.Equal(CommandIntent.ActivateTarget, decoded.Fact.Command.Admission.Meaning.Intent);

                ImmutableArray<byte> plain = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", null));
                RecordedCommandDecode undeclared = RecordFactPayloads.DecodeCommand(plain, 1L);
                Assert.True(undeclared.Valid);
                Assert.Null(undeclared.Fact.Command.Admission.Meaning.ExpectedRequest);
                Assert.True(carried.Length > plain.Length);
                for (int cut = carried.Length - 1; cut > carried.Length - 30; cut--)
                {
                    byte[] shorter = new byte[cut];
                    for (int at = 0; at < cut; at++) shorter[at] = carried[at];
                    Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(shorter), 1L).Valid);
                }
                Assert.Throws<InvalidDataException>(() => Built(arrangement.DeclaringAdmission("adm-bad", 1L, "#name",
                    declared, CommandIntent.EnterText)));
                ImmutableArray<byte> typing = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", null,
                    CommandIntent.EnterText));
                Assert.Equal(plain.Length - 1, typing.Length);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Round-trip two body paths, one null, and damage only the stated path count.
        //◇   Because:    The rule owner judges path validity, so the Record keeps a malformed path exactly, while a
        //◇               count the remaining bytes cannot satisfy is framing damage.
        [Fact]
        public void ExpectedRequest_RoundTripsItsBodyPathsInOrder_AndADamagedPathCountIsRefused()
        {
            var arrangement = new RecordCourseArrangement("format-expected-body");
            arrangement.Run(() =>
            {
                var declared = new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                    TimeSpan.FromMilliseconds(1500), ImmutableArray.Create("filters.status", null));
                ImmutableArray<byte> carried = Built(arrangement.DeclaringAdmission("adm-body", 1L, "#save", declared));
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(carried, 1L);
                Assert.True(decoded.Valid);
                ExpectedRequest back = decoded.Fact.Command.Admission.Meaning.ExpectedRequest;
                Assert.Equal(new[] { "filters.status", null }, back.BodyFields.ToArray());
                Assert.Equal(201, back.Status);
                Assert.Equal(TimeSpan.FromMilliseconds(1500), back.CloseAfter);
                Assert.Empty(RecordFactPayloads.DecodeCommand(Built(arrangement.DeclaringAdmission("adm-body", 1L,
                    "#save", new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                        TimeSpan.FromMilliseconds(1500)))), 1L).Fact.Command.Admission.Meaning.ExpectedRequest
                    .BodyFields);

                //◆ Invariant:    The count is the int32 just before the first path's presence byte and length.
                byte[] bytes = carried.ToArray();
                int path = Find(bytes, Encoding.Unicode.GetBytes("filters.status"));
                Assert.True(path > 9);
                int count = path - 9;
                Assert.Equal(2, BitConverter.ToInt32(bytes, count));
                foreach (int damaged in new[] { -1, 3, int.MaxValue })
                {
                    byte[] changed = (byte[])bytes.Clone();
                    BitConverter.GetBytes(damaged).CopyTo(changed, count);
                    Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(changed), 1L).Valid,
                        "count " + damaged + " was decoded");
                }
            });
        }

        private static int Find(byte[] haystack, byte[] needle)
        {
            for (int at = 0; at + needle.Length <= haystack.Length; at++)
            {
                int same = 0;
                while (same < needle.Length && haystack[at + same] == needle[same]) same++;
                if (same == needle.Length) return at;
            }
            return -1;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the older status check and exercise the later intents in the same fact layout.
        //◇   Because:    Each intent changes only its admitted code. The first code above the new range refuses.
        [Fact]
        public void AppendedCommandIntents_RoundTrip_AndAnIntentCodeBeyondTheLayoutIsRefused()
        {
            var arrangement = new RecordCourseArrangement("format-status-check");
            arrangement.Run(() =>
            {
                ImmutableArray<byte> checkedStatus = Built(arrangement.CheckingAdmission("adm-check", 1L,
                    "/api/health"));
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(checkedStatus, 1L);
                Assert.True(decoded.Valid);
                ProtectedCommandMeaning meaning = decoded.Fact.Command.Admission.Meaning;
                Assert.Equal(CommandIntent.CheckHttpStatus, meaning.Intent);
                Assert.Equal("/api/health", meaning.OriginalTarget);
                Assert.Null(meaning.ExpectedRequest);
                Assert.Equal(EffectiveClassification.ContinuationPermitted,
                    decoded.Fact.Command.Admission.Classification);

                ImmutableArray<byte> replacing = Built(arrangement.CheckingAdmission("adm-check", 1L, "/api/health",
                    CommandIntent.ReplaceText));
                Assert.Equal(replacing.Length, checkedStatus.Length);
                Assert.True(RecordFactPayloads.DecodeCommand(replacing, 1L).Valid);

                foreach (CommandIntent intent in new[] { CommandIntent.SendRequest, CommandIntent.CheckAnswer,
                    CommandIntent.WaitUntil, CommandIntent.PressKey })
                {
                    ImmutableArray<byte> carried = Built(arrangement.CheckingAdmission("adm-check", 1L, "/api/health", intent));
                    Assert.Equal(checkedStatus.Length, carried.Length);
                    RecordedCommandDecode roundTrip = RecordFactPayloads.DecodeCommand(carried, 1L);
                    Assert.True(roundTrip.Valid);
                    Assert.Equal(intent, roundTrip.Fact.Command.Admission.Meaning.Intent);
                }

                ImmutableArray<byte> beyond = Built(arrangement.CheckingAdmission("adm-check", 1L, "/api/health",
                    (CommandIntent)20));
                Assert.Equal(checkedStatus.Length, beyond.Length);
                Assert.False(RecordFactPayloads.DecodeCommand(beyond, 1L).Valid);
            });
        }

        private static ImmutableArray<byte> Built(CommandAdmission admission)
        {
            var fact = new CommandFact(admission, CommandStage.Admitted, null, null, UncertaintyKind.None, null,
                ContinuationKind.Continue, 0, admission.Revision);
            return RecordFactPayloads.BuildCommand(CommandFactKind.Admission, fact, null);
        }

        //◆ Scope:
        //◆   Covers:     The highest lifecycle kind this layout admits, and its neighbour above it.
        //◆   Excludes:   Which kinds a live or recovery course may elect.
        [Fact]
        public void DecodeLifecycle_AdmitsRunnerLost_AndRefusesAKindCodeBeyondThisLayoutsRange()
        {
            var arrangement = new RecordCourseArrangement("runner-lost-format");
            arrangement.Run(() =>
            {
                ImmutableArray<byte> loss = RecordFactPayloads.BuildLifecycle(
                    arrangement.Lifecycle("runner-lost", LifecycleFactKind.RunnerLost, null), null);
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(loss, 1L);
                Assert.True(decoded.Valid);
                Assert.Equal(LifecycleFactKind.RunnerLost, decoded.Fact.Lifecycle.Kind);

                ImmutableArray<byte> earlier = RecordFactPayloads.BuildLifecycle(
                    arrangement.Lifecycle("ownership-ended", LifecycleFactKind.LiveOwnershipEnded, null), null);
                RecordedCommandDecode ended = RecordFactPayloads.DecodeCommand(earlier, 1L);
                Assert.True(ended.Valid);
                Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, ended.Fact.Lifecycle.Kind);

                ImmutableArray<byte> beyond = RecordFactPayloads.BuildLifecycle(
                    arrangement.Lifecycle("runner-lost", (LifecycleFactKind)(LifecycleFactKind.RunnerLost + 1),
                        null), null);
                Assert.Equal(loss.Length, beyond.Length);
                Assert.False(RecordFactPayloads.DecodeCommand(beyond, 1L).Valid);
            });
        }

        //◆ Scope:        Reject missing diagnostics schema tags and negative encoded counters at the codec boundary.
        [Fact]
        public void DecodeEvidence_FailsClosed_OnASessionDiagnosticsFrameMissingItsTagOrCarryingANegativeScalar()
        {
            var arrangement = new RecordCourseArrangement("session-diagnostics-decode-boundary");
            arrangement.Run(() =>
            {
                UnassignedDiagnostics healthy = arrangement.Unassigned("diag-decode-boundary", "console line",
                    57L, 3L, 1536L, true, 2);
                ImmutableArray<byte> current = RecordFactPayloads.BuildSessionDiagnostics(healthy);
                Assert.True(RecordFactPayloads.DecodeEvidence(current, 1).Valid);

                //◆ Invariant:    Locate the tag from the kind and independently length-framed Identity bytes.
                int tagAt = 4 + 1 + 4 + healthy.Identity.Length * 2 + 1;
                byte[] bytes = new byte[current.Length];
                for (int i = 0; i < current.Length; i++) bytes[i] = current[i];
                Assert.Equal((byte)2, bytes[tagAt]);

                byte[] untagged = new byte[bytes.Length - 1];
                Array.Copy(bytes, 0, untagged, 0, tagAt);
                Array.Copy(bytes, tagAt + 1, untagged, tagAt, bytes.Length - tagAt - 1);
                Assert.False(RecordFactPayloads.DecodeEvidence(ImmutableArray.Create(untagged), 1).Valid);

                UnassignedDiagnostics tainted = arrangement.Unassigned("diag-decode-boundary", "console line",
                    57L, 3L, 1536L, true, -2);
                ImmutableArray<byte> malformed = RecordFactPayloads.BuildSessionDiagnostics(tainted);
                Assert.False(RecordFactPayloads.DecodeEvidence(malformed, 1).Valid);
            });
        }

        //◆ Scope:
        //◆   Covers:     A typed origin, an explicitly unestablished origin, a body whose required origin field is
        //◆               absent, and a source code outside the declared set.
        //◆   Excludes:   Classifying the opaque raw source text, which Record never parses.
        [Fact]
        public void GapCodec_CarriesEachStatedOrigin_AndRefusesAnAbsentFieldOrAnUnknownSourceCode()
        {
            var arrangement = new RecordCourseArrangement("gap-origin-codec");
            arrangement.Run(() =>
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Vary only the origin across the three gaps below.
                //◇   Because:    Every other field is length-bearing, so holding them equal is what makes the byte
                //◇               comparisons establish the origin field's own extent.
                GapFact browserFrames = arrangement.Gap("gap-origin", GapKind.Missing, "the source was not read",
                    null, EvidenceSourceKind.BrowserFrames);
                ImmutableArray<byte> stated = RecordFactPayloads.BuildGap(browserFrames);
                RecordedEvidenceDecode read = RecordFactPayloads.DecodeEvidence(stated, 1);
                Assert.True(read.Valid);
                Assert.Equal(EvidenceSourceKind.BrowserFrames, read.Fact.Gap.Origin);
                Assert.Equal("ResourceSeries", read.Fact.Gap.Source);

                GapFact unestablished = arrangement.Gap("gap-origin", GapKind.Missing, "the source was not read",
                    null, null);
                ImmutableArray<byte> explicitly = RecordFactPayloads.BuildGap(unestablished);
                RecordedEvidenceDecode unknown = RecordFactPayloads.DecodeEvidence(explicitly, 1);
                Assert.True(unknown.Valid);
                Assert.Null(unknown.Fact.Gap.Origin);

                //◆ Invariant:    The origin presence byte is the body's last byte, so a body ending one byte earlier
                //◆               is missing a required field rather than carrying an absent origin.
                Assert.Equal(explicitly.Length + 4, stated.Length);
                byte[] truncated = new byte[explicitly.Length - 1];
                for (int i = 0; i < truncated.Length; i++) truncated[i] = explicitly[i];
                Assert.False(RecordFactPayloads.DecodeEvidence(ImmutableArray.Create(truncated), 1).Valid);

                GapFact foreignSource = arrangement.Gap("gap-origin", GapKind.Missing, "the source was not read",
                    null, (EvidenceSourceKind)(EvidenceSourceKind.FailureVideo + 1));
                ImmutableArray<byte> beyond = RecordFactPayloads.BuildGap(foreignSource);
                Assert.Equal(stated.Length, beyond.Length);
                Assert.False(RecordFactPayloads.DecodeEvidence(beyond, 1).Valid);
            });
        }
    }
}
