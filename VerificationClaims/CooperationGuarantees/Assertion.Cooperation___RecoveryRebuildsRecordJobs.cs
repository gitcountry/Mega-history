//◆ Recovery rebuilds a real record's closed-capture jobs as persisted Job rows and releases its own courses.
//◆ Best-known arts: public-composition cooperation test; real append log; crash-consistent later-writer rebuild.
//◇ Minimal sufficiency: the existing owned record course plus the two public boxes; no substitute record.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
namespace Mega.Tests.CooperationGuarantees
{
    //◆ Proof scope: the real join from the background worker's recovery to the real execution record. A real live
    //◆ producer appends an accepted window and closes its capture through the public record box and departs; real
    //◆ recovery, composed through the public ExecutionObligationsBox.CreateWorker, then opens that same record as
    //◆ the later writer, discovers its accepted prefix pair, folds the real evidence and appends real Job rows
    //◆ that are read back from the record itself.
    //◆ The union is the real shared pure policy, obtained through CaptureBox.CreateWindowUnion, so the jobs the
    //◆ record persists here are the ones that policy actually derives. These cases state only what any correct
    //◆ union must give for their own windows — overlapping windows of one domain form one job covering both —
    //◆ and assert nothing about how it merges, splits or separates domains beyond that.
    //◆ Remaining recovery — proposed outcome, evidence completeness, media, qualification, finalization and
    //◆ publication — stays owed, so every pass still throws that branch. None of this is a settled Reconcile.
    public sealed class RecoveryRebuildsRecordJobsCooperationTest
    {
        private const string WindowId = "window-recovered-1";
        private const string OverlappedId = "window-recovered-2";
        private const string ProfileDigest = "profile-digest-coop";
        private const string Cause = "deadline-recovered-1";

        //◆ The jobs a departed producer never defined become persisted Job rows of its own record, appended once,
        //◆ with the recovery courses released afterwards.
        [Fact]
        public void Recovery_RebuildsTheClosedCapturesJobsAsPersistedRecordRows_AndReleasesItsCourses()
        {
            new ReadSelectionRecordCourse("RecoveryRebuildsRecordJobs").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L));

                IRecovery recovery = Worker(course, facts);
                //◆ The remaining-recovery branch is owed, so the pass throws after its real appends.
                Owed(recovery, course);
                VideoJob[] persisted = PersistedJobs(course, facts);
                //◆ One closed window forms one job of the record's own rows, covering that window.
                Assert.Single(persisted);
                Assert.Equal(new[] { WindowId }, Names(persisted[0].WindowIds));

                //◆ An exact retry resumes the one accepted open and converges on the same persisted rows.
                Owed(recovery, course);
                Assert.Equal(JobIds(persisted), JobIds(PersistedJobs(course, facts)));

