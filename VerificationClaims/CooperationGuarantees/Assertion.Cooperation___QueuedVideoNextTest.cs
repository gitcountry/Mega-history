//◆ Declares owed next-test independence while original background media settles.
//◆ Best-known arts: real-owner integration; positive phase witnesses.
//◇ Minimal sufficiency: Closed capture defines merged jobs without a mid-test grouping scheduler.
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
    //◆ Proof scope: the real join from one execution's own Record to the real native encoder. A real live
    //◆ producer activates with this case's own frozen video profile, admits a real command, records one accepted
    //◆ window of REAL authored JPEG files and closes its capture through the public Record box. The job is then
    //◆ derived from that record's own read-back closed window set by the real shared pure union
    //◆ (CaptureBox.CreateWindowUnion), and handed to the real public video box over the same storage root.
    //◆ The encoder, its exclusion, its admission decision and its framing rule are all real. What this case
    //◆ chooses is the frozen profile itself, including the maximum output byte ceiling the encode is judged
    //◆ against, and one declared machine capacity reading: a first real sample can establish no CPU share, so
    //◆ nothing here is a claim that real resource admission was proved. That stays Observes_HostMachine's own.
    public sealed class QueuedVideoNextTestCooperationTest
    {
        private const string WindowId = "window-queued-video-1";
        private const string AdmissionId = "admission-queued-video-1";
        private const string ClosureId = "cc-queued-video-1";
        private const long AdmissionSequence = 1L;

        //◆ A frozen output ceiling of 256 bytes. An MP4 of this job's own two represented intervals cannot be
        //◆  that small — its container alone carries more — so the real encode's own output exceeds this
        //◆  execution's frozen profile deterministically, rather than by a size race this case could lose.
        private const long FrozenMaximumOutputBytes = 256L;

        //◆ The exact refusal the production attempt reports for an output over the frozen maximum. Asserting
        //◆  this exact text is what makes the native course POSITIVELY WITNESSED: of the five Irrecoverable
        //◆  reasons EncodingAttempt can answer, this one is reachable ONLY after the encoder actually began on
        //◆  this frozen representation, every accepted frame was written, Finalize succeeded, and a real
        //◆  decode-back of the produced file matched the represented timeline exactly. An unencodable profile, a
        //◆  rejected frame set, an undecodable container or a contradicted sample count each carry a DIFFERENT
        //◆  reason, so none of them can be mistaken for this one.
        private const string OverCeiling = "the output exceeds the frozen maximum output bytes";

        //◆ A real encode over this execution's own frozen output ceiling is refused Irrecoverably with that
        //◆ supported reason, keeps its failed attempt and retains every promised input.
        [Fact]
        public void FrozenOutputByteCeiling_RemainsIrrecoverableAndRetainsOriginalAcceptedInputs()
        {
            new ReadSelectionRecordCourse("QueuedVideoFrozenCeiling").Run(course =>
                QueuedVideoMedia.Run(course, FrozenMaximumOutputBytes, media =>
            {
                ExecutionFactsOffer facts = course.Records();

                //◆ The real live producer's own course: every prerequisite of the native effect is positively
                //◆  committed by the record itself, so a later refusal cannot be an unreached arrangement.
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

                //◆ The job is the RECORD's own: its closed window set is read back out of the evidence prefix
                //◆  and the real shared pure union derives the job from exactly those rows.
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
                //◆ The record kept this window's own authored frame promises, which are what the encoder reads.
                Assert.Equal(2, accepted[0].Frames.Length);

                VideoJob job = Assert.Single(CaptureBox.CreateWindowUnion().Merge(accepted));
                Assert.Equal(new[] { WindowId }, Ids(job.WindowIds));

                //◆ The decisive native course, over the real box, the real admission and the real framing rule.
                VideoProcessingAnswer refused = media.Processing.ProcessVideo(
                    media.Request(course.Binding, job, accepted, "attempt-1", course.Cut()),
                    CancellationToken.None);
                Assert.True(refused.Status == VideoProcessingStatus.Irrecoverable,
                    "the real encoder answered " + refused.Status + "/" + refused.Pending + " with reason "
                        + (refused.IrrecoverableReason == null ? "absent" : "\"" + refused.IrrecoverableReason + "\"")
                        + "; the owned root is " + course.OwnedRoot);
                Assert.Equal(OverCeiling, refused.IrrecoverableReason);
                //◆ A refusal names no candidate: nothing of this output may be published or completed.
                Assert.Null(refused.VerifiedOutput);
                //◆ The attempt's own scratch is the ONLY thing it removes, and its removal is established
                //◆  rather than merely attempted, so this attempt's custody actually ended.
                Assert.True(refused.Scratch.HasValue, "the refused attempt established no scratch outcome");
                Assert.NotEqual(CleanupOutcome.Remaining, refused.Scratch.Value);
                Assert.False(File.Exists(media.ScratchLocator("attempt-1")),
                    "the refused attempt's own scratch output must not stand");

                //◆ The ORIGINAL ACCEPTED INPUTS are retained, byte for byte: an irrecoverable encode removes
                //◆  no promised frame, because input removal belongs to the accepting caller and this job was
                //◆  never accepted. Content is compared, so an equal-length overwrite could not pass here.
                Retained(media, "after the first refusal");

                //◆ The classification is stable and irreversible, not a transient condition: a FRESH second
                //◆  attempt of the same job under the same frozen profile reaches the SAME irrecoverable
                //◆  refusal rather than a Pending, Busy or Uncertain answer that would invite another pass for
                //◆  ever. This states nothing about resuming or recovering the first attempt; it is a second
                //◆  attempt of its own, and what it shows is that the refusal follows from the frozen ceiling
                //◆  and this content rather than from the moment either attempt ran.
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

                //◆ The real native owner releases its own resources on its own terms. The owner above attempts
                //◆  this same retirement on every failed path; this is the positive statement that a healthy
                //◆  course actually reaches it.
                Assert.Equal(VideoRetirementStatus.Retired, media.Retire(course.Cut()));
            }));
        }

        //◆ Both promised frames still stand with exactly the bytes their producer wrote.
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

        //◆ The one capture closure this execution's own evidence prefix holds.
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

        //◆ Exactly the recorded windows the record's own closure named, in recorded order.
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

        //◇ The pinned immutable reference offers no instance ToArray, so a named set is copied by hand.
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

        //◆ First prove the predecessor gate refuses unreleased work; after actual release, successor work runs.
        //◆ Witness original job Pending and footage retained, then real worker decode-verified completion and cleanup.
        [Fact]
        public void NextTest_ProgressesWhileOriginalVideoIsPendingThenRealWorkerEncodesIt()
        { throw new System.NotImplementedException(); }

        //◆ Use a real admitted command and host start/end observations, not an invented command or test-authored grant.
        //◆ No job is grouped mid-test; capture close defines the exact promised union.
        [Fact]
        public void FailedCommandWindow_UsesActualHostBoundariesAndDefinesMergedVideoAfterCaptureClose()
        { throw new System.NotImplementedException(); }

        //◆ The real in-flight command reaches its original deadline; retain actual boundary timing and uncertain
        //◆ outcome.
        //◆ Late completion cannot move the cutoff, duplicate the window or replay the operation.
        [Fact]
        public void TimeoutWindow_UsesActualInFlightCommandAndOriginalHostCutoff()
        { throw new System.NotImplementedException(); }

        //◆ Every owner is attempted despite case failure; actual source/native close precedes a Retired answer.
        [Fact]
        public void Cleanup_EndsAndReleasesARealExecutionLeftActivatedByTheCase()
        { throw new System.NotImplementedException(); }

        //◆ Positively witness a real encoder attempt Processing before successor execution; do not infer phase from
        //◆ a job.
        //◆ The same attempt naturally completes while no teardown/recovery action manufactures that progress.
        [Fact]
        public void NextTest_ProgressesWhileOriginalVideoIsProcessingThenEncodingCompletesNaturally()
        { throw new System.NotImplementedException(); }

    }
}
