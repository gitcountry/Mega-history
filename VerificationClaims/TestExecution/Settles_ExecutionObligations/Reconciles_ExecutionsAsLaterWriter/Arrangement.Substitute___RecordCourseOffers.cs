//◆ Scripts one record course protocol: construction, its Open and Close answers, and what was asked.
//◆ Best-known arts: test double for one collaborator protocol; scripted outcome per instance.
//◇ Minimal sufficiency: counts and scripted answers only; it holds no file and proves no native custody.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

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
        private bool _constructNothing;

        internal IList<ScriptedCourse> Created { get { return _created; } }

        internal void ScriptOpen(RecordOpenAnswer open) { _open = open; }

        internal void ScriptClose(RecordCloseAnswer close) { _close = close; }

        //◆ The append answer every course handed out from here gives, for a case whose claim is what the subject
        //◆  does with a rejected append and which therefore must script it before the course exists.
        internal void ScriptWrite(FactWriteAnswer write) { _write = write; }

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
        private bool _evidenceEstablished;
        private readonly List<ScriptedCommandCursor> _openedCommands = new List<ScriptedCommandCursor>();
        private ImmutableArray<RecordedCommand> _commandRows = ImmutableArray.Create(new RecordedCommand[0]);
        private RecordReadStatus _commandWalk = RecordReadStatus.End;

        internal IList<ScriptedEvidenceCursor> Opened { get { return _opened; } }

        internal IList<ScriptedCommandCursor> OpenedCommands { get { return _openedCommands; } }

        internal int SourceReads { get; private set; }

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

        internal void ScriptClose(ReaderCloseAnswer close) { _close = close; }

        //◆ Answers the pair this execution's record would have discovered: its commands prefix always, and its
        //◆  evidence prefix only once rows were scripted, since an unestablished evidence stream is a null
        //◆  prefix rather than an empty healthy one.
        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            SourceReads++;
            if (_sources != null) return _sources;
            return new SourceRead(RecordReadStatus.Read, RecordFault.None,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands),
                _evidenceEstablished ? ScriptedCourse.PrefixFor(binding, RecordStream.Evidence) : null,
                null, null);
        }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
            out IEvidenceFactReader reader, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_handBackNoCursor)
            {
                reader = null;
                return _open;
            }
            var cursor = new ScriptedEvidenceCursor(_rows, _walk, _close);
            _opened.Add(cursor);
            reader = cursor;
            return _open;
        }

        //◆ The exact command rows one walk hands back, in their own appended order, and the standing it ends on.
        internal void ScriptCommandRows(ImmutableArray<RecordedCommand> rows, RecordReadStatus walk)
        {
            _commandRows = rows;
            _commandWalk = walk;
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
        private ExecutionDecision _decision = new ExecutionDecision(ContinuationKind.Stop, null, null);

        //◆ Every facts value the fold asked this policy to decide from, in order.
        internal IList<OutcomeFacts> Proposed { get { return _proposed; } }

        //◆ The previous and accepted states of each fold step, so a case can state that one command's own
        //◆  previous state was handed back and that each revision folded exactly once.
        internal IList<OutcomeCommand> FoldedPrevious { get { return _foldedPrevious; } }
        internal IList<OutcomeCommand> FoldedAccepted { get { return _foldedAccepted; } }

        internal void ScriptDecision(ExecutionDecision decision) { _decision = decision; }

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
            return _decision;
        }

        public bool HasSupportedFailure(OutcomeFacts facts)
        { throw new InvalidOperationException("this increment's recovery classifies no supported failure itself"); }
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

    //◆ One course's scripted Open and Close with the exact requests it received, and the recovered job appends
    //◆  it was actually asked for. Every other member of the Commands, Capture and Work protocols throws: this
    //◆  increment's subject has no call site for them, so a silent default would hide a call that should not
    //◆  exist rather than disclose it.
    //◆ An Opened answer carries this execution's own activation and commands prefix and a null evidence prefix,
    //◆  matching the real record: that null is lazy absence, never an empty healthy evidence stream.
    //◆ A scripted answer is not an effect: an Opened answer is no acquired exclusion and a both-closed answer is
    //◆  no released native handle. Those belong to a real-Record claim elsewhere.
    internal sealed class ScriptedCourse : IRecordControl, IRecordCommands, IRecordCapture, IRecordWork
    {
        private readonly List<string> _definedJobs = new List<string>();
        private readonly List<string> _recoveredCauses = new List<string>();
        private readonly List<TerminalProposal> _recoveredTerminals = new List<TerminalProposal>();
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
                return new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None, ActivationFor(binding),
                    PrefixFor(binding, RecordStream.Commands), null);
            return _open;
        }

        //◆ This execution's own activation, as its record would have replayed it.
        internal static ActivationSnapshot ActivationFor(ExecutionBinding binding)
        {
            return new ActivationSnapshot(binding, "invocation-01", null, null, null, null, null, null, null, 1,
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

        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("RecordGap"); }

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
        { throw Unreached("RecordProgress"); }

        public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("RecordArtifact"); }

        public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("RecordAbsence"); }

        //◆ The recovered lifecycle appends this fold actually asked for, with the cause identity and the
        //◆  policy's own proposed terminal it carried, in order.
        public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _recoveredCauses.Add(fact == null ? null : fact.Identity);
            _recoveredTerminals.Add(terminal);
            return _write;
        }

        public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("CloseRecoveredRecording"); }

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

        public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("BindRecoveredHandoff"); }

        public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("Finalize"); }

        public FactWriteAnswer RecordPublication(PublicationFact publication, MonotonicCut cut,
            CancellationToken cancellation)
        { throw Unreached("RecordPublication"); }

        public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
            MonotonicCut cut, CancellationToken cancellation)
        { throw Unreached("CopyStablePrefixes"); }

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
}
