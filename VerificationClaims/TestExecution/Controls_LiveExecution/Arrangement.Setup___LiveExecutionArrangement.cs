//◆ Scope: Owns one isolated real Record course and its composed live execution for a case.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Controls_LiveExecution
{
    //◆ Invariant:    Every case owns its own temporary directory and fresh execution identity.
    internal sealed class LiveExecutionArrangement : IDisposable
    {
        private readonly string _base;
        private readonly ExecutionFactsOffer _facts;
        private readonly List<ICommandFactReader> _readers = new List<ICommandFactReader>();
        private bool _releaseObserved;

        //◆ Precondition: Use the canonical invocation binding and one clock for the case's Record, LiveExecutionBox,
        //◆               host observation and operation cuts. Inject timer delivery only when a case requires it.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Default to a clock whose timers never fire.
        //◇   Because:    An owed call asks for autonomous progress, which may take the pass. A case then owns every
        //◇               pass, so a single call's answer and the teardown stay exact.
        internal LiveExecutionArrangement(string caseName, string invocationId, TimeProvider clock = null)
        {
            Clock = clock ?? new UndeliveredTimerClock();
            _base = Path.Combine(Path.GetTempPath(), "mi31-live-box", caseName + "-" + Token());
            string rootPath = Path.Combine(_base, "origin");
            Directory.CreateDirectory(rootPath);
            Root = new StorageRoot(rootPath);
            InvocationId = invocationId;
            Binding = ExecutionIdentity.BindInvocation(Root, invocationId);

            _facts = ExecutionFactsBox.Create(Clock, MaximumRowBytes);

            //◆ Invariant:    Use the real Commands port through one pass-through that can withhold an acknowledgement.
            Commands = new LostAckRecordCommands(_facts.Commands);
            Policy = new PolicyResolutionReadSubstitute();
            Observation = new HostObservationSubstitute(Clock, "test-clock");
            Processes = new OwnedProcessControlSubstitute();
            ProcessRead = new OwnedProcessReadSubstitute();
            Sessions = new BrowserSessionsSubstitute(Commands, Binding);
            Effects = new BrowserEffectsSubstitute(Commands, Binding);
            Capture = new CaptureControlSubstitute();
            Handoff = new LiveHandoffSubstitute();
            Kick = new WorkKickSubstitute();
            ScriptStop = new ScriptStopSubstitute();

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the same real course's Evidence port.
            //◇   Because:    Only that join can establish where diagnostics were appended relative to Commands.
            RunControl = LiveExecutionBox.Create(Root, Clock, _facts.Control, Commands, _facts.Capture,
                _facts.Read, _facts.Outcome, Policy, Sessions, Effects, Capture, Handoff, Kick, Processes,
                ProcessRead, Observation);
        }

        internal StorageRoot Root { get; }
        //◆ Invariant:    Retaining diagnostic files withholds directory deletion only. Readers and run retirement still
        //◆               need observed cleanup.
        internal bool RetainRecordsForDiagnosis { get; set; }
        internal string InvocationId { get; }
        internal ExecutionBinding Binding { get; }
        internal TimeProvider Clock { get; }
        internal long MaximumRowBytes { get { return 256 * 1024; } }

        internal IRunControl RunControl { get; }
        internal LostAckRecordCommands Commands { get; }
        internal PolicyResolutionReadSubstitute Policy { get; }
        internal HostObservationSubstitute Observation { get; }
        internal OwnedProcessControlSubstitute Processes { get; }
        internal OwnedProcessReadSubstitute ProcessRead { get; }
        internal BrowserSessionsSubstitute Sessions { get; }
        internal BrowserEffectsSubstitute Effects { get; }
        internal CaptureControlSubstitute Capture { get; }
        internal LiveHandoffSubstitute Handoff { get; }
        internal WorkKickSubstitute Kick { get; }
        internal ScriptStopSubstitute ScriptStop { get; }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2)); }

        internal ProcessRef Runner(int pid)
        {
            return new ProcessRef(pid, Moment(1),
                new OwnedScope("scope-" + Binding.ExecutionId, OwnedScopeKind.Execution));
        }

        internal RunnerPredecessor NoPredecessor()
        { return new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null); }

        //◆ Duty:
        //◆   Actor:      Arrangement.
        //◆   Do:         Write and close a real header with a different activation under the same canonical execution.
        //◆               The lifecycle's next Open then reaches the actual ForeignBinding check.
        internal void SeedForeignActivation()
        {
            var foreign = new ExecutionBinding(Root, Binding.ExecutionId, "foreign-" + Token());
            RecordOpenAnswer opened = _facts.Control.Open(foreign, RecordOpenPurpose.Live, Cut(), CancellationToken.None);
            if (opened.Status != RecordOpenStatus.Opened)
                throw new InvalidOperationException("Could not seed a foreign activation head frame: "
                    + opened.Status + "/" + opened.Fault);
            RecordCloseAnswer closed = _facts.Control.Close(Cut(), CancellationToken.None);
            if (!closed.CommandsClosed)
                throw new InvalidOperationException("Could not close the seeded foreign course: " + closed.Fault);
        }

        internal RunActivationRequest ActivationRequest(ProcessRef runner, TimeSpan duration, int softMaximum)
        {
            return new RunActivationRequest(InvocationId,
                new ExternalReferences("run-1", "Mi31LiveRecordBoxTest", "attempt-1"), true, duration, true,
                softMaximum, runner, NoPredecessor(), Cut());
        }

        internal AuthoredLine Line(string authoredId, string target)
        {
            return new AuthoredLine(authoredId, 1, "enterText", CommandIntent.EnterText, WaitIntent.NotAWait,
                TimeSpan.FromSeconds(30), target, "protected-value", ImmutableArray.Create("expected"), "group-A",
                "LoginPage", ImmutableArray.Create("field-one"), null, BrowserReadSelection.None);
        }

        //◆ Precondition: Establish a session through the same public line path before EnterText.
        internal AuthoredLine EstablishSessionLine(string authoredId, string startLocation)
        {
            return new AuthoredLine(authoredId, 0, "establishSession", CommandIntent.EstablishSession,
                WaitIntent.NotAWait, TimeSpan.FromSeconds(30), startLocation, null, ImmutableArray<string>.Empty,
                "group-A", "LoginPage", ImmutableArray<string>.Empty, null, BrowserReadSelection.None);
        }

        internal ExecuteRequest ExecuteLine(string requestId, AuthoredLine line)
        { return new ExecuteRequest(Binding, requestId, line); }

        internal EndRequest EndRun(string requestId)
        { return new EndRequest(Binding, requestId, Cut(), false); }

        //◆ Precondition: The System-clock case completed its autonomous Record/handoff proof before this cleanup
        //◆               rendezvous. These public calls do not supply that proof.
        internal void ObserveReleaseForCleanup(AwaitReleaseRequest request)
        {
            if (!ReferenceEquals(Clock, TimeProvider.System))
                throw new InvalidOperationException("release observation requires this case's real clock");
            while (true)
            {
                ReleaseAnswer answer = RunControl.AwaitRelease(request, CancellationToken.None);
                if (answer.Status == ReleaseStatus.Released) { _releaseObserved = true; return; }
                if (answer.Status != ReleaseStatus.Owed
                    || request.Cut.Lapsed(Clock.GetElapsedTime(request.Cut.EntryTimestamp)))
                    throw new InvalidOperationException("cleanup release=" + answer.Status
                        + " [" + string.Join(",", answer.Blockers) + "]");
                Thread.Yield();
            }
        }

        internal DateTimeOffset Moment(int hour)
        { return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1)); }

        //◆ BoundInference:
        //◆   From:       A typed read of the real Commands prefix.
        //◆   Warrants:   The scanned rows are durable. Return them only after reader close; retain the reader if close
        //◆               remains owed.
        //◆   LeavesOpen: Whether the writer received acknowledgement.
        internal ImmutableArray<RecordedCommand> ReadCommandFacts()
        {
            MonotonicCut cut = Cut();
            SourceRead sources = _facts.Read.ReadSources(Root, Binding, cut, CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Commands == null)
                throw new InvalidOperationException("Could not read the Commands prefix: " + sources.Status + "/"
                    + sources.Fault);
            ICommandFactReader reader;
            RecordReadStatus opened = _facts.Read.OpenCommands(Root, sources.Commands, out reader, cut,
                CancellationToken.None);
            if (opened != RecordReadStatus.Read || reader == null)
                throw new InvalidOperationException("Could not open the Commands reader: " + opened);
            _readers.Add(reader);
            var facts = new List<RecordedCommand>();
            bool ended = false;
            for (int page = 0; page < MaximumPages; page++)
            {
                CommandPage read = reader.ReadNext(256, 256 * 1024, cut, CancellationToken.None);
                if (read.Status == RecordReadStatus.End) { ended = true; break; }
                if (read.Status != RecordReadStatus.Read)
                    throw new InvalidOperationException("The Commands read stopped: " + read.Status + "/"
                        + read.Fault);
                for (int at = 0; at < read.Facts.Length; at++) facts.Add(read.Facts[at]);
            }
            ReaderCloseAnswer closed = Close(reader, cut);
            if (closed.Status != ReaderCloseStatus.Retired)
                throw new InvalidOperationException("The Commands reader did not retire: " + closed.Status + "/"
                    + closed.Fault);
            if (!ended) throw new InvalidOperationException("The Commands scan reached its page bound before End.");
            return ImmutableArray.Create(facts.ToArray());
        }

        //◆ BoundInference:
        //◆   From:       Read-only origin probe.
        //◆   Warrants:   Record verifies the selected Commands prefix under a deny-write open. The live writer
        //◆               must release its handle before that open can succeed.
        internal ReleaseRead ObserveReleasedHandoff()
        {
            MonotonicCut cut = Cut();
            SourceRead sources = _facts.Read.ReadSources(Root, Binding, cut, CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Commands == null)
                return new ReleaseRead(ReleaseReadStatus.Unavailable, sources.Fault, null, null);
            return _facts.Read.ReadReleasedHandoff(Binding, sources.Commands, cut, CancellationToken.None);
        }

        //◆ BoundInference:
        //◆   From:       Every byte of every file in this case's Record origin, read with sharing for the live writer.
        //◆   Warrants:   Whether the text occurs there as UTF-16LE, the Record's text framing, or as UTF-8.
        //◆   LeavesOpen: Which fact holds it; a case reads the typed facts for that.
        internal bool RecordBytesContain(string text)
        {
            byte[][] needles = { System.Text.Encoding.Unicode.GetBytes(text), System.Text.Encoding.UTF8.GetBytes(text) };
            foreach (string file in Directory.GetFiles(Path.Combine(_base, "origin"), "*", SearchOption.AllDirectories))
            {
                byte[] bytes;
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    bytes = copy.ToArray();
                }
                foreach (byte[] needle in needles)
                    for (int at = 0; at + needle.Length <= bytes.Length; at++)
                    {
                        int same = 0;
                        while (same < needle.Length && bytes[at + same] == needle[same]) same++;
                        if (same == needle.Length) return true;
                    }
            }
            return false;
        }

        internal static ImmutableArray<RecordedCommand> LifecycleRows(ImmutableArray<RecordedCommand> facts,
            string identity)
        {
            var found = new List<RecordedCommand>();
            for (int at = 0; at < facts.Length; at++)
            {
                RecordedCommand fact = facts[at];
                if (fact.Kind == CommandFactKind.Lifecycle && fact.Lifecycle != null
                    && string.Equals(fact.Lifecycle.Identity, identity))
                    found.Add(fact);
            }
            return ImmutableArray.Create(found.ToArray());
        }

        //◆ Invariant:    The Commands scan stops after 64 pages, even if the cursor has yet to return End.
        private const int MaximumPages = 64;

        private ReaderCloseAnswer Close(ICommandFactReader reader, MonotonicCut cut)
        {
            ReaderCloseAnswer closed = reader.Close(cut, CancellationToken.None);
            if (closed.Status == ReaderCloseStatus.Retired) _readers.Remove(reader);
            return closed;
        }

        //◆ Duty:
        //◆   Actor:      Arrangement.
        //◆   Do:         Run one case body, then dispose its arrangement. A cleanup failure joins the body's failure
        //◆               and never replaces it.
        internal static void Run(LiveExecutionArrangement world, Action<LiveExecutionArrangement> body)
        {
            Exception primary = null;
            try { body(world); }
            catch (Exception failure) { primary = failure; }
            try { world.Dispose(); }
            catch (Exception cleanup)
            {
                if (primary == null) throw;
                throw new AggregateException(primary, cleanup);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◆ Duty:
        //◆   Actor:      Arrangement.
        //◆   Do:         Retire the run and remove its owned directory only after confirmed custody ended. Keep the
        //◆               directory if retirement remains owed.
        public void Dispose()
        {
            if (ReferenceEquals(Clock, TimeProvider.System))
            {
                DisposeRealClock();
                return;
            }
            var failures = new List<Exception>();
            MonotonicCut readerCut = Cut();
            //◆ Invariant:    Close every retained reader first and observe each answer.
            foreach (ICommandFactReader reader in _readers.ToArray())
            {
                try
                {
                    ReaderCloseAnswer closed = reader.Close(readerCut, CancellationToken.None);
                    if (closed.Status != ReaderCloseStatus.Retired)
                        throw new InvalidOperationException("abandoned reader close " + closed.Status + "/" + closed.Fault);
                    _readers.Remove(reader);
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            bool retired = false;
            try
            {
                RunRetireAnswer answer = RunControl.Retire(new RunRetireRequest(Cut()), CancellationToken.None);
                //◆ Invariant:    Retirement never ends a live execution. Drive public End before retrying retirement on
                //◆               an unreleased run.
                string ending = "";
                if (answer.Status == RunRetireStatus.Owed)
                {
                    EndAnswer ended = RunControl.End(EndRun("arrangement-end-" + Token()), CancellationToken.None);
                    ending = " after end " + ended.Status + " [" + string.Join(", ", ended.Blockers) + "]";
                    answer = RunControl.Retire(new RunRetireRequest(Cut()), CancellationToken.None);
                }
                retired = answer.Status == RunRetireStatus.Retired;
                if (!retired) failures.Add(new InvalidOperationException("run retire status " + answer.Status + ending));
            }
            catch (Exception failure) { failures.Add(failure); }

            if (retired && _readers.Count == 0 && !RetainRecordsForDiagnosis)
            {
                try { Directory.Delete(_base, true); }
                catch (IOException failure) { failures.Add(failure); }
                catch (UnauthorizedAccessException failure) { failures.Add(failure); }
            }
            if (failures.Count > 0)
                throw new AggregateException("Live execution cleanup was not confirmed; retained " + _base, failures);
        }

        private void DisposeRealClock()
        {
            var failures = new List<Exception>();
            MonotonicCut readerCut = Cut();
            foreach (ICommandFactReader reader in _readers.ToArray())
            {
                try
                {
                    ReaderCloseAnswer closed = reader.Close(readerCut, CancellationToken.None);
                    if (closed.Status != ReaderCloseStatus.Retired)
                        throw new InvalidOperationException("abandoned reader close " + closed.Status + "/" + closed.Fault);
                    _readers.Remove(reader);
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            bool retired = false;
            var request = new RunRetireRequest(Cut());
            try
            {
                while (true)
                {
                    RunRetireAnswer answer = RunControl.Retire(request, CancellationToken.None);
                    if (answer.Status == RunRetireStatus.Retired) { retired = true; break; }
                    if (!_releaseObserved || answer.Status != RunRetireStatus.Owed
                        || request.Cut.Lapsed(Clock.GetElapsedTime(request.Cut.EntryTimestamp)))
                        throw new InvalidOperationException("run retire=" + answer.Status
                            + "; releaseObserved=" + _releaseObserved);
                    Thread.Yield();
                }
            }
            catch (Exception failure) { failures.Add(failure); }
            if (retired && _readers.Count == 0 && !RetainRecordsForDiagnosis)
            {
                try { Directory.Delete(_base, true); }
                catch (IOException failure) { failures.Add(failure); }
                catch (UnauthorizedAccessException failure) { failures.Add(failure); }
            }
            if (failures.Count > 0)
                throw new AggregateException("real-clock Live cleanup was not confirmed; retained " + _base, failures);
        }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
