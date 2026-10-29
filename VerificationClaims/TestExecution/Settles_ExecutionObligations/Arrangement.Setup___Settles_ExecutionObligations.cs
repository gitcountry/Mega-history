// ◆ Composes this box through its public factory over the consumer-local neighbour substitutes, one controlled clock
//   and an owned dispatch-exclusion directory, and removes that directory afterwards.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    // [Constraint] every port the box receives is a substitute over one ObligationsWorld; the ports the box must never
    //   reach are absent (null): the record's activation, command history and effect authorization, the authority's
    //   write tail. Each Compose builds a new box instance over the same world, clock and exclusion directory, as two
    //   processes on one data root are. Every worker started here runs on its own thread under this setup's token;
    //   Dispose cancels it and joins them (bounded) before removing the directory, so a failed case leaves no worker
    //   parked on the controlled clock, and reports any cleanup it could not complete.
    internal sealed class SettlesExecutionObligationsSetup : IDisposable
    {
        internal static readonly TimeSpan LaunchBudget = TimeSpan.FromSeconds(5);

        // [Constraint] explicit small TEST profile for this finite corpus, not a deployment default. One full row
        //   per history/inventory page exercises continuation; two active bindings cover this box's scenarios.
        internal static ExecutionObligationsOptions Options(string directory, TimeProvider clock)
        {
            return new ExecutionObligationsOptions(new WorkerLaunchTerms(LaunchBudget), directory, clock,
                new ExecutionReadPageBudget(1, 64 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64),
                new SourceReadPageBudget(1, 64 * 1024), new SourceReadWorkBudget(1024 * 1024),
                new PublicationReadWorkBudget(1024 * 1024), 2, 2);
        }

        internal SettlesExecutionObligationsSetup()
        {
            Clock = new PendingTimerClock();
            World = new ObligationsWorld(Clock);
            Record = new WorldRecord(World);
            Writer = new WorldWriter(World);
            Inventory = new WorldInventory(World);
            Publication = new WorldPublication(World);
            Video = new WorldVideo(World);
            Frames = new WorldFrames(World);
            Processes = new WorldOwnedProcesses(World);
            Observation = new WorldHostObservation(World);
            DispatchDirectory = Path.Combine(Path.GetTempPath(), "so-box-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(DispatchDirectory);
        }

        internal PendingTimerClock Clock { get; }
        internal ObligationsWorld World { get; }
        internal WorldRecord Record { get; }
        internal WorldWriter Writer { get; }
        internal WorldInventory Inventory { get; }
        internal WorldPublication Publication { get; }
        internal WorldVideo Video { get; }
        internal WorldFrames Frames { get; }
        internal WorldOwnedProcesses Processes { get; }
        internal WorldHostObservation Observation { get; }
        internal string DispatchDirectory { get; }

        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly List<Task<DispatchSummary>> _workers = new List<Task<DispatchSummary>>();

        internal Task<DispatchSummary> StartWorker(ExecutionObligationsOffer box, RunDispatchRequest request)
        {
            CancellationToken token = _stop.Token;
            Task<DispatchSummary> worker = Task.Factory.StartNew(() => box.Dispatch.RunDispatch(request, token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            _workers.Add(worker);
            return worker;
        }

        internal ExecutionObligationsOffer Compose()
        {
            ExecutionObligationsOptions options = Options(DispatchDirectory, Clock);
            var record = new ExecutionRecordOffer(null, Record, null, null, Record, Record);
            var writer = new SingleExecutionWriterOffer(Writer, Writer, null);
            var evidence = new EvidenceInventoryOffer(Inventory, Inventory, Inventory, Inventory);
            var publication = new SealedReviewBundlesOffer(Publication, Publication);
            return ExecutionObligationsBox.Create(options, record, writer, evidence, Video, publication, Frames, Processes, Processes, Observation);
        }

        // [Constraint] cancels and joins every started worker (bounded, 10 s), releases held launches and removes the
        //   directory, then reports incomplete cleanup (a worker still running, or the directory left) by throwing;
        //   the owning test class disposes this through xUnit, which reports that alongside any primary failure.
        public void Dispose()
        {
            _stop.Cancel();
            bool joined;
            try { joined = Task.WaitAll(_workers.ToArray(), TimeSpan.FromSeconds(10)); }
            catch (AggregateException) { joined = _workers.TrueForAll(w => w.IsCompleted); }
            Processes.Dispose();
            for (int attempt = 0; attempt < 40 && Directory.Exists(DispatchDirectory); attempt++)
            {
                try { Directory.Delete(DispatchDirectory, true); }
                catch (IOException) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) { Thread.Sleep(50); }
            }
            if (joined) _stop.Dispose();
            int running = _workers.FindAll(w => !w.IsCompleted).Count;
            bool left = Directory.Exists(DispatchDirectory);
            int readHolds = Record.ReadHolds + Inventory.ReadHolds;
            if (running > 0 || left || readHolds > 0) throw new InvalidOperationException("box setup cleanup incomplete: " + running + " dispatch worker(s) still running after the bounded join"
                + (left ? ", exclusion directory not removed" : "") + (readHolds > 0 ? ", " + readHolds + " read cursor(s) not released" : ""));
        }
    }
}
