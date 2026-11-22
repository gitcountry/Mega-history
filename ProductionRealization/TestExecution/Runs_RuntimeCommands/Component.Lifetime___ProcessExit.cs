//◆ Scope: Paces shutdown observations and joins the process root's actual activities.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class ProcessExit : IProcessExit
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Fixed retirement polling pace.
        //◇   Because:    It prevents spinning between observations and is separate from each configured attempt budget.
        private const int PaceMilliseconds = 20;

        private readonly object _pace = new object();
        private readonly IScriptServer _server;
        private readonly IRunControl _run;
        private readonly IRecordControl _record;
        private readonly IBrowserRetirement _browser;
        private readonly IVideoRetirement _video;
        private readonly IQualificationRetirement _qualification;
        private readonly IKickRetirement _kick;
        //◆ Scope:        Observes retirement of the dispatcher's own Run and Waiter exclusion handles. Those places
        //◆               stay held until the dispatcher gives them back.
        private readonly IWorkDispatchRetirement _dispatchRetirement;
        private readonly IRecovery _recovery;
        private readonly IOwnedProcessesRetirement _processes;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Direct review retirement parameters.
        //◇   Because:    MEGA016 checks received capability types without unwrapping generic collections.
        private readonly IReviewRetirement _reviewRetirement;
        private readonly IReviewRetirement _locateRetirement;
        private readonly IReviewRetirement _waitRetirement;
        private readonly IReviewRetirement _catalogueRetirement;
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
            IStartupPaths paths, TimeProvider time, TimeSpan observationBudget, IReviewRetirement catalogueRetirement = null)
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
            _catalogueRetirement = catalogueRetirement;
            _output = output;
            _outputFile = outputFile;
            _paths = paths;
            _time = time;
            _observationBudget = observationBudget;
        }

        //◆ Duty:
        //◆   Actor:      Process exit.
        //◆   Do:         Poll each constructed owner until joined. While the server owes retirement, observe only the
        //◆               server so the execution retains its siblings. After its admission closes the server joins its
        //◆               connection and run control.
        //◆ Invariant:    Retirement answers depend on observed joins, including when startup refused or no peer was
        //◆               admitted.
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
            bool catalogueRetirementDone = _catalogueRetirement == null;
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
                        Paced();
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
                //◆ Duty:
                //◆   Actor:      Process exit.
                //◆   Do:         Attempt dispatcher retirement before Recovery to close its pass route. Keep polling
                //◆               when the dispatcher still owes native custody.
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
                if (!catalogueRetirementDone)
                {
                    if (_catalogueRetirement.Retire(Attempt(), none).Status == ReaderCloseStatus.Retired) catalogueRetirementDone = true;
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
                Paced();
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pace on this thread's own kernel timeout rather than the clock's delay task.
        //◇   Because:    That task completes from a timer callback on a pool thread, which a lowered thread can keep
        //◇               from running.
        private void Paced()
        {
            lock (_pace) Monitor.Wait(_pace, PaceMilliseconds);
        }

        //◆ Invariant:    Each attempt starts immediately before its owner's call with the full configured retirement
        //◆               budget. A prior owner's elapsed time cannot spend it, and no acting attempt is restamped.
        private MonotonicCut Attempt()
        {
            return new MonotonicCut(_time.GetTimestamp(), _observationBudget);
        }
    }
}
