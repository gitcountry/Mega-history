// ◆ Keeps a process root alive through its ordered physical retirement, including operator-output tails.
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Owners retire one at a time in order Server, Browser, Kick, Processes, Video, Qualification,
    //   Output; an owner this root does not hold (null) is skipped, and a later owner is never asked before an earlier
    //   one answered Retired. Every attempt runs on the calling thread; between attempts the only held resource is
    //   one Delay on the supplied clock, waited to completion, so nothing of this activity outlives AwaitRetired.
    //   Reports are nonsecret standings: the first Owed or failed attempt of an owner, every 60th after it, and the
    //   Browser's and Kick's last finished attempts. A report sink that throws is ignored; it never ends retirement
    //   early.
    internal sealed class ProcessExit : IProcessExit
    {
        // [Constraint] Private mechanical retry pace, not a PRODUCT setting or a native-completion deadline.
        private static readonly TimeSpan RetryPace = TimeSpan.FromMilliseconds(1000);
        private const int ReportEvery = 60;
        private readonly ProcessExitKind _kind;
        private readonly IScriptServer _server;
        private readonly IBrowserRetirement _browser;
        private readonly IKickRetirement _kick;
        private readonly IOwnedProcessesRetirement _processes;
        private readonly IVideoRetirement _video;
        private readonly IQualificationRetirement _qualification;
        private readonly IOperatorOutputFile _output;
        private readonly TimeProvider _time;
        private readonly TimeSpan _attemptBudget;
        private readonly Action<string> _report;

        internal ProcessExit(ProcessExitKind kind, IScriptServer server, IBrowserRetirement browser, IKickRetirement kick,
            IOwnedProcessesRetirement processes, IVideoRetirement video, IQualificationRetirement qualification,
            IOperatorOutputFile output, TimeProvider time, TimeSpan attemptBudget, Action<string> report)
        {
            _kind = kind;
            _server = server;
            _browser = browser;
            _kick = kick;
            _processes = processes;
            _video = video;
            _qualification = qualification;
            _output = output;
            _time = time;
            _attemptBudget = attemptBudget;
            _report = report;
        }

        public void AwaitRetired()
        {
            for (int owner = 0; owner < 7; owner++)
            {
                if (!Held(owner)) continue;
                int failed = 0;
                while (true)
                {
                    string standing;
                    try { standing = Attempt(owner); }
                    catch (Exception) { standing = "attempt threw"; }
                    if (standing == null) break;
                    if (failed % ReportEvery == 0) Report(Name(owner) + " retirement owed (" + standing + "), attempt " + (failed + 1).ToString(CultureInfo.InvariantCulture) + "; the process stays alive");
                    failed++;
                    _time.Delay(RetryPace).Wait();
                }
            }
        }

        private bool Held(int owner)
        {
            switch (owner)
            {
                case 0: return _server != null;
                case 1: return _browser != null;
                case 2: return _kick != null;
                case 3: return _processes != null;
                case 4: return _video != null;
                case 5: return _qualification != null;
                default: return _output != null;
            }
        }

        // [Constraint] One owner invocation, its own attempt: null when it answered Retired, otherwise its standing.
        //   Server receives the configured duration unchanged and stamps its own cut; every other owner receives one
        //   cut stamped here, never a remainder of an earlier attempt.
        private string Attempt(int owner)
        {
            if (owner == 0) return _server.Retire(new ServeRetireRequest(_attemptBudget), CancellationToken.None) == ServeRetireAnswer.Retired ? null : "Owed";
            var cut = new MonotonicCut(_time.GetTimestamp(), _attemptBudget);
            switch (owner)
            {
                case 1:
                    BrowserRetireAnswer browser = _browser.Retire(cut, CancellationToken.None);
                    if (browser == null) return "no answer";
                    if (browser.Status != BrowserRetireStatus.Retired) return browser.Status + BrowserDetail(browser);
                    if (browser.Profiles.IsDefault) return "profile facts unavailable" + BrowserDetail(browser);
                    foreach (BrowserProfileCleanup profile in browser.Profiles)
                    {
                        if (profile == null || profile.Status == BrowserProfileCleanupStatus.Pending) return "profile attempt unfinished" + BrowserDetail(browser);
                        if (profile.Status == BrowserProfileCleanupStatus.Retained)
                            Report("browser profile retained: " + profile.LeafId + ", reason " + profile.Reason);
                    }
                    Report("browser retired" + BrowserDetail(browser));
                    return null;
                case 2:
                    KickRetireAnswer kick = _kick.Retire(cut, CancellationToken.None);
                    if (kick == null) return "no answer";
                    if (kick.Status != KickRetireStatus.Retired) return "" + kick.Status;
                    Report("kick retired: finished attempts " + kick.Finished.ToString(CultureInfo.InvariantCulture) + Last(kick.Last));
                    return null;
                case 3:
                    AcquisitionRetirementStatus processes = _processes.Retire(cut, CancellationToken.None);
                    return processes == AcquisitionRetirementStatus.Retired ? null : "" + processes;
                case 4:
                    VideoRetirement video = _video.Retire(cut, CancellationToken.None);
                    if (video == null) return "no answer";
                    if (video.Status == VideoRetirementStatus.Retired) return null;
                    return video.Acting == null ? "" + video.Status : video.Status + ", acting job " + video.Acting.ExecutionId + "/" + video.Acting.JobId;
                case 5:
                    QualificationRetirement qualification = _qualification.Retire(cut, CancellationToken.None);
                    return qualification == QualificationRetirement.Retired ? null : "" + qualification;
                default:
                    OperatorOutputRetire output = _output.Retire(cut, CancellationToken.None);
                    return output == OperatorOutputRetire.Retired ? null : "" + output;
            }
        }

        private static string Last(IndependentLaunchResult last)
        {
            if (last == null) return "; no attempt finished";
            return "; last attempt disposition " + last.Disposition + ", creation " + last.Creation;
        }

        private static string BrowserDetail(BrowserRetireAnswer answer)
        {
            string current = answer.CurrentPrerequisite == null ? "unknown (no complete current pass)" : FactValueText.BrowserPrerequisite(answer.CurrentPrerequisite.FirstUnmet);
            string detail = "; current prerequisite " + current;
            BrowserRetirementFaultObservation fault = answer.LastFault;
            return fault == null ? detail + "; no fault recorded" : detail + "; last recorded fault " + fault.Category +
                " at " + fault.Step + "; catch observation " + (fault.Observed == null ? "unavailable" : "available");
        }

        private string Name(int owner)
        {
            switch (owner)
            {
                case 0: return _kind + " server";
                case 1: return _kind + " browser";
                case 2: return _kind + " kick";
                case 3: return _kind + " owned-process acquisitions";
                case 4: return _kind + " video";
                case 5: return _kind + " qualification";
                default: return _kind + " operator output";
            }
        }

        private void Report(string text)
        {
            try { _report(text); }
            catch (Exception) { }
        }
    }
}
