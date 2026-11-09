//◆ Scope:        Proves a real encode refused over its frozen output ceiling.
//◆ Best-known arts: real-owner integration; positive phase witnesses.
//◇ Minimal sufficiency: one Record-derived job and a frozen ceiling isolate late native size refusal.
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Owns:       Exercises real Record, closed-window job derivation and a native encode over stored authored
    //◆               JPEGs.
    //◆   Excludes:   The profile and admission capacity are declared. No real resource measurement or queued successor
    //◆               is exercised.
    public sealed class QueuedVideoNextTestCooperationTest
    {
        private const string WindowId = "window-queued-video-1";
        private const string AdmissionId = "admission-queued-video-1";
        private const string ClosureId = "cc-queued-video-1";
        private const long AdmissionSequence = 1L;

        //◇ Reason:
        //◇   Choice:     Freeze the maximum output at 256 bytes.
        //◇   Because:    The represented MP4 necessarily exceeds that ceiling.
        private const long FrozenMaximumOutputBytes = 256L;

        //◆ Meaning:
        //◆   From:       The exact OverCeiling refusal from EncodingAttempt.
        //◆   Warrants:   The native encode finalized and decode-back matched the frozen representation before the byte
        //◆               check.
        //◆   Excludes:   Other Irrecoverable branches cannot establish that phase.
        private const string OverCeiling = "the output exceeds the frozen maximum output bytes";

        [Fact]
        public void FrozenOutputByteCeiling_RemainsIrrecoverableAndRetainsOriginalAcceptedInputs()
        {
            new ReadSelectionRecordCourse("QueuedVideoFrozenCeiling").Run(course =>
                QueuedVideoMedia.Run(course, FrozenMaximumOutputBytes, media =>
            {
                ExecutionFactsOffer facts = course.Records();

                RecordOpenAnswer opened = course.Open(facts);
                Assert.True(opened.Status == RecordOpenStatus.Opened,
                    "the public course open answered " + opened.Status + "/" + opened.Fault);
                Committed("activate", facts.Commands.Activate(media.Activation(course.Binding), course.Cut(),
                    CancellationToken.None));
                CommandWriteAnswer admitted = facts.Commands.Admit(
                    course.Admission(AdmissionId, AdmissionSequence, BrowserReadKind.TableRow), course.Cut(),
                    CancellationToken.None);
                Committed("admit the command", admitted.Write);
                var command = new CommandReference(course.Binding.ExecutionId, AdmissionId, AdmissionSequence);
                Committed("record the accepted window",
                    facts.Capture.RecordWindow(media.Window(WindowId, command), course.Cut(),
                        CancellationToken.None));
                Committed("close the capture",
                    facts.Capture.CloseCapture(course.Closure(ClosureId, WindowId), course.Cut(),
                        CancellationToken.None));

                //◆ Invariant:    The shared union derives the job from the exact window set accepted in the closed
                //◆               Evidence prefix.
                RecordedEvidenceRead evidence = QueuedVideoMedia.ReadEvidence(course, facts);
                Assert.True(evidence.SourceStatus == RecordReadStatus.Read,
                    "the record's own source read answered " + evidence.SourceStatus + "/" + evidence.SourceFault);
                Assert.Equal(RecordReadStatus.Read, evidence.OpenStatus);
                Assert.True(evidence.CloseStatus == ReaderCloseStatus.Retired,
                    "this case's own evidence reader was not released: " + evidence.CloseStatus + "/"
                        + evidence.CloseFault);
                CaptureClosure closed = Closure(evidence);
                Assert.Equal(new[] { WindowId }, Ids(closed.WindowIds));
                ImmutableArray<WindowFact> accepted = AcceptedWindows(evidence, closed);
                Assert.Single(accepted);
                Assert.Equal(2, accepted[0].Frames.Length);

                VideoJob job = Assert.Single(CaptureBox.CreateWindowUnion().Merge(accepted));
                Assert.Equal(new[] { WindowId }, Ids(job.WindowIds));

                VideoProcessingAnswer refused = media.Processing.ProcessVideo(
                    media.Request(course.Binding, job, accepted, "attempt-1", course.Cut()),
                    CancellationToken.None);
                Assert.True(refused.Status == VideoProcessingStatus.Irrecoverable,
                    "the real encoder answered " + refused.Status + "/" + refused.Pending + " with reason "
                        + (refused.IrrecoverableReason == null ? "absent" : "\"" + refused.IrrecoverableReason + "\"")
                        + "; the owned root is " + course.OwnedRoot);
                Assert.Equal(OverCeiling, refused.IrrecoverableReason);
                Assert.Null(refused.VerifiedOutput);
                //◆ Meaning:
                //◆   From:       The scratch outcome and absent attempt path.
                //◆   Warrants:   The refused attempt released its output without retaining scratch.
                Assert.True(refused.Scratch.HasValue, "the refused attempt established no scratch outcome");
                Assert.NotEqual(CleanupOutcome.Remaining, refused.Scratch.Value);
                Assert.False(File.Exists(media.ScratchLocator("attempt-1")),
                    "the refused attempt's own scratch output must not stand");

                //◆ Invariant:    Refusal preserves all accepted inputs. Content checks distinguish preservation from an
                //◆               equal-length overwrite.
                Retained(media, "after the first refusal");

                //◆ Meaning:
                //◆   From:       A fresh attempt with the same job and frozen profile.
                //◆   Warrants:   It reaches the same irrecoverable refusal independently of the first attempt.
                //◆   Excludes:   This does not exercise resuming or recovering the first attempt.
                VideoProcessingAnswer again = media.Processing.ProcessVideo(
                    media.Request(course.Binding, job, accepted, "attempt-2", course.Cut()),
                    CancellationToken.None);
                Assert.True(again.Status == VideoProcessingStatus.Irrecoverable,
                    "the second attempt answered " + again.Status + "/" + again.Pending + " with reason "
                        + (again.IrrecoverableReason == null ? "absent" : "\"" + again.IrrecoverableReason + "\""));
                Assert.Equal(OverCeiling, again.IrrecoverableReason);
                Assert.Null(again.VerifiedOutput);
                Assert.False(File.Exists(media.ScratchLocator("attempt-2")),
                    "the second refused attempt's own scratch output must not stand");
                Retained(media, "after the second refusal");

                Assert.Equal(VideoRetirementStatus.Retired, media.Retire(course.Cut()));
            }));
        }

        private static void Retained(QueuedVideoMedia media, string when)
        {
            Same(media.FirstAuthored, QueuedVideoMedia.Standing(media.FirstFramePath), media.FirstFramePath, when);
            Same(media.SecondAuthored, QueuedVideoMedia.Standing(media.SecondFramePath), media.SecondFramePath,
                when);
        }

        private static void Same(ContentBinding authored, ContentBinding standing, string path, string when)
        {
            Assert.True(standing != null, "the accepted input " + path + " does not stand " + when);
            Assert.Equal(authored.Length, standing.Length);
            Assert.Equal(authored.Sha256, standing.Sha256);
        }

        private static CaptureClosure Closure(RecordedEvidenceRead evidence)
        {
            CaptureClosure found = null;
            for (int at = 0; at < evidence.Rows.Length; at++)
            {
                RecordedEvidence row = evidence.Rows[at];
                if (row.Kind != EvidenceFactKind.CaptureClosed || row.CaptureClosed == null) continue;
                Assert.Null(found);
                found = row.CaptureClosed;
            }
            Assert.True(found != null, "the record holds no closed capture, so no job could be defined");
            return found;
        }

        private static ImmutableArray<WindowFact> AcceptedWindows(RecordedEvidenceRead evidence,
            CaptureClosure closed)
        {
            var named = new System.Collections.Generic.List<WindowFact>();
            for (int at = 0; at < evidence.Rows.Length; at++)
            {
                RecordedEvidence row = evidence.Rows[at];
                if (row.Kind != EvidenceFactKind.Window || row.Window == null) continue;
                if (closed.WindowIds.IndexOf(row.Window.WindowId) < 0) continue;
                named.Add(row.Window);
            }
            return ImmutableArray.Create(named.ToArray());
        }

        private static string[] Ids(ImmutableArray<string> names)
        {
            if (names.IsDefault) return new string[0];
            var copied = new string[names.Length];
            for (int at = 0; at < names.Length; at++) copied[at] = names[at];
            return copied;
        }

        private static void Committed(string step, FactWriteAnswer answer)
        {
            Assert.True(answer.Status == FactWriteStatus.Committed,
                "the real record did not commit " + step + ": " + answer.Status + "/" + answer.Fault);
        }

    }
}
