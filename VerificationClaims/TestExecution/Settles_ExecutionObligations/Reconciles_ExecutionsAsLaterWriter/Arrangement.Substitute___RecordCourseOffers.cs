//◆ Scope: Script Record courses, read cursors and Recovery collaborators, and record the requests they receive.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ Invariant:    Each Create supplies one independent ScriptedCourse recorded in construction order.
    internal sealed class RecordCourseOffers : IRecordCourseFactory
    {
        private readonly List<ScriptedCourse> _created = new List<ScriptedCourse>();
        private RecordOpenAnswer _open = ScriptedCourse.Opened();
        private RecordCloseAnswer _close = ScriptedCourse.BothClosed();
        private FactWriteAnswer _write;
        private FactWriteAnswer[] _artifactAnswers;
        private FactWriteAnswer[] _closureAnswers;
        private bool _recordingAlreadyClosed;
        private FactWriteAnswer _captureClosureAnswer;
        private TerminalBasis _acceptedTerminal;
        private FactWriteAnswer[] _progressAnswers;
        private ParticipantIdentity _activationHost;
        private bool _policyUnresolved;
        private bool _constructNothing;
        private bool _acquisition;

        internal IList<ScriptedCourse> Created { get { return _created; } }

        internal void ScriptOpen(RecordOpenAnswer open) { _open = open; }

        internal void ScriptClose(RecordCloseAnswer close) { _close = close; }

        //◆ Invariant:    Cases may script exact append answers by invocation and lose an acknowledgement without
        //◆               causing native effects.
        internal void ScriptWrite(FactWriteAnswer write) { _write = write; }

        internal void ScriptArtifactAnswers(params FactWriteAnswer[] answers) { _artifactAnswers = answers; }
        internal void ScriptClosureAnswers(params FactWriteAnswer[] answers) { _closureAnswers = answers; }
        internal void ScriptRecordingAlreadyClosed() { _recordingAlreadyClosed = true; }

        internal void ScriptCaptureClosureAnswer(FactWriteAnswer answer) { _captureClosureAnswer = answer; }
        internal void ScriptAcceptedTerminal(TerminalBasis basis) { _acceptedTerminal = basis; }

        internal void ScriptProgressAnswers(params FactWriteAnswer[] answers) { _progressAnswers = answers; }

        internal void ScriptActivationHost(ParticipantIdentity host) { _activationHost = host; }

        internal void ScriptUnresolvedPolicy(bool unresolved) { _policyUnresolved = unresolved; }

        internal void ScriptNoCourse() { _constructNothing = true; }

        //◆ Invariant:    Every course made after this call admits the torn-Evidence acquisition.
        internal void ScriptEvidenceAcquisition() { _acquisition = true; }

        //◆ Invariant:    A case may act when a course is asked for, before it is made or opened.
        internal Action Constructing { get; set; }

        public void Create(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordWork work)
        {
            if (_constructNothing)
            {
                control = null;
                commands = null;
                capture = null;
                work = null;
                return;
            }
            Constructing?.Invoke();
            var course = new ScriptedCourse(_open, _close);
            if (_write != null) course.ScriptWrite(_write);
            if (_artifactAnswers != null) course.ScriptArtifactAnswers(_artifactAnswers);
            if (_closureAnswers != null) course.ScriptClosureAnswers(_closureAnswers);
            if (_recordingAlreadyClosed) course.ScriptRecordingAlreadyClosed();
            if (_captureClosureAnswer != null) course.ScriptCaptureClosureAnswer(_captureClosureAnswer);
            if (_acceptedTerminal != null) course.ScriptAcceptedTerminal(_acceptedTerminal);
            if (_progressAnswers != null) course.ScriptProgressAnswers(_progressAnswers);
            if (_activationHost != null) course.ScriptActivationHost(_activationHost);
            if (_policyUnresolved) course.ScriptUnresolvedPolicy(true);
            if (_acquisition) course.AllowEvidenceAcquisition = true;
            _created.Add(course);
            control = course;
            commands = course;
            capture = course;
            work = course;
        }
    }

    //◆ Scope:
    //◆   Covers:     Script Commands and Evidence opens, selected reads and close answers.
    //◆   Excludes:   Real cursor paging and an OS close stall. A scripted Owed answer only exercises Recovery's
    //◆               handling of unobserved close.
    internal sealed class ScriptedRecordRead : IRecordRead
    {
        private readonly List<ScriptedEvidenceCursor> _opened = new List<ScriptedEvidenceCursor>();
        private RecordReadStatus _open = RecordReadStatus.Read;
        private bool _handBackNoCursor;
        private ImmutableArray<RecordedEvidence> _rows = ImmutableArray.Create(new RecordedEvidence[0]);
        private RecordReadStatus _walk = RecordReadStatus.End;
        private ReaderCloseAnswer _close = ScriptedEvidenceCursor.Retired();
        private SourceRead _sources;
        private string _origin;
        private SourceRead _namespace;
        private FinalizedFact _finalized;
        private bool _evidenceEstablished;
        private readonly List<ScriptedCommandCursor> _openedCommands = new List<ScriptedCommandCursor>();
        private ImmutableArray<RecordedCommand> _commandRows = ImmutableArray.Create(new RecordedCommand[0]);
        private RecordReadStatus _commandWalk = RecordReadStatus.End;

        internal IList<ScriptedEvidenceCursor> Opened { get { return _opened; } }

        internal IList<ScriptedCommandCursor> OpenedCommands { get { return _openedCommands; } }

        internal int SourceReads { get; private set; }

        internal RecordPrefix LastEvidencePrefix { get; private set; }
        internal ReaderCloseAnswer EvidenceBindClose { get; set; }
        internal RecordFault EvidenceBindFault { get; set; }

        internal void ScriptOpen(RecordReadStatus status, bool handBackNoCursor)
        {
            _open = status;
            _handBackNoCursor = handBackNoCursor;
        }

        //◆ Invariant:    The cursor receives the supplied rows in appended order and the scripted terminal read
        //◆               standing.
        internal void ScriptRows(ImmutableArray<RecordedEvidence> rows, RecordReadStatus walk)
        {
            _rows = rows;
            _walk = walk;
            _evidenceEstablished = true;
        }

        internal void ScriptSources(SourceRead sources) { _sources = sources; }

        //◆ BoundInference:
        //◆   From:       A scripted already-accepted finalization.
        //◆   Warrants:   Its stable Commands boundary is the one the simulated record reports.
        internal void ScriptFinalized(FinalizedFact finalized) { _finalized = finalized; }

        internal void ScriptClose(ReaderCloseAnswer close) { _close = close; }

        //◆ Invariant:    The first requested root is the origin. A different root represents the configured namespace
        //◆               and defaults to Unavailable, preventing convergence on a publication that the case never
        //◆               established.
        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            SourceReads++;
            if (_origin == null && readRoot != null) _origin = readRoot.Identity;
            if (readRoot != null && !string.Equals(readRoot.Identity, _origin, StringComparison.OrdinalIgnoreCase))
            {
                NamespaceReads++;
                return _namespace ?? new SourceRead(RecordReadStatus.Unavailable, RecordFault.None, null, null,
                    null, null);
            }
            if (_sources != null) return _sources;
            //◆ Invariant:    A usable Commands read with Evidence uses Read/None and the prefix. Genuine lazy absence
            //◆               uses Read/Missing and null. Cases explicitly script damage or unavailability.
            return new SourceRead(RecordReadStatus.Read,
                _evidenceEstablished ? RecordFault.None : RecordFault.Missing,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands),
                _evidenceEstablished ? ScriptedCourse.PrefixFor(binding, RecordStream.Evidence) : null,
                _finalized,
                _finalized == null ? null : ScriptedCourse.PrefixFor(binding, RecordStream.Commands));
        }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
            out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut, CancellationToken cancellation)
        {
            fault = EvidenceBindFault;
            close = EvidenceBindClose;
            if (_handBackNoCursor)
            {
                reader = null;
                return _open;
            }
            LastEvidencePrefix = prefix;
            var cursor = new ScriptedEvidenceCursor(_rows, _walk, _close);
            _opened.Add(cursor);
            reader = cursor;
            return _open;
        }

        internal void ScriptPublishedNamespace(SourceRead received) { _namespace = received; }

        //◆ Invariant:    The configured namespace returns the exact scripted source pair for convergence.
        internal SourceRead PublishedPair(ExecutionBinding binding)
        {
            return new SourceRead(RecordReadStatus.Read, RecordFault.None,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands),
                ScriptedCourse.PrefixFor(binding, RecordStream.Evidence),
                _finalized,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands));
        }

        internal int NamespaceReads { get; private set; }

        internal void ScriptCommandRows(ImmutableArray<RecordedCommand> rows, RecordReadStatus walk)
        {
            _commandRows = rows;
            _commandWalk = walk;
        }

        //◆ Invariant:    The first accepted terminal is shared across scripted reads of this prefix.
        internal TerminalSnapshot LatchedTerminal
        {
            get
            {
                for (int i = 0; !_commandRows.IsDefault && i < _commandRows.Length; i++)
                    if (_commandRows[i] != null && _commandRows[i].Terminal != null) return _commandRows[i].Terminal;
                return null;
            }
        }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
            out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
        {
            var cursor = new ScriptedCommandCursor(_commandRows, _commandWalk);
            _openedCommands.Add(cursor);
            reader = cursor;
            return RecordReadStatus.Read;
        }

        public string ExecutionFolderKey(string executionId) { throw Unreached("ExecutionFolderKey"); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("DiscoverActivation"); }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("ReadActivation"); }

        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("ReadReleasedHandoff"); }

        private static InvalidOperationException Unreached(string member)
        {
            return new InvalidOperationException("this increment's evidence fold reaches no " + member);
        }
    }

    //◆ Scope:
    //◆   Covers:     Return the scripted Evidence rows on one data page, then the terminal standing, and honor scripted
    //◆               Owed or Retired close answers.
    //◆   Excludes:   Later-page recovery decisions and native cursor cleanup.
    internal sealed class ScriptedEvidenceCursor : IEvidenceFactReader
    {
        private readonly ImmutableArray<RecordedEvidence> _rows;
        private readonly RecordReadStatus _walk;
        private readonly ReaderCloseAnswer _close;
        private bool _drained;

        internal ScriptedEvidenceCursor(ImmutableArray<RecordedEvidence> rows, RecordReadStatus walk,
            ReaderCloseAnswer close)
        {
            _rows = rows;
            _walk = walk;
            _close = close;
        }

        internal int Pages { get; private set; }
        internal int Closes { get; private set; }

        internal ReaderCloseAnswer NextClose { get; set; }

        internal static ReaderCloseAnswer Retired()
        {
            return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
        }

        internal static ReaderCloseAnswer Unreturned(RecordFault fault)
        {
            return new ReaderCloseAnswer(ReaderCloseStatus.Owed, fault);
        }

        public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Pages++;
            if (_drained)
                return new EvidencePage(_walk, RecordFault.None, null, 0,
                    ImmutableArray.Create(new RecordedEvidence[0]));
            _drained = true;
            return new EvidencePage(_walk, RecordFault.None, null, _rows.Length, _rows);
        }

        public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            Closes++;
            if (NextClose != null)
            {
                ReaderCloseAnswer scripted = NextClose;
                NextClose = null;
                return scripted;
            }
            return _close;
        }
    }

    //◆ Scope:
    //◆   Covers:     Return one Commands data page, a scripted terminal read standing and a successful close.
    //◆   Excludes:   Later-page handling and an Owed Commands close.
    internal sealed class ScriptedCommandCursor : ICommandFactReader
    {
        private readonly ImmutableArray<RecordedCommand> _rows;
        private readonly RecordReadStatus _walk;
        private bool _drained;

        internal ScriptedCommandCursor(ImmutableArray<RecordedCommand> rows, RecordReadStatus walk)
        {
            _rows = rows;
            _walk = walk;
        }

        internal int Pages { get; private set; }
        internal int Closes { get; private set; }

        public CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Pages++;
            if (_drained)
                return new CommandPage(_walk, RecordFault.None, null, 0,
                    ImmutableArray.Create(new RecordedCommand[0]));
            _drained = true;
            return new CommandPage(_walk, RecordFault.None, null, _rows.Length, _rows);
        }

        public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            Closes++;
            return ScriptedEvidenceCursor.Retired();
        }
    }

    //◆ Scope:
    //◆   Covers:     Record the exact facts sent to the scripted fold policy.
    //◆   Excludes:   Correctness of the real lifecycle policy.
    internal sealed class ScriptedOutcomePolicy : IExecutionOutcomeRules
    {
        private readonly List<OutcomeFacts> _proposed = new List<OutcomeFacts>();
        private readonly List<OutcomeCommand> _foldedPrevious = new List<OutcomeCommand>();
        private readonly List<OutcomeCommand> _foldedAccepted = new List<OutcomeCommand>();
        private readonly List<LifecycleFact> _pendingCauses = new List<LifecycleFact>();
        private readonly List<ExecutionDecision> _decisions = new List<ExecutionDecision>();
        private ExecutionDecision _decision = new ExecutionDecision(ContinuationKind.Stop, null, null);

        internal IList<OutcomeFacts> Proposed { get { return _proposed; } }

        internal IList<OutcomeCommand> FoldedPrevious { get { return _foldedPrevious; } }
        internal IList<OutcomeCommand> FoldedAccepted { get { return _foldedAccepted; } }

        internal IList<LifecycleFact> PendingCauses { get { return _pendingCauses; } }

        internal void ScriptDecision(ExecutionDecision decision) { _decision = decision; }

        //◆ Invariant:    Per-call policy answers are used in order and the last answer repeats.
        internal void ScriptDecisions(params ExecutionDecision[] decisions)
        {
            _decisions.Clear();
            _decisions.AddRange(decisions);
        }

        public OutcomeCommand ProjectAccepted(CommandFact fact)
        {
            if (fact == null || fact.Admission == null || fact.Admission.Reference == null) return null;
            if (fact.Admission.Meaning == null) return null;
            CommandObservations observations = fact.Result != null ? fact.Result.Observations : fact.Observations;
            return new OutcomeCommand(fact.Admission.Reference, fact.Admission.Meaning.Intent,
                fact.Admission.Classification, fact.Stage,
                fact.Result != null ? fact.Result.Kind : (ObjectiveResultKind?)null, fact.Uncertainty,
                observations != null ? observations.Session : null,
                observations != null ? observations.Observed : fact.Admission.Started);
        }

        public CommandOutcomeSummary ObserveAccepted(CommandOutcomeSummary prior, OutcomeCommand previous,
            OutcomeCommand accepted)
        {
            _foldedPrevious.Add(previous);
            _foldedAccepted.Add(accepted);
            return new CommandOutcomeSummary(prior.SoftFailureCount + 1, prior.SupportedFailure,
                prior.UnresolvedWithoutProviderLossCount);
        }

        public ExecutionDecision Propose(OutcomeFacts facts, OutcomeCommand pendingCommand,
            LifecycleFact pendingLifecycle)
        {
            _proposed.Add(facts);
            _pendingCauses.Add(pendingLifecycle);
            if (_decisions.Count == 0) return _decision;
            return _decisions[_proposed.Count <= _decisions.Count
                ? _proposed.Count - 1 : _decisions.Count - 1];
        }
    }

    //◆ Scope:
    //◆   Covers:     Return the scripted union result for the supplied windows.
    //◆   Excludes:   Actual pure job derivation.
    internal sealed class ScriptedWindowUnion : IWindowUnion
    {
        private ImmutableArray<VideoJob> _jobs = ImmutableArray.Create(new VideoJob[0]);

        internal int Merges { get; private set; }
        internal ImmutableArray<WindowFact> Merged { get; private set; }

        internal void ScriptJobs(ImmutableArray<VideoJob> jobs) { _jobs = jobs; }

        public ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows)
        {
            Merges++;
            Merged = closedWindows;
            return _jobs;
        }
    }

    //◆ Scope:
    //◆   Covers:     Record exact course Open, Evidence acquisition, Close and recovered append requests. An
    //◆               Opened course carries the arranged activation and Commands prefix.
    //◆   Excludes:   Physical acquisition or release of Record exclusion and handles.
    //◆ Invariant:    Scripted append order is evidence of the request order, and the case chooses the acceptance or
    //◆               refusal.
    internal sealed class ScriptedCourse : IRecordControl, IRecordCommands, IRecordCapture, IRecordWork
    {
        public bool IsEvidenceEndUnestablished() { return false; }

        private readonly List<string> _definedJobs = new List<string>();
        private readonly List<string> _recoveredCauses = new List<string>();
        private readonly List<TerminalProposal> _recoveredTerminals = new List<TerminalProposal>();
        private readonly List<LifecycleFact> _recoveredLifecycles = new List<LifecycleFact>();
        private readonly List<string> _appends = new List<string>();
        private readonly List<JobProgress> _progress = new List<JobProgress>();
        private readonly List<QualifiedArtifact> _artifacts = new List<QualifiedArtifact>();
        private readonly List<GapFact> _gaps = new List<GapFact>();
        private readonly List<FactWriteAnswer> _artifactAnswers = new List<FactWriteAnswer>();
        private readonly List<RecordingClosure> _closures = new List<RecordingClosure>();
        private readonly List<HandoffFact> _handoffs = new List<HandoffFact>();
        private readonly List<FactWriteAnswer> _closureAnswers = new List<FactWriteAnswer>();
        //◆ Invariant:    An accepted recording closure is held separately from the accepted terminal basis.
        private RecordingClosure _acceptedClosure;
        private bool _alreadyClosed;
        private TerminalBasis _acceptedTerminal;
        private ParticipantIdentity _activationHost;
        private bool _policyUnresolved;
        private readonly List<FactWriteAnswer> _progressAnswers = new List<FactWriteAnswer>();
        private readonly List<FinalizedFact> _finalized = new List<FinalizedFact>();
        private readonly List<PublicationFact> _publications = new List<PublicationFact>();
        private readonly List<RecordPrefix> _copies = new List<RecordPrefix>();
        private readonly List<string> _stages = new List<string>();
        private RecordOpenAnswer _open;
        private RecordCloseAnswer _close;
        private FactWriteAnswer _write = new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null);

        internal ScriptedCourse(RecordOpenAnswer open, RecordCloseAnswer close)
        {
            _open = open;
            _close = close;
        }

        internal int Opens { get; private set; }
        internal int Closes { get; private set; }
        internal int EvidenceAcquisitions { get; private set; }
        internal bool AllowEvidenceAcquisition { get; set; }
        internal ExecutionBinding OpenedBinding { get; private set; }
        internal RecordOpenPurpose OpenedPurpose { get; private set; }

        internal IList<string> DefinedJobs { get { return _definedJobs; } }

        internal IList<string> RecoveredCauses { get { return _recoveredCauses; } }
        internal IList<TerminalProposal> RecoveredTerminals { get { return _recoveredTerminals; } }

        internal IList<LifecycleFact> RecoveredLifecycles { get { return _recoveredLifecycles; } }

        internal IList<string> Appends { get { return _appends; } }
        internal IList<JobProgress> Progress { get { return _progress; } }
        internal IList<QualifiedArtifact> Artifacts { get { return _artifacts; } }
        internal IList<RecordingClosure> Closures { get { return _closures; } }
        internal IList<HandoffFact> Handoffs { get { return _handoffs; } }
        internal IList<GapFact> Gaps { get { return _gaps; } }
        internal IList<FinalizedFact> Finalized { get { return _finalized; } }
        internal IList<PublicationFact> Publications { get { return _publications; } }
        internal IList<RecordPrefix> Copies { get { return _copies; } }
        internal IList<string> Stages { get { return _stages; } }

        //◆ Invariant:    A scripted response can lose acknowledgement without changing the preceding sequence of
        //◆               requested operations.
        internal void ScriptArtifactAnswers(params FactWriteAnswer[] answers)
        {
            _artifactAnswers.Clear();
            _artifactAnswers.AddRange(answers);
        }

        internal void ScriptClosureAnswers(params FactWriteAnswer[] answers)
        {
            _closureAnswers.Clear();
            _closureAnswers.AddRange(answers);
        }

        internal void ScriptRecordingAlreadyClosed() { _alreadyClosed = true; }

        private FactWriteAnswer _captureClosureAnswer;

        //◆ Scope:
        //◆   Covers:     Answer a recovered capture closure with the one arranged answer, for a case that states
        //◆               what the real Record answers it.
        //◆   Excludes:   Judging the closure, which every other case leaves unreached.
        internal void ScriptCaptureClosureAnswer(FactWriteAnswer answer) { _captureClosureAnswer = answer; }

        internal void ScriptAcceptedTerminal(TerminalBasis basis) { _acceptedTerminal = basis; }

        internal void ScriptProgressAnswers(params FactWriteAnswer[] answers)
        {
            _progressAnswers.Clear();
            _progressAnswers.AddRange(answers);
        }

        internal static FactWriteAnswer Unacknowledged()
        {
            return new FactWriteAnswer(FactWriteStatus.Unavailable, RecordFault.Unestablished, null);
        }

        internal static FactWriteAnswer Accepted()
        {
            return new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null);
        }

        internal static FactWriteAnswer Rejected()
        {
            return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Busy, null);
        }

        internal void ScriptClose(RecordCloseAnswer close) { _close = close; }

        internal void ScriptWrite(FactWriteAnswer write) { _write = write; }

        internal Action BeforeCloseAnswer { get; set; }

        internal static RecordOpenAnswer Opened()
        {
            return new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None, null, null, null);
        }

        internal static RecordOpenAnswer Unopened(RecordOpenStatus status, RecordFault fault)
        {
            return new RecordOpenAnswer(status, fault, null, null, null);
        }

        internal static RecordCloseAnswer BothClosed()
        {
            return new RecordCloseAnswer(true, true, RecordFault.None);
        }

        internal static RecordCloseAnswer StillHeld(RecordFault fault)
        {
            return new RecordCloseAnswer(false, true, fault);
        }

        internal void ScriptActivationHost(ParticipantIdentity host) { _activationHost = host; }

        //◆ Invariant:    A scripted activation can carry unresolved policy with no capture terms.
        internal void ScriptUnresolvedPolicy(bool unresolved) { _policyUnresolved = unresolved; }

        //◆ Invariant:    An Opened response missing an explicit activation is completed from the exact requested
        //◆               binding. A case using this default cannot witness foreign activation in that response.
        public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Opens++;
            OpenedBinding = binding;
            OpenedPurpose = purpose;
            if (_open != null && _open.Status == RecordOpenStatus.Opened && _open.Activation == null
                && binding != null)
                return new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None,
                    ActivationFor(binding, _activationHost, _policyUnresolved),
                    PrefixFor(binding, RecordStream.Commands), null);
            return _open;
        }

        //◆ Scope:
        //◆   Covers:     Build the replayed activation with frozen policy values passed to assessment and media.
        //◆   Excludes:   Actual settings-file resolution.
        internal static ActivationSnapshot ActivationFor(ExecutionBinding binding)
        {
            return ActivationFor(binding, null);
        }

        internal static ActivationSnapshot ActivationFor(ExecutionBinding binding, ParticipantIdentity host)
        {
            return ActivationFor(binding, host, false);
        }

        //◆ Invariant:    The unresolved fixture carries the persisted Unavailable policy resolution with absent terms.
        //◆               Recovery must treat it as an accepted activation without invented defaults.
        internal static ActivationSnapshot ActivationFor(ExecutionBinding binding, ParticipantIdentity host,
            bool unresolved)
        {
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(500), 320, 240, 70, 1048576,
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 64, 8, 512, 8388608, 0,
                TimeSpan.FromSeconds(1), 16);
            FrozenPolicyResolution policy = unresolved
                ? new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null,
                    InvalidSettingsReason.None)
                : new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-01",
                    new PolicyTerms("MEGA-EVIDENCE-SETTINGS-V1", ImmutableArray<EvidenceObligation>.Empty, capture,
                        new VideoSpecification(320, 240, 5, 400000, 16777216),
                        new AdmissionTerms(60, 85, "exec-01", TimeSpan.FromSeconds(30))),
                    InvalidSettingsReason.None);
            return new ActivationSnapshot(binding, "invocation-01", null, null, policy, null, host, null, null, 1,
                "meaning-digest");
        }

        internal static RecordPrefix PrefixFor(ExecutionBinding binding, RecordStream stream)
        {
            return new RecordPrefix(binding, stream, "source-01", 4096, 8, "chain-digest-01");
        }

        public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            Closes++;
            BeforeCloseAnswer?.Invoke();
            return _close;
        }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("Issue"); }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("Activate"); }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("Admit"); }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation, int softFailureCount, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("RecordResult"); }

        public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
            UncertaintyKind uncertainty, CommandObservations observations, ContinuationKind continuation,
            int softFailureCount, TerminalProposal terminal, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("RecordUncertainty"); }

        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("RecordLifecycle"); }

        public FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("CloseRecording"); }

        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("BindHandoff"); }

        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("RecordWindow"); }

        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("RecordStill"); }

        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("RecordSample"); }

        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            _appends.Add("gap:" + (gap == null ? "none" : gap.Identity));
            _gaps.Add(gap);
            return _write;
        }

        public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("RecordSessionDiagnostics"); }

        public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("CloseCapture"); }

        public FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("DefineJob"); }

        public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("progress:" + (progress == null ? "none" : progress.JobId + "/" + progress.Standing));
            _progress.Add(progress);
            return Answered(_progressAnswers, _progress.Count);
        }

        //◆ Invariant:    A member uses its scripted answers in call order and repeats the last one.
        private FactWriteAnswer Answered(List<FactWriteAnswer> scripted, int call)
        {
            if (scripted.Count == 0) return _write;
            return scripted[call <= scripted.Count ? call - 1 : scripted.Count - 1];
        }

        public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("artifact:" + (artifact == null ? "none" : artifact.RelativePath));
            _artifacts.Add(artifact);
            return Answered(_artifactAnswers, _artifacts.Count);
        }

        public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("absence:" + (absence == null ? "none" : absence.FrameId));
            return _write;
        }

        public RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
            out RecordFault fault)
        {
            if (!AllowEvidenceAcquisition) throw Unreached("EstablishExistingEvidence");
            EvidenceAcquisitions++;
            fault = RecordFault.None;
            return RecordOpenStatus.Opened;
        }

        public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _recoveredCauses.Add(fact == null ? null : fact.Identity);
            _recoveredLifecycles.Add(fact);
            _recoveredTerminals.Add(terminal);
            //◆ Invariant:    Latch a proposed terminal only for an accepted append.
            if (terminal != null && _acceptedTerminal == null
                && (_write.Status == FactWriteStatus.Committed || _write.Status == FactWriteStatus.Existing))
                _acceptedTerminal = terminal.Basis;
            return _write;
        }

        public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("recording-closed:" + (closure == null ? "none" : closure.Identity));
            _closures.Add(closure);
            FactWriteAnswer answer = Answered(_closureAnswers, _closures.Count);
            //◆ Invariant:    Only an accepted closure establishes the substitute's closure prerequisite.
            if (answer != null && (answer.Status == FactWriteStatus.Committed
                || answer.Status == FactWriteStatus.Existing))
                _acceptedClosure = closure;
            return answer;
        }

        public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (_captureClosureAnswer == null) throw Unreached("CloseRecoveredCapture");
            _appends.Add("capture-closed:" + (closure == null ? "none" : closure.Identity));
            return _captureClosureAnswer;
        }

        public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        {
            _definedJobs.Add(job == null ? null : job.JobId);
            return _write;
        }

        //◆ Scope:
        //◆   Covers:     Record each whole handoff asked for, in order, and refuse one with no identity or no
        //◆               terminal basis.
        //◆   Excludes:   Every other judgement the real Record makes about this fact.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Model no Evidence-prefix precondition.
        //◇   Because:    This writer claims no Evidence extent, so the real prefix law never engages.
        public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("handoff:" + (handoff == null ? "none" : handoff.Identity));
            _handoffs.Add(handoff);
            if (handoff == null || string.IsNullOrEmpty(handoff.Identity) || handoff.Terminal == null)
                return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Invalid, null);
            return _write;
        }

        //◆ Scope:
        //◆   Covers:     Check logical closure, an independently latched terminal and exact terminal basis. Return the
        //◆               arranged post-append Commands boundary.
        //◆   Excludes:   Evidence seal or extent consistency, the real finalized-row replay and full Record retry
        //◆               semantics.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the terminal basis independently of the closure.
        //◇   Because:    Comparing the closure to itself would accept whatever the caller put in both places.
        public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut, CancellationToken cancellation)
        {
            _appends.Add("finalized:" + (finalized == null ? "none" : finalized.Identity));
            _finalized.Add(finalized);
            if (!_alreadyClosed && _acceptedClosure == null)
                return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing, null);
            if (_acceptedTerminal == null)
                return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing, null);
            if (finalized == null || finalized.Terminal == null
                || finalized.Terminal.Kind != _acceptedTerminal.Kind
                || !string.Equals(finalized.Terminal.FactId, _acceptedTerminal.FactId))
                return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.ForeignBinding, null);
            return new FactWriteAnswer(_write.Status, _write.Fault,
                OpenedBinding == null ? null : PrefixFor(OpenedBinding, RecordStream.Commands));
        }

        public FactWriteAnswer RecordPublication(PublicationFact publication, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("publication:" + (publication == null
                ? "none" : publication.Scope + "/" + publication.Standing));
            _publications.Add(publication);
            return _write;
        }

        //◆ Scope:        Record the exact requested stable copy and return its scripted revalidation.
        public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _copies.Add(commands);
            _stages.Add(stage == null ? null : stage.Identity);
            return new SourceRead(RecordReadStatus.Read, RecordFault.None, commands, evidence, null, null);
        }

        private static InvalidOperationException Unreached(string member)
        {
            return new InvalidOperationException("this increment's recovery course reaches no " + member);
        }
    }

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Let Open run the supplied action before answering.
    //◇   Because:    A case can observe the subject while the port call is still entered.
    internal sealed class ReentrantOpenCourse : IRecordControl, IRecordCommands, IRecordCapture, IRecordWork
    {
        private readonly ScriptedCourse _inner = new ScriptedCourse(
            ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy), ScriptedCourse.BothClosed());
        private readonly Action _whileOpening;

        internal ReentrantOpenCourse(Action whileOpening) { _whileOpening = whileOpening; }

        public bool IsEvidenceEndUnestablished() { return _inner.IsEvidenceEndUnestablished(); }

        internal int Opens { get; private set; }

        internal int Closes { get { return _inner.Closes; } }

        public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Opens++;
            _whileOpening();
            return _inner.Open(binding, purpose, cut, cancellation);
        }

        public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.Close(cut, cancellation);
        }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.Issue(command, operation, attemptId, reason, justification, cut, cancellation); }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.Activate(activation, cut, cancellation); }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.Admit(command, cut, cancellation); }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation, int softFailureCount, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordResult(command, attemptId, result, continuation, softFailureCount, terminal, cut, cancellation); }

        public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
            UncertaintyKind uncertainty, CommandObservations observations, ContinuationKind continuation,
            int softFailureCount, TerminalProposal terminal, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.RecordUncertainty(command, attemptId, uncertainty, observations, continuation, softFailureCount, terminal, cut, cancellation); }

        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordLifecycle(fact, terminal, cut, cancellation); }

        public FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.CloseRecording(closure, cut, cancellation); }

        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.BindHandoff(handoff, cut, cancellation); }

        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.RecordWindow(window, cut, cancellation); }

        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.RecordStill(still, cut, cancellation); }

        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordSample(sample, cut, cancellation); }

        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.RecordGap(gap, cut, cancellation); }

        public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordSessionDiagnostics(diagnostics, cut, cancellation); }

        public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.CloseCapture(closure, cut, cancellation); }

        public FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.DefineJob(job, cut, cancellation); }

        public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordProgress(progress, cut, cancellation); }

        public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordArtifact(artifact, cut, cancellation); }

        public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordAbsence(absence, cut, cancellation); }

        public RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
            out RecordFault fault)
        { return _inner.EstablishExistingEvidence(cut, cancellation, out fault); }

        public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        { return _inner.RecordRecoveredLifecycle(fact, terminal, cut, cancellation); }

        public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.CloseRecoveredRecording(closure, cut, cancellation); }

        public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.CloseRecoveredCapture(closure, cut, cancellation); }

        public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.DefineRecoveredJob(job, cut, cancellation); }

        public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.BindRecoveredHandoff(handoff, cut, cancellation); }

        public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut, CancellationToken cancellation)
        { return _inner.Finalize(finalized, cut, cancellation); }

        public FactWriteAnswer RecordPublication(PublicationFact publication, MonotonicCut cut,
            CancellationToken cancellation)
        { return _inner.RecordPublication(publication, cut, cancellation); }

        public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
            MonotonicCut cut, CancellationToken cancellation)
        { return _inner.CopyStablePrefixes(commands, evidence, stage, cut, cancellation); }
    }

    //◆ Scope:
    //◆   Covers:     Record the exact facts supplied to the scripted assessor. Its default result is unestablished.
    //◆   Excludes:   The real completeness decision.
    internal sealed class ScriptedCompleteness : IEvidenceCompleteness
    {
        private readonly List<CompletenessFacts> _asked = new List<CompletenessFacts>();
        private CompletenessAssessment _assessment =
            new CompletenessAssessment(EvidenceCompleteness.Owed, ImmutableArray<CoverageItem>.Empty, null);

        internal IList<CompletenessFacts> Asked { get { return _asked; } }

        internal void ScriptAssessment(CompletenessAssessment assessment) { _assessment = assessment; }

        internal static CompletenessAssessment Established(EvidenceCompleteness completeness)
        {
            return new CompletenessAssessment(completeness, ImmutableArray<CoverageItem>.Empty, true);
        }

        public CompletenessAssessment Assess(CompletenessFacts facts)
        {
            _asked.Add(facts);
            return _assessment;
        }
    }

    //◆ Scope:
    //◆   Covers:     Record exact encode and verify requests and return scripted media outcomes, with locator and
    //◆               binding on normal Verified replies.
    //◆   Excludes:   Native encoding, scratch writes, exclusion and real retained tails.
    internal sealed class ScriptedVideo : IVideoProcessing
    {
        private readonly List<VideoVerificationRequest> _verifications =
            new List<VideoVerificationRequest>();
        private readonly List<ProcessVideoRequest> _encodes = new List<ProcessVideoRequest>();
        private readonly Dictionary<string, VideoProcessingAnswer> _jobEncodes =
            new Dictionary<string, VideoProcessingAnswer>(StringComparer.Ordinal);
        private VideoProcessingAnswer _verifyAnswer =
            new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, VideoPendingReason.EncoderBusy, null,
                null);
        private VideoProcessingAnswer _encodeAnswer =
            new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, VideoPendingReason.Unknown, null, null);

        internal IList<VideoVerificationRequest> Verifications { get { return _verifications; } }
        internal IList<ProcessVideoRequest> Encodes { get { return _encodes; } }

        internal void ScriptAnswer(VideoProcessingAnswer answer) { _verifyAnswer = answer; }

        internal void ScriptEncode(VideoProcessingAnswer answer) { _encodeAnswer = answer; }

        internal void ScriptEncodeFor(string jobId, VideoProcessingAnswer answer) { _jobEncodes[jobId] = answer; }

        internal static VideoProcessingAnswer Verified(string locator, ContentBinding content)
        {
            return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                new VerifiedVideoCandidate(locator, content), VideoPendingReason.None, null, null);
        }

        internal static VideoProcessingAnswer Irrecoverable(string reason)
        {
            return new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, VideoPendingReason.None,
                reason, null);
        }

        internal static VideoProcessingAnswer Deferred(VideoPendingReason reason)
        {
            return new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, reason, null, null);
        }

        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            _encodes.Add(request);
            VideoProcessingAnswer scripted;
            if (request != null && request.Job != null
                && _jobEncodes.TryGetValue(request.Job.JobId, out scripted))
                return scripted;
            return _encodeAnswer;
        }

        public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
            CancellationToken cancellation)
        {
            _verifications.Add(request);
            return _verifyAnswer;
        }
    }

    //◆ Scope:
    //◆   Covers:     Record the exact still candidate and frozen bounds sent to the scripted qualifier.
    //◆   Excludes:   Decoding or qualifying the file's actual bytes.
    internal sealed class ScriptedQualifier : IRepresentationQualification
    {
        private readonly List<QualificationRequest> _asked = new List<QualificationRequest>();
        private QualificationResult _result = new QualificationResult(QualificationStatus.Unavailable,
            QualificationRefusal.Changed);

        internal IList<QualificationRequest> Asked { get { return _asked; } }

        internal void ScriptResult(QualificationResult result) { _result = result; }

        internal static QualificationResult Qualified()
        {
            return new QualificationResult(QualificationStatus.Qualified, QualificationRefusal.None);
        }

        internal static QualificationResult Refused(QualificationRefusal refusal)
        {
            return new QualificationResult(QualificationStatus.Refused, refusal);
        }

        public QualificationResult QualifyRepresentation(QualificationRequest request,
            CancellationToken cancellation)
        {
            _asked.Add(request);
            return _result;
        }
    }

    internal sealed class ScriptedProcessRead : IOwnedProcessRead
    {
        private ProcessRef _self = new ProcessRef(4242,
            new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
            new OwnedScope("exec-01", OwnedScopeKind.Execution));

        internal void ScriptNoSelf() { _self = null; }

        internal void ScriptSelf(int pid, DateTimeOffset startTime)
        {
            _self = new ProcessRef(pid, startTime, new OwnedScope("exec-01", OwnedScopeKind.Execution));
        }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return new OwnedMembers(_self, ImmutableArray<ProcessRef>.Empty);
        }
    }

    //◆ Scope:        Supply a worker-clock reading in the arranged domain, with the clock fields the case chooses.
    internal sealed class ScriptedHostObservation : IHostObservation
    {
        private readonly List<ObserveProcessesRequest> _observed = new List<ObserveProcessesRequest>();
        private readonly List<ProcessStanding> _standings = new List<ProcessStanding>();
        private ReadingStatus _status = ReadingStatus.Found;
        private ProcessStanding _misnamed;
        private ClockReading _reading = new ClockReading(123456789L,
            new ObservationTime("mega-clock-recovery-test", false, 0, 7000000L, Disposition.Observed,
                new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero), TimeShape.Point,
                TimeSpan.FromTicks(1)));

        private bool _advancing;

        internal int Reads { get; private set; }

        internal void ScriptNoReading() { _reading = null; }

        //◆ Invariant:    Each advancing-clock read supplies a later coordinate for the worker's next observation.
        internal void ScriptAdvancing() { _advancing = true; }

        public ClockReading ReadClock()
        {
            Reads++;
            if (_reading == null) return null;
            if (!_advancing) return _reading;
            ObservationTime moved = _reading.Observed;
            return new ClockReading(_reading.Timestamp + Reads,
                new ObservationTime(moved.ClockDomain, moved.SourceKnown, moved.SourceTick,
                    moved.ReceiptTick + (Reads * 10000L), moved.UtcDisposition, moved.UtcBefore, moved.UtcAfter,
                    moved.Shape, moved.Precision));
        }

        internal IList<ObserveProcessesRequest> Observed { get { return _observed; } }

        //◆ Invariant:    A standing is keyed to the exact requested PID and creation identity. Cases can explicitly
        //◆               script wrong identity or an unestablished read.
        internal void ScriptStanding(int pid, DateTimeOffset startTime, ProcessState state,
            ObservationTime sourceTime, ObservationTime observed)
        {
            _standings.Add(new ProcessStanding(new ProcessRef(pid, startTime, null), state,
                new Measured<int>(Disposition.Unavailable, 0), sourceTime, observed));
        }

        internal void ScriptReading(ReadingStatus status) { _status = status; }

        internal void ScriptMisnamedStanding(int pid, DateTimeOffset startTime, ProcessState state)
        {
            _misnamed = new ProcessStanding(new ProcessRef(pid, startTime, null), state,
                new Measured<int>(Disposition.Unavailable, 0), null, null);
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            _observed.Add(request);
            if (_status != ReadingStatus.Found)
                return new ObserveProcessesResult(_status, ImmutableArray<ProcessStanding>.Empty);
            var rows = new ProcessStanding[request.Processes.Length];
            for (int i = 0; i < rows.Length; i++)
                rows[i] = _misnamed != null ? _misnamed : Standing(request.Processes[i]);
            return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(rows));
        }

        private ProcessStanding Standing(ProcessRef asked)
        {
            for (int i = 0; i < _standings.Count; i++)
            {
                ProcessRef held = _standings[i].Process;
                if (held.Pid != asked.Pid || held.StartTime.UtcTicks != asked.StartTime.UtcTicks) continue;
                return new ProcessStanding(asked, _standings[i].State, _standings[i].ExitCode,
                    _standings[i].SourceTime, _standings[i].Observed);
            }
            return new ProcessStanding(asked, ProcessState.Unknown,
                new Measured<int>(Disposition.Unavailable, 0), null, null);
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("this increment's recovery samples no machine");
        }
    }

    internal sealed class ScriptedQualificationRetirement : IQualificationRetirement
    {
        private QualificationRetirement _status = QualificationRetirement.Retired;

        internal int Retirements { get; private set; }

        internal void ScriptStatus(QualificationRetirement status) { _status = status; }

        public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Retirements++;
            return _status;
        }
    }

    //◆ Scope:
    //◆   Covers:     Record each sweep's exact promised membership.
    //◆   Excludes:   Actual removal of files.
    internal sealed class ScriptedFrameCleanup : ITemporaryFrameCleanup
    {
        private readonly List<string[]> _swept = new List<string[]>();
        private CaptureStanding _standing = CaptureStanding.Retired;

        internal IList<string[]> Swept { get { return _swept; } }

        internal void ScriptStanding(CaptureStanding standing) { _standing = standing; }

        public CaptureAnswer RemoveUnpromisedFrames(ActivationSnapshot activation,
            ImmutableArray<FrameReference> promised, MonotonicCut cut, CancellationToken cancellation)
        {
            var named = new string[promised.IsDefault ? 0 : promised.Length];
            for (int i = 0; i < named.Length; i++)
                named[i] = promised[i] == null ? null : promised[i].Identity;
            _swept.Add(named);
            return new CaptureAnswer(_standing, null, RecordFault.None,
                "the scripted standing of this execution's own frame sweep");
        }
    }

    internal sealed class ScriptedVideoRetirement : IVideoRetirement
    {
        private VideoRetirementStatus _status = VideoRetirementStatus.Retired;

        internal int Retirements { get; private set; }

        internal void ScriptStatus(VideoRetirementStatus status) { _status = status; }

        public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Retirements++;
            return new VideoRetirement(_status, null, null, null);
        }
    }

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use neutral timestamp reads and only an explicit Advance to lapse time.
    //◇   Because:    Incidental extra reads cannot move a case's intended cut end to a different operation.
    internal sealed class AdvanceableRecoveryClock : TimeProvider
    {
        private readonly object _gate = new object();
        private long _now = 1_000_000_000L;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp() { lock (_gate) return _now; }

        internal void Advance(TimeSpan by) { lock (_gate) _now += by.Ticks; }

        public override DateTimeOffset GetUtcNow() { return new DateTimeOffset(2026, 11, 13, 0, 0, 0, TimeSpan.Zero); }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        { throw new NotSupportedException("this clock creates no timer"); }
    }

    //◆ Scope:
    //◆   Covers:     Record exact publication, staging, and removal requests and supply scripted answers.
    //◆   Excludes:   File custody, stage creation, and actual same-volume no-replace rename.
    internal sealed class ScriptedWorkFiles : IWorkFiles
    {
        private readonly List<string> _removed = new List<string>();
        private readonly List<string> _published = new List<string>();
        private readonly List<string> _scratches = new List<string>();
        private readonly List<string> _candidates = new List<string>();
        private readonly List<string> _publishedOutputs = new List<string>();
        private readonly List<string> _staged = new List<string>();
        private readonly List<OutputPublicationStanding> _stagedPayloads =
            new List<OutputPublicationStanding>();
        private readonly List<string> _verified = new List<string>();
        private readonly List<Disposition> _publishedPayloads = new List<Disposition>();
        private readonly List<string> _removedStages = new List<string>();
        private readonly List<OutputPublicationStanding> _namespaceStandings =
            new List<OutputPublicationStanding>();
        private readonly StorageRoot _stage = new StorageRoot("C:\\published\\.staging-exec-01");
        private OutputPublicationStanding _namespaceStanding = OutputPublicationStanding.Published;
        private OutputPublicationStanding _outputStanding = OutputPublicationStanding.Published;
        private readonly string _scratch = "C:\\data\\exec-01\\.video-scratch\\";
        private readonly string _candidate = "C:\\data\\exec-01\\";

        internal IList<string> Removed { get { return _removed; } }
        internal IList<string> Published { get { return _published; } }

        internal IList<string> Scratches { get { return _scratches; } }
        internal IList<string> Candidates { get { return _candidates; } }
        internal IList<string> PublishedOutputs { get { return _publishedOutputs; } }

        internal IList<string> Staged { get { return _staged; } }

        internal IList<string> Verified { get { return _verified; } }

        internal IList<string> RemovedStages { get { return _removedStages; } }

        internal void ScriptPublishedPayloads(params Disposition[] dispositions)
        {
            _publishedPayloads.Clear();
            _publishedPayloads.AddRange(dispositions);
        }

        internal void ScriptNamespaces(params OutputPublicationStanding[] standings)
        {
            _namespaceStandings.Clear();
            _namespaceStandings.AddRange(standings);
        }

        internal void ScriptStagedPayloads(params OutputPublicationStanding[] standings)
        {
            _stagedPayloads.Clear();
            _stagedPayloads.AddRange(standings);
        }

        internal void ScriptNamespace(OutputPublicationStanding standing) { _namespaceStanding = standing; }

        internal void ScriptOutputPublication(OutputPublicationStanding standing) { _outputStanding = standing; }

        public StorageRoot PublicationStage(ActivationSnapshot activation, string destination)
        {
            return _stage;
        }

        //◆ Scope:        Record the binding and job attempt for which the file surface was asked to name scratch.
        public string VideoScratch(ActivationSnapshot activation, VideoJob job, string attemptId,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _scratches.Add(attemptId);
            return _scratch + job.JobId + "-" + attemptId + ".mp4";
        }

        public string CandidateLocator(ActivationSnapshot activation, FrameReference frame)
        {
            _candidates.Add(frame == null ? null : frame.Identity);
            return frame == null ? null : _candidate + frame.RelativePath;
        }

        public OutputPublicationAnswer PublishNoReplace(ActivationSnapshot activation, VideoJob job,
            string attemptId, VerifiedVideoCandidate verifiedScratch, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _publishedOutputs.Add(job == null ? null : job.JobId + "/" + attemptId);
            return new OutputPublicationAnswer(_outputStanding,
                "videos/" + job.JobId + "-" + attemptId + ".mp4",
                _outputStanding == OutputPublicationStanding.Published ? verifiedScratch?.Content : null,
                "the scripted standing of this execution's own no-replace publication");
        }

        public InputAbsence RemoveCompletedInput(ActivationSnapshot activation, FrameReference frame,
            JobProgress acceptedCompletion, MonotonicCut cut, CancellationToken cancellation)
        {
            _removed.Add(frame == null ? null : frame.Identity);
            return new InputAbsence(frame.Identity, frame.RelativePath, acceptedCompletion.JobId,
                Disposition.Absent, "removed after its own accepted completion", null);
        }

        public OutputPublicationAnswer CopyRetainedArtifact(ActivationSnapshot activation,
            QualifiedArtifact artifact, StorageRoot stage, MonotonicCut cut, CancellationToken cancellation)
        {
            _staged.Add(artifact == null ? null : artifact.RelativePath);
            OutputPublicationStanding standing = _stagedPayloads.Count == 0
                ? OutputPublicationStanding.Published
                : _stagedPayloads[_staged.Count <= _stagedPayloads.Count
                    ? _staged.Count - 1 : _stagedPayloads.Count - 1];
            return new OutputPublicationAnswer(standing, artifact == null ? null : artifact.RelativePath,
                standing == OutputPublicationStanding.Published && artifact != null ? artifact.Content : null,
                "the scripted standing of this execution's own retained payload copy");
        }

        //◆ Invariant:    Each published-payload request is logged by exact relative path. The default observation is
        //◆               absent, since an unpublished namespace cannot establish a payload.
        public Disposition VerifyPublishedPayload(ActivationSnapshot activation, QualifiedArtifact artifact,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            _verified.Add(artifact == null ? null : artifact.RelativePath);
            if (_publishedPayloads.Count == 0) return Disposition.Absent;
            return _publishedPayloads[_verified.Count <= _publishedPayloads.Count
                ? _verified.Count - 1 : _publishedPayloads.Count - 1];
        }

        public OutputPublicationAnswer PublishStagedNamespace(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            _published.Add(destination);
            OutputPublicationStanding standing = _namespaceStandings.Count == 0
                ? _namespaceStanding
                : _namespaceStandings[_published.Count <= _namespaceStandings.Count
                    ? _published.Count - 1 : _namespaceStandings.Count - 1];
            return new OutputPublicationAnswer(standing, null, null,
                "the scripted standing of this execution's own staged namespace");
        }

        //◆ Scope:        Record the exact stage shell released by the caller and return the fixed scripted disposition.
        public Disposition RemovePublicationStage(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            _removedStages.Add(stage == null ? null : stage.Identity);
            return Disposition.Absent;
        }
    }
}
