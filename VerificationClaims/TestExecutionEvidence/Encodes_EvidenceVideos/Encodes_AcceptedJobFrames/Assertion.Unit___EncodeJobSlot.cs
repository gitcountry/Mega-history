//◆ Scope: Checks exact one-slot native custody cases without retained-job registries.
//◆ Best-known arts: owner-local contract cases; independent observations; healthy progression.
//◇ Minimal sufficiency: explicit owed cases replace obsolete private arrangements, not their useful guarantees.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Scope:
    //◆   Covers:     Observe slot standing and returned attempt/session identities through its own offers.
    //◆   Excludes:   Internal representation and native work. Refusing sessions fail a case if called.
    public sealed class EncodeJobSlotUnitTest
    {
        private const string Execution = "e1f2a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f70";

        [Fact]
        public void TryEnter_ReservesOneActualAttemptAndRefusesForeignWorkUntilRetired()
        {
            var slot = new EncodeJobSlot();
            EncodeJob accepted = Job(Execution, "activation-1", "job-1", "attempt-1");
            EncodeJob foreign = Job("aaaa", "activation-1", "job-1", "attempt-1");
            var session = new EncoderSessionPort();
            IEncodeSession handed;

            Assert.Equal(SlotStanding.Free, slot.TryEnter(accepted, out handed));
            Assert.Null(handed);
            slot.Retain(accepted, session);

            Assert.Equal(SlotStanding.OtherAttempt, slot.TryEnter(foreign, out handed));
            Assert.Null(handed);
            Assert.Same(accepted, slot.ReadActive());

            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(accepted, out handed));
            Assert.Same(session, handed);
            Assert.Equal(SlotStanding.InCall, slot.TryEnter(accepted, out handed));
            Assert.Null(handed);
            slot.Retain(accepted, null);
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(accepted, out handed));
            Assert.Same(session, handed);
            slot.Retain(accepted, null);

            slot.ReleaseAfterRetirement(accepted);
            Assert.Null(slot.ReadActive());
            Assert.Equal(SlotStanding.Free, slot.TryEnter(foreign, out handed));
            Assert.Null(handed);
            Assert.Same(foreign, slot.ReadActive());
        }

        //◆ BoundInference:
        //◆   From:       An ASCII case-only change in execution digest spelling.
        //◆   Warrants:   The same execution, with activation, job, attempt and retained inputs still exact.
        [Fact]
        public void TryEnter_ExactAttemptRetryResumesWithoutRebindingItsInputs()
        {
            var slot = new EncodeJobSlot();
            ImmutableArray<WindowFact> first = ImmutableArray.Create(Window("w-first", 0, 10000000));
            ImmutableArray<WindowFact> second = ImmutableArray.Create(Window("w-second", 0, 20000000));
            EncodeJob admitted = Job(Execution, "activation-1", "job-1", "attempt-1", first, "C:\\scratch\\first.mp4");
            EncodeJob retried = Job(Execution.ToUpperInvariant(), "activation-1", "job-1", "attempt-1", second,
                "C:\\scratch\\second.mp4");
            var session = new EncoderSessionPort();
            IEncodeSession handed;

            Assert.Equal(SlotStanding.Free, slot.TryEnter(admitted, out handed));
            slot.Retain(admitted, session);

            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(retried, out handed));
            Assert.Same(session, handed);
            Assert.Same(admitted, slot.ReadActive());
            Assert.Same(first[0], slot.ReadActive().Windows[0]);
            Assert.Equal("C:\\scratch\\first.mp4", slot.ReadActive().ScratchLocator);
            slot.Retain(retried, null);

            Assert.Equal(SlotStanding.OtherAttempt,
                slot.TryEnter(Job(Execution, "activation-2", "job-1", "attempt-1"), out IEncodeSession refused));
            Assert.Equal(SlotStanding.OtherAttempt,
                slot.TryEnter(Job(Execution, "activation-1", "job-2", "attempt-1"), out refused));
            Assert.Equal(SlotStanding.OtherAttempt,
                slot.TryEnter(Job(Execution, "activation-1", "job-1", "attempt-2"), out refused));
            Assert.Equal(SlotStanding.OtherAttempt,
                slot.TryEnter(Job(Execution, "activation-1", "job-1", "attempt-1", first, "C:\\scratch\\first.mp4",
                    "other-root"), out refused));
            Assert.Null(refused);
            Assert.Same(admitted, slot.ReadActive());
        }

        [Fact]
        public void Retain_UnfinishedNativeSessionSurvivesBoundedCallerReturn()
        {
            var slot = new EncodeJobSlot();
            EncodeJob acting = Job(Execution, "activation-1", "job-1", "attempt-1");
            var owned = new EncoderSessionPort();
            var replacement = new EncoderSessionPort();
            IEncodeSession handed;

            Assert.Equal(SlotStanding.Free, slot.TryEnter(acting, out handed));
            slot.Retain(acting, owned);

            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(owned, handed);
            slot.Retain(acting, replacement);
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(owned, handed);
            slot.Retain(acting, null);

            slot.Retain(Job("bbbb", "activation-1", "job-1", "attempt-1"), replacement);
            Assert.Same(acting, slot.ReadActive());
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(owned, handed);
        }

        [Fact]
        public void ReleaseAfterRetirement_CannotClearAnotherAttemptsCustody()
        {
            var slot = new EncodeJobSlot();
            EncodeJob acting = Job(Execution, "activation-1", "job-1", "attempt-1");
            EncodeJob other = Job("cccc", "activation-9", "job-9", "attempt-9");
            var session = new EncoderSessionPort();
            IEncodeSession handed;

            Assert.Equal(SlotStanding.Free, slot.TryEnter(acting, out handed));
            slot.Retain(acting, session);

            slot.ReleaseAfterRetirement(other);
            slot.ReleaseAfterRetirement(null);
            Assert.Same(acting, slot.ReadActive());
            Assert.Equal(SlotStanding.OtherAttempt, slot.TryEnter(other, out handed));
            Assert.Null(handed);

            slot.ReleaseAfterRetirement(acting);
            Assert.Null(slot.ReadActive());

            Assert.Equal(SlotStanding.Free, slot.TryEnter(other, out handed));
            slot.Retain(other, session);
            slot.ReleaseAfterRetirement(acting);
            Assert.Same(other, slot.ReadActive());
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(other, out handed));
            Assert.Same(session, handed);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the session before closing admission and check ReadActive after closure.
        //◇   Because:    Closed admission never hands a session out. ReadActive identifies the still-held attempt that
        //◇               retirement can drain.
        [Fact]
        public void CloseAdmission_DoesNotClearTheHeldSessionBeforePhysicalRetirement()
        {
            var slot = new EncodeJobSlot();
            EncodeJob acting = Job(Execution, "activation-1", "job-1", "attempt-1");
            EncodeJob later = Job("dddd", "activation-2", "job-2", "attempt-2");
            var session = new EncoderSessionPort();
            IEncodeSession handed;

            Assert.Equal(SlotStanding.Free, slot.TryEnter(acting, out handed));
            slot.Retain(acting, session);

            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(session, handed);
            slot.Retain(acting, null);

            slot.CloseAdmission();

            Assert.Same(acting, slot.ReadActive());

            Assert.Equal(SlotStanding.Retiring, slot.TryEnter(acting, out handed));
            Assert.Null(handed);
            Assert.Equal(SlotStanding.Retiring, slot.TryEnter(later, out handed));
            Assert.Null(handed);
            Assert.Same(acting, slot.ReadActive());

            slot.ReleaseAfterRetirement(acting);
            Assert.Null(slot.ReadActive());
            Assert.Equal(SlotStanding.Retiring, slot.TryEnter(later, out handed));
            Assert.Null(handed);
            Assert.Null(slot.ReadActive());
        }

        private static EncodeJob Job(string executionId, string activationId, string jobId, string attemptId)
        {
            return Job(executionId, activationId, jobId, attemptId,
                ImmutableArray.Create(Window("w-" + jobId, 0, 10000000)), "C:\\scratch\\" + attemptId + ".mp4");
        }

        private static EncodeJob Job(string executionId, string activationId, string jobId, string attemptId,
            ImmutableArray<WindowFact> windows, string scratchLocator, string root = "C:\\mega-root")
        {
            var binding = new ExecutionBinding(new StorageRoot(root), executionId, activationId);
            var job = new VideoJob(jobId, "profile-slot", "mega-clock-slot", 0, 10000000,
                ImmutableArray.Create("w-" + jobId));
            return new EncodeJob(binding, job, windows, ImmutableArray<MissingExtent>.Empty,
                new VideoSpecification(960, 600, 4, 700000, 100663296),
                Capture(), attemptId, scratchLocator);
        }

        private static CaptureTerms Capture()
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152, TimeSpan.FromSeconds(1), 10000);
        }

        private static WindowFact Window(string windowId, long from, long to)
        {
            var frame = new FrameReference("occurrence-" + windowId, "frames/frame.jpg", new ContentBinding(10, "ab"),
                null, Point(from), Point(from), FrameRepresentation.Observed, 1);
            return new WindowFact(windowId, new CommandReference("exec-slot", "admission-slot", 1),
                TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                "profile-slot", Point(from), Point(to), false, Point(from), ImmutableArray.Create(frame),
                ImmutableArray<MissingExtent>.Empty);
        }

        private static ObservationTime Point(long tick)
        {
            return new ObservationTime("mega-clock-slot", true, tick, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
