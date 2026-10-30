// ◆ Box case for the seal's read custody through the public factory: the seal holds its own operation and one row
//   read at a time, so exactly two full read allowances seal a source whose rows nest further reads.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] InventoryReadMemory admits a read while fewer than MaxReads are held and its full per-read allowance
    //   fits the total less 256 + 512·MaxReads. The arranged source nests a read inside a row at each seal site: a
    //   frame's use ledger (entry), a job pinning that frame (item pins), a job related to the failed command's
    //   trigger (coverage) and an admitted still of that verification (still witness). Arrangement uses the fixture's
    //   ordinary composition; only the seals run in the two narrow compositions.
    public sealed class SealCustodyBoxTest : IDisposable
    {
        private const long PerRead = 8 * 1024 * 1024;
        private const long TwoAllowances = 2 * PerRead + 256 + 2 * 512;
        private static readonly byte[] FrameBytes = { 0xFF, 0xD8, 1, 2, 3, 4, 5, 0xFF, 0xD9 };
        private static readonly byte[] StillBytes = { 0xFF, 0xD8, 9, 8, 7, 6, 0xFF, 0xD9 };
        private static readonly CommandReference Verification = new CommandReference(MaintainsEvidenceInventorySetup.ExecutionId, "adm-1", 1);
        private readonly MaintainsEvidenceInventorySetup _box = new MaintainsEvidenceInventorySetup();

        public void Dispose() { _box.Dispose(); }

        [Fact]
        public void TheSeal_HoldsItsOperationAndOneRowRead_SoTwoAllowancesSealASourceWhoseRowsNestReads_AndOneByteLessSealsNothing()
        {
            _box.History.Commands = ImmutableArray.Create(FailedVerification());
            var work = new VideoWorkSetup(_box);
            JobFrame frame = work.Frame(FrameBytes, "frame-1", "w-1");
            CandidateRequest shape = _box.Candidate(StillBytes, "still-1");
            var stillUse = new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Optional, Verification, "", null);
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Intake.AcceptCandidate(new CandidateRequest(shape.Grant, shape.Producer,
                shape.Bytes, shape.Kind, shape.Occurrence, stillUse, shape.Cut), CancellationToken.None).Status);
            string trigger = ValueDigest.Of(ImmutableArray.Create(MaintainsEvidenceInventorySetup.ExecutionId, "trigger", "Command", "adm-1"));
            JobRef job = work.Accepted(new JobRequest(_box.Grant, _box.Producer(), "job-1", trigger, TriggerClass.BlockingFailure,
                ImmutableArray.Create(VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), frame)),
                MaintainsEvidenceInventorySetup.Terms().Video, _box.Cut()));
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Failed(job, "frames unreadable"), CancellationToken.None).Status);
            work.RetireProducer();
            _box.History.Terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 3, 7, MaintainsEvidenceInventorySetup.Time(70),
                new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            _box.History.Closure = new CommandRecordingClosure(8, MaintainsEvidenceInventorySetup.Time(80));
            _box.History.Revision = 8;
            Assert.Equal(HandoffStatus.Bound, work.Offer.Finalization.BindHandoff(new HandoffRequest(_box.Grant, "terminal-1", true, _box.Cut()),
                CancellationToken.None).Status);
            long log = _box.LogLength;

            SealAnswer below = Narrow(TwoAllowances - 1).Finalization.SealEvidenceSource(new SealRequest(_box.Grant, _box.Cut()), CancellationToken.None);
            long logAfterBelow = _box.LogLength;
            SealAnswer sealedAnswer = Narrow(TwoAllowances).Finalization.SealEvidenceSource(new SealRequest(_box.Grant, _box.Cut()), CancellationToken.None);

            Assert.Equal(SealStatus.Unavailable, below.Status); Assert.Null(below.Manifest);
            Assert.Equal(log, logAfterBelow);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            SourceManifest m = sealedAnswer.Manifest;
            EvidenceInventoryOffer fresh = _box.Compose();
            Assert.Equal(2, EvidenceSelections.SourceRows(fresh.Read, m, SealedSourceList.Entries, page => page.Entries, _box.Cut()).Length);
            SealedJob sealedJob = Assert.Single(EvidenceSelections.SourceRows(fresh.Read, m, SealedSourceList.Jobs, page => page.Jobs, _box.Cut()));
            Assert.Equal("job-1", sealedJob.Job.JobId);
            Assert.Equal(JobDisposition.Irrecoverable, sealedJob.Disposition);
            Assert.Contains(EvidenceSelections.SourceRows(fresh.Read, m, SealedSourceList.Triggers, page => page.Triggers, _box.Cut()),
                t => t.TriggerId == trigger);
            Assert.Equal(EvidenceStage.Sealed, EvidenceSelections.Point(fresh.Read, _box.Binding, _box.Cut()).Summary.Stage);
        }

        // [Constraint] a fresh box instance over the same root admitting at most two reads, with `total` bytes in all.
        private EvidenceInventoryOffer Narrow(long total)
        {
            var limits = new SourceReadAdmissionLimits(2, PerRead, total, 1024 * 1024, TimeSpan.FromSeconds(120));
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(_box.Root, _box.Clock, limits), _box.History, _box.Tail, _box.Qualification);
        }

        // A blocking verification that failed: both the BlockingFailure trigger and the per-run stills instance apply.
        private static CommandFact FailedVerification()
        {
            var meaning = new ProtectedCommandMeaning("authored-1", 1, CommandIntent.VerifyProperty, "verify", "#status", null, "s-1", "digest",
                WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(Verification, meaning, EffectiveClassification.Blocking, MaintainsEvidenceInventorySetup.Time(20), 2);
            var result = new ObjectiveResult(ObjectiveResultKind.Failed, new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null,
                MaintainsEvidenceInventorySetup.Time(21), false, true, TimeSpan.FromSeconds(1), MaintainsEvidenceInventorySetup.Time(22)));
            return new CommandFact(admission, CommandStage.Completed, null, result, UncertaintyKind.None, null, ContinuationKind.Stop, 0, 3);
        }
    }
}
