//◆ Owns this case's real storage root, its record courses, every public review retirement and its own fixture values.
//◆ Best-known arts: public-root composition; owner-driven confirmed cleanup; per-case resource isolation.
//◇ Minimal sufficiency: one owned directory plus public box factories; no substitute record and no shared fixture.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ This case writes through the real Record and reads through the public Review box over the same bytes. Each
    //◆  instance owns a private directory under the process temporary root and one real execution identity, so
    //◆  concurrent cases never share a root, a file or an execution. Every course and every review retirement is
    //◆  retained so cleanup observes their actual answers even when the assertion failed first.
    internal sealed class ReadSelectionRecordCourse : IDisposable
    {
        private const long MaximumRowBytes = 256 * 1024;
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);
        private readonly List<IRecordControl> courses = new List<IRecordControl>();
        private readonly List<IReviewRetirement> retirements = new List<IReviewRetirement>();
        private readonly string owned;
        private readonly TimeProvider clock;
        //◆ This case's own short configured publication root, outside the owned record root.
        private readonly string published;
        private bool retainOwnedInputs;
        private bool cleaned;

        internal ReadSelectionRecordCourse(string caseName, TimeProvider clock = null)
        {
            this.clock = clock ?? TimeProvider.System;
            this.owned = Path.Combine(Path.GetTempPath(), "mi31-coop-read", caseName + "-" + Token());
            RootPath = Path.Combine(this.owned, "origin");
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
            //◆ A SHORT configured publication root of this case's own, directly under the process temporary
            //◆  directory. It is deliberately NOT under the owned root: a staged publication path carries this
            //◆  execution's 64-character id twice (once in the stage name, once as the execution directory
            //◆  within it), so the supported configured destination is bounded near 44 characters and a root
            //◆  nested beside the record bytes cannot fit. This is the supported profile, not a universal
            //◆  claim, and it is removed with this case rather than left behind.
            this.published = Path.Combine(Path.GetTempPath(), "p" + Token().Substring(0, 7));
            Binding = ExecutionIdentity.BindInvocation(Root, "invocation-" + Token());
        }

        internal StorageRoot Root { get; }
        internal string RootPath { get; }
        internal ExecutionBinding Binding { get; }
        internal string OwnedRoot { get { return this.owned; } }

        //◆ The configured PUBLICATION root: the parent a sealed execution namespace appears under, and the
        //◆  physical read root a receiving reader binds, with the original binding supplying the execution.
        internal string PublicationRoot { get { return this.published; } }
        internal TimeProvider Clock { get { return this.clock; } }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), Budget); }

        //◆ Keep this case's own record bytes instead of removing them, for a failure cleanup cannot see. A case whose
        //◆  body failed calls this first: IDisposable cannot be told about that failure, and a removed root destroys
        //◆  the only raw diagnostics for a bad append or read.
        internal void RetainOwnedInputs() { this.retainOwnedInputs = true; }

        //◆ One real record course, composed only through the public Record box. Construction opens nothing, and the
        //◆  control is tracked before any acquisition, so a failed or lost Open still leaves an owned course here.
        internal ExecutionFactsOffer Records()
        {
            ExecutionFactsOffer offer = ExecutionFactsBox.Create(Clock, MaximumRowBytes);
            this.courses.Add(offer.Control);
            return offer;
        }

        //◆ The actual public acquisition this course requires before any append, with this fixture's own exact
        //◆  binding and the live purpose a writing producer uses. The answer is returned unjudged: the oracle is
        //◆  the assertion's, so a refused Open cannot pass here as arrangement success.
        internal RecordOpenAnswer Open(ExecutionFactsOffer facts)
        {
            return facts.Control.Open(Binding, RecordOpenPurpose.Live, Cut(), CancellationToken.None);
        }

        //◆ One real review composition, through the public Review box only, over this same root as read-only
        //◆  authority: it receives the record's reader and nothing that could append. Each composition's own three
        //◆  retirements are retained so cleanup joins all of them.
        internal ReviewReadsOffer Reviews(IRecordRead read) { return Reviews(read, Limits()); }

        //◆ One real review composition over a DIFFERENT physical read root, with this same record reader: the
        //◆  receiving side of a portable copy, which binds the original execution identity while reading bytes
        //◆  that live somewhere else. Its retirements are retained exactly as the origin-rooted one's are.
        internal ReviewReadsOffer ReviewsAt(StorageRoot readRoot, IRecordRead read)
        {
            ReviewReadsOffer offer = ReviewReadsBox.Create(readRoot, read, Limits(), Clock);
            if (offer == null) throw new InvalidOperationException("the public review box established no offer");
            if (offer.Retirements.IsDefault)
                throw new InvalidOperationException("the public review box established no retirement set");
            foreach (IReviewRetirement retirement in offer.Retirements) this.retirements.Add(retirement);
            return offer;
        }

        internal ReviewReadsOffer Reviews(IRecordRead read, ReviewReadLimits limits)
        {
            ReviewReadsOffer offer = ReviewReadsBox.Create(Root, read, limits, Clock);
            if (offer == null) throw new InvalidOperationException("the public review box established no offer");
            if (offer.Retirements.IsDefault)
                throw new InvalidOperationException("the public review box established no retirement set");
            foreach (IReviewRetirement retirement in offer.Retirements) this.retirements.Add(retirement);
            return offer;
        }

        //◆ Bounds well above one legal row and this case's few facts, so the page shape is never what this case is
        //◆  actually measuring.
        internal ReviewReadLimits Limits()
        {
            return new ReviewReadLimits(2, 256, 64, 8 * 1024 * 1024, 16, 1024 * 1024);
        }

        //◆ The named profile the volume case is supported under. Every bound except one is the small case's own: the
        //◆  existing eight-mebibyte page ceiling already admits a whole pair of that size once a single ask carries a
        //◆  real batch of facts, so the source batch cap is the only bound chosen here and no new bound exists.
        //◇ Reach is the ceiling divided by the source page, times that batch: 8 asks of 256 facts, so 2048 facts.
        internal ReviewReadLimits ScaleLimits()
        {
            return new ReviewReadLimits(2, 256, 64, 8 * 1024 * 1024, 256, 1024 * 1024);
        }

        internal ReadReviewRequest Rows()
        {
            return new ReadReviewRequest(Binding, Unconstrained(), 64, 8 * 1024 * 1024, null, Cut());
        }

        //◆ One synthetic recorded resource reading. This is an authored established measurement appended through the
        //◆  real record: it is a recorded volume, never a claim that any sampler or twenty-minute run produced it.
        internal ResourceSample Sample(int ordinal)
        {
            return new ResourceSample("tick-" + ordinal.ToString("D5", CultureInfo.InvariantCulture),
                new Measured<double>(Disposition.Observed, 11.5),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(120)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(1000)),
                new Measured<long>(Disposition.Observed, 256L * 1024 * 1024),
                new Measured<long>(Disposition.Observed, 768L * 1024 * 1024),
                new Measured<long>(Disposition.Observed, 40L * 1024 * 1024 * 1024),
                ImmutableArray<ProcessResources>.Empty, Observed(40000000L + ordinal));
        }

        //◆ A conclusive failed read: the one result kind a failure page must find, with its own established
        //◆  observations rather than an unknown or a fabricated effect.
        internal ObjectiveResult FailedRead(int ordinal)
        {
            CommandObservations observations = new CommandObservations("provider-coop",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null,
                Observed(50000000L + ordinal), false, false, null, Observed(51000000L + ordinal));
            return new ObjectiveResult(ObjectiveResultKind.Failed, observations);
        }

        //◆ One recorded capture window of this execution, as representative content only. It promises no frame and
        //◆  claims no shortage, and this execution's policy names no video obligation, so it forces no coverage
        //◆  verdict in either direction.
        internal WindowFact Window(string windowId, CommandReference command)
        {
            return new WindowFact(windowId, command, TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                "profile-digest-coop", Observed(60000000L), Observed(61000000L), false, Observed(60500000L),
                ImmutableArray<FrameReference>.Empty, ImmutableArray<MissingExtent>.Empty);
        }

        internal EvidenceObligation VideoObligation(TriggerClass triggerClass)
        {
            return new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, triggerClass);
        }

        //◆ One recorded execution deadline owning no command at all: the global cause whose footage had no honest
        //◆  association route until a window could reference this fact's own already-owned identity.
        internal LifecycleFact BoundaryCause(string identity)
        {
            return new LifecycleFact(identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, Observed(70000000L), null, null, OwnClosureScope.None, null, null, 1L);
        }

        //◆ A boundary window naming no command, carrying the reference to the lifecycle fact it was observed for.
        //◆  Its promised frames are an established empty set and its bounds are established, so the window's own
        //◆  selected-frame and timing inputs are known and only its job outcome decides coverage.
        internal WindowFact BoundaryWindow(string windowId, TriggerClass triggerClass, string lifecycleFactIdentity, bool hasFootage)
        {
            return new WindowFact(windowId, null, triggerClass, VideoObligation(triggerClass),
                "profile-digest-coop", Observed(71000000L), Observed(72000000L), false, Observed(71500000L),
                hasFootage ? ImmutableArray.Create(new FrameReference("boundary-frame", "frames/boundary.jpg",
                    new ContentBinding(12, "boundary-frame-digest"), null, Observed(71500000L), Observed(71500000L),
                    FrameRepresentation.Observed, 1L)) : ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty, lifecycleFactIdentity);
        }

        //◆ Capture's own closure over exactly the windows this case recorded, which a job definition requires.
        internal CaptureClosure Closure(string identity, string windowId)
        {
            return new CaptureClosure(identity, 1L, Observed(73000000L), CaptureClosureReason.Deadline,
                ImmutableArray.Create(windowId), ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
        }

        internal VideoJob VideoJobOver(string jobId, string windowId)
        {
            return new VideoJob(jobId, "profile-digest-coop", "coop-clock-1", 71000000L, 72000000L,
                ImmutableArray.Create(windowId));
        }

        //◆ An accepted completed encode with an actual qualified output, which is what a matched window needs
        //◆  before its coverage may read Complete. This is an accepted-facts relationship only: no frame was
        //◆  captured and no byte was natively qualified by this case.
        internal JobProgress AcceptedProgress(string jobId)
        {
            QualifiedArtifact output = new QualifiedArtifact("art-" + jobId, jobId, null, "video",
                "qualification-rule-coop", jobId + ".mp4", null, "source-digest-coop", Observed(74000000L));
            return new JobProgress(jobId, "attempt-coop-1", JobStanding.Completed, null, null, null, output,
                Observed(74000000L));
        }

        //◆ This case's own publication stage, created here because Record copies a stable pair into a stage the
        //◆  CALLER owns: the record never creates or clears it. Cleanup removes it on the same confirmed terms as
        //◆  the owned root, so nothing is left behind in the temporary directory.
        internal StorageRoot OwnedPublicationStage()
        {
            Directory.CreateDirectory(this.published);
            return new StorageRoot(this.published);
        }

        //◆ The handover this execution's own ending produced, naming the same basis and the exact Evidence extent
        //◆  this course sealed, which the record compares against its own. Its foreground cleanup is observed, so
        //◆  no cleanup stays owed and the only duty a reader can still find outstanding is publication.
        internal HandoffFact Handover(string identity, string lifecycleIdentity, RecordPrefix evidence)
        {
            return new HandoffFact(identity, new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity),
                ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, null, evidence, RecordFault.None,
                new ParticipantIdentity(4120, Moment(8), "runtime-host"), Observed(79000000L));
        }

        //◆ One bounded rows request of this case's own, small enough that a legal multi-row execution must hand
        //◆  back a continuation rather than fitting in one page. The bound is the request's, never the record's.
        internal ReadReviewRequest RowsPage(int maximumItems, string after)
        {
            return new ReadReviewRequest(Binding, Unconstrained(), maximumItems, 8 * 1024 * 1024, after, Cut());
        }

        //◆ A capture closure that promises nothing: no window, no still and no gap. Record checks every identity
        //◆  a closure names against this course's own accepted Evidence row keys and refuses one it never
        //◆  recorded, so a closure may only name what its own course actually appended. An execution that
        //◆  recorded a resource series alone promised no window, and this states exactly that rather than
        //◆  naming a window to satisfy the seal.
        internal CaptureClosure ClosureNamingNothing(string identity)
        {
            return new CaptureClosure(identity, 1L, Observed(73000000L), CaptureClosureReason.Ended,
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
        }

        //◆ The ending this execution actually reached, proposed on its own recorded lifecycle fact. A finalization
        //◆  must name this same basis, so both are built from the one lifecycle identity rather than two literals.
        internal TerminalProposal Ending(string lifecycleIdentity)
        {
            return new TerminalProposal(TerminalOutcome.Succeeded, 1L, Observed(75000000L),
                new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity));
        }

        //◆ This course's own recording closure over that same ending basis: the prerequisite a finalization needs.
        internal RecordingClosure RecordingClosed(string identity, string lifecycleIdentity)
        {
            return new RecordingClosure(identity, new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity),
                Observed(76000000L));
        }

        //◆ The finalized boundary over the exact Evidence extent this course actually sealed, which the record
        //◆  compares against its own. Completeness travels as stated: Owed is this execution's honest standing,
        //◆  and a Complete claim would additionally require the closed capture a caller must really have.
        internal FinalizedFact Finalized(string identity, string lifecycleIdentity, RecordPrefix evidence)
        {
            return new FinalizedFact(identity, new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity), evidence,
                EvidenceCompleteness.Owed, ObservedEffect.Observed, Observed(77000000L));
        }

        //◆ One publication report of the stated scope naming the exact finalized pair the record requires it to
        //◆  carry. The local destination is this origin's own root and the configured one this case's publication
        //◆  root, so neither is an invented path.
        internal PublicationFact Published(string identity, PublicationScope scope, RecordPrefix commands,
            RecordPrefix evidence, PublicationStanding standing)
        {
            return new PublicationFact(identity, commands, evidence, scope,
                scope == PublicationScope.Local ? RootPath : PublicationRoot, standing, null, Observed(78000000L));
        }

        //◆ The actual durable size of this case's recorded source, from the files themselves. These are measured
        //◆  bytes; a page byte allowance reserves what an ask may deliver and is not a quantity of this kind.
        internal long OwnedByteLength()
        {
            long total = 0;
            foreach (string path in Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories))
                total = total + new FileInfo(path).Length;
            return total;
        }

        internal ReviewFilter Unconstrained()
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }

        internal ObservationTime Observed(long tick)
        {
            return new ObservationTime("coop-clock-1", true, tick, tick + 3, Disposition.Observed,
                Moment(9), Moment(10), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        internal DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 11, 2, hour, 30, 0, 0, TimeSpan.Zero);
        }

        //◆ One fully established activation for this execution, with a frozen soft-failure allowance the read side
        //◆  can classify against. A case needing more of this run's frozen promise supplies its own obligations;
        //◆  the per-run resource one every execution owes is always present.
        internal ActivationSnapshot Activation(params EvidenceObligation[] additional)
        {
            return Activation(new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L,
                TimeSpan.FromSeconds(5), 64), "policy-digest-coop", additional);
        }

        internal ActivationSnapshot Activation(CaptureTerms capture, string policyDigest,
            params EvidenceObligation[] additional)
        {
            EvidenceObligation[] declared = new EvidenceObligation[1 + (additional == null ? 0 : additional.Length)];
            declared[0] = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
            for (int at = 0; additional != null && at < additional.Length; at++)
                declared[1 + at] = additional[at];
            ImmutableArray<EvidenceObligation> obligations = ImmutableArray.Create(declared);
            PolicyTerms terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                capture,
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return new ActivationSnapshot(Binding, "invocation-coop-1",
                new ExternalReferences("run-coop-1", "SuiteCoop.ReadSelection", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, policyDigest, terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, "coop-clock-1", TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(8), "runtime-host"),
                new ParticipantIdentity(915, Moment(8), "runner"),
                Observed(12000000L), 1L, "meaning-coop");
        }

        //◆ Two admissions that differ in exactly one leaf: the typed selection's kind. Every raw field the caller
        //◆  authored, including the selection's own key column, row key and column order, is the same text in both.
        internal CommandAdmission Admission(string admissionId, long sequence, BrowserReadKind kind)
        {
            BrowserReadSelection selection = new BrowserReadSelection(kind, "Id", "row-7",
                ImmutableArray.Create("Id", "Name", "Total"));
            ProtectedCommandMeaning meaning = new ProtectedCommandMeaning("authored-coop", 14,
                CommandIntent.VerifyCollection, "verify collection", "#grid", "group-coop", "session-coop",
                "input-digest-coop", WaitIntent.Verification, "GridPage",
                ImmutableArray.Create("Id", "Name", "Total"), "row-7", TimeSpan.FromSeconds(30), "authored",
                selection);
            return new CommandAdmission(new CommandReference(Binding.ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.ContinuationPermitted, Observed(22000000L + sequence), 4L);
        }

        //◆ A succeeded read whose observations are actually zero: no provider code, no details, no diagnostics, no
        //◆  polls, no session and nothing observed. Established empty, never unknown and never fabricated.
        internal ObjectiveResult ZeroObservations()
        {
            CommandObservations observations = new CommandObservations(null,
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, null, null, false, false,
                null, Observed(32000000L));
            return new ObjectiveResult(ObjectiveResultKind.Succeeded, observations);
        }

        //◆ Every file this root holds, by path, exact length and the actual SHA-256 of its bytes, so a read-only
        //◆  consumer can be held to changing none of them: an equal-length in-place overwrite changes the digest.
        internal ImmutableArray<string> Bytes()
        {
            List<string> facts = new List<string>();
            foreach (string path in Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories))
            {
                //◆ Streamed per small owned file and shared, so no whole-root content is buffered and a lingering
                //◆  handle cannot turn this oracle into an exception. These bytes are never decoded here.
                using (FileStream bytes = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (SHA256Managed digest = new SHA256Managed())
                {
                    long length = bytes.Length;
                    byte[] hash = digest.ComputeHash(bytes);
                    StringBuilder hex = new StringBuilder(hash.Length * 2);
                    for (int i = 0; i < hash.Length; i++)
                        hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                    facts.Add(path.Substring(RootPath.Length) + "|"
                        + length.ToString(CultureInfo.InvariantCulture) + "|" + hex.ToString());
                }
            }
            facts.Sort(StringComparer.Ordinal);
            return ImmutableArray.Create(facts.ToArray());
        }

        //◆ Run the assertion, then always attempt every retirement, every course close and the root removal. A
        //◆  failed assertion retains this case's record bytes, and the report names that exact path, because a
        //◆  retained diagnostic nobody can find is no diagnostic; the original failure travels as the inner one.
        internal void Run(Action<ReadSelectionRecordCourse> assertion)
        {
            Exception primary = null;
            Exception cleanup = null;
            try { assertion(this); }
            catch (Exception failure) { primary = failure; RetainOwnedInputs(); }
            try { Cleanup(); }
            catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null)
                throw new AggregateException("read-selection assertion and cleanup failed; owned root retained at "
                    + this.owned, primary, cleanup);
            if (primary != null)
                throw new InvalidOperationException("read-selection assertion failed; owned root retained at "
                    + this.owned, primary);
            if (cleanup != null) throw cleanup;
        }

        //◆ Run always cleans, so this is the safety net for a case that holds this owner directly: an unconfirmed
        //◆  cleanup leaves this repeatable rather than reporting a custody that never ended.
        public void Dispose() { Cleanup(); }

        //◆ Owner-first: every review retirement is joined and its actual answer observed, then every course is
        //◆  closed and both append streams confirmed, then the owned root is removed only when nothing is owed for
        //◆  diagnosis. A failure at any stage does not skip the later ones, and the report names the retained path.
        private void Cleanup()
        {
            //◆ A confirmed cleanup runs once, so a case may also hold this owner in a using block without a second
            //◆  removal turning an absent root into a false failure. One that left anything owed stays repeatable.
            if (this.cleaned) return;
            MonotonicCut cut = Cut();
            List<string> failures = new List<string>();
            //◆ An owner that threw keeps its actual exception, with its own type and stack, for the report.
            List<Exception> thrown = new List<Exception>();
            //◆ Each owner is attempted on its own: a throwing or unconfirmed one is kept in its own list and never
            //◆  stops the owners after it from being asked.
            List<IReviewRetirement> owedRetirements = new List<IReviewRetirement>();
            foreach (IReviewRetirement retirement in this.retirements)
            {
                try
                {
                    ReaderCloseAnswer answer = retirement.Retire(cut, CancellationToken.None);
                    if (answer == null)
                    { owedRetirements.Add(retirement); failures.Add("a review retirement established no answer"); }
                    else if (answer.Status != ReaderCloseStatus.Retired)
                    {
                        owedRetirements.Add(retirement);
                        failures.Add("review retirement answered " + answer.Status + "/" + answer.Fault);
                    }
                }
                catch (Exception failure)
                {
                    owedRetirements.Add(retirement);
                    failures.Add("review retirement threw: " + failure.Message);
                    thrown.Add(failure);
                }
            }
            List<IRecordControl> owedCourses = new List<IRecordControl>();
            foreach (IRecordControl course in this.courses)
            {
                try
                {
                    RecordCloseAnswer answer = course.Close(cut, CancellationToken.None);
                    if (answer == null)
                    { owedCourses.Add(course); failures.Add("a course close established no answer"); }
                    else if (!answer.CommandsClosed || !answer.EvidenceClosed)
                    {
                        owedCourses.Add(course);
                        failures.Add("course close left CommandsClosed=" + answer.CommandsClosed
                            + " EvidenceClosed=" + answer.EvidenceClosed + " fault=" + answer.Fault);
                    }
                }
                catch (Exception failure)
                {
                    owedCourses.Add(course);
                    failures.Add("course close threw: " + failure.Message);
                    thrown.Add(failure);
                }
            }
            //◆ Only an owner that actually confirmed is released. A normally ended course is removed; one whose
            //◆  custody is unconfirmed is retained, because dropping its reference would not end that custody.
            this.retirements.Clear();
            this.retirements.AddRange(owedRetirements);
            this.courses.Clear();
            this.courses.AddRange(owedCourses);
            if (failures.Count == 0 && !this.retainOwnedInputs)
            {
                try { Directory.Delete(this.owned, true); }
                catch (IOException failure)
                { failures.Add("owned root removal failed, retained at " + this.owned + ": " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { failures.Add("owned root removal failed, retained at " + this.owned + ": " + failure.Message); }
                if (failures.Count == 0 && Directory.Exists(this.owned))
                    failures.Add("the owned root still exists after removal at " + this.owned);
                //◆ This case's own short publication root is removed on the same confirmed terms, because it
                //◆  lies outside the owned root and would otherwise be left behind in the temporary directory.
                //◇ It may never have been created: a case that configured no publication is not a failure.
                if (Directory.Exists(this.published))
                {
                    try { Directory.Delete(this.published, true); }
                    catch (IOException failure)
                    { failures.Add("publication root retained at " + this.published + ": " + failure.Message); }
                    catch (UnauthorizedAccessException failure)
                    { failures.Add("publication root retained at " + this.published + ": " + failure.Message); }
                    if (failures.Count == 0 && Directory.Exists(this.published))
                        failures.Add("the publication root still exists after removal at " + this.published);
                }
            }
            else if (failures.Count > 0)
            {
                failures.Add("owned root retained for diagnosis at " + this.owned);
                if (Directory.Exists(this.published))
                    failures.Add("publication root retained for diagnosis at " + this.published);
            }
            if (failures.Count > 0)
            {
                string report = "read-selection cleanup was not confirmed: " + string.Join("; ", failures);
                if (thrown.Count > 0) throw new AggregateException(report, thrown);
                throw new InvalidOperationException(report);
            }
            this.cleaned = true;
        }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
