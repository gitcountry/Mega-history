//◆ Scope: Owns isolated Record courses, Capture, Recovery, public Review retirements and fixture data.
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
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:        Writes through public Record and reads through public Review over the same bytes, with per-case
    //◆               storage and cleanup.
    internal sealed class ReadSelectionRecordCourse : IDisposable
    {
        private const long MaximumRowBytes = 256 * 1024;
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);
        private readonly List<IRecordControl> courses = new List<IRecordControl>();
        private readonly List<IReviewRetirement> retirements = new List<IReviewRetirement>();
        private readonly List<OwnedCapture> captures = new List<OwnedCapture>();
        private readonly List<IRecovery> recoveries = new List<IRecovery>();
        private readonly string owned;
        private readonly string caseName;
        private readonly TimeProvider clock;
        private readonly string published;
        private bool retainOwnedInputs;
        private bool cleaned;
        private readonly bool ownsRoot = true;

        internal ReadSelectionRecordCourse(string caseName, TimeProvider clock = null)
        {
            this.clock = clock ?? TimeProvider.System;
            this.caseName = caseName;
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Keep the case name in diagnostics and use only the token for the owned directory.
            //◇   Because:    The real recovery scratch filename has its own Windows path budget.
            this.owned = Path.Combine(Path.GetTempPath(), "mi31-coop-read", Token());
            RootPath = Path.Combine(this.owned, "origin");
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use a short separate temporary publication root.
            //◇   Because:    Keeps real Windows publication paths within the path bound.
            this.published = Path.Combine(Path.GetTempPath(), "p" + Token().Substring(0, 7));
            Binding = ExecutionIdentity.BindInvocation(Root, "invocation-" + Token());
        }

        //◆ Scope:
        //◆   Covers:     A second execution bound under this course's storage and publication roots, as one later
        //◆               worker meets two executions of one root. Its cleanup closes its own Record courses and
        //◆               Review retirements.
        //◆   Excludes:   Removing either root, which only the course that created them does, after this one.
        internal ReadSelectionRecordCourse Sibling() { return new ReadSelectionRecordCourse(this); }

        private ReadSelectionRecordCourse(ReadSelectionRecordCourse owner)
        {
            this.clock = owner.clock;
            this.owned = owner.owned;
            this.caseName = owner.caseName;
            this.published = owner.published;
            this.ownsRoot = false;
            RootPath = owner.RootPath;
            Root = owner.Root;
            Binding = ExecutionIdentity.BindInvocation(Root, "invocation-" + Token());
        }

        internal StorageRoot Root { get; }
        internal string RootPath { get; }
        internal ExecutionBinding Binding { get; }
        internal string OwnedRoot { get { return this.owned; } }

        internal string PublicationRoot { get { return this.published; } }
        internal TimeProvider Clock { get { return this.clock; } }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), Budget); }

        //◆ Duty:
        //◆   Actor:      The fixture
        //◆   Do:         Keep record bytes for the caller’s inspection when requested.
        internal void RetainOwnedInputs() { this.retainOwnedInputs = true; }

        //◆ Precondition: Register before starting Capture, with the same terminal and cutoff used by the case.
        internal void OwnCapture(ICaptureControl capture, TerminalSnapshot terminal, ObservationTime cutoff)
        {
            if (capture == null) throw new ArgumentNullException(nameof(capture));
            this.captures.Add(new OwnedCapture(capture, terminal, cutoff));
        }

        //◆ Precondition: Complete one pending registration only after the real ending is accepted. Preserve its exact
        //◆               terminal and cutoff on every retirement retry; never replace an already established ending.
        internal void CompleteCaptureOwnership(ICaptureControl capture, TerminalSnapshot terminal,
            ObservationTime cutoff)
        {
            if (terminal == null) throw new ArgumentNullException(nameof(terminal));
            if (cutoff == null) throw new ArgumentNullException(nameof(cutoff));
            foreach (OwnedCapture owned in this.captures)
            {
                if (!ReferenceEquals(owned.Control, capture)) continue;
                if (owned.Terminal != null)
                    throw new InvalidOperationException("this capture already has its accepted ending");
                owned.Terminal = terminal;
                owned.Cutoff = cutoff;
                return;
            }
            throw new InvalidOperationException("this capture was not registered before starting");
        }

        internal IRecovery OwnRecovery(IRecovery recovery)
        {
            if (recovery == null) throw new ArgumentNullException(nameof(recovery));
            this.recoveries.Add(recovery);
            return recovery;
        }

        private sealed class OwnedCapture
        {
            internal readonly ICaptureControl Control;
            internal TerminalSnapshot Terminal;
            internal ObservationTime Cutoff;

            internal OwnedCapture(ICaptureControl control, TerminalSnapshot terminal, ObservationTime cutoff)
            { Control = control; Terminal = terminal; Cutoff = cutoff; }
        }

        //◆ Invariant:    Public Record construction does not acquire the course.
        internal ExecutionFactsOffer Records()
        {
            ExecutionFactsOffer offer = ExecutionFactsBox.Create(Clock, MaximumRowBytes);
            this.courses.Add(offer.Control);
            return offer;
        }

        //◆ Precondition: Acquire the public course before any append.
        internal RecordOpenAnswer Open(ExecutionFactsOffer facts)
        {
            return facts.Control.Open(Binding, RecordOpenPurpose.Live, Cut(), CancellationToken.None);
        }

        internal ReviewReadsOffer Reviews(IRecordRead read) { return Reviews(read, Limits()); }

        internal ITestCatalogueRead Catalogue(IRecordRead read)
        {
            ITestCatalogueRead catalogue;
            ImmutableArray<IReviewRetirement> owned;
            ReviewReadsBox.CreateCatalogue(Root, read, Limits(), Clock, out catalogue, out owned);
            this.retirements.AddRange(owned);
            return catalogue;
        }

        //◆ Scope:        Composes public Review over a separate read root using the same record reader and original
        //◆               identity.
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

        internal ReviewReadLimits Limits()
        {
            return new ReviewReadLimits(2, 256, 64, 8 * 1024 * 1024, 16, 1024 * 1024);
        }

        //◆ Invariant:    The supported volume profile changes only the evidence scan ceiling.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a 2048-fact allowance.
        //◇   Because:    It covers eight source requests of 256 facts.
        internal ReviewReadLimits ScaleLimits()
        {
            return new ReviewReadLimits(2, 256, 64, 8 * 1024 * 1024, 256, 1024 * 1024);
        }

        internal ReadReviewRequest Rows()
        {
            return new ReadReviewRequest(Binding, Unconstrained(), 64, 8 * 1024 * 1024, null, Cut());
        }

        //◆ Scope:        Builds the test's established resource sample at its controlled observation time.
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

        internal ObjectiveResult FailedRead(int ordinal)
        {
            CommandObservations observations = new CommandObservations("provider-coop",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null,
                Observed(50000000L + ordinal), false, false, null, Observed(51000000L + ordinal));
            return new ObjectiveResult(ObjectiveResultKind.Failed, observations);
        }

        //◆ Scope:        Authors representative window facts without promising frame bytes or a native encode.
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

        internal LifecycleFact BoundaryCause(string identity)
        {
            return new LifecycleFact(identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, Observed(70000000L), null, null, OwnClosureScope.None, null, null, 1L);
        }

        internal WindowFact BoundaryWindow(string windowId, TriggerClass triggerClass, string lifecycleFactIdentity,
            bool hasFootage, ImmutableArray<MissingExtent>? missing = null)
        {
            return new WindowFact(windowId, null, triggerClass, VideoObligation(triggerClass),
                "profile-digest-coop", Observed(71000000L), Observed(72000000L), false, Observed(71500000L),
                hasFootage ? ImmutableArray.Create(new FrameReference("boundary-frame", "frames/boundary.jpg",
                    new ContentBinding(12, "boundary-frame-digest"), null, Observed(71500000L), Observed(71500000L),
                    FrameRepresentation.Observed, 1L)) : ImmutableArray<FrameReference>.Empty,
                missing ?? ImmutableArray<MissingExtent>.Empty, lifecycleFactIdentity);
        }

        //◆ Precondition: A job definition requires closure over the exact recorded window set.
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

        //◆ Scope:        Seeds accepted completion and qualified-output facts for matched-window assessment.
        internal JobProgress AcceptedProgress(string jobId)
        {
            QualifiedArtifact output = new QualifiedArtifact("art-" + jobId, jobId, null, "video",
                "qualification-rule-coop", jobId + ".mp4", null, "source-digest-coop", Observed(74000000L));
            return new JobProgress(jobId, "attempt-coop-1", JobStanding.Completed, null, null, null, output,
                Observed(74000000L));
        }

        //◆ Duty:
        //◆   Actor:      The caller
        //◆   Do:         Create the stage into which Record copies the stable pair.
        internal StorageRoot OwnedPublicationStage()
        {
            Directory.CreateDirectory(this.published);
            return new StorageRoot(this.published);
        }

        //◆ Invariant:    The live handoff supplies no Evidence extent. Record selects the one it holds.
        internal HandoffFact Handover(string identity, string lifecycleIdentity)
        {
            return new HandoffFact(identity, new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity),
                ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, null, null, RecordFault.None,
                new ParticipantIdentity(4120, Moment(8), "runtime-host"), Observed(79000000L));
        }

        internal ReadReviewRequest RowsPage(int maximumItems, string after)
        {
            return new ReadReviewRequest(Binding, Unconstrained(), maximumItems, 8 * 1024 * 1024, after, Cut());
        }

        //◆ Invariant:    An empty capture closure promises no windows, stills or gaps. Record still validates its
        //◆               identities.
        internal CaptureClosure ClosureNamingNothing(string identity)
        {
            return new CaptureClosure(identity, 1L, Observed(73000000L), CaptureClosureReason.Ended,
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
        }

        internal TerminalProposal Ending(string lifecycleIdentity)
        {
            return new TerminalProposal(TerminalOutcome.Succeeded, 1L, Observed(75000000L),
                new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity));
        }

        internal RecordingClosure RecordingClosed(string identity, string lifecycleIdentity)
        {
            return new RecordingClosure(identity, new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity),
                Observed(76000000L));
        }

        internal FinalizedFact Finalized(string identity, string lifecycleIdentity, RecordPrefix evidence)
        {
            return new FinalizedFact(identity, new TerminalBasis(BasisKind.Lifecycle, lifecycleIdentity), evidence,
                EvidenceCompleteness.Owed, ObservedEffect.Observed, Observed(77000000L));
        }

        //◆ Precondition: A publication report must name the exact finalized pair and its stated scope.
        internal PublicationFact Published(string identity, PublicationScope scope, RecordPrefix commands,
            RecordPrefix evidence, PublicationStanding standing)
        {
            return new PublicationFact(identity, commands, evidence, scope,
                scope == PublicationScope.Local ? RootPath : PublicationRoot, standing, null, Observed(78000000L));
        }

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
            return Activation(new FrozenPolicyResolution(FrozenPolicyKind.Resolved, policyDigest, terms,
                InvalidSettingsReason.None));
        }

        //◆ Scope:        Freezes a policy the case already resolved, such as one read through the real settings box.
        internal ActivationSnapshot Activation(FrozenPolicyResolution policy)
        {
            return new ActivationSnapshot(Binding, "invocation-coop-1",
                new ExternalReferences("run-coop-1", "SuiteCoop.ReadSelection", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false), policy,
                new DeadlineCoordinates(880000000L, "coop-clock-1", TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(8), "runtime-host"),
                new ParticipantIdentity(915, Moment(8), "runner"),
                Observed(12000000L), 1L, "meaning-coop");
        }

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

        internal ObjectiveResult ZeroObservations()
        {
            CommandObservations observations = new CommandObservations(null,
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, null, null, false, false,
                null, Observed(32000000L));
            return new ObjectiveResult(ObjectiveResultKind.Succeeded, observations);
        }

        //◆ BoundInference:
        //◆   From:       Snapshot of every relative path, byte length and SHA-256.
        //◆   Warrants:   A later comparison detects changes to the source files.
        internal ImmutableArray<string> Bytes()
        {
            List<string> facts = new List<string>();
            foreach (string path in Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories))
            {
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

        //◆ Duty:
        //◆   Actor:      The fixture
        //◆   Do:         Attempt all retirements and root removal, preserving the assertion failure and cleanup
        //◆               results.
        internal void Run(Action<ReadSelectionRecordCourse> assertion)
        {
            Exception primary = null;
            Exception cleanup = null;
            try { assertion(this); }
            catch (Exception failure) { primary = failure; RetainOwnedInputs(); }
            try { Cleanup(); }
            catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null)
                throw new AggregateException("read-selection assertion and cleanup failed for " + this.caseName
                    + ". Owned root retained at " + this.owned, primary, cleanup);
            if (primary != null)
                throw new InvalidOperationException("read-selection assertion failed for " + this.caseName
                    + ". Owned root retained at " + this.owned, primary);
            if (cleanup != null) throw cleanup;
        }

        public void Dispose() { Cleanup(); }

        //◆ Duty:
        //◆   Actor:      The fixture
        //◆   Do:         Retire fact producers before Review and Record. Keep Record open while a producer's custody
        //◆               is unconfirmed. Remove roots only after every owner confirms its end.
        private void Cleanup()
        {
            //◆ Invariant:    Confirmed cleanup runs once even if a using block disposes the fixture again.
            if (this.cleaned) return;
            MonotonicCut cut = Cut();
            List<string> failures = new List<string>();
            List<Exception> thrown = new List<Exception>();
            List<OwnedCapture> owedCaptures = new List<OwnedCapture>();
            foreach (OwnedCapture capture in this.captures)
            {
                try { capture.Control.StopCaptureSources(capture.Cutoff); }
                catch (Exception failure)
                { failures.Add("capture stop threw: " + failure.Message); thrown.Add(failure); }
                try
                {
                    CaptureAnswer answer = capture.Control.RetireCapture(capture.Terminal, capture.Cutoff, cut,
                        CancellationToken.None);
                    if (answer == null || answer.Standing != CaptureStanding.Retired)
                    {
                        owedCaptures.Add(capture);
                        failures.Add("capture retirement answered " + (answer == null ? "no answer"
                            : answer.Standing + "/" + answer.Fault + ": " + answer.Reason));
                    }
                }
                catch (Exception failure)
                {
                    owedCaptures.Add(capture);
                    failures.Add("capture retirement threw: " + failure.Message);
                    thrown.Add(failure);
                }
            }
            this.captures.Clear();
            this.captures.AddRange(owedCaptures);
            List<IRecovery> owedRecoveries = new List<IRecovery>();
            foreach (IRecovery recovery in this.recoveries)
            {
                try
                {
                    ReconcileAnswer answer = recovery.Retire(cut, CancellationToken.None);
                    if (answer == null || answer.Status != ReconcileStatus.Settled || answer.NativeCustodyOwed)
                    {
                        owedRecoveries.Add(recovery);
                        failures.Add("recovery retirement answered " + (answer == null ? "no answer"
                            : answer.Status + ", native custody owed=" + answer.NativeCustodyOwed));
                    }
                }
                catch (Exception failure)
                {
                    owedRecoveries.Add(recovery);
                    failures.Add("recovery retirement threw: " + failure.Message);
                    thrown.Add(failure);
                }
            }
            this.recoveries.Clear();
            this.recoveries.AddRange(owedRecoveries);
            //◆ Invariant:    One throwing or unconfirmed owner cannot prevent the fixture from attempting the others.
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
                if (this.captures.Count != 0 || this.recoveries.Count != 0)
                {
                    owedCourses.Add(course);
                    continue;
                }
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
            this.retirements.Clear();
            this.retirements.AddRange(owedRetirements);
            this.courses.Clear();
            this.courses.AddRange(owedCourses);
            if (failures.Count == 0 && !this.retainOwnedInputs && this.ownsRoot)
            {
                try { Directory.Delete(this.owned, true); }
                catch (IOException failure)
                { failures.Add("owned root removal failed, retained at " + this.owned + ": " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { failures.Add("owned root removal failed, retained at " + this.owned + ": " + failure.Message); }
                if (failures.Count == 0 && Directory.Exists(this.owned))
                    failures.Add("the owned root still exists after removal at " + this.owned);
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
