//◆ Scope: Composes in-process Lifecycle, Record and optional real Capture for authenticated runner pairs.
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
    //◆ Scope:
    //◆   Covers:     One course per owned root. Passive witnesses forward Record and run-control calls and retain
    //◆               the observed crossings. A supplied frame source selects real Capture.
    //◆   Excludes:   Native host launch, a simulated controller or reading a predecessor's release from the successor's
    //◆               root.
    internal sealed class LivePairHost : IDisposable
    {
        private const long MaximumRowBytes = 256 * 1024;
        private readonly string _base;
        private readonly ExecutionFactsOffer _facts;
        private readonly List<IEvidenceFactReader> _evidenceReaders = new List<IEvidenceFactReader>();
        private readonly List<ICommandFactReader> _readers = new List<ICommandFactReader>();
        private readonly TimeProvider _time;

        //◆ Invariant:    The outage wrapper forwards the real clock or capture owner except for the case's declared
        //◆               fault. Clock retains the real owner behind the lifecycle's wrapper.
        //◆ Invariant:    A held admission action runs on the lifecycle's own calling thread before the real command
        //◆               admission is written, and that write waits for it to return.
        //◆ Invariant:    A read wrapper reaches only the lifecycle's reader. Settlement and the case's own reads keep
        //◆               the real Record reader.
        internal LivePairHost(string caseName, ProcessRef self, TimeProvider time,
            IFrameStreamControl frameLossSource = null,
            Func<IRecordCapture, IRecordCapture> arrangeCapture = null,
            Action<LifecycleFact> beforeLifecycleWrite = null,
            Action<BoundaryObservationRequest, ObservationAnswer> observeBoundary = null,
            Func<IHostObservation, IHostObservation> arrangeClock = null,
            Action<CommandAdmission> beforeCommandAdmission = null,
            Func<IRecordRead, IRecordRead> arrangeRead = null,
            Action<LifecycleFact, FactWriteAnswer> afterLifecycleWrite = null)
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
            //◆ Precondition: A real clock reading from this host's own context and clock domain before activation. Cuts
            //◆               and the record course use the same TimeProvider.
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
            IRecordCommands commands = beforeLifecycleWrite == null && beforeCommandAdmission == null
                && afterLifecycleWrite == null
                ? _facts.Commands
                : new HeldLifecycleWrite(_facts.Commands, beforeLifecycleWrite, beforeCommandAdmission,
                    afterLifecycleWrite);
            IHostObservation observed = arrangeClock == null ? Clock : arrangeClock(Clock);
            IRecordRead lifecycleRead = arrangeRead == null ? _facts.Read : arrangeRead(_facts.Read);
            Served = new ObservedRunControl(LiveExecutionBox.Create(Root, time, Opens, commands, _facts.Capture,
                lifecycleRead, _facts.Outcome, Neighbours, Neighbours, Neighbours, captureControl, Handoff, Neighbours,
                Processes, Processes, observed), observeBoundary);
        }

        internal StorageRoot Root { get; }
        internal IHostObservation Clock { get; }
        internal IRecordCapture CaptureFacts { get { return _facts.Capture; } }
        internal ObservedRunControl Served { get; }
        internal ObservedRecordControl Opens { get; }
        internal PairHandoff Handoff { get; }
        internal PairNeighbours Neighbours { get; }
        internal OwnProcessHost Processes { get; }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the real lifecycle's binding for this invocation.
        //◇   Because:    A case must read the execution opened by real activation rather than introduce its own
        //◇               identity.
        internal ExecutionBinding Binding(string invocationId)
        { return ExecutionIdentity.BindInvocation(Root, invocationId); }

        internal MonotonicCut Cut()
        { return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromMinutes(2)); }

        //◆ Scope:        Locks beyond an accepted Evidence end during a following public append.
        internal FactWriteAnswer AppendGapWithLockedEvidence(GapFact beforeFault, GapFact blocked)
        {
            MonotonicCut cut = Cut();
            string grown = AppendGapAndFindEvidence(beforeFault, out RecordPrefix prefix);
            using (var reader = new FileStream(grown, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                reader.Lock(prefix.End, MaximumRowBytes);
                return _facts.Capture.RecordGap(blocked, cut, CancellationToken.None);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Identify the Evidence file by the extent that actually grew under a public Evidence append.
        //◇   Because:    This Pair does not own the Record file name or codec.
        internal string AppendGapAndFindEvidence(GapFact gap, out RecordPrefix prefix)
        {
            var initial = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in Directory.GetFiles(Root.Identity, "*", SearchOption.AllDirectories))
                initial.Add(path, new FileInfo(path).Length);
            FactWriteAnswer seeded = AppendGap(gap);
            if (seeded.Status != FactWriteStatus.Committed || seeded.Prefix == null)
                throw new InvalidDataException("The real Evidence append did not establish a prefix.");

            string grown = null;
            foreach (string path in Directory.GetFiles(Root.Identity, "*", SearchOption.AllDirectories))
            {
                long length = new FileInfo(path).Length;
                if (length != seeded.Prefix.End
                    || (initial.TryGetValue(path, out long previous) && previous == length)) continue;
                if (grown != null) throw new InvalidDataException("Two files match the accepted Evidence extent.");
                grown = path;
            }
            if (grown == null) throw new InvalidDataException("No file matches the accepted Evidence extent.");
            prefix = seeded.Prefix;
            return grown;
        }

        //◆ Scope:        Holds the accepted Evidence prefix unreadable through a second handle, changing no bytes.
        //◆ Duty:
        //◆   When:       This read hold is returned.
        //◆   Actor:      Caller.
        //◆   Do:         Dispose the returned handle on every path; disposal releases the lock.
        internal IDisposable LockEvidencePrefix(string discoveredPath, RecordPrefix prefix)
        {
            var reader = new FileStream(discoveredPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                reader.Lock(0, prefix.End);
                return reader;
            }
            catch { reader.Dispose(); throw; }
        }

        internal SourceRead ReadSources(string invocationId)
        { return _facts.Read.ReadSources(Root, Binding(invocationId), Cut(), CancellationToken.None); }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retry only Busy, within a short bound.
        //◇   Because:    The lifecycle's own Evidence writes can hold the slot briefly while a case appends.
        internal FactWriteAnswer AppendGap(GapFact gap)
        {
            MonotonicCut cut = Cut();
            FactWriteAnswer appended = null;
            SpinWait.SpinUntil(() =>
            {
                appended = _facts.Capture.RecordGap(gap, cut, CancellationToken.None);
                return appended != null && appended.Fault != RecordFault.Busy;
            }, TimeSpan.FromSeconds(3));
            return appended;
        }

        internal RecordPrefix ReadEvidencePrefix(string invocationId)
        {
            SourceRead sources = _facts.Read.ReadSources(Root, Binding(invocationId), Cut(), CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Evidence == null)
                throw new InvalidDataException("No authenticated Evidence extent: status=" + sources.Status
                    + "; fault=" + sources.Fault + "; root=" + Root.Identity);
            return sources.Evidence;
        }

        internal ReleaseRead ReadReleasedHandoff(string invocationId)
        {
            MonotonicCut cut = Cut();
            ExecutionBinding binding = Binding(invocationId);
            SourceRead sources = _facts.Read.ReadSources(Root, binding, cut, CancellationToken.None);
            if (sources.Commands == null) throw new InvalidDataException("No authenticated Commands extent.");
            return _facts.Read.ReadReleasedHandoff(binding, sources.Commands, cut, CancellationToken.None);
        }

        //◆ BoundInference:
        //◆   From:       Commands returned by the public typed reader.
        //◆   Warrants:   A complete read through End of this execution's authenticated Commands prefix.
        //◆   LeavesOpen: Writer acknowledgement and effects outside the recorded course.
        internal ImmutableArray<RecordedCommand> ReadCommandFacts(string invocationId)
        {
            MonotonicCut cut = Cut();
            ExecutionBinding binding = Binding(invocationId);
            SourceRead sources = _facts.Read.ReadSources(Root, binding, cut, CancellationToken.None);
            if (sources.Commands == null)
                throw new InvalidDataException("Commands source was unavailable: status=" + sources.Status
                    + "; fault=" + sources.Fault + "; commands=" + (sources.Commands != null)
                    + "; evidence=" + (sources.Evidence != null) + "; root=" + Root.Identity);
            ICommandFactReader reader;
            RecordReadStatus opened = _facts.Read.OpenCommands(Root, sources.Commands, out reader, cut,
                CancellationToken.None);
            if (reader != null) _readers.Add(reader);
            if (opened != RecordReadStatus.Read || reader == null)
                throw new InvalidDataException("Commands cursor was unavailable: status=" + opened
                    + "; reader=" + (reader != null) + "; root=" + Root.Identity);
            try
            {
                var facts = ImmutableArray.CreateBuilder<RecordedCommand>();
                for (int page = 0; page < 64; page++)
                {
                    CommandPage read = reader.ReadNext(256, 256 * 1024, cut, CancellationToken.None);
                    if (read.Status == RecordReadStatus.End) return facts.ToImmutable();
                    if (read.Status != RecordReadStatus.Read) break;
                    facts.AddRange(read.Facts);
                }
                throw new InvalidDataException("Commands read did not reach End.");
            }
            finally
            {
                if (reader.Close(cut, CancellationToken.None).Status == ReaderCloseStatus.Retired)
                    _readers.Remove(reader);
            }
        }

        internal ImmutableArray<RecordedEvidence> ReadEvidenceFacts(string invocationId)
        {
            MonotonicCut cut = Cut();
            SourceRead sources = _facts.Read.ReadSources(Root, Binding(invocationId), cut, CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Evidence == null)
                throw new InvalidDataException("Evidence source was unavailable: status=" + sources.Status
                    + "; fault=" + sources.Fault + "; root=" + Root.Identity);
            RecordReadStatus opened = _facts.Read.OpenEvidence(Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, cut, CancellationToken.None);
            if (reader != null) _evidenceReaders.Add(reader);
            if (opened != RecordReadStatus.Read || reader == null)
                throw new InvalidDataException("Evidence cursor was unavailable.");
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

        //◆ Duty:
        //◆   Actor:      Pair host cleanup.
        //◆   Do:         Retire the run to close Record and remove its directory only after confirmed retirement. Leave
        //◆               it in place while custody is owed.
        public void Dispose()
        {
            var failures = new List<string>();
            MonotonicCut cut = Cut();
            foreach (ICommandFactReader reader in _readers.ToArray())
            {
                try
                {
                    if (reader.Close(cut, CancellationToken.None).Status != ReaderCloseStatus.Retired)
                        failures.Add("an abandoned Commands reader did not retire");
                    else _readers.Remove(reader);
                }
                catch (Exception failure) { failures.Add("Commands reader close threw: " + failure.Message); }
            }
            foreach (IEvidenceFactReader reader in _evidenceReaders.ToArray())
            {
                try
                {
                    if (reader.Close(cut, CancellationToken.None).Status != ReaderCloseStatus.Retired)
                        failures.Add("an abandoned Evidence reader did not retire");
                    else _evidenceReaders.Remove(reader);
                }
                catch (Exception failure) { failures.Add("Evidence reader close threw: " + failure.Message); }
            }
            bool retired = false;
            try
            {
                var request = new RunRetireRequest(Cut());
                while (true)
                {
                    RunRetireAnswer answer = Served.Retire(request, CancellationToken.None);
                    if (answer.Status == RunRetireStatus.Retired) { retired = true; break; }
                    if (!Served.ReleaseObserved || !ReferenceEquals(_time, TimeProvider.System)
                        || answer.Status != RunRetireStatus.Owed
                        || request.Cut.Lapsed(_time.GetElapsedTime(request.Cut.EntryTimestamp)))
                    {
                        failures.Add("run retirement=" + answer.Status + "; releaseObserved=" + Served.ReleaseObserved);
                        break;
                    }
                    Thread.Yield();
                }
            }
            catch (Exception failure) { failures.Add("run retire threw: " + failure.Message); }
            if (!retired) failures.Add("run retirement remains owed");
            if (retired && _readers.Count == 0 && _evidenceReaders.Count == 0)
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

    //◆ Scope:
    //◆   Covers:     Recording real Record.Open crossings while forwarding all calls unchanged.
    //◆   Excludes:   Inventing a Record response or refusal.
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

    //◆ Scope:
    //◆   Covers:     Recording the real run-control requests and answers across the same pass-through.
    //◆   Excludes:   Supplying a simulated controller answer.
    internal sealed class ObservedRunControl : IRunControl
    {
        private readonly IRunControl _real;
        private readonly object _gate = new object();

        private readonly Action<BoundaryObservationRequest, ObservationAnswer> _observeBoundary;
        private EndAnswer _endAnswer;
        private ReleaseAnswer _lastReleaseAnswer;
        private bool _releaseObserved;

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
        internal bool ObserveRelease { get; set; }
        internal bool ReleaseObserved { get { lock (_gate) return _releaseObserved; } }
        internal EndAnswer ObservedEndAnswer { get { lock (_gate) return _endAnswer; } }
        internal ReleaseAnswer ObservedReleaseAnswer { get { lock (_gate) return _lastReleaseAnswer; } }
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Record every authored line that reaches run control.
        //◇   Because:    Count dispatch even when completion is unestablished, including detection of replay.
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
            EndAnswer answer = _real.End(request, cancellation);
            if (answer != null && answer.Status == EndStatus.TerminalReported && answer.Terminal != null
                && !answer.ReleaseOwed)
                lock (_gate) _releaseObserved = true;
            if (ObserveRelease)
                lock (_gate) _endAnswer = answer;
            return answer;
        }

        public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
        {
            lock (_gate) Releases.Add(request);
            ReleaseAnswer answer = _real.AwaitRelease(request, cancellation);
            if (answer != null && answer.Status == ReleaseStatus.Released)
                lock (_gate) _releaseObserved = true;
            if (ObserveRelease)
                lock (_gate) _lastReleaseAnswer = answer;
            return answer;
        }

        internal string ReleaseObservations()
        {
            lock (_gate)
            {
                string blockers = _lastReleaseAnswer == null || _lastReleaseAnswer.Blockers.IsDefaultOrEmpty
                    ? "none" : string.Join(", ", _lastReleaseAnswer.Blockers);
                return "runtimeEnd=" + (_endAnswer?.Status.ToString() ?? "none")
                    + " terminal=" + (_endAnswer?.Terminal?.Outcome.ToString() ?? "none")
                    + " awaitReleaseCalls=" + Releases.Count
                    + " lastAwaitRelease=" + (_lastReleaseAnswer?.Status.ToString() ?? "none")
                    + " lastAwaitReleaseBlockers=" + blockers;
            }
        }

        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
        { return _real.Retire(request, cancellation); }
    }

    //◆ Invariant:    Forward real host observation except for ReadClock during the declared withholding window.
    //◆               WithheldReads counts reads that actually reached that window.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use a window and require a positive WithheldReads witness.
    //◇   Because:    The outage must reach a real reading without relying on a particular call ordinal.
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

    //◆ Scope:
    //◆   Covers:     Control when the test enters the real writer, on the lifecycle write or the command admission.
    //◆   Excludes:   Owning either write or its answer.
    internal sealed class HeldLifecycleWrite : IRecordCommands
    {
        private readonly IRecordCommands _real;
        private readonly Action<LifecycleFact> _beforeWrite;
        private readonly Action<CommandAdmission> _beforeAdmission;
        private readonly Action<LifecycleFact, FactWriteAnswer> _afterWrite;

        internal HeldLifecycleWrite(IRecordCommands real, Action<LifecycleFact> beforeWrite,
            Action<CommandAdmission> beforeAdmission,
            Action<LifecycleFact, FactWriteAnswer> afterWrite)
        {
            _real = real;
            _beforeWrite = beforeWrite;
            _beforeAdmission = beforeAdmission;
            _afterWrite = afterWrite;
        }

        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (_beforeWrite != null) _beforeWrite(fact);
            FactWriteAnswer written = _real.RecordLifecycle(fact, terminal, cut, cancellation);
            _afterWrite?.Invoke(fact, written);
            return written;
        }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
        { return _real.Issue(command, operation, attemptId, reason, justification, cut, cancellation); }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut, CancellationToken cancellation)
        { return _real.Activate(activation, cut, cancellation); }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_beforeAdmission != null) _beforeAdmission(command);
            return _real.Admit(command, cut, cancellation);
        }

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


    //◆ Scope:
    //◆   Covers:     Read actual settlement facts from the predecessor's origin root. Return Owed with observed
    //◆               blockers, or Unavailable when unreadable.
    //◆   Excludes:   Settled from the in-process predecessor, whose original process is still alive. The original
    //◆               End/AwaitRelease course owns its release here.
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Always include the live-origin blocker.
            //◇   Because:    This process is the predecessor's original host and cannot be observed exited during the
            //◇               case.
            blockers.Add(SettlementBlocker.OriginalHostMayStillWrite);
            return new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None,
                ImmutableArray.Create(blockers.ToArray()));
        }
    }

    //◆ Scope:
    //◆   Covers:     Local neighbor answers for a case with no established session or settings. Boundary and
    //◆               diagnostics are empty, policy is NoConfiguredCoverage, and cleanup neighbors return settled for
    //◆               their empty custody.
    //◆   Excludes:   Native capture, browser cleanup or effect proof. An unexpected line effect fails the case. Release
    //◆               proves record-side release within this arrangement.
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

        public void CompleteVerificationStill(VerificationStillNeed need, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation) { }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        { return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None, null); }

        public CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut, CancellationToken cancellation)
        { return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None, null); }

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff, bool permitFailureTail = false)
        { return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null); }

        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation, ObservationTime frameDecisionObserved = null)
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

        public VerificationImageAnswer CaptureVerificationImage(SessionRef session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            return new VerificationImageAnswer(VerificationImageStanding.Unavailable);
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("this Pair authors no line, so no effect is ever performed"); }

        //◆ Invariant:    This neighbour has no browser or profile. Normal End still asks for its policy closure.
        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        { return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, null,
            new ResponsePolicyClosure(ResponsePolicyClosureKind.Unprofiled, null)); }

        //◆ Invariant:    This arrangement has no dispatcher and returns Closed without admitting a kick.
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
