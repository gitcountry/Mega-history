//◆ Owns one real isolated Record course and the actual LiveExecutionBox it is composed into for one case.
//◆ Best-known arts: per-case resource isolation; owner-driven cleanup; public-factory-only composition.
//◇ Minimal sufficiency: one owned directory plus plain builders replace a shared fixture or byte donor.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Controls_LiveExecution
{
    //◆ Each instance owns a private base directory beneath the task's own process temporary root and a fresh
    //◆  execution identity, so concurrent cases never share a directory, a file or an execution.
    internal sealed class LiveExecutionArrangement : IDisposable
    {
        private readonly string _base;
        private readonly ExecutionFactsOffer _facts;
        private readonly List<ICommandFactReader> _readers = new List<ICommandFactReader>();

        //◆ Binding is the exact canonical ExecutionIdentity.BindInvocation(Root, invocationId) result: the real
        //◆  Lifecycle derives the same value from invocationId alone, so a case's own request/answer bindings
        //◆  must match it, never an arrangement-fabricated identity.
        //◆ clock is this case's one clock domain: the box, the record course, every cut this arrangement stamps
        //◆  and the host reading all take it. A case that needs no delivery control omits it and gets the system
        //◆  clock; a case that must own timer delivery passes the neutral facility clock.
        internal LiveExecutionArrangement(string caseName, string invocationId, TimeProvider clock = null)
        {
            Clock = clock ?? TimeProvider.System;
            _base = Path.Combine(Path.GetTempPath(), "mi31-live-box", caseName + "-" + Token());
            string rootPath = Path.Combine(_base, "origin");
            Directory.CreateDirectory(rootPath);
            Root = new StorageRoot(rootPath);
            InvocationId = invocationId;
            Binding = ExecutionIdentity.BindInvocation(Root, invocationId);

            _facts = ExecutionFactsBox.Create(Clock, MaximumRowBytes);

            //◆ One commands port for this whole case: the real one, behind a pass-through that a case can arm to
            //◆  lose exactly one durable acknowledgement. Disarmed it changes nothing.
            Commands = new LostAckRecordCommands(_facts.Commands);
            Policy = new PolicyResolutionReadSubstitute();
            //◆ A plain local name for this arrangement's one clock; no oracle needs per-execution distinctness.
            Observation = new HostObservationSubstitute(Clock, "test-clock");
            Processes = new OwnedProcessControlSubstitute();
            ProcessRead = new OwnedProcessReadSubstitute();
            Sessions = new BrowserSessionsSubstitute(Commands, Binding);
            Effects = new BrowserEffectsSubstitute(Commands, Binding);
            Capture = new CaptureControlSubstitute();
            Handoff = new LiveHandoffSubstitute();
            Kick = new WorkKickSubstitute();
            ScriptStop = new ScriptStopSubstitute();

            //◆ The Evidence append port is the real one from this same owned record course, not a substitute:
            //◆ session diagnostics must land in that course's own Evidence slot, and only the real course can
            //◆ show they did so without touching the Commands stream beside it.
            RunControl = LiveExecutionBox.Create(Root, Clock, _facts.Control, Commands, _facts.Capture,
                _facts.Read, _facts.Outcome, Policy, Sessions, Effects, Capture, Handoff, Kick, Processes,
                ProcessRead, Observation);
        }

        internal StorageRoot Root { get; }
        //◆ Set by a case that wants its own raw records left on disk when it fails. It suppresses ONLY the
        //◆ directory removal: the readers are still closed and the run is still retired and joined below, so
        //◆ no owner is left holding native custody because a case failed.
        internal bool RetainRecordsForDiagnosis { get; set; }
        //◆ Where those retained records are, for a failure report to name.
        internal string RecordsPath { get { return _base; } }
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

        //◆ A live operation cut with ample room; no case here needs a lapsed one.
        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2)); }

        internal ProcessRef Runner(int pid)
        {
            return new ProcessRef(pid, Moment(1),
                new OwnedScope("scope-" + Binding.ExecutionId, OwnedScopeKind.Execution));
        }

        internal RunnerPredecessor NoPredecessor()
        { return new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null); }

        //◆ Genuinely write and close a real head frame naming a different activation under this arrangement's own
        //◆  canonical ExecutionId, so the real Lifecycle's own fresh Open for InvocationId authentically disagrees
        //◆  with it (RecordFault.ForeignBinding), never a scripted refusal.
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

        //◆ EnterText needs an actually established session first (AuthoredLineExecution refuses it locally with
        //◆  none); this authors that prerequisite EstablishSession line over the exact same public path.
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

        internal DateTimeOffset Moment(int hour)
        { return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1)); }

        //◆ Read this execution's actual durable Commands facts through the public typed reader, and observe that
        //◆  reader's own close answer. A reader this call opened is retained until it is closed, so cleanup
        //◆  closes and observes one a failing case abandoned.
        //◇ Reading says what is durable; it is never evidence that the writer was acknowledged.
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
            for (int page = 0; page < MaximumPages; page++)
            {
                CommandPage read = reader.ReadNext(256, 256 * 1024, cut, CancellationToken.None);
                if (read.Status == RecordReadStatus.End) break;
                if (read.Status != RecordReadStatus.Read)
                    throw new InvalidOperationException("The Commands read stopped: " + read.Status + "/"
                        + read.Fault);
                for (int at = 0; at < read.Facts.Length; at++) facts.Add(read.Facts[at]);
            }
            ReaderCloseAnswer closed = Close(reader, cut);
            if (closed.Status != ReaderCloseStatus.Retired)
                throw new InvalidOperationException("The Commands reader did not retire: " + closed.Status + "/"
                    + closed.Fault);
            return ImmutableArray.Create(facts.ToArray());
        }

        //◆ A read-only origin probe: the current Commands prefix, then the deny-write open that only
        //◆  succeeds once the live writer has actually released its own handle.
        internal ReleaseRead ObserveReleasedHandoff()
        {
            MonotonicCut cut = Cut();
            SourceRead sources = _facts.Read.ReadSources(Root, Binding, cut, CancellationToken.None);
            if (sources.Status != RecordReadStatus.Read || sources.Commands == null)
                return new ReleaseRead(ReleaseReadStatus.Unavailable, sources.Fault, null, null);
            return _facts.Read.ReadReleasedHandoff(Binding, sources.Commands, cut, CancellationToken.None);
        }

        //◆ The durable rows of one exact lifecycle fact identity, as the record actually holds them.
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

        //◆ Ample for the few rows one of these cases writes; a read that needs more pages than this is a defect
        //◆  to report, not a loop to widen silently.
        private const int MaximumPages = 64;

        private ReaderCloseAnswer Close(ICommandFactReader reader, MonotonicCut cut)
        {
            ReaderCloseAnswer closed = reader.Close(cut, CancellationToken.None);
            if (closed.Status == ReaderCloseStatus.Retired) _readers.Remove(reader);
            return closed;
        }

        //◆ Retire the run, which drives the real Record course's own close as part of its retirement, observe
        //◆  the actual answer, and remove the owned directory only once it reports confirmed custody ended. An
        //◆  owed or unconfirmed retirement leaves the directory in place: this never deletes unconfirmed live
        //◆  custody.
        public void Dispose()
        {
            var failures = new List<string>();
            MonotonicCut readerCut = Cut();
            //◆ A reader a failing case abandoned is closed first and its actual answer observed: the record
            //◆  course cannot be reported closed while this arrangement still holds a reader over it.
            foreach (ICommandFactReader reader in _readers.ToArray())
            {
                ReaderCloseAnswer closed = reader.Close(readerCut, CancellationToken.None);
                if (closed.Status != ReaderCloseStatus.Retired)
                    failures.Add("abandoned reader close " + closed.Status + "/" + closed.Fault);
                else _readers.Remove(reader);
            }
            bool retired = false;
            try
            {
                RunRetireAnswer answer = RunControl.Retire(new RunRetireRequest(Cut()), CancellationToken.None);
                //◆ Retirement joins owners and never ends a live execution: while an acknowledged activation has
                //◆  not released it answers Owed and touches nothing. A case that left its execution live has it
                //◆  ended here through the public End, and only the attempt after that may join the owners.
                string ending = "";
                if (answer.Status == RunRetireStatus.Owed)
                {
                    EndAnswer ended = RunControl.End(EndRun("arrangement-end-" + Token()), CancellationToken.None);
                    ending = " after end " + ended.Status + " [" + string.Join(", ", ended.Blockers) + "]";
                    answer = RunControl.Retire(new RunRetireRequest(Cut()), CancellationToken.None);
                }
                retired = answer.Status == RunRetireStatus.Retired;
                if (!retired) failures.Add("run retire status " + answer.Status + ending);
            }
            catch (NotImplementedException) { failures.Add("run retire owed"); }

            //◆ A case that asked to keep its records keeps them: the owners above are already closed and
            //◆ joined, so this withholds evidence from deletion without withholding cleanup.
            if (retired && _readers.Count == 0 && !RetainRecordsForDiagnosis)
            {
                try { Directory.Delete(_base, true); }
                catch (IOException failure) { failures.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { failures.Add("owned root removal failed: " + failure.Message); }
            }
            if (failures.Count > 0)
                throw new InvalidOperationException("Live execution cleanup was not confirmed: "
                    + string.Join("; ", failures));
        }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
