// ◆ Owns one real EvidenceInventoryBox on a test-owned storage root, drives it through its public offers to a bound
//   handoff (with or without accepted video work), and composes the review reads box over its real read.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] the Pair's real participants are this box and the inventory box; every other neighbour is a
    //   consumer-local substitute (PairNeighbours). Setup validates its own preconditions (an answer that is not the
    //   expected one throws); the assertions keep the oracle. Read owns cursor release in finally; construction is
    //   inert. WithPair removes successful inputs, but retains available failed inputs with their exact root.
    internal sealed class InventoryPairSetup : IDisposable
    {
        internal const string ExecutionId = "exec-pair";
        internal const string TerminalIdentity = "terminal-pair";
        private static readonly byte[] FrameBytes = { 0xFF, 0xD8, 9, 8, 7, 0xFF, 0xD9 };
        private bool _ownsRoot;

        internal InventoryPairSetup()
        {
            RootPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "mega-rr-pair-" + Guid.NewGuid().ToString("N")));
            try
            {
                if (Directory.Exists(RootPath)) throw new InvalidOperationException("fresh pair root already exists");
                _ownsRoot = true;
                Directory.CreateDirectory(RootPath);
                Root = new StorageRoot(RootPath);
                Binding = new ExecutionBinding(Root, ExecutionId, "act-pair");
                Grant = new WriterGrant(Binding, "live-holder", 3, "fence-3", GrantPurpose.Live);
                Tail = new AdmittingWriteTail(Grant);
                History = new PairHistory(Binding, new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "settings-pair", Terms(), InvalidSettingsReason.None));
                Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, Clock, ReadLimits), History, Tail, Qualification);
            }
            catch (Exception primary)
            {
                RetainInputs(primary);
                throw;
            }
        }

        internal static void WithPair(Action<InventoryPairSetup> body)
        {
            var pair = new InventoryPairSetup();
            Exception failure = null;
            try { body(pair); }
            catch (Exception primary) { failure = primary; }
            finally
            {
                if (failure == null)
                {
                    try { pair.Dispose(); }
                    catch (Exception cleanup) { failure = cleanup; }
                }
                if (failure != null) pair.RetainInputs(failure);
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void RetainInputs(Exception failure)
        {
            if (_ownsRoot) failure.Data["InventoryPairRetainedRoot"] = RootPath;
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal ExecutionBinding Binding { get; }
        internal WriterGrant Grant { get; }
        internal SteppingClock Clock { get; } = new SteppingClock();
        internal AdmittingWriteTail Tail { get; }
        internal PairHistory History { get; }
        internal SwitchedQualification Qualification { get; } = new SwitchedQualification();
        internal EvidenceInventoryOffer Inventory { get; }
        // [Constraint] this finite fixture passes the same producer profile to EI and the review composition;
        //   encoded page/work budgets are separate from its decoded state allowance.
        internal SourceReadAdmissionLimits ReadLimits { get; } = new SourceReadAdmissionLimits(4, 1048576, 4194304, 262144, TimeSpan.FromSeconds(30));

        internal ReviewReadsOffer Reads()
        {
            return ServesReviewReadsSetup.ComposePair(new PairCatalog(Binding), History, Inventory.Read, new AbsentPublication(), Clock, ReadLimits);
        }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        internal JobSummary ReadJob(JobRef job)
        {
            MonotonicCut cut = Cut();
            EvidenceAnswer summary = Read(EvidenceReadSelection.ForSummary(), null, cut);
            if (summary.Page.Summary == null) throw new InvalidOperationException("inventory summary missing");
            var expected = new InventoryReadExpectation(summary.Page.Pin, 0);
            EvidenceAnswer selected = Read(EvidenceReadSelection.ForJob(job), expected, cut);
            if (selected.Page.Jobs.IsDefault || selected.Page.Jobs.Length != 1 ||
                selected.Page.Jobs[0] == null || !SameJob(selected.Page.Jobs[0].Job, job))
                throw new InvalidOperationException("accepted job not read");
            return selected.Page.Jobs[0];
        }

        internal EvidenceReadPage ReadSummary(InventoryReadExpectation expected = null)
        { return Read(EvidenceReadSelection.ForSummary(), expected, Cut()).Page; }

        private EvidenceAnswer Read(EvidenceReadSelection selection, InventoryReadExpectation expected, MonotonicCut cut)
        {
            EvidenceReadCursor cursor = null;
            long pass = -1, offset = -1;
            Exception failure = null;
            try
            {
                while (!cut.Lapsed(Clock.GetElapsedTime(cut.EntryTimestamp)))
                {
                    EvidenceAnswer answer = Inventory.Read.ReadEvidence(new ReadEvidenceRequest(Binding, expected, selection, 0,
                        new SourceReadPageBudget(1, 1048576), new SourceReadWorkBudget(8388608), cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null)
                        cursor = answer.Progress.Continuation;
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null)
                        cursor = answer.Page.Continuation;
                    if (cut.Lapsed(Clock.GetElapsedTime(cut.EntryTimestamp)))
                        throw new InvalidOperationException("inventory selection outlasted its cut");
                    if (answer != null && answer.Status == EvidenceReadStatus.Ready)
                    {
                        EvidenceReadPage page = answer.Page;
                        InventoryReadPin pin = page == null ? null : page.Pin;
                        if (pin == null || !SameBinding(pin.Binding, Binding) || pin.Revision < 0 || pin.CommittedEndOffset < 0 ||
                            string.IsNullOrEmpty(pin.TailDigest) || page.Selection == null || page.Selection.Kind != selection.Kind ||
                            !SameJob(page.Selection.Job, selection.Job) || page.Selection.Item != null || page.FromIndex != 0 ||
                            page.End != SourcePageEnd.Complete || page.Continuation != null ||
                            selection.Kind == EvidenceReadKind.Summary && page.Summary == null ||
                            expected != null && (pin.Revision < expected.MinimumRevision || expected.ExactPin != null &&
                                (!SameBinding(pin.Binding, expected.ExactPin.Binding) || pin.Revision != expected.ExactPin.Revision ||
                                pin.CommittedEndOffset != expected.ExactPin.CommittedEndOffset || pin.TailDigest != expected.ExactPin.TailDigest)))
                            throw new InvalidOperationException("inventory selection returned a foreign row or prefix");
                        return answer;
                    }
                    if (answer == null || answer.Status != EvidenceReadStatus.Scanning || answer.Progress == null || cursor == null ||
                        string.IsNullOrEmpty(cursor.Token) || answer.Progress.CompletedPasses < 0 || answer.Progress.NextInputOffset < 0 ||
                        answer.Progress.CompletedPasses < pass || answer.Progress.CompletedPasses == pass && answer.Progress.NextInputOffset <= offset)
                        throw new InvalidOperationException("inventory selection failed or did not advance");
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                throw new InvalidOperationException("inventory selection outlasted its cut");
            }
            catch (Exception primary) { failure = primary; throw; }
            finally
            {
                try { if (cursor != null) Inventory.Read.ReleaseEvidenceRead(cursor); }
                catch (Exception cleanup)
                {
                    if (failure != null) throw new AggregateException("inventory selection and cursor cleanup failed", failure, cleanup);
                    throw;
                }
            }
        }

        private static bool SameExecution(string left, string right)
        {
            if (left == null || right == null) return left == right;
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
            {
                char a = left[i], b = right[i];
                if (a >= 'A' && a <= 'Z') a = (char)(a + ('a' - 'A'));
                if (b >= 'A' && b <= 'Z') b = (char)(b + ('a' - 'A'));
                if (a != b) return false;
            }
            return true;
        }

        private static bool SameBinding(ExecutionBinding left, ExecutionBinding right)
        {
            return left != null && right != null && left.Root != null && right.Root != null &&
                left.Root.Identity == right.Root.Identity && SameExecution(left.ExecutionId, right.ExecutionId) && left.ActivationId == right.ActivationId;
        }

        internal static bool SameJob(JobRef left, JobRef right)
        {
            if (left == null || right == null) return left == right;
            return SameExecution(left.ExecutionId, right.ExecutionId) && left.JobId == right.JobId &&
                left.TriggerId == right.TriggerId && left.AcceptedRevision == right.AcceptedRevision;
        }

        internal static ObservationTime Time(long tick)
        {
            var utc = new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-pair", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static PolicyTerms Terms()
        {
            var obligations = ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure));
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152, TimeSpan.FromSeconds(1), 64);
            return new PolicyTerms("1", obligations, capture, Video, new AdmissionTerms(50, 90, "machine", TimeSpan.FromMinutes(1)));
        }

        private static readonly VideoSpecification Video = new VideoSpecification(960, 600, 4, 700000, 100663296, 60, 11796480, 16);

        private ProducerRef Producer() { return new ProducerRef(ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, 1); }

        // [Constraint] the small case-owned tree is observed as physical bytes, without knowing the provider's
        //   filenames or parsing its format. Read-only review must preserve every file's name, length and content.
        internal ImmutableArray<string> StorageSnapshot()
        {
            string[] files = Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            var snapshot = ImmutableArray.CreateBuilder<string>(files.Length);
            foreach (string file in files)
            {
                using (var input = File.OpenRead(file))
                using (var sha = System.Security.Cryptography.SHA256.Create())
                {
                    long length = input.Length;
                    string digest = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                    snapshot.Add(file.Substring(RootPath.Length + 1) + "|" + length.ToString(CultureInfo.InvariantCulture) + "|" + digest);
                }
            }
            return snapshot.ToImmutable();
        }

        // [Constraint] a producer that registered and retired with nothing accepted, then the handoff bound for the
        //   terminal: no job, the seal and the publication owed.
        internal void BindWithoutJobs()
        {
            Register();
            Retire();
            Bind();
        }

        // [Constraint] one accepted frame, one accepted video job over it (Pending), the producer retired and the
        //   handoff bound: the job, the seal and the publication owed. Qualification is allowed only for the frame.
        internal JobRef BindWithPendingVideo()
        {
            Register();
            Qualification.Allow = true;
            string sha = Sha(FrameBytes);
            var occurrence = new SourceOccurrence("frame-1", new ObservedSession("s-1", 1), Time(10), false, new ContentBinding(FrameBytes.Length, sha));
            var use = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, new CommandReference(ExecutionId, "adm-3", 3), "w-1", TriggerClass.BlockingFailure);
            AcceptAnswer frame = Inventory.Intake.AcceptCandidate(new CandidateRequest(Grant, Producer(), ImmutableArray.Create(FrameBytes), CandidateKind.Jpeg, occurrence, use, Cut()), CancellationToken.None);
            Qualification.Allow = false;
            if (frame.Status != AcceptStatus.Accepted) throw new InvalidOperationException("frame not accepted: " + frame.Status + " " + frame.Refusal);
            var window = new JobWindow("w-1", Time(0), Time(1000), false, ImmutableArray.Create(new JobFrame(frame.Item, occurrence)), ImmutableArray<EvidenceGap>.Empty);
            JobAnswer job = Inventory.Jobs.AcceptVideoWork(new JobRequest(Grant, Producer(), "job-1", "trigger-1", TriggerClass.BlockingFailure, ImmutableArray.Create(window), Video, Cut()), CancellationToken.None);
            if (job.Status != AcceptStatus.Accepted) throw new InvalidOperationException("job not accepted: " + job.Status + " " + job.Refusal);
            Retire();
            Bind();
            return job.Job;
        }

        private void Register()
        {
            ProducerAnswer registered = Inventory.Intake.RegisterProducer(new RegisterProducerRequest(Grant, Producer(), Cut()), CancellationToken.None);
            if (registered.Status != ProducerStatus.Registered) throw new InvalidOperationException("producer not registered: " + registered.Status);
        }

        private void Retire()
        {
            ProducerAnswer retired = Inventory.Intake.RetireProducer(new RetireProducerRequest(Grant, Producer(), ImmutableArray<EvidenceGap>.Empty, Cut()), CancellationToken.None);
            if (retired.Status != ProducerStatus.Retired) throw new InvalidOperationException("producer not retired: " + retired.Status);
        }

        private void Bind()
        {
            History.Terminal = new TerminalSnapshot(TerminalIdentity, TerminalOutcome.Failed, 3, 7, Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            History.Closure = new CommandRecordingClosure(8, Time(80));
            History.Revision = 8;
            HandoffAnswer bound = Inventory.Finalization.BindHandoff(new HandoffRequest(Grant, TerminalIdentity, true, Cut()), CancellationToken.None);
            if (bound.Status != HandoffStatus.Bound) throw new InvalidOperationException("handoff not bound: " + bound.Status);
        }

        private static string Sha(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new System.Security.Cryptography.SHA256Managed()) { hash = sha.ComputeHash(bytes); }
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        public void Dispose()
        {
            if (!_ownsRoot || !Directory.Exists(RootPath)) return;
            Exception last = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    foreach (string file in Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
                    Directory.Delete(RootPath, true);
                    return;
                }
                catch (IOException e) { last = e; }
                catch (UnauthorizedAccessException e) { last = e; }
                Thread.Sleep(100);
            }
            throw new InvalidOperationException("owned pair root cleanup incomplete: " + RootPath, last);
        }
    }
}