                //◆ Every course this recovery opened is actually released; nothing stays retained.
                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            });
        }

        //◆ Two accepted windows of one domain that overlap, 100..600 and 250..500, are one closed job of this
        //◆ record covering both: the shared pure union derives it and the record persists exactly that one row.
        //◇ This states only what any correct union must give for these two windows, not how it merges; the
        //◇ derived job identity and bounds are the policy's own and are not asserted here.
        [Fact]
        public void Recovery_PersistsOneClosedJobRow_ForTwoOverlappingAcceptedWindows()
        {
            new ReadSelectionRecordCourse("RecoveryUnionsOverlappingWindows").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteClosedCapture(course, facts, Overlapping(course, WindowId, 100L, 600L),
                    Overlapping(course, OverlappedId, 250L, 500L));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course);

                VideoJob[] persisted = PersistedJobs(course, facts);
                Assert.Single(persisted);
                //◆ Both accepted windows belong to that one job; neither is dropped and neither is split out.
                string[] covered = Names(persisted[0].WindowIds);
                Assert.Equal(2, covered.Length);
                Assert.Contains(WindowId, covered);
                Assert.Contains(OverlappedId, covered);

                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ A real capture the producer never closed names no closed window set, so recovery persists no Job row
        //◆ at all. An unclosed capture is not an empty healthy completed set.
        [Fact]
        public void Recovery_PersistsNoJobRow_WhenTheRealCaptureWasNeverClosed()
        {
            new ReadSelectionRecordCourse("RecoveryLeavesUnclosedCapture").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                WriteWindowWithoutClosing(course, facts, Overlapping(course, WindowId, 100L, 600L));

                IRecovery recovery = Worker(course, facts);
                Owed(recovery, course);

                Assert.Empty(PersistedJobs(course, facts));
                Assert.Equal(ReconcileStatus.Settled,
                    recovery.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ One real live producer: it activates, records its boundary cause and each window, closes its capture
        //◆ naming exactly those windows and departs by releasing both streams. It defines no job, so recovery is
        //◆ the first writer to form them.
        private static void WriteClosedCapture(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            params WindowFact[] windows)
        {
            Windows(course, facts, windows);
            var named = new string[windows.Length];
            for (int at = 0; at < windows.Length; at++) named[at] = windows[at].WindowId;
            Committed("close capture", facts.Capture.CloseCapture(
                new CaptureClosure("cc-recovered-1", 1L, course.Observed(700L), CaptureClosureReason.Deadline,
                    ImmutableArray.Create(named), ImmutableArray<string>.Empty, ImmutableArray<string>.Empty),
                course.Cut(), CancellationToken.None));
            Departed(course, facts);
        }

        private static void WriteWindowWithoutClosing(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            params WindowFact[] windows)
        {
            Windows(course, facts, windows);
            Departed(course, facts);
        }

        private static void Windows(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            WindowFact[] windows)
        {
            RecordOpenAnswer opened = course.Open(facts);
            Assert.True(opened.Status == RecordOpenStatus.Opened,
                "the public course open answered " + opened.Status + "/" + opened.Fault);
            Committed("activate", facts.Commands.Activate(
                course.Activation(course.VideoObligation(TriggerClass.ExecutionTimeout)), course.Cut(),
                CancellationToken.None));
            Committed("lifecycle", facts.Commands.RecordLifecycle(course.BoundaryCause(Cause), null, course.Cut(),
                CancellationToken.None));
            for (int at = 0; at < windows.Length; at++)
                Committed("window " + windows[at].WindowId,
                    facts.Capture.RecordWindow(windows[at], course.Cut(), CancellationToken.None));
        }

        //◆ One accepted window of this execution's own domain and profile over an exact source interval, so the
        //◆ shared union sees two real overlapping windows rather than fixture defaults.
        private static WindowFact Overlapping(ReadSelectionRecordCourse course, string windowId, long from,
            long to)
        {
            return new WindowFact(windowId, null, TriggerClass.ExecutionTimeout,
                course.VideoObligation(TriggerClass.ExecutionTimeout), ProfileDigest, course.Observed(from),
                course.Observed(to), false, course.Observed(from), ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty, Cause);
        }

        //◆ The producer's exclusion and handles are gone, as a departed process's would be, so recovery can
        //◆ actually become this record's later writer.
        private static void Departed(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the live producer did not release both streams, so recovery could not become the later writer: "
                    + closed.Fault);
        }

        //◆ Real recovery through the public worker composition only, over this same root, record course factory
        //◆ and reader, with the real shared pure window union. The owners later phases reach are not supplied,
        //◆ because no body here calls them.
        private static IRecovery Worker(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            var options = new WorkerOptions(course.Root, course.RootPath, TimeSpan.FromSeconds(30), 16,
                TimeSpan.FromSeconds(1), null, course.Clock);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses,
                facts.Read, facts.Outcome, CaptureBox.CreateWindowUnion(), null, null, null, null, null, null,
                null, null, null);
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ Reaches recovery and discards its owed remaining-recovery throw, for a claim about the rows the pass
        //◆ left in the real record rather than about its answer. It never converts that throw into an answer.
        private static void Owed(IRecovery recovery, ReadSelectionRecordCourse course)
        {
            Assert.Throws<NotImplementedException>(
                () => { recovery.ReconcileExecution(new ReconcileRequest(course.Binding, course.Cut()),
                    CancellationToken.None); });
        }

        //◇ The pinned immutable reference offers no instance ToArray, so a named set is copied by hand.
        private static string[] Names(ImmutableArray<string> names)
        {
            if (names.IsDefault) return new string[0];
            var copied = new string[names.Length];
            for (int at = 0; at < names.Length; at++) copied[at] = names[at];
            return copied;
        }

        private static string[] JobIds(VideoJob[] jobs)
        {
            var ids = new string[jobs.Length];
            for (int at = 0; at < jobs.Length; at++) ids[at] = jobs[at].JobId;
            return ids;
        }

        //◆ Every Job row this execution's real evidence stream now holds, read back through the record's own
        //◆ source read and evidence reader, in appended order.
        private static VideoJob[] PersistedJobs(ReadSelectionRecordCourse course, ExecutionFactsOffer facts)
        {
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read,
                "the record's own source read answered " + sources.Status + "/" + sources.Fault);
            if (sources.Evidence == null) return new VideoJob[0];
            IEvidenceFactReader reader;
            RecordReadStatus opened = facts.Read.OpenEvidence(course.Root, sources.Evidence, out reader,
                course.Cut(), CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's evidence reader answered " + opened);
            var found = new VideoJob[sources.Evidence.LastSequence + 1];
            int held = 0;
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(1, sources.Evidence.End, course.Cut(),
                        CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                    {
                        RecordedEvidence row = page.Facts[at];
                        if (row == null || row.Kind != EvidenceFactKind.Job || row.Job == null) continue;
                        found[held] = row.Job;
                        held++;
                    }
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(course.Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's own evidence reader was not released: " + released.Status + "/"
                        + released.Fault);
            }
            var exact = new VideoJob[held];
            for (int at = 0; at < held; at++) exact[at] = found[at];
            return exact;
        }

        private static void Committed(string step, FactWriteAnswer answer)
        {
            Assert.True(answer.Status == FactWriteStatus.Committed,
                "the real record did not commit " + step + ": " + answer.Status + "/" + answer.Fault);
        }
    }
}
