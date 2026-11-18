//◆ Scope: Checks command, lifecycle and evidence payload encoding and decoding for the formats they admit.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    public sealed class RecordFactPayloadsTest
    {

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Round-trip a keyed and a whole-cell table row through the current builder and V8 decoder.
        //◇   Because:    Only a table row carries the key element, and a keyed row carries no RowKey.
        [Fact]
        public void KeyElement_RoundTripsForATableRowAtV8_AndTheWriterRefusesItOnAnyOtherKind()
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
                    RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(Built(admission), 1L,
                        RecordFormat.V8);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Round-trip a declared and an undeclared activation through the current builder and V8
        //◇               decoder, then cut the declared tail and write a declaration on another intent.
        //◇   Because:    Only an activation carries the declaration's presence byte, so every other recorded meaning
        //◇               keeps its V8 bytes, and a declaration can never ride a line that cannot honor it.
        [Fact]
        public void ExpectedRequest_RoundTripsOnAnActivationAtV8_AndTheWriterRefusesItOnAnyOtherIntent()
        {
            var arrangement = new RecordCourseArrangement("format-expected-request");
            arrangement.Run(() =>
            {
                var declared = new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                    TimeSpan.FromMilliseconds(1500));
                ImmutableArray<byte> carried = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", declared));
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(carried, 1L, RecordFormat.V8);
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
                RecordedCommandDecode undeclared = RecordFactPayloads.DecodeCommand(plain, 1L, RecordFormat.V8);
                Assert.True(undeclared.Valid);
                Assert.Null(undeclared.Fact.Command.Admission.Meaning.ExpectedRequest);
                Assert.True(carried.Length > plain.Length);
                Assert.False(RecordFactPayloads.DecodeCommand(carried, 1L, RecordFormat.V7).Valid);
                for (int cut = carried.Length - 1; cut > carried.Length - 30; cut--)
                {
                    byte[] shorter = new byte[cut];
                    for (int at = 0; at < cut; at++) shorter[at] = carried[at];
                    Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(shorter), 1L,
                        RecordFormat.V8).Valid);
                }
                Assert.Throws<InvalidDataException>(() => Built(arrangement.DeclaringAdmission("adm-bad", 1L, "#name",
                    declared, CommandIntent.EnterText)));
                ImmutableArray<byte> typing = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", null,
                    CommandIntent.EnterText));
                Assert.Equal(plain.Length - 1, typing.Length);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Record the status check and a replacement with otherwise identical meaning, and read each
        //◇               at V8 and V7.
        //◇   Because:    The check's intent code is the first above V7's bound, so only V8 may read it, while its
        //◇               bytes otherwise equal the replacement's.
        [Fact]
        public void CheckHttpStatus_RoundTripsAtV8_AndV7RefusesItsIntentCode()
        {
            var arrangement = new RecordCourseArrangement("format-status-check");
            arrangement.Run(() =>
            {
                ImmutableArray<byte> checkedStatus = Built(arrangement.CheckingAdmission("adm-check", 1L,
                    "/api/health"));
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(checkedStatus, 1L, RecordFormat.V8);
                Assert.True(decoded.Valid);
                ProtectedCommandMeaning meaning = decoded.Fact.Command.Admission.Meaning;
                Assert.Equal(CommandIntent.CheckHttpStatus, meaning.Intent);
                Assert.Equal("/api/health", meaning.OriginalTarget);
                Assert.Null(meaning.ExpectedRequest);
                Assert.Equal(EffectiveClassification.ContinuationPermitted,
                    decoded.Fact.Command.Admission.Classification);
                Assert.False(RecordFactPayloads.DecodeCommand(checkedStatus, 1L, RecordFormat.V7).Valid);
                ImmutableArray<byte> replacing = Built(arrangement.CheckingAdmission("adm-check", 1L, "/api/health",
                    CommandIntent.ReplaceText));
                Assert.Equal(replacing.Length, checkedStatus.Length);
                Assert.True(RecordFactPayloads.DecodeCommand(replacing, 1L, RecordFormat.V7).Valid);
            });
        }

        private static ImmutableArray<byte> Built(CommandAdmission admission)
        {
            var fact = new CommandFact(admission, CommandStage.Admitted, null, null, UncertaintyKind.None, null,
                ContinuationKind.Continue, 0, admission.Revision);
            return RecordFactPayloads.BuildCommand(CommandFactKind.Admission, fact, null);
        }

        [Fact]
        public void DecodeLifecycle_OnlyCurrentFormatAdmitsRunnerLost()
        {
            var arrangement = new RecordCourseArrangement("runner-lost-format");
            arrangement.Run(() =>
            {
                ImmutableArray<byte> loss = RecordFactPayloads.BuildLifecycle(
                    arrangement.Lifecycle("runner-lost", LifecycleFactKind.RunnerLost, null), null);
                ImmutableArray<byte> earlier = RecordFactPayloads.BuildLifecycle(
                    arrangement.Lifecycle("ownership-ended", LifecycleFactKind.LiveOwnershipEnded, null), null);
                RecordedCommandDecode current = RecordFactPayloads.DecodeCommand(loss, 1L, RecordFormat.V7);
                Assert.True(current.Valid);
                Assert.Equal(LifecycleFactKind.RunnerLost, current.Fact.Lifecycle.Kind);
                Assert.True(RecordFactPayloads.DecodeCommand(loss, 1L, RecordFormat.V8).Valid);

                foreach (RecordFormat retained in new[] { RecordFormat.V3, RecordFormat.V4, RecordFormat.V5, RecordFormat.V6 })
                {
                    Assert.False(RecordFactPayloads.DecodeCommand(loss, 1L, retained).Valid);
                    RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(earlier, 1L, retained);
                    Assert.True(decoded.Valid);
                    Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, decoded.Fact.Lifecycle.Kind);
                }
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
                Assert.True(RecordFactPayloads.DecodeEvidence(current, 1, RecordFactPayloads.WriteFormat).Valid);

                //◆ Invariant:    Locate the tag from the kind and independently length-framed Identity bytes.
                int tagAt = 4 + 1 + 4 + healthy.Identity.Length * 2 + 1;
                byte[] bytes = new byte[current.Length];
                for (int i = 0; i < current.Length; i++) bytes[i] = current[i];
                Assert.Equal((byte)2, bytes[tagAt]);

                byte[] untagged = new byte[bytes.Length - 1];
                Array.Copy(bytes, 0, untagged, 0, tagAt);
                Array.Copy(bytes, tagAt + 1, untagged, tagAt, bytes.Length - tagAt - 1);
                Assert.False(RecordFactPayloads.DecodeEvidence(ImmutableArray.Create(untagged), 1, RecordFactPayloads.WriteFormat).Valid);

                UnassignedDiagnostics tainted = arrangement.Unassigned("diag-decode-boundary", "console line",
                    57L, 3L, 1536L, true, -2);
                ImmutableArray<byte> malformed = RecordFactPayloads.BuildSessionDiagnostics(tainted);
                Assert.False(RecordFactPayloads.DecodeEvidence(malformed, 1, RecordFactPayloads.WriteFormat).Valid);
            });
        }

        //◆ Scope:        Distinguish typed origin, explicit unknown origin and the V3 absence of the field. A newer
        //◆               body missing the required presence byte is damage.
        [Fact]
        public void GapCodec_CarriesEachStatedOrigin_KeepsTheRetainedShapeUnestablished_AndRefusesAnOmittedField()
        {
            var arrangement = new RecordCourseArrangement("gap-origin-codec");
            arrangement.Run(() =>
            {
                GapFact browserFrames = arrangement.Gap("gap-origin-frames", GapKind.Missing, "frames lost", null,
                    EvidenceSourceKind.BrowserFrames);
                ImmutableArray<byte> stated = RecordFactPayloads.BuildGap(browserFrames, RecordFormat.V4);
                RecordedEvidenceDecode read = RecordFactPayloads.DecodeEvidence(stated, 1, RecordFormat.V4);
                Assert.True(read.Valid);
                Assert.Equal(EvidenceSourceKind.BrowserFrames, read.Fact.Gap.Origin);
                Assert.Equal("ResourceSeries", read.Fact.Gap.Source);

                GapFact unestablished = arrangement.Gap("gap-origin-unknown", GapKind.Unknown, "source unknown",
                    null, null);
                ImmutableArray<byte> explicitly = RecordFactPayloads.BuildGap(unestablished, RecordFormat.V4);
                RecordedEvidenceDecode unknown = RecordFactPayloads.DecodeEvidence(explicitly, 1, RecordFormat.V4);
                Assert.True(unknown.Valid);
                Assert.Null(unknown.Fact.Gap.Origin);

                ImmutableArray<byte> retainedUnknown = RecordFactPayloads.BuildGap(unestablished, RecordFormat.V3);
                Assert.Equal(retainedUnknown.Length + 1, explicitly.Length);
                for (int i = 0; i < retainedUnknown.Length; i++) Assert.Equal(retainedUnknown[i], explicitly[i]);
                ImmutableArray<byte> retainedStated = RecordFactPayloads.BuildGap(browserFrames, RecordFormat.V3);
                Assert.Equal(retainedStated.Length + 5, stated.Length);
                for (int i = 0; i < retainedStated.Length; i++) Assert.Equal(retainedStated[i], stated[i]);

                RecordedEvidenceDecode old = RecordFactPayloads.DecodeEvidence(retainedStated, 1, RecordFormat.V3);
                Assert.True(old.Valid);
                Assert.Null(old.Fact.Gap.Origin);
                Assert.Equal("ResourceSeries", old.Fact.Gap.Source);

                Assert.False(RecordFactPayloads.DecodeEvidence(retainedStated, 1, RecordFormat.V4).Valid);
                Assert.False(RecordFactPayloads.DecodeEvidence(retainedUnknown, 1, RecordFormat.V4).Valid);
            });
        }
    }
}
