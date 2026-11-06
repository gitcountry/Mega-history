//◆ Declares owed exact one-slot native custody cases without retained-job registries.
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
    //◆ The slot is observed only through its own answers: the retained attempt it hands back, the session it
    //◆  hands back and the standing it reports. No case reads its representation, and the sessions are refusing
    //◆  identities, so a slot that called one would fail its case.
    public sealed class EncodeJobSlotUnitTest
    {
        private const string Execution = "e1f2a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f70";

        //◆ One active session is retained, not an unbounded multi-job history.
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
            //◇ A second caller must not be handed the one native session while this turn still acts.
            Assert.Equal(SlotStanding.InCall, slot.TryEnter(accepted, out handed));
            Assert.Null(handed);
            slot.Retain(accepted, null);
            //◇ A turn that established no new session leaves the one the native owner still acts on.
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(accepted, out handed));
            Assert.Same(session, handed);
            slot.Retain(accepted, null);

            slot.ReleaseAfterRetirement(accepted);
            Assert.Null(slot.ReadActive());
            Assert.Equal(SlotStanding.Free, slot.TryEnter(foreign, out handed));
            Assert.Null(handed);
            Assert.Same(foreign, slot.ReadActive());
        }

        //◆ Execution spelling follows the accepted ASCII identity rule; activation/job/attempt and input facts remain
        //◆ exact.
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

            //◇ The digest spelling alone must not separate one execution from itself.
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(retried, out handed));
            Assert.Same(session, handed);
            Assert.Same(admitted, slot.ReadActive());
            Assert.Same(first[0], slot.ReadActive().Windows[0]);
            Assert.Equal("C:\\scratch\\first.mp4", slot.ReadActive().ScratchLocator);
            slot.Retain(retried, null);

            IEncodeSession refused;
            Assert.Equal(SlotStanding.OtherAttempt,
                slot.TryEnter(Job(Execution, "activation-2", "job-1", "attempt-1"), out refused));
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

        //◆ The original session stays owned through cancellation or an expired observer budget.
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

            //◇ A later caller that returned on its own bound must not swap the session the native owner acts on.
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(owned, handed);
            slot.Retain(acting, replacement);
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(owned, handed);
            slot.Retain(acting, null);

            //◇ A foreign attempt's retain cannot reach this custody.
            slot.Retain(Job("bbbb", "activation-1", "job-1", "attempt-1"), replacement);
            Assert.Same(acting, slot.ReadActive());
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(owned, handed);
        }

        //◆ A stale or mismatched release cannot admit another job while native work still acts.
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

            //◇ The repeated release of a finished attempt must not clear the next attempt that entered.
            Assert.Equal(SlotStanding.Free, slot.TryEnter(other, out handed));
            slot.Retain(other, session);
            slot.ReleaseAfterRetirement(acting);
            Assert.Same(other, slot.ReadActive());
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(other, out handed));
            Assert.Same(session, handed);
        }

        //◆ Closing admission is independent of joining, and ReadActive still identifies actual retained work.
        //◇ After closure the retained session is deliberately no longer handed to anyone, because no entrance
        //◇  is admitted at all; what the slot keeps internally then has no observable consumer but retirement,
        //◇  which reads the attempt rather than the session. The session's retention is therefore asserted
        //◇  above, while admission is still open and a turn can actually receive it.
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

            //◇ While admission is open the retained session is handed back to this attempt's own next turn,
            //◇  and an already retained session is never replaced.
            Assert.Equal(SlotStanding.SameAttempt, slot.TryEnter(acting, out handed));
            Assert.Same(session, handed);
            slot.Retain(acting, null);

            slot.CloseAdmission();

            //◇ Closing admission joins and discards NOTHING: the exact attempt is still held and still
            //◇  identified, so retirement can observe and end precisely it.
            Assert.Same(acting, slot.ReadActive());

            //◇ But nothing enters past that closure - this attempt's own owner included. Closure begins this
            //◇  native owner's lifetime retirement, and entering to "finish the tail" would be resumed native
            //◇  work on an owner already closed for good; retirement drains what is held by reading this slot
            //◇  rather than entering it. A foreign attempt is refused the same way, by closure rather than by
            //◇  the attempt that happens to be held.
            Assert.Equal(SlotStanding.Retiring, slot.TryEnter(acting, out handed));
            Assert.Null(handed);
            Assert.Equal(SlotStanding.Retiring, slot.TryEnter(later, out handed));
            Assert.Null(handed);
            //◇ And those refusals changed nothing they found.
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
