//◆ Own paced shutdown observations and the join of the process root's actual activities.
//◆ Best-known arts: structured resource lifetime; supplied time.
//◇ Minimal sufficiency: a fixed concrete owner list has no per-resource wrapper, registry or background watcher.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class ProcessExit : IProcessExit
    {
        //◆ Fixed retirement-poll pace; not a configured setting, only this Lifetime's own anti-spin choice.
        private const int PaceMilliseconds = 20;

        private readonly IScriptServer _server;
        private readonly IRunControl _run;
        private readonly IRecordControl _record;
        private readonly IBrowserRetirement _browser;
        private readonly IVideoRetirement _video;
        private readonly IQualificationRetirement _qualification;
        private readonly IKickRetirement _kick;
        //◆ Not a registry, one named field: the dispatcher's own Run/Waiter exclusion handles, given back only
        //◆  through this call. A root that reaches the dispatcher but never this leaves that place held for
        //◆  its whole process lifetime, queuing or Coalescing every other worker behind it.
        private readonly IWorkDispatchRetirement _dispatchRetirement;
        private readonly IRecovery _recovery;
        private readonly IOwnedProcessesRetirement _processes;
        //◆ Three direct parameters, not ImmutableArray<IReviewRetirement>: MEGA016's received-capability check is
        //◆  type-level and does not unwrap a generic collection's element type, so a wrapped array parameter
        //◆  never covers its element interface (verified by a guard-rejected build).
        private readonly IReviewRetirement _reviewRetirement;
        private readonly IReviewRetirement _locateRetirement;
        private readonly IReviewRetirement _waitRetirement;
        private readonly IReviewOutput _output;
        private readonly IOperatorOutputFile _outputFile;
        private readonly IStartupPaths _paths;
        private readonly TimeProvider _time;
        private readonly TimeSpan _observationBudget;

        public ProcessExit(IScriptServer server, IRunControl run, IRecordControl record,
            IBrowserRetirement browser, IVideoRetirement video, IQualificationRetirement qualification,
            IKickRetirement kick, IWorkDispatchRetirement dispatchRetirement, IRecovery recovery,
            IOwnedProcessesRetirement processes,
            IReviewRetirement reviewRetirement, IReviewRetirement locateRetirement, IReviewRetirement waitRetirement,
            IReviewOutput output, IOperatorOutputFile outputFile,
            IStartupPaths paths, TimeProvider time, TimeSpan observationBudget)
        {
            if (time == null) throw new ArgumentNullException("time");
            _server = server;
            _run = run;
            _record = record;
            _browser = browser;
            _video = video;
            _qualification = qualification;
            _kick = kick;
            _dispatchRetirement = dispatchRetirement;
            _recovery = recovery;
            _processes = processes;
            _reviewRetirement = reviewRetirement;
            _locateRetirement = locateRetirement;
            _waitRetirement = waitRetirement;
            _output = output;
            _outputFile = outputFile;
            _paths = paths;
            _time = time;
            _observationBudget = observationBudget;
        }

        //◆ Only the owners this root actually constructed (non-null) are polled; a missing owner needs no
        //◆  retirement. Each pass gives every still-owed owner one fresh bounded attempt of the same configured
        //◆  budget, paced by a fixed sleep, and never returns while any remains Owed.
        //◆ Each owner's attempt is stamped immediately before its own call, as its own distinct operation with
        //◆  its own configured bound -- never an extension of another owner's spent cut. So a qualifier, record
        //◆  course or process ledger that consumes its whole budget and still answers Owed cannot steal budget
        //◆  from a later owner, which closes on its own pass however stuck an earlier one is.
        //◆ Order: while a constructed server is still Owed, ONLY the server is observed. Its siblings are the
        //◆  ones the execution it is serving still uses, so retiring them first would tear down a live
        //◆  execution. A served server answers Owed without closing anything and retires its own Run and
        //◆  connection itself once its admission is actually closed (RuntimeChannelServer.Retire), so sibling
        //◆  cleanup is correct only after the server itself reports Retired. An unused or refused admission
        //◆  closes atomically on the first attempt, so a startup refusal still joins its setup resources in
        //◆  that same pass rather than waiting for a peer that will never arrive.
        public void AwaitRetired() => AwaitRetirement(false);

        public bool AwaitWorkerRetirementFailure() => AwaitRetirement(true);

        private bool AwaitRetirement(bool worker)
        {
            bool failed = false;
            bool serverDone = _server == null;
            bool runDone = _run == null;
            bool recordDone = _record == null;
            bool browserDone = _browser == null;
            bool videoDone = _video == null;
            bool qualificationDone = _qualification == null;
            bool kickDone = _kick == null;
            bool dispatchDone = _dispatchRetirement == null;
            bool recoveryDone = _recovery == null;
            bool processesDone = _processes == null;
            bool reviewRetirementDone = _reviewRetirement == null;
            bool locateRetirementDone = _locateRetirement == null;
            bool waitRetirementDone = _waitRetirement == null;
            bool outputDone = _output == null;
            bool outputFileDone = _outputFile == null;
            bool pathsDone = _paths == null;

            while (true)
            {
                CancellationToken none = CancellationToken.None;
                bool allDone = true;

                if (!serverDone)
                {
                    if (_server.Retire(new ServeRetireRequest(_observationBudget), none) == ServeRetireAnswer.Retired)
                        serverDone = true;
                    else
                    {
                        _time.Delay(TimeSpan.FromMilliseconds(PaceMilliseconds), none).Wait();
                        continue;
                    }
                }
                if (!runDone)
                {
                    if (_run.Retire(new RunRetireRequest(Attempt()), none).Status == RunRetireStatus.Retired) runDone = true;
                    else allDone = false;
                }
                if (!recordDone && (!worker || recoveryDone))
                {
                    RecordCloseAnswer closed = _record.Close(Attempt(), none);
                    if (closed.CommandsClosed && closed.EvidenceClosed) recordDone = true;
                    else allDone = false;
                }
                if (!browserDone)
                {
                    if (_browser.Retire(Attempt(), none).Status == BrowserRetireStatus.Retired) browserDone = true;
                    else allDone = false;
                }
                if (!videoDone)
                {
                    VideoRetirementStatus status = _video.Retire(Attempt(), none).Status;
                    if (status == VideoRetirementStatus.Retired) videoDone = true;
                    else if (worker && status == VideoRetirementStatus.Failed)
                    {
                        failed = true;
                        videoDone = true;
                    }
                    else allDone = false;
                }
                if (!qualificationDone)
                {
                    QualificationRetirement status = _qualification.Retire(Attempt(), none);
                    if (status == QualificationRetirement.Retired) qualificationDone = true;
                    else if (worker && status == QualificationRetirement.Failed)
                    {
                        failed = true;
                        qualificationDone = true;
                    }
                    else allDone = false;
                }
                if (!kickDone)
                {
                    if (_kick.Retire(Attempt(), none).Status == KickRetireStatus.Retired) kickDone = true;
                    else allDone = false;
                }
                //◆ Before Recovery, because the dispatcher is the caller that drives it: giving its exclusion
                //◆  back first means no pass can be taken while the courses Recovery still holds are closing.
                //◆  Owed here is unfinished native custody and keeps this loop asking, never a handed-back place.
                if (!dispatchDone)
                {
                    if (_dispatchRetirement.Retire(Attempt(), none).Status == ReaderCloseStatus.Retired) dispatchDone = true;
                    else allDone = false;
                }
                if (!recoveryDone)
                {
                    ReconcileAnswer retirement = _recovery.Retire(Attempt(), none);
                    if (retirement.Status == ReconcileStatus.Settled && !retirement.NativeCustodyOwed) recoveryDone = true;
                    else if (worker && retirement.Status == ReconcileStatus.Unavailable && !retirement.NativeCustodyOwed
                        && retirement.Pending.Length == 1 && retirement.Pending[0] == ReconcilePending.CleanupOwed)
                    {
                        failed = true;
                        recoveryDone = true;
                    }
                    else allDone = false;
                }
                if (!processesDone)
                {
                    if (_processes.Retire(Attempt(), none) == AcquisitionRetirementStatus.Retired) processesDone = true;
                    else allDone = false;
                }
                if (!reviewRetirementDone)
                {
                    if (_reviewRetirement.Retire(Attempt(), none).Status == ReaderCloseStatus.Retired) reviewRetirementDone = true;
                    else allDone = false;
                }
                if (!locateRetirementDone)
                {
                    if (_locateRetirement.Retire(Attempt(), none).Status == ReaderCloseStatus.Retired) locateRetirementDone = true;
                    else allDone = false;
                }
                if (!waitRetirementDone)
                {
                    if (_waitRetirement.Retire(Attempt(), none).Status == ReaderCloseStatus.Retired) waitRetirementDone = true;
                    else allDone = false;
                }
                if (!outputDone)
                {
                    if (_output.Retire(Attempt(), none) == OutputRetirement.Retired) outputDone = true;
                    else allDone = false;
                }
                if (!outputFileDone)
                {
                    if (_outputFile.Retire(Attempt(), none) == OutputRetirement.Retired) outputFileDone = true;
                    else allDone = false;
                }
                if (!pathsDone)
                {
                    if (_paths.Retire(Attempt(), none) == OutputRetirement.Retired) pathsDone = true;
                    else allDone = false;
                }

                if (allDone && recordDone) return failed;
                _time.Delay(TimeSpan.FromMilliseconds(PaceMilliseconds), none).Wait();
            }
        }

        //◆ One owner's own attempt: the configured retirement budget, stamped where that operation actually
        //◆ begins. It is read once per call site per pass, so no owner inherits time another owner spent, and
        //◆ no owner's own cut is recomputed or extended while its attempt is still acting.
        private MonotonicCut Attempt()
        {
            return new MonotonicCut(_time.GetTimestamp(), _observationBudget);
        }
    }
}
