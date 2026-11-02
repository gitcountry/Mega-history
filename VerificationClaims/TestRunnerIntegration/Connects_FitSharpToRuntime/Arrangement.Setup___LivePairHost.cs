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
        private readonly List<ICommandFactReader> _readers = new List<ICommandFactReader>();
        private readonly TimeProvider _time;

        internal LivePairHost(string caseName, ProcessRef self, TimeProvider time)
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
            IHostObservation clock = HostMachineBox.Create(new HostMachineOptions(time,
                HostMachineBox.CreateClockContextSource().Acquire()));
            Served = new ObservedRunControl(LiveExecutionBox.Create(Root, time, Opens, _facts.Commands, _facts.Capture, _facts.Read,
                _facts.Outcome, Neighbours, Neighbours, Neighbours, Neighbours, Handoff, Neighbours, Processes,
                Processes, clock));
        }

        internal StorageRoot Root { get; }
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
        internal ImmutableArray<RecordedCommand> ReadCommandFacts(string invocationId)
        {
            MonotonicCut cut = Cut();
            ExecutionBinding binding = Binding(invocationId);
            SourceRead sources = _facts.Read.ReadSources(Root, binding, cut, CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Commands == null)
                return ImmutableArray<RecordedCommand>.Empty;
            ICommandFactReader reader;
            if (_facts.Read.OpenCommands(Root, sources.Commands, out reader, cut, CancellationToken.None)
                != RecordReadStatus.Read || reader == null) return ImmutableArray<RecordedCommand>.Empty;
            _readers.Add(reader);
            var facts = new List<RecordedCommand>();
            for (int page = 0; page < 64; page++)
            {
                CommandPage read = reader.ReadNext(256, 256 * 1024, cut, CancellationToken.None);
                if (read.Status != RecordReadStatus.Read) break;
                for (int at = 0; at < read.Facts.Length; at++) facts.Add(read.Facts[at]);
            }
            if (reader.Close(cut, CancellationToken.None).Status == ReaderCloseStatus.Retired) _readers.Remove(reader);
            return ImmutableArray.Create(facts.ToArray());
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

        internal ObservedRunControl(IRunControl real) { _real = real; }

        internal List<RunActivationRequest> Activations { get; } = new List<RunActivationRequest>();
        internal List<RunActivationAnswer> ActivationAnswers { get; } = new List<RunActivationAnswer>();
        internal List<EndRequest> Ends { get; } = new List<EndRequest>();
        internal List<AwaitReleaseRequest> Releases { get; } = new List<AwaitReleaseRequest>();
        internal int ActivateCalls { get { lock (_gate) return Activations.Count; } }

        public RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation)
        {
            lock (_gate) Activations.Add(request);
            RunActivationAnswer answer = _real.Activate(request, stop, cancellation);
            lock (_gate) ActivationAnswers.Add(answer);
            return answer;
        }

        public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation)
        { return _real.Execute(request, cancellation); }

        public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation)
        { return _real.ObserveBoundary(request, cancellation); }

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

        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation)
        {
            return new PolicyResolutionResult(PolicyResolutionStatus.NoConfiguredCoverage, null, null,
                InvalidSettingsReason.None);
        }
    }
}
