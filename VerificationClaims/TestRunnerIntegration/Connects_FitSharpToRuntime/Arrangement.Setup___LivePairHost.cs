//◆ Owns one private-host side of a Pair: a real Record course, the real LiveExecutionBox and passive witnesses.
//◆ Best-known arts: public-factory-only composition; passive pass-through observation; owner-driven cleanup.
//◇ Minimal sufficiency: neighbours answer only what they actually hold, and no run controller is simulated.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    //◆ One of these stands behind one ChannelPairing's server, as one launched private host would: its own
    //◆  storage root, its own real Record course from ExecutionFactsBox, and the real IRunControl from
    //◆  LiveExecutionBox. Successive fixtures of one runner get successive hosts, so a predecessor's release is
    //◆  read from the predecessor's own root, never from this one's.
    //◆ The two witnesses are pass-through only: each forwards every call to the real offer it wraps and
    //◆  records what crossed it. Neither answers anything of its own, so an assertion about dispatch or about
    //◆  Record.Open is an assertion about the real box, not about a simulation of it.
    internal sealed class LivePairHost : IDisposable
    {
        private const long MaximumRowBytes = 256 * 1024;
        private readonly string _base;
        private readonly ExecutionFactsOffer _facts;
        private readonly List<IEvidenceFactReader> _evidenceReaders = new List<IEvidenceFactReader>();
        private readonly List<ICommandFactReader> _readers = new List<ICommandFactReader>();
        private readonly TimeProvider _time;

        //◆ arrangeClock wraps the REAL host observation this host built, exactly as arrangeCapture wraps the real
        //◆  Record capture: a case that needs an actual external outage states it on the real reading rather than
        //◆  replacing the clock owner. The lifecycle receives the wrapper; Clock stays the real one it wraps.
        internal LivePairHost(string caseName, ProcessRef self, TimeProvider time,
            IFrameStreamControl frameLossSource = null,
            Func<IRecordCapture, IRecordCapture> arrangeCapture = null,
            Action<LifecycleFact> beforeLifecycleWrite = null,
            Action<BoundaryObservationRequest, ObservationAnswer> observeBoundary = null,
            Func<IHostObservation, IHostObservation> arrangeClock = null)
        {
            _time = time;
            _base = Path.Combine(Path.GetTempPath(), "mi31-live-pair", caseName + "-" + Guid.NewGuid().ToString("N"));
            string origin = Path.Combine(_base, "origin");
            Directory.CreateDirectory(origin);
            Root = new StorageRoot(origin);
            _facts = ExecutionFactsBox.Create(time, MaximumRowBytes);
            Processes = new OwnProcessHost(self);
            Opens = new ObservedRecordControl(_facts.Control);
            Handoff = new PairHandoff(_facts.Read);
            Neighbours = new PairNeighbours();
            //◆ The real clock owner, on the same TimeProvider as every cut and the record course, with one fresh
            //◆  context of its own: an activation is refused without an actual reading and its own clock domain.
            Clock = HostMachineBox.Create(new HostMachineOptions(time,
                HostMachineBox.CreateClockContextSource().Acquire()));
            ICaptureControl captureControl = Neighbours;
            if (frameLossSource != null)
            {
                Neighbours.ResolveFrameLossPolicy = true;
                captureControl = CaptureBox.Create(new CaptureOptions(Root, time),
                    arrangeCapture == null ? _facts.Capture : arrangeCapture(_facts.Capture),
                    frameLossSource, Clock, Processes, new NoFrameBytes()).Control;
            }
            IRecordCommands commands = beforeLifecycleWrite == null
                ? _facts.Commands : new HeldLifecycleWrite(_facts.Commands, beforeLifecycleWrite);
            IHostObservation observed = arrangeClock == null ? Clock : arrangeClock(Clock);
            Served = new ObservedRunControl(LiveExecutionBox.Create(Root, time, Opens, commands, _facts.Capture, _facts.Read,
                _facts.Outcome, Neighbours, Neighbours, Neighbours, captureControl, Handoff, Neighbours, Processes,
                Processes, observed), observeBoundary);
        }

        internal StorageRoot Root { get; }
        internal IHostObservation Clock { get; }
        internal IRecordCapture CaptureFacts { get { return _facts.Capture; } }
        //◆ the run controller the pairing's server is given: the real one, behind the passive witness.
        internal ObservedRunControl Served { get; }
        internal ObservedRecordControl Opens { get; }
        internal PairHandoff Handoff { get; }
        internal PairNeighbours Neighbours { get; }
        internal OwnProcessHost Processes { get; }

        //◆ the binding the real lifecycle derives for an invocation, so a case reads the same execution the
        //◆  real activation opened instead of an arrangement-invented identity.
        internal ExecutionBinding Binding(string invocationId)
        { return ExecutionIdentity.BindInvocation(Root, invocationId); }

        internal MonotonicCut Cut()
        { return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromMinutes(2)); }

        //◆ This execution's actual durable Commands facts, read through the public typed reader. Reading says
        //◆  what is durable; it never says the writer was acknowledged.
        internal ImmutableArray<RecordedCommand> ReadCommandFacts(string invocationId, bool requireComplete = false)
        {
            MonotonicCut cut = Cut();
            ExecutionBinding binding = Binding(invocationId);
            SourceRead sources = _facts.Read.ReadSources(Root, binding, cut, CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Commands == null)
                return EmptyCommandFacts(requireComplete);
            ICommandFactReader reader;
            if (_facts.Read.OpenCommands(Root, sources.Commands, out reader, cut, CancellationToken.None)
                != RecordReadStatus.Read || reader == null) return EmptyCommandFacts(requireComplete);
            _readers.Add(reader);
            var facts = new List<RecordedCommand>();
            bool complete = false;
            for (int page = 0; page < 64; page++)
            {
                CommandPage read = reader.ReadNext(256, 256 * 1024, cut, CancellationToken.None);
                if (read.Status == RecordReadStatus.End) { complete = true; break; }
                if (read.Status != RecordReadStatus.Read) break;
                for (int at = 0; at < read.Facts.Length; at++) facts.Add(read.Facts[at]);
            }
            if (reader.Close(cut, CancellationToken.None).Status == ReaderCloseStatus.Retired) _readers.Remove(reader);
            if (requireComplete && !complete) throw new InvalidDataException("Commands read did not reach End.");
            return ImmutableArray.Create(facts.ToArray());
        }

        private static ImmutableArray<RecordedCommand> EmptyCommandFacts(bool requireComplete)
        {
            if (requireComplete) throw new InvalidDataException("Commands source or cursor was unavailable.");
            return ImmutableArray<RecordedCommand>.Empty;
        }

        internal ImmutableArray<RecordedEvidence> ReadEvidenceFacts(string invocationId)
        {
            MonotonicCut cut = Cut();
            SourceRead sources = _facts.Read.ReadSources(Root, Binding(invocationId), cut, CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Evidence == null
                || _facts.Read.OpenEvidence(Root, sources.Evidence, out IEvidenceFactReader reader, out _, out _,
                    cut, CancellationToken.None) != RecordReadStatus.Read || reader == null)
                throw new InvalidDataException("Evidence source or cursor was unavailable.");
            _evidenceReaders.Add(reader);
            try
            {
                var facts = ImmutableArray.CreateBuilder<RecordedEvidence>();
                for (int page = 0; page < 64; page++)
                {
                    EvidencePage read = reader.ReadNext(256, 256 * 1024, cut, CancellationToken.None);
                    if (read.Status == RecordReadStatus.End) return facts.ToImmutable();
                    if (read.Status != RecordReadStatus.Read) break;
                    facts.AddRange(read.Facts);
                }
                throw new InvalidDataException("Evidence read did not reach End.");
            }
            finally
            {
                if (reader.Close(cut, CancellationToken.None).Status == ReaderCloseStatus.Retired)
                    _evidenceReaders.Remove(reader);
            }
        }

        //◆ Retire the run, which drives this host's own Record close, then remove the owned directory only once
        //◆  retirement was actually confirmed. An owed retirement leaves the directory in place rather than
        //◆  deleting custody this arrangement cannot say ended.
        public void Dispose()
        {
            var failures = new List<string>();
            MonotonicCut cut = Cut();
            foreach (ICommandFactReader reader in _readers.ToArray())
            {
                if (reader.Close(cut, CancellationToken.None).Status != ReaderCloseStatus.Retired)
                    failures.Add("an abandoned Commands reader did not retire");
                else _readers.Remove(reader);
            }
            foreach (IEvidenceFactReader reader in _evidenceReaders.ToArray())
            {
                if (reader.Close(cut, CancellationToken.None).Status != ReaderCloseStatus.Retired)
                    failures.Add("an abandoned Evidence reader did not retire");
                else _evidenceReaders.Remove(reader);
            }
            bool retired = false;
            try { retired = Served.Retire(new RunRetireRequest(Cut()), CancellationToken.None).Status == RunRetireStatus.Retired; }
            catch (Exception failure) { failures.Add("run retire threw: " + failure.Message); }
            if (!retired) failures.Add("run retirement remains owed");
            if (retired && _readers.Count == 0)
            {
                try { Directory.Delete(_base, true); }
                catch (IOException failure) { failures.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure) { failures.Add("owned root removal failed: " + failure.Message); }
            }
            if (failures.Count != 0)
                throw new InvalidOperationException("live pair host cleanup was not confirmed at root="
                    + Root.Identity + ": " + string.Join("; ", failures));
        }
    }

    //◆ Passive witness over the real IRecordControl: every call is forwarded unchanged and only the opens this
    //◆  host actually performed are recorded. It decides nothing, so "no Open happened" is a fact about the real
    //◆  record course rather than a refusal this witness invented.
    internal sealed class ObservedRecordControl : IRecordControl
    {
        private readonly IRecordControl _real;
        private readonly object _gate = new object();

        internal ObservedRecordControl(IRecordControl real) { _real = real; }

        internal List<ExecutionBinding> Opened { get; } = new List<ExecutionBinding>();
        internal int OpenCalls { get { lock (_gate) return Opened.Count; } }

        public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation)
        {
            lock (_gate) Opened.Add(binding);
            return _real.Open(binding, purpose, cut, cancellation);
        }

        public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        { return _real.Close(cut, cancellation); }
    }

    //◆ Passive witness over the real IRunControl: every call is forwarded to the real box and the requests that
    //◆  crossed are kept. It supplies no answer of its own, so the predecessor a fixture actually carried and the
    //◆  answer the real lifecycle actually gave are both read from the same crossing.
    internal sealed class ObservedRunControl : IRunControl
    {
        private readonly IRunControl _real;
        private readonly object _gate = new object();

        private readonly Action<BoundaryObservationRequest, ObservationAnswer> _observeBoundary;

        internal ObservedRunControl(IRunControl real,
            Action<BoundaryObservationRequest, ObservationAnswer> observeBoundary = null)
        {
            _real = real;
            _observeBoundary = observeBoundary;
        }

        internal List<RunActivationRequest> Activations { get; } = new List<RunActivationRequest>();
        internal List<RunActivationAnswer> ActivationAnswers { get; } = new List<RunActivationAnswer>();
        internal List<EndRequest> Ends { get; } = new List<EndRequest>();
        internal List<AwaitReleaseRequest> Releases { get; } = new List<AwaitReleaseRequest>();
        //◆ Every authored line that actually reached the real run control, so a case can show that an operation
        //◆  whose completion was never established was asked for exactly once and never replayed.
        internal List<ExecuteRequest> Executes { get; } = new List<ExecuteRequest>();
        internal int ActivateCalls { get { lock (_gate) return Activations.Count; } }

        public RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation)
        {
            lock (_gate) Activations.Add(request);
            RunActivationAnswer answer = _real.Activate(request, stop, cancellation);
            lock (_gate) ActivationAnswers.Add(answer);
            return answer;
        }

        public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation)
        {
            lock (_gate) Executes.Add(request);
            return _real.Execute(request, cancellation);
        }

        public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation)
        {
            ObservationAnswer answer = _real.ObserveBoundary(request, cancellation);
            _observeBoundary?.Invoke(request, answer);
            return answer;
        }

        public EndAnswer End(EndRequest request, CancellationToken cancellation)
        {
            lock (_gate) Ends.Add(request);
            return _real.End(request, cancellation);
        }

        public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
        {
            lock (_gate) Releases.Add(request);
            return _real.AwaitRelease(request, cancellation);
        }

        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
        { return _real.Retire(request, cancellation); }
    }

    //◆ The real host observation, with its clock reading withheld for the span a case declares. Every member
    //◆  forwards to the real owner; only ReadClock can answer nothing, and only while Withholding is set, which
    //◆  is the shape the real reading already has when its context cannot be read (IHostObservation.ReadClock).
    //◆ Withholding is a declared WINDOW, not a count: it answers nothing for every read inside the span the case
    //◆  opened and the real reading outside it, so no case depends on which ordinal read it lands on.
    //◇ WithheldReads is the positive witness that the outage actually reached a reading; a case asserting an
    //◇ outage effect without it would pass even if the window never covered one.
    internal sealed class HeldClockHost : IHostObservation
    {
        private readonly IHostObservation _real;

        internal HeldClockHost(IHostObservation real) { _real = real; }

        internal bool Withholding { get; set; }
        internal int WithheldReads { get; private set; }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        { return _real.ObserveProcesses(request, cancellation); }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        { return _real.SampleMachine(request, cancellation); }

        public ClockReading ReadClock()
        {
            if (!Withholding) return _real.ReadClock();
            WithheldReads++;
            return null;
        }
    }

    //◆ Controls when the test calls the real lifecycle writer; all writes and answers belong to Record.
    internal sealed class HeldLifecycleWrite : IRecordCommands
    {
        private readonly IRecordCommands _real;
        private readonly Action<LifecycleFact> _beforeWrite;

        internal HeldLifecycleWrite(IRecordCommands real, Action<LifecycleFact> beforeWrite)
        {
            _real = real;
            _beforeWrite = beforeWrite;
        }

        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _beforeWrite(fact);
            return _real.RecordLifecycle(fact, terminal, cut, cancellation);
        }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
        { return _real.Issue(command, operation, attemptId, reason, justification, cut, cancellation); }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut, CancellationToken cancellation)
        { return _real.Activate(activation, cut, cancellation); }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        { return _real.Admit(command, cut, cancellation); }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation, int softFailureCount, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        { return _real.RecordResult(command, attemptId, result, continuation, softFailureCount, terminal, cut, cancellation); }

        public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
            UncertaintyKind uncertainty, CommandObservations observations, ContinuationKind continuation,
            int softFailureCount, TerminalProposal terminal, MonotonicCut cut, CancellationToken cancellation)
        {
            return _real.RecordUncertainty(command, attemptId, uncertainty, observations, continuation,
                softFailureCount, terminal, cut, cancellation);
        }

        public FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut, CancellationToken cancellation)
        { return _real.CloseRecording(closure, cut, cancellation); }

        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
        { return _real.BindHandoff(handoff, cut, cancellation); }
    }


    //◆ The predecessor-settlement neighbour, answering only from state it actually read. It asks the real
    //◆  public record read about the predecessor's own root and reports Owed with the real blockers whenever that
    //◆  read does not establish a released handoff, and Unavailable when it cannot read at all.
    //◆ It never answers Settled. In this Pair the predecessor's original host is this very process, which is
    //◆  observably alive, and ReadSettlement requires that host observed Exited or NotPresent; inventing a
    //◆  settlement to admit a successor is exactly the false claim this neighbour exists to refuse. A legitimate
    //◆  release therefore has to be established by the predecessor's own End and AwaitRelease course.
    internal sealed class PairHandoff : ILiveHandoff
    {
        private readonly IRecordRead _read;

        internal PairHandoff(IRecordRead read) { _read = read; }

        internal List<SettlementRequest> Asked { get; } = new List<SettlementRequest>();

        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            Asked.Add(request);
            if (request == null || request.Execution == null || request.Execution.Root == null)
                return new SettlementAnswer(SettlementStatus.Unavailable, SettlementBasis.None,
                    ImmutableArray<SettlementBlocker>.Empty);
            SourceRead sources = _read.ReadSources(request.Execution.Root, request.Execution, request.Cut, cancellation);
            if (sources.Status != RecordReadStatus.Read || sources.Commands == null)
                return new SettlementAnswer(SettlementStatus.Unavailable, SettlementBasis.None,
                    ImmutableArray.Create(SettlementBlocker.HandoffNotBound));
            ReleaseRead released = _read.ReadReleasedHandoff(request.Execution, sources.Commands, request.Cut, cancellation);
            var blockers = new List<SettlementBlocker>();
            if (released == null || released.Status != ReleaseReadStatus.WriterExcluded || released.Handoff == null)
                blockers.Add(SettlementBlocker.HandoffNotBound);
            //◆ Recorded unconditionally and last: this process is the predecessor's original host and has not
            //◆  exited, so no read of the origin can discharge it here.
            blockers.Add(SettlementBlocker.OriginalHostMayStillWrite);
            return new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                ImmutableArray.Create(blockers.ToArray()));
        }
    }

    //◆ The remaining neighbours of one host. Reads report what this fixture holds: no session was established and
    //◆  no settings file is deployed, so boundary and diagnostics reads are empty and policy is
    //◆  NoConfiguredCoverage.
    //◆ The stop and retire answers are this double's own word, not native proof: StopCaptureSources,
    //◆  RetireCapture and RetireBrowser answer settled although nothing was ever captured or launched, and the
    //◆  ending pass clears CaptureOwed, BrowserOwed and CleanupNotObserved from exactly these local successes.
    //◆  A release this Pair observes is therefore a record-side release, never evidence of native cleanup.
    //◆ The line-effect operations are refused loudly instead: this Pair authors no line, so their call sites
    //◆  are structurally absent and a call arriving is a wrong caller, not a default to answer.
    internal sealed class PairNeighbours : ICaptureControl, IBrowserSessions, IBrowserEffects, IWorkKick,
        IPolicyResolutionRead
    {
        internal int CaptureStarts { get; private set; }
        internal int Kicks { get; private set; }

        public CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CaptureStarts++;
            return new CaptureAnswer(CaptureStanding.Started, null, RecordFault.None, null);
        }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, TimeSpan lineTimeout, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        { return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None, null); }

        public CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut, CancellationToken cancellation)
        { return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None, null); }

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff)
        { return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null); }

        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation)
        { return new CaptureAnswer(CaptureStanding.Retired, null, RecordFault.None, null); }

        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            return new BrowserBoundaryReading(BoundaryReadingStatus.Read, ImmutableArray<BrowserLoss>.Empty,
                request == null ? 0 : request.AfterSequence);
        }

        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request,
            CancellationToken cancellation)
        {
            return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read,
                ImmutableArray<SessionDiagnosticEvent>.Empty, request == null ? 0 : request.AfterSequence,
                DiagnosticsCollection.NotCollected, 0, 0, 0, true, 0, false);
        }

        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            return new BrowserRetireAnswer(BrowserRetireStatus.Retired, ImmutableArray<ProcessRef>.Empty, 0, 0,
                null, null);
        }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("this Pair authors no line, so no session is ever established"); }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("this Pair authors no line, so no session is ever ended"); }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("this Pair authors no line, so no effect is ever performed"); }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("this Pair never intervenes on a browser"); }

        //◆ Closed: this arrangement owns no dispatcher, so it opens no launch admission and admits no kick.
        public KickAnswer Kick(KickRequest request)
        {
            Kicks++;
            return new KickAnswer(KickStatus.Closed);
        }

        internal bool ResolveFrameLossPolicy { get; set; }

        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation)
        {
            if (ResolveFrameLossPolicy)
            {
                var terms = new PolicyTerms(EvidenceSettingsSchema.Current, ImmutableArray.Create(
                    new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                        TriggerClass.ExecutionTimeout)),
                    new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                        TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L,
                        TimeSpan.FromSeconds(5), 64),
                    new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                    new AdmissionTerms(55, 85, "pair-video", TimeSpan.FromSeconds(30)));
                return new PolicyResolutionResult(PolicyResolutionStatus.Resolved, "pair-frame-loss", terms,
                    InvalidSettingsReason.None);
            }
            return new PolicyResolutionResult(PolicyResolutionStatus.NoConfiguredCoverage, null, null,
                InvalidSettingsReason.None);
        }
    }
}
