//◆ Scope: Owns real Live, Record, Capture and public Review over controlled external browser and host ports.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class LateBoundaryCourse
    {
        private readonly ReadSelectionRecordCourse _course;
        private readonly IRunControl _live;
        private readonly LateBoundaryEnvironment _environment;
        private RunActivationAnswer _activation;

        internal LateBoundaryCourse(ReadSelectionRecordCourse course, EvidenceRequirement? requirement,
            bool duringOwnClosure)
        {
            _course = course;
            Record = course.Records();
            _environment = new LateBoundaryEnvironment(course.Clock);
            Browser = new LateBoundaryBrowser(Record.Commands, _environment.ReadClock, duringOwnClosure);
            CaptureOffer capture = CaptureBox.Create(new CaptureOptions(course.Root, course.Clock), Record.Capture,
                Browser, _environment, _environment, new FailLoudJpegFramingRules());
            string settings = Path.Combine(course.OwnedRoot, "late-loss.settings");
            string text = File.ReadAllText(ShippedDefault());
            const string declared = "obligation=FailureVideo,Required,InterruptionOrBoundaryLoss";
            if (requirement.HasValue)
                text = text.Replace(declared, "obligation=FailureVideo," + requirement.Value
                    + ",InterruptionOrBoundaryLoss");
            else text = text.Replace(declared + "\r\n", "").Replace(declared + "\n", "");
            File.WriteAllText(settings, text);
            IPolicyResolutionRead policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(settings,
                course.Clock));
            _live = LiveExecutionBox.Create(course.Root, course.Clock, Record.Control, Record.Commands,
                Record.Capture, Record.Read, Record.Outcome, policy, Browser, Browser, capture.Control,
                _environment, _environment, _environment, _environment, _environment);
        }

        internal ExecutionFactsOffer Record { get; }
        internal LateBoundaryBrowser Browser { get; }
        internal EndAnswer Ended { get; private set; }
        internal Mega.SharedPrimitives.Identifies_ExecutionSources.ExecutionBinding Binding
        { get { return _activation.Binding; } }

        internal void Start()
        {
            _activation = _live.Activate(new RunActivationRequest("late-loss-" + Guid.NewGuid().ToString("N"),
                new ExternalReferences("late-loss", "Cooperation.LateBoundaryLoss", "one"), false,
                TimeSpan.Zero, false, 0, _environment.ReadMembers(null).Self, null, _course.Cut()),
                _environment, CancellationToken.None);
            if (_activation.Status != RunActivationStatus.Activated)
                throw new InvalidOperationException("real Live activation answered " + _activation.Status);
            var line = new AuthoredLine("establish", 1, "establish session", CommandIntent.EstablishSession,
                WaitIntent.NotAWait, null, "about:blank", "", ImmutableArray<string>.Empty, "", "",
                ImmutableArray<string>.Empty, null, null);
            LineAnswer established = _live.Execute(new ExecuteRequest(Binding, "establish-once", line),
                CancellationToken.None);
            if (established.Status != LineStatus.Passed)
                throw new InvalidOperationException("real Live establishment answered " + established.Status
                    + ": " + established.Message);
        }

        internal EndAnswer End()
        {
            Ended = _live.End(new EndRequest(Binding, "normal-end", _course.Cut(), false),
                CancellationToken.None);
            return Ended;
        }

        internal ReviewAnswer Overview()
        { return _course.Reviews(Record.Read).Review.OpenReview(new OpenReviewRequest(Binding, _course.Cut()),
            CancellationToken.None); }

        internal ImmutableArray<RecordedCommand> Commands()
        {
            SourceRead source = Record.Read.ReadSources(_course.Root, Binding, _course.Cut(),
                CancellationToken.None);
            if (source.Status != RecordReadStatus.Read)
                throw new InvalidOperationException("the actual source read answered " + source.Status);
            ICommandFactReader reader;
            if (Record.Read.OpenCommands(_course.Root, source.Commands, out reader, _course.Cut(),
                CancellationToken.None) != RecordReadStatus.Read)
                throw new InvalidOperationException("the actual Commands reader was not established");
            try
            {
                CommandPage page = reader.ReadNext(64, source.Commands.End, _course.Cut(), CancellationToken.None);
                if (page.Status != RecordReadStatus.Read)
                    throw new InvalidOperationException("the actual Commands page answered " + page.Status);
                return page.Facts;
            }
            finally
            {
                ReaderCloseAnswer closed = reader.Close(_course.Cut(), CancellationToken.None);
                if (closed == null || closed.Status != ReaderCloseStatus.Retired)
                    throw new InvalidOperationException("the actual Commands reader did not retire");
            }
        }

        //◆ Duty:
        //◆   Actor:      The fixture.
        //◆   Do:         Retire Live and its producers before the enclosing fixture closes Record. Preserve body and
        //◆               cleanup failures, including a body failure before the first End.
        internal void Run(Action<LateBoundaryCourse> assertion)
        {
            Exception primary = null;
            var cleanup = new List<Exception>();
            try { assertion(this); }
            catch (Exception failure) { primary = failure; }
            if (_activation != null && _activation.Binding != null)
            {
                try
                {
                    EndAnswer ended = End();
                    if (ended.ReleaseOwed)
                        throw new InvalidOperationException("Live cleanup still owes "
                            + string.Join(",", ended.Blockers));
                }
                catch (Exception failure) { cleanup.Add(failure); }
            }
            try
            {
                RunRetireAnswer retired = _live.Retire(new RunRetireRequest(_course.Cut()), CancellationToken.None);
                if (retired == null || retired.Status != RunRetireStatus.Retired)
                    throw new InvalidOperationException("Live did not confirm retirement");
            }
            catch (Exception failure) { cleanup.Add(failure); }
            if (primary != null) cleanup.Insert(0, primary);
            if (cleanup.Count != 0) throw new AggregateException("late-boundary assertion or cleanup failed", cleanup);
        }

        private static string ShippedDefault()
        {
            var folder = new DirectoryInfo(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\'));
            while (folder != null && !folder.Name.StartsWith("out-", StringComparison.Ordinal)) folder = folder.Parent;
            if (folder == null || folder.Parent == null) throw new InvalidOperationException("no source-bound output");
            return Path.Combine(folder.Parent.FullName, "BuildVerification", "evidence.settings.default");
        }
    }

    //◆ Scope: Supplies actual same-clock receipt coordinates and no acquired child resources or machine sample.
    internal sealed class LateBoundaryEnvironment : IHostObservation, IOwnedProcessRead, IOwnedProcessControl,
        ILiveHandoff, IWorkKick, IScriptStop
    {
        private readonly TimeProvider _time;
        private readonly string _domain = "late-loss-" + Guid.NewGuid().ToString("N");
        internal LateBoundaryEnvironment(TimeProvider time) { _time = time; }

        public ClockReading ReadClock()
        {
            DateTimeOffset before = _time.GetUtcNow();
            long raw = _time.GetTimestamp();
            DateTimeOffset after = _time.GetUtcNow();
            long receipt = ObservedDuration.ToPersistedUnits(raw, _time.TimestampFrequency);
            return new ClockReading(raw, new ObservationTime(_domain, false, 0L, receipt,
                after >= before ? Disposition.Observed : Disposition.Unavailable, before, after, TimeShape.Point,
                TimeSpan.FromTicks(Math.Max(1L, (TimeSpan.TicksPerSecond + _time.TimestampFrequency - 1)
                    / _time.TimestampFrequency))));
        }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            using (Process self = Process.GetCurrentProcess())
                return new OwnedMembers(new ProcessRef(self.Id, self.StartTime, scope),
                    ImmutableArray<ProcessRef>.Empty);
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        { return new MachineSampleResult(ReadingStatus.Unavailable, null); }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        { return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty); }

        public KickAnswer Kick(KickRequest request) { return new KickAnswer(KickStatus.Busy); }
        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request) { return ScriptStopAnswer.NoOutstanding; }
        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("this activation declares no predecessor"); }
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("this Live course requests no process observation"); }
        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("the controlled browser acquires no process"); }
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("the controlled browser adopts no process"); }
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("no process pin is acquired in this course"); }
        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("no owned Job is acquired in this course"); }
    }
}
