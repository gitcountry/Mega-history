//◆ Scripts one record course protocol: construction, its Open and Close answers, and what was asked.
//◆ Best-known arts: test double for one collaborator protocol; scripted outcome per instance.
//◇ Minimal sufficiency: counts and scripted answers only; it holds no file and proves no native custody.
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
    //◆ Hands out one ScriptedCourse per Create and keeps them in construction order, so a case can script the
    //◆  next course's answers before the subject constructs it and inspect that exact course afterwards.
    internal sealed class RecordCourseOffers : IRecordCourseFactory
    {
        private readonly List<ScriptedCourse> _created = new List<ScriptedCourse>();
        private RecordOpenAnswer _open = ScriptedCourse.Opened();
        private RecordCloseAnswer _close = ScriptedCourse.BothClosed();
        private FactWriteAnswer _write;
        private FactWriteAnswer[] _artifactAnswers;
        private FactWriteAnswer[] _closureAnswers;
        private bool _recordingAlreadyClosed;
        private TerminalBasis _acceptedTerminal;
        private FactWriteAnswer[] _progressAnswers;
        private ParticipantIdentity _activationHost;
        private bool _policyUnresolved;
        private bool _constructNothing;

        internal IList<ScriptedCourse> Created { get { return _created; } }

        internal void ScriptOpen(RecordOpenAnswer open) { _open = open; }

        internal void ScriptClose(RecordCloseAnswer close) { _close = close; }

        //◆ The append answer every course handed out from here gives, for a case whose claim is what the subject
        //◆  does with a rejected append and which therefore must script it before the course exists.
        internal void ScriptWrite(FactWriteAnswer write) { _write = write; }

        //◆ The per-call answers the artifact and progress members of every course handed out from here give.
        //◆  A case about an uncertain acknowledgement must script these before the subject constructs its
        //◆  course, because the course it inspects afterwards is the one the subject made.
        internal void ScriptArtifactAnswers(params FactWriteAnswer[] answers) { _artifactAnswers = answers; }
        internal void ScriptClosureAnswers(params FactWriteAnswer[] answers) { _closureAnswers = answers; }
        internal void ScriptRecordingAlreadyClosed() { _recordingAlreadyClosed = true; }
        internal void ScriptAcceptedTerminal(TerminalBasis basis) { _acceptedTerminal = basis; }

        internal void ScriptProgressAnswers(params FactWriteAnswer[] answers) { _progressAnswers = answers; }

        //◆ Scripted here because the course that replays the activation is the one the subject itself
        //◆  constructs.
        internal void ScriptActivationHost(ParticipantIdentity host) { _activationHost = host; }

        //◆ Scripted before the subject constructs that course and cleared before constructing an independent
        //◆  healthy one, so one arrangement holds both.
        internal void ScriptUnresolvedPolicy(bool unresolved) { _policyUnresolved = unresolved; }

        //◆ The broken-collaborator arrangement: construction hands back no course at all.
        internal void ScriptNoCourse() { _constructNothing = true; }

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
            var course = new ScriptedCourse(_open, _close);
            if (_write != null) course.ScriptWrite(_write);
            if (_artifactAnswers != null) course.ScriptArtifactAnswers(_artifactAnswers);
            if (_closureAnswers != null) course.ScriptClosureAnswers(_closureAnswers);
            if (_recordingAlreadyClosed) course.ScriptRecordingAlreadyClosed();
            if (_acceptedTerminal != null) course.ScriptAcceptedTerminal(_acceptedTerminal);
            if (_progressAnswers != null) course.ScriptProgressAnswers(_progressAnswers);
            if (_activationHost != null) course.ScriptActivationHost(_activationHost);
            if (_policyUnresolved) course.ScriptUnresolvedPolicy(true);
            _created.Add(course);
            control = course;
            commands = course;
            capture = course;
            work = course;
        }
    }

    //◆ Scripts the one evidence read this increment's subject performs: an open standing, the pages one forward
    //◆  walk returns, and that cursor's own close answers in order.
    //◆ A scripted Owed close is a controlled cursor, not an operating-system stall: it proves what this custody
    //◆  does with an unobserved close, never that a native close can hang.
    internal sealed class ScriptedRecordRead : IRecordRead
    {
        private readonly List<ScriptedEvidenceCursor> _opened = new List<ScriptedEvidenceCursor>();
        private RecordReadStatus _open = RecordReadStatus.Read;
        private bool _handBackNoCursor;
        private ImmutableArray<RecordedEvidence> _rows = ImmutableArray.Create(new RecordedEvidence[0]);
        private RecordReadStatus _walk = RecordReadStatus.End;
        private ReaderCloseAnswer _close = ScriptedEvidenceCursor.Retired();
        private SourceRead _sources;
        //◆ The first root this fold read, which is this execution's own origin, and what a read of any other
        //◆  root — its configured namespace — answers.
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

        //◆ The exact rows one walk hands back, in their own appended order, and the standing it ends on.
        //◆ Scripting rows also establishes this execution's evidence prefix, because a prefix is what the
        //◆  record's own source read would have discovered for them.
        internal void ScriptRows(ImmutableArray<RecordedEvidence> rows, RecordReadStatus walk)
        {
            _rows = rows;
            _walk = walk;
            _evidenceEstablished = true;
        }

        //◆ Replaces the whole discovered pair, for a case about the source read's own answer.
        internal void ScriptSources(SourceRead sources) { _sources = sources; }

        //◆ The finalization this record already accepted and the stable Commands boundary it bound, which is
        //◆  what the source read itself states to a later pass.
        internal void ScriptFinalized(FinalizedFact finalized) { _finalized = finalized; }

        internal void ScriptClose(ReaderCloseAnswer close) { _close = close; }

        //◆ Answers the pair this execution's record would have discovered: its commands prefix always, and its
        //◆  evidence prefix only once rows were scripted, since an unestablished evidence stream is a null
        //◆  prefix rather than an empty healthy one.
        //◆ A read of a DIFFERENT root than this execution's own is a read of its configured namespace, and by
        //◆  default nothing stands there: a namespace that was never published must not answer the origin's
        //◆  own prefixes, or a pass would converge on a publication it never made.
        //◇ The origin is the first root this fold asks for, which is the storage root recovery opens before
        //◇ anything else, so no case has to declare it.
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
            //◆ The real record's own two shapes, and only those: a usable Commands prefix with Evidence present
            //◆  is Read/None/evidence, and one with Evidence ABSENT is Read/MISSING/null — lazy absence as the
            //◆  truthful absence of a source. Read/None/null is not a shape ExecutionFactRecord.ReadSources can
            //◆  ever answer, so this double must not invent it; a case that needs damage or unavailability
            //◆  scripts its own answer through ScriptSources.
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

        //◆ What a read of this execution's CONFIGURED namespace answers, for a case about converging on a
        //◆  publication whose own rename reply was lost. Scripting the origin's exact prefixes and
        //◆  finalization is what states that the namespace already holds this execution's finished work.
        internal void ScriptPublishedNamespace(SourceRead received) { _namespace = received; }

        //◆ The same exact pair this execution's own finalized prefix names, as a published namespace would
        //◆  answer it, so a case states convergence without restating the prefix shape by hand.
        internal SourceRead PublishedPair(ExecutionBinding binding)
        {
            return new SourceRead(RecordReadStatus.Read, RecordFault.None,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands),
                ScriptedCourse.PrefixFor(binding, RecordStream.Evidence),
                _finalized,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands));
        }

        //◆ How many times a namespace root was read, so a case can state that convergence was established
        //◆  read-only rather than by publishing again.
        internal int NamespaceReads { get; private set; }

        //◆ The exact command rows one walk hands back, in their own appended order, and the standing it ends on.
        internal void ScriptCommandRows(ImmutableArray<RecordedCommand> rows, RecordReadStatus walk)
        {
            _commandRows = rows;
            _commandWalk = walk;
        }

        //◆ The first terminal this scripted prefix latches, so the arrangement can state ONE world to both
        //◆  halves: the write half judges a finalization against the accepted terminal this read half holds.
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

    //◆ One scripted forward cursor: it hands its whole scripted row set back on its first page and ends on the
    //◆  scripted standing, then answers its scripted closes in order so a case can script Owed then Retired.
    //◇ One page is enough here: the subject's own walk must end on the standing, and a multi-page split proves
    //◇ nothing extra about this unit while the real paging belongs to the accepted Record reader.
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

        //◆ Scripted after construction so a case can let the same cursor answer Owed and then Retired.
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

    //◆ One scripted forward commands cursor, in the same one-page shape as the evidence cursor above: the whole
    //◆  scripted row set on its first page, the scripted standing, then an empty page, and a Retired close.
    //◇ A commands cursor needs no scripted Owed close here: the commands fold closes its own cursor inside the
    //◇ same pass, and unobserved-close custody is already claimed by the evidence cursor's own cases.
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

    //◆ Lets the commands fold run and records exactly which facts the policy was asked to decide from, so a
    //◆  case can state which probe the fold selected without restating the decision rule.
    //◆ The real rule lives in Keeps_ExecutionFacts/Decides_ExecutionOutcome and has its own unit facts,
    //◆  including this projection's own. Nothing here claims any of its precedence or classification.
    //◇ Its projection mirrors only the shape the fold needs, so the fold can proceed; its correctness is that
    //◇ other owner's claim, which is why no case here asserts a projected value as policy truth.
    internal sealed class ScriptedOutcomePolicy : IExecutionOutcomeRules
    {
        private readonly List<OutcomeFacts> _proposed = new List<OutcomeFacts>();
        private readonly List<OutcomeCommand> _foldedPrevious = new List<OutcomeCommand>();
        private readonly List<OutcomeCommand> _foldedAccepted = new List<OutcomeCommand>();
        private readonly List<LifecycleFact> _pendingCauses = new List<LifecycleFact>();
        private readonly List<ExecutionDecision> _decisions = new List<ExecutionDecision>();
        private ExecutionDecision _decision = new ExecutionDecision(ContinuationKind.Stop, null, null);

        //◆ Every facts value the fold asked this policy to decide from, in order.
        internal IList<OutcomeFacts> Proposed { get { return _proposed; } }

        //◆ The previous and accepted states of each fold step, so a case can state that one command's own
        //◆  previous state was handed back and that each revision folded exactly once.
        internal IList<OutcomeCommand> FoldedPrevious { get { return _foldedPrevious; } }
        internal IList<OutcomeCommand> FoldedAccepted { get { return _foldedAccepted; } }

        //◆ The pending lifecycle fact this policy was asked to decide FROM, in order, so a case can state that
        //◆  the election was made from the original recorded cause and never from a fact recovery authored.
        internal IList<LifecycleFact> PendingCauses { get { return _pendingCauses; } }

        internal void ScriptDecision(ExecutionDecision decision) { _decision = decision; }

        //◆ One decision per call, in order, its last entry repeating: a case about which of several recorded
        //◆  causes this authority actually elects needs a different answer for each candidate.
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

    //◆ Scripts the received window union: the jobs one merge derives, or an unestablished default.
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

    //◆ One course's scripted Open and Close with the exact requests it received, and every recovered append it
    //◆  was actually asked for, in order. The members of the Commands, Capture and Work protocols this
    //◆  subject has no call site for still throw, so a silent default never hides a call that should not exist
    //◆  rather than disclosing it.
    //◆ An Opened answer carries this execution's own activation and commands prefix and a null evidence prefix,
    //◆  matching the real record: that null is lazy absence, never an empty healthy evidence stream.
    //◆ A scripted answer is not an effect: an Opened answer is no acquired exclusion and a both-closed answer is
    //◆  no released native handle. Those belong to a real-Record claim elsewhere.
    internal sealed class ScriptedCourse : IRecordControl, IRecordCommands, IRecordCapture, IRecordWork
    {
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
        //◆ The closure this course actually accepted, and the case's declaration that one already stood in its
        //◆  own prefix. Either establishes the recording as logically closed; neither is inferred.
        private RecordingClosure _acceptedClosure;
        private bool _alreadyClosed;
        //◆ The accepted terminal's own basis, which the real record keeps independently of any closure: either
        //◆  the one this execution's prefix already latched, or the one a recovered lifecycle this course
        //◆  accepted actually proposed. A finalization must name exactly it.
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
        internal ExecutionBinding OpenedBinding { get; private set; }
        internal RecordOpenPurpose OpenedPurpose { get; private set; }

        //◆ The JobIds this course was actually asked to define, in order, including a repeated ask.
        internal IList<string> DefinedJobs { get { return _definedJobs; } }

        //◆ The recovered lifecycle causes this course was asked to append, with their proposed terminals.
        internal IList<string> RecoveredCauses { get { return _recoveredCauses; } }
        internal IList<TerminalProposal> RecoveredTerminals { get { return _recoveredTerminals; } }

        //◆ The whole lifecycle facts this course was asked to append, so a case can state the kind, boundary,
        //◆  command and observation of a takeover row rather than only its identity.
        internal IList<LifecycleFact> RecoveredLifecycles { get { return _recoveredLifecycles; } }

        //◆ Every recovered append in order, so a case can state that the verified artifact preceded the input
        //◆  absence and that the finalization preceded both publications.
        internal IList<string> Appends { get { return _appends; } }
        internal IList<JobProgress> Progress { get { return _progress; } }
        internal IList<QualifiedArtifact> Artifacts { get { return _artifacts; } }
        //◆ The whole recording closures this settlement asked for, in order, so a case states each one's
        //◆  identity, terminal basis and observation rather than only that something was appended.
        internal IList<RecordingClosure> Closures { get { return _closures; } }
        //◆ The whole recovered handoffs this settlement asked for, in order.
        internal IList<HandoffFact> Handoffs { get { return _handoffs; } }
        internal IList<GapFact> Gaps { get { return _gaps; } }
        internal IList<FinalizedFact> Finalized { get { return _finalized; } }
        internal IList<PublicationFact> Publications { get { return _publications; } }
        //◆ The exact Commands prefix each stable copy was asked for, and the stage it was asked to copy into.
        internal IList<RecordPrefix> Copies { get { return _copies; } }
        internal IList<string> Stages { get { return _stages; } }

        //◆ The answers these two members give, call by call, so a case can lose one acknowledgement without
        //◆  losing the others and then let the retry proceed.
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

        //◆ The case declares that this execution's own prefix already holds a recording closure, so this half
        //◆  states the same world its read half does and a finalization over it has its prerequisite.
        internal void ScriptRecordingAlreadyClosed() { _alreadyClosed = true; }

        //◆ The terminal this execution's own prefix already latched, declared so this half judges a
        //◆  finalization against the same accepted terminal its read half holds.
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

        //◆ The exact host identity this execution's own accepted activation recorded, which the live owner
        //◆  writes at activation. Unscripted it stays absent, which is the honest unestablished host.
        internal void ScriptActivationHost(ParticipantIdentity host) { _activationHost = host; }

        //◆ Whether this course's replayed activation froze NO capture terms, as the live owner persists a
        //◆  resolution that threw. It is a value, not a latch, so one arrangement can state an execution with
        //◆  unresolved policy beside an independent healthy one.
        internal void ScriptUnresolvedPolicy(bool unresolved) { _policyUnresolved = unresolved; }

        //◆ An Opened script with no activation of its own is completed from the binding it was actually asked
        //◆  about, so every opened answer carries the activation and commands prefix a real open would.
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

        //◆ This execution's own activation, as its record would have replayed it, carrying the frozen policy
        //◆  resolution the completeness assessment and the media requests are assembled from.
        //◇ Its terms are established values a passive double may hold, so a case states which frozen inputs
        //◇ recovery passed on, never what a real settings file resolves to.
        internal static ActivationSnapshot ActivationFor(ExecutionBinding binding)
        {
            return ActivationFor(binding, null);
        }

        internal static ActivationSnapshot ActivationFor(ExecutionBinding binding, ParticipantIdentity host)
        {
            return ActivationFor(binding, host, false);
        }

        //◆ unresolved states the EXACT resolution the live owner persists when its own policy resolution threw:
        //◆  FrozenPolicyResolution(Unavailable, null, null, None), from ExecutionLifecycle's "resolution failure
        //◆  stays explicit and invents no default terms; it never blocks this activation". It is a SUPPORTED
        //◆  activation state carrying no capture terms, and its null Terms round-trips through the record by
        //◆  design, so a later writer replays precisely this rather than a value this double invented.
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

        //◆ One stream's accepted prefix for this exact binding, so a discovered pair is this execution's own.
        internal static RecordPrefix PrefixFor(ExecutionBinding binding, RecordStream stream)
        {
            return new RecordPrefix(binding, stream, "source-01", 4096, 8, "chain-digest-01");
        }

        public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            Closes++;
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

        //◆ The gaps this recovery recorded for evidence it could not qualify, in order.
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

        //◆ Every recovered append this course was actually asked for, in the exact order it was asked, so a
        //◆  case can state the order the arms ran in as well as what each one wrote.
        public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("progress:" + (progress == null ? "none" : progress.JobId + "/" + progress.Standing));
            _progress.Add(progress);
            return Answered(_progressAnswers, _progress.Count);
        }

        //◆ The answer this member gives on its own nth call: the scripted sequence in order, its last entry
        //◆  repeating, and the course's single scripted write where a case scripted no sequence at all.
        //◇ Per member and per call, because an uncertain acknowledgement is exactly a case where one member's
        //◇ answer differs from the next call's and from its sibling's.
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

        //◆ The recovered lifecycle appends this fold actually asked for, with the cause identity and the
        //◆  policy's own proposed terminal it carried, in order.
        public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _recoveredCauses.Add(fact == null ? null : fact.Identity);
            _recoveredLifecycles.Add(fact);
            _recoveredTerminals.Add(terminal);
            //◆ An ACCEPTED row carrying a proposal latches that terminal, exactly as the real record latches it
            //◆  atomically with the row, so a later finalization of this same course has a basis to name.
            if (terminal != null && _acceptedTerminal == null
                && (_write.Status == FactWriteStatus.Committed || _write.Status == FactWriteStatus.Existing))
                _acceptedTerminal = terminal.Basis;
            return _write;
        }

        //◆ The recovered recording closures this settlement actually asked for, whole, in order. A case states
        //◆  the identity, the terminal basis and the observation each carried, so a retry submitting a newer
        //◆  instant under the same identity is visible here rather than only in a conflict much later.
        public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("recording-closed:" + (closure == null ? "none" : closure.Identity));
            _closures.Add(closure);
            FactWriteAnswer answer = Answered(_closureAnswers, _closures.Count);
            //◆ Only an ACCEPTED closure establishes the prerequisite; an uncertain or refused one leaves the
            //◆  recording open, exactly as the real record's own standing would.
            if (answer != null && (answer.Status == FactWriteStatus.Committed
                || answer.Status == FactWriteStatus.Existing))
                _acceptedClosure = closure;
            return answer;
        }

        public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("CloseRecoveredCapture"); }

        //◆ The one recovered write this increment's fold actually reaches: it records the exact jobs appended,
        //◆  in order, and answers the scripted write standing.
        public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        {
            _definedJobs.Add(job == null ? null : job.JobId);
            return _write;
        }

        //◆ The recovered handoffs this settlement actually asked for, whole, in order, so a case states the
        //◆  identity, the terminal basis, the host and every unclaimed field each carried rather than only that
        //◆  something was appended.
        //◆ The record's own two refusals, and no more: a handoff with no identity or no terminal basis is
        //◆  Invalid there, and nothing else about this fact is judged here. There is no Evidence-prefix
        //◆  precondition to model, because this writer claims no Evidence extent of its own.
        public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _appends.Add("handoff:" + (handoff == null ? "none" : handoff.Identity));
            _handoffs.Add(handoff);
            if (handoff == null || string.IsNullOrEmpty(handoff.Identity) || handoff.Terminal == null)
                return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Invalid, null);
            return _write;
        }

        //◆ The finalization answers its own post-append Commands boundary, which is what the publication must
        //◆  then use. A case scripts that boundary so it can state the exact prefix the publication carried.
        //◆ The prerequisites the real record actually states for a finalization, and no more: the recording
        //◆  must be logically CLOSED, an accepted terminal must exist, and the fact must name THAT terminal's
        //◆  own basis. A pass that finalizes in the wrong order cannot pass here either.
        //◆ The accepted terminal is an INDEPENDENT fact, never the closure read back: comparing the closure to
        //◆  itself would agree with whatever a caller put in both places and discriminate nothing.
        //◇ This is not a second Record. It judges only what this course was handed, against immutable values it
        //◇ already holds; it rebuilds no payload, keys nothing and reconstructs no prefix.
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
            //◆ The record's own post-append Commands boundary, which is what the publication must then use.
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

        //◆ The stable copy this publication asked for, answered as the scripted re-validation of it. The
        //◆  default answers the exact pair it was asked to copy, which is what a healthy record's own copy
        //◆  re-validates to; a case scripts something else to state what an unverified copy does.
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

    //◆ A course whose Open runs the supplied work before answering, so a case can observe what the subject
    //◆  can still serve while one Open has not returned. Every other member defers to the scripted course.
    internal sealed class ReentrantOpenCourse : IRecordControl, IRecordCommands, IRecordCapture, IRecordWork
    {
        private readonly ScriptedCourse _inner = new ScriptedCourse(
            ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy), ScriptedCourse.BothClosed());
        private readonly Action _whileOpening;

        internal ReentrantOpenCourse(Action whileOpening) { _whileOpening = whileOpening; }

        internal int Opens { get; private set; }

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

    //◆ Lets the finalization arm run and records the exact facts it was asked to assess from, so a case can
    //◆  state which inputs recovery assembled without restating the assessment rule.
    //◆ The real rule lives in TestExecutionReview/Serves_ReviewReads and has its own claims. Nothing here
    //◆  decides completeness; the default answers an unestablished assessment, which is the honest default for
    //◆  a double, and a case scripts an established one deliberately.
    internal sealed class ScriptedCompleteness : IEvidenceCompleteness
    {
        private readonly List<CompletenessFacts> _asked = new List<CompletenessFacts>();
        private CompletenessAssessment _assessment =
            new CompletenessAssessment(EvidenceCompleteness.Owed, ImmutableArray<CoverageItem>.Empty, null);

        //◆ Every facts value recovery asked this assessor to decide from, in order.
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

    //◆ Scripts both media operations recovery reaches: encoding a job that has no output, and verifying one
    //◆  whose output already stands. Each records the exact requests it was given, in order.
    //◆ A Verified answer here always carries a producer-shaped candidate with its own locator and content
    //◆  binding, because that is the only shape the real producer returns: a Verified answer with no candidate
    //◆  would let a caller record a binding nothing verified, which is exactly what must not pass.
    //◇ Scripted answers are no native effect: nothing is encoded, no scratch is written and no exclusion is
    //◇ held. The real per-attempt exclusion and native tail are the encoder's own claims.
    internal sealed class ScriptedVideo : IVideoProcessing
    {
        private readonly List<VideoVerificationRequest> _verifications =
            new List<VideoVerificationRequest>();
        private readonly List<ProcessVideoRequest> _encodes = new List<ProcessVideoRequest>();
        //◆ The per-job encode answers, by JobId: an execution with two jobs needs one answer for one of them
        //◆  and a different answer for its sibling, which a single scripted answer cannot state.
        private readonly Dictionary<string, VideoProcessingAnswer> _jobEncodes =
            new Dictionary<string, VideoProcessingAnswer>(StringComparer.Ordinal);
        private VideoProcessingAnswer _verifyAnswer =
            new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, VideoPendingReason.EncoderBusy, null,
                null);
        private VideoProcessingAnswer _encodeAnswer =
            new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, VideoPendingReason.Cpu, null, null);

        //◆ The exact requests recovery made, in order.
        internal IList<VideoVerificationRequest> Verifications { get { return _verifications; } }
        internal IList<ProcessVideoRequest> Encodes { get { return _encodes; } }

        internal void ScriptAnswer(VideoProcessingAnswer answer) { _verifyAnswer = answer; }

        internal void ScriptEncode(VideoProcessingAnswer answer) { _encodeAnswer = answer; }

        //◆ One answer for exactly that JobId, on every encode of it, ahead of the answer every other job gets.
        //◆  A case naming no job keeps the single scripted answer for all of them.
        internal void ScriptEncodeFor(string jobId, VideoProcessingAnswer answer) { _jobEncodes[jobId] = answer; }

        //◆ The producer's own shape: the bytes it actually read, bound by their length and digest.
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

    //◆ Scripts the qualifier recovery passes a retained still candidate to, recording the exact requests it
    //◆  made so a case can state which candidate and which frozen bounds were actually used.
    //◇ It decodes nothing. Whether those bytes are that representation is the real qualifier's own claim,
    //◇ proved in its own test home against real files.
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

    //◆ This host process's own exact identity, as the process reader would observe it for one scope. A case can
    //◆  script an unestablished Self, which is the honest absence recovery must not replace with a guess.
    internal sealed class ScriptedProcessRead : IOwnedProcessRead
    {
        private ProcessRef _self = new ProcessRef(4242,
            new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
            new OwnedScope("exec-01", OwnedScopeKind.Execution));

        internal void ScriptNoSelf() { _self = null; }

        //◆ A different process reading this scope, which is what a FRESH worker over the same record is.
        internal void ScriptSelf(int pid, DateTimeOffset startTime)
        {
            _self = new ProcessRef(pid, startTime, new OwnedScope("exec-01", OwnedScopeKind.Execution));
        }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return new OwnedMembers(_self, ImmutableArray<ProcessRef>.Empty);
        }
    }

    //◆ The one clock reading a new worker observation is stamped from, in this worker's own configured domain,
    //◆  and the host's own reading of exact process identities recovery asks it about.
    //◆  A case can script no reading at all, which stays an honest absence rather than a manufactured zero.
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

        //◆ A clock that genuinely MOVES: every read answers a later coordinate, as a real host clock does.
        //◆  A case that needs to prove a retry did not restamp a fact must not be able to pass merely because
        //◆  the double happened to return the same instant twice.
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

        //◆ The exact identities recovery actually asked about, in the order it asked, so a case can claim that
        //◆  one bounded reading covered its known participants and that no second reading was taken.
        internal IList<ObserveProcessesRequest> Observed { get { return _observed; } }

        //◆ One standing per requested identity, keyed by that identity, as the real reader promises: exactly
        //◆  one row per requested process, in request order, each naming that exact pid and birth. An identity
        //◆  no case scripted answers Unknown, which is the honest unreadable standing.
        internal void ScriptStanding(int pid, DateTimeOffset startTime, ProcessState state,
            ObservationTime sourceTime, ObservationTime observed)
        {
            _standings.Add(new ProcessStanding(new ProcessRef(pid, startTime, null), state,
                new Measured<int>(Disposition.Unavailable, 0), sourceTime, observed));
        }

        //◆ A reading that answers something other than Found, which carries no standings at all.
        internal void ScriptReading(ReadingStatus status) { _status = status; }

        //◆ A reading that answers a row for ANOTHER identity than the one asked about: the shape that must
        //◆  never be paired with a subject and recorded as its standing.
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

        //◆ The scripted standing of that exact identity, matched by pid AND birth, or an Unknown one naming the
        //◆  identity actually asked about.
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

    //◆ The qualifier's own global retirement, on the same terms as the encoder's.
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

    //◆ Records the EXACT promised membership each sweep was handed, so a case can state which frames retirement
    //◆  told the pool to retain and that no sweep happened at all without its prerequisites.
    //◇ It deletes nothing and holds no file: the real rolling eviction and the real native-retirement gate are
    //◇ the frame pool's own claims, proved in its own test home.
    internal sealed class ScriptedFrameCleanup : ITemporaryFrameCleanup
    {
        private readonly List<string[]> _swept = new List<string[]>();
        private CaptureStanding _standing = CaptureStanding.Retired;

        //◆ One entry per sweep, each the frame identities it was asked to retain, in order.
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

    //◆ The encoder's own global retirement, counted so a case can state that the record close followed it.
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

    //◆ Scripts the file surface's own answers and records exactly what recovery asked it to publish or remove.
    //◆ It holds no file, creates no stage and renames nothing: the real same-volume no-replace publication is
    //◆  the WorkFiles mechanism's own claim, proved in its own test home against real files.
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
        private readonly string _scratch = "C:\\data\\exec-01\\.video-scratch\\";
        private readonly string _candidate = "C:\\data\\exec-01\\";

        //◆ The frame identities this reclamation was asked to remove, in order, and the destinations it was
        //◆  asked to publish a filled stage into.
        internal IList<string> Removed { get { return _removed; } }
        internal IList<string> Published { get { return _published; } }

        //◆ The attempts a scratch was named for, the frames a candidate was named for, and the job attempts a
        //◆  no-replace publication was asked for, each in order.
        internal IList<string> Scratches { get { return _scratches; } }
        internal IList<string> Candidates { get { return _candidates; } }
        internal IList<string> PublishedOutputs { get { return _publishedOutputs; } }

        //◆ The retained payload relative paths this publication asked to stage, in order.
        internal IList<string> Staged { get { return _staged; } }

        //◆ The published payload relative paths this convergence asked about, read-only, in order.
        internal IList<string> Verified { get { return _verified; } }

        //◆ The stages this caller actually asked to release, so a case states that the emptied shell was
        //◆  given back by its owner rather than left behind.
        internal IList<string> RemovedStages { get { return _removedStages; } }

        //◆ One disposition per published payload asked about, in order, its last entry repeating.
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

        //◆ One standing per staged payload, in order, its last entry repeating: a case about a payload that
        //◆  cannot be copied needs a different answer for one artifact than for its siblings.
        internal void ScriptStagedPayloads(params OutputPublicationStanding[] standings)
        {
            _stagedPayloads.Clear();
            _stagedPayloads.AddRange(standings);
        }

        internal void ScriptNamespace(OutputPublicationStanding standing) { _namespaceStanding = standing; }

        public StorageRoot PublicationStage(ActivationSnapshot activation, string destination)
        {
            return _stage;
        }

        //◆ The one scratch locator this execution's job attempt is named, recorded so a case can state that a
        //◆  repeated pass was handed back the SAME locator and that nothing was created at it here.
        //◇ It holds no file: the real contained naming and its one parent-folder creation are the WorkFiles
        //◇ mechanism's own claim, proved against real files in its own test home.
        public string VideoScratch(ActivationSnapshot activation, VideoJob job, string attemptId,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _scratches.Add(attemptId);
            return _scratch + job.JobId + "-" + attemptId + ".mp4";
        }

        //◆ The frame candidate this qualification was asked to name, recorded in order.
        public string CandidateLocator(ActivationSnapshot activation, FrameReference frame)
        {
            _candidates.Add(frame == null ? null : frame.Identity);
            return frame == null ? null : _candidate + frame.RelativePath;
        }

        //◆ The no-replace publications this recovery asked for, with the exact candidate each carried, so a case
        //◆  can state that the published artifact names the bytes that were actually published.
        public OutputPublicationAnswer PublishNoReplace(ActivationSnapshot activation, VideoJob job,
            string attemptId, VerifiedVideoCandidate verifiedScratch, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _publishedOutputs.Add(job == null ? null : job.JobId + "/" + attemptId);
            return new OutputPublicationAnswer(OutputPublicationStanding.Published,
                "videos/" + job.JobId + "-" + attemptId + ".mp4",
                verifiedScratch == null ? null : verifiedScratch.Content,
                "the scripted standing of this execution's own no-replace publication");
        }

        public InputAbsence RemoveCompletedInput(ActivationSnapshot activation, FrameReference frame,
            JobProgress acceptedCompletion, MonotonicCut cut, CancellationToken cancellation)
        {
            _removed.Add(frame == null ? null : frame.Identity);
            return new InputAbsence(frame.Identity, frame.RelativePath, acceptedCompletion.JobId,
                Disposition.Absent, "removed after its own accepted completion", null);
        }

        //◆ The retained payloads this publication asked to stage, by the exact relative path each named and in
        //◆  order, so a case states WHICH artifacts were copied rather than only how many.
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

        //◆ The published payloads this convergence actually asked about, by the exact relative path each
        //◆  named, so a case states WHICH payloads were established read-only rather than only how many.
        //◇ Absent by default: a namespace nothing published holds none of them, and answering Observed there
        //◇ would let a pass converge on a publication it never made.
        public Disposition VerifyPublishedPayload(ActivationSnapshot activation, QualifiedArtifact artifact,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            _verified.Add(artifact == null ? null : artifact.RelativePath);
            if (_publishedPayloads.Count == 0) return Disposition.Absent;
            return _publishedPayloads[_verified.Count <= _publishedPayloads.Count
                ? _verified.Count - 1 : _publishedPayloads.Count - 1];
        }

        //◆ One standing per seal submission, in order, its last entry repeating: a case about a stage that is
        //◆  gone and then rebuilt needs the first submission to refuse and the second to publish.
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

        //◆ The emptied stage shells this caller gave back, in order. The disposition itself is fixed to
        //◆  Absent; no case scripts anything else here.
        public Disposition RemovePublicationStage(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            _removedStages.Add(stage == null ? null : stage.Identity);
            return Disposition.Absent;
        }
    }
}
