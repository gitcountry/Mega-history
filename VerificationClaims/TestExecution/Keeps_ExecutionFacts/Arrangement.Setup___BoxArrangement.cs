//◆ Owns one isolated Box-level storage root, every course this case opened and their confirmed cleanup.
//◆ Best-known arts: per-case resource isolation; owner-driven cleanup; product-aware value arrangement.
//◇ Minimal sufficiency: one owned base directory plus plain public-API value builders; no borrowed Unit fixture.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    //◆ Each instance owns a private base directory beneath the process temporary root and one real execution
    //◆  identity bound through ExecutionIdentity.BindInvocation, so concurrent cases never share a base directory,
    //◆  a file or an execution. Every course this case opens through the public ExecutionFactsBox.Create is
    //◆  retained so Dispose can close it and observe that actual answer, even when the case failed first.
    internal sealed class BoxArrangement : IDisposable
    {
        //◆ Holds the supplied path with the production writer's own access and share mode, publishes its acquisition
        //◆  atomically (temporary name, then rename) and waits bounded for release. Distinct nonzero exits for an
        //◆  absent path, a denied open and never-released keep a failed acquire from standing in for a held writer.
        private const string HolderScript =
            "param($path, $control, $bound)\r\n" +
            "$ErrorActionPreference = 'Stop'\r\n" +
            "if (-not (Test-Path -LiteralPath $path)) { exit 2 }\r\n" +
            "try { $handle = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::Read) } catch { exit 3 }\r\n" +
            "$released = $false\r\n" +
            "try {\r\n" +
            "  $resolved = (Resolve-Path -LiteralPath $path).ProviderPath\r\n" +
            "  $me = [Diagnostics.Process]::GetCurrentProcess()\r\n" +
            "  [IO.File]::WriteAllText((Join-Path $control 'acquired.tmp'), \"$($me.Id)|$resolved\")\r\n" +
            "  Move-Item (Join-Path $control 'acquired.tmp') (Join-Path $control 'acquired')\r\n" +
            "  $watch = [Diagnostics.Stopwatch]::StartNew()\r\n" +
            "  while (-not (Test-Path -LiteralPath (Join-Path $control 'release')) -and $watch.Elapsed.TotalSeconds -lt [double]$bound) { Start-Sleep -Milliseconds 20 }\r\n" +
            "  $released = Test-Path -LiteralPath (Join-Path $control 'release')\r\n" +
            "}\r\n" +
            "finally { $handle.Close() }\r\n" +
            "if ($released) { exit 0 } else { exit 4 }\r\n";
        //◆ Child hold 60 s < launcher wait 120 s < join 180 s. The join must outlast the launcher's own wait plus
        //◆  its terminate-and-observe allowance, so a hung child still yields the Job's decisive facts instead of a
        //◆  bare unfinished-launcher report. A completed Join says the launcher returned, never that native work ended.
        private const int HolderHoldSeconds = 60;
        private const int HolderLaunchBoundMs = 120000;
        private static readonly TimeSpan HolderJoinBound = TimeSpan.FromSeconds(180);
        private static readonly TimeSpan HolderAcquisitionBound = TimeSpan.FromSeconds(30);
        private const int HolderReleasedExitCode = 0;

        private readonly List<IRecordControl> _courses = new List<IRecordControl>();
        private readonly List<ICommandFactReader> _commandReaders = new List<ICommandFactReader>();
        private readonly string _base;
        private bool _retainOwnedInputs;
        private string _holderControl;
        private string _holderOut;
        private string _holderError;
        private Thread _holderLauncher;
        private JobLaunchResult _holderResult;
        private Exception _holderLaunchFailure;

        internal BoxArrangement(string caseName)
        {
            _base = Path.Combine(Path.GetTempPath(), "mi31-box", caseName + "-" + Token());
            RootPath = Path.Combine(_base, "origin");
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
            Binding = ExecutionIdentity.BindInvocation(Root, "invocation-" + Token());
        }

        internal StorageRoot Root { get; }
        internal string RootPath { get; }
        internal ExecutionBinding Binding { get; }
        internal long MaximumRowBytes { get { return 256 * 1024; } }
        internal TimeProvider Clock { get { return TimeProvider.System; } }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2)); }

        //◆ A further real execution identity under this same owned storage root, so one case can address several
        //◆  independent executions, each with its own folder and files, without sharing a root between cases.
        internal ExecutionBinding Bind(string invocation)
        {
            return ExecutionIdentity.BindInvocation(Root, invocation + "-" + Token());
        }

        //◆ One independent course composed only through the public Box factory; construction opens nothing.
        internal ExecutionFactsOffer Offer()
        {
            ExecutionFactsOffer offer = ExecutionFactsBox.Create(Clock, MaximumRowBytes);
            _courses.Add(offer.Control);
            return offer;
        }

        internal ICommandFactReader Retain(ICommandFactReader reader)
        {
            if (reader != null) _commandReaders.Add(reader);
            return reader;
        }

        internal ObservationTime Observed(long tick)
        {
            return new ObservationTime("clock-domain-1", true, tick, tick + 5, Disposition.Observed, Moment(21),
                Moment(22), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        internal DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1));
        }

        //◆ A fully populated, distinguishable-in-every-field activation; every optional parameter overrides exactly
        //◆  one leaf so a single-field mutation is one call away.
        internal ActivationSnapshot Snapshot(
            string invocationId = "invocation-1",
            string run = "run-1", string test = "SuiteBox.PageA", string attempt = "attempt-1",
            TimeSpan? executionDuration = null, bool durationOverridden = false,
            int softFailureMaximum = 3, bool softFailureOverridden = true,
            FrozenPolicyKind policyKind = FrozenPolicyKind.Resolved, string policyDigest = "policy-digest-1",
            PolicyTerms terms = null, InvalidSettingsReason invalidReason = InvalidSettingsReason.None,
            long armedTick = 880000000L, string clockDomain = "clock-domain-1", TimeSpan? deadlineDuration = null,
            int hostPid = 4120, DateTimeOffset? hostStart = null, string hostRole = "runtime-host",
            int runnerPid = 915, DateTimeOffset? runnerStart = null, string runnerRole = "runner",
            ObservationTime activated = null, long revision = 1L, string meaningDigest = "meaning-A",
            ExecutionBinding binding = null)
        {
            return new ActivationSnapshot(binding ?? Binding, invocationId,
                new ExternalReferences(run, test, attempt),
                new LifecycleSettings(executionDuration ?? TimeSpan.FromMinutes(20), durationOverridden,
                    softFailureMaximum, softFailureOverridden),
                new FrozenPolicyResolution(policyKind, policyDigest, terms ?? DefaultTerms(), invalidReason),
                new DeadlineCoordinates(armedTick, clockDomain, deadlineDuration ?? TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(hostPid, hostStart ?? Moment(1), hostRole),
                new ParticipantIdentity(runnerPid, runnerStart ?? Moment(2), runnerRole),
                activated ?? Observed(12345678L), revision, meaningDigest);
        }

        internal PolicyTerms DefaultTerms(int frameHeight = 720)
        {
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null));
            return new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, frameHeight, 70, 400000L,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 400, 50, 9000, 4000000000L, 0L,
                    TimeSpan.FromSeconds(5), 64),
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
        }

        //◆ A fully populated, distinguishable-in-every-field admission; every optional parameter overrides exactly
        //◆  one leaf, including the read selection's kind/key/row/column-order.
        internal CommandAdmission Admission(
            string admissionId, long sequence,
            string authoredId = "authored-1", int row = 14, CommandIntent intent = CommandIntent.EnterText,
            string originalCommand = "enter text", string originalTarget = "#user", string group = "group-A",
            string sessionId = "session-1", string protectedInputDigest = "input-digest-9",
            WaitIntent waitIntent = WaitIntent.NotAWait, string page = "LoginPage",
            ImmutableArray<string>? originalFields = null, string collectionRowKey = null,
            TimeSpan? effectiveTimeout = null, string timeoutSource = "authored",
            BrowserReadSelection readSelection = null, bool noReadSelection = false,
            EffectiveClassification classification = EffectiveClassification.Blocking,
            ObservationTime started = null, long revision = 4L, ExecutionBinding binding = null)
        {
            //◆ A caller explicit null must stay null: noReadSelection distinguishes that genuine case from
            //◆  "unspecified, use the default selection", which an ordinary ?? fallback cannot tell apart.
            BrowserReadSelection selection = noReadSelection ? null
                : readSelection ?? new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "row-3",
                    ImmutableArray.Create("Id", "Name"));
            var meaning = new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget,
                group, sessionId, protectedInputDigest, waitIntent, page,
                originalFields ?? ImmutableArray.Create("field-one", null, ""), collectionRowKey,
                effectiveTimeout ?? TimeSpan.FromSeconds(30), timeoutSource, selection);
            return new CommandAdmission(
                new CommandReference((binding ?? Binding).ExecutionId, admissionId, sequence), meaning,
                classification, started ?? Observed(22345678L), revision);
        }

        //◆ A definite local failure decided before any provider was reached: no provider code, nothing observed and
        //◆  no polls, which is what a pre-dispatch refusal truthfully looks like.
        internal ObjectiveResult LocallyFailed(string message)
        {
            var diagnostics = ImmutableArray.Create(new ResultDiagnostic("validation", message, 0,
                Observed(42345670L)));
            var observations = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, diagnostics,
                DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, null, null, false, false, null,
                Observed(42345671L));
            return new ObjectiveResult(ObjectiveResultKind.Failed, observations);
        }

        //◆ The pid the holder itself reported, and the path it itself resolved and opened. Both are the child's own
        //◆  statements, so the case can check the holder's identity against the Job's root and the exact file.
        internal int HolderPid { get; private set; }
        internal string HolderHeldPath { get; private set; }

        //◆ Where this case's own inputs live: the child's output, its control files and the record bytes.
        internal string OwnedRoot { get { return _base; } }

        //◆ Keep this case's own inputs instead of removing them, for a failure Dispose cannot see. Dispose already
        //◆  retains after a cleanup failure; a case whose body failed calls this first, because Dispose cannot be
        //◆  told about that failure through IDisposable and a removed root destroys the only raw diagnostics.
        internal void RetainOwnedInputs() { _retainOwnedInputs = true; }

        //◆ Launch one independently owned child, through the existing neutral owned-Job facility, that actually holds
        //◆  this exact path across a process boundary, and return only once that child has published its own
        //◆  acquisition of it. The launcher runs on this arrangement's own thread because the facility's Run observes
        //◆  the whole course and returns after the child has ended; the hold has to outlive the launch call.
        internal void HoldAcrossProcess(string commandsPath)
        {
            _holderControl = Path.Combine(_base, "holder-" + Token());
            Directory.CreateDirectory(_holderControl);
            string script = Path.Combine(_holderControl, "hold.ps1");
            File.WriteAllText(script, HolderScript);
            _holderOut = Path.Combine(_holderControl, "holder.out");
            _holderError = Path.Combine(_holderControl, "holder.err");
            string command = "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script
                + "\" \"" + commandsPath + "\" \"" + _holderControl + "\" "
                + HolderHoldSeconds.ToString(CultureInfo.InvariantCulture);
            string directory = _holderControl, standardOut = _holderOut, standardError = _holderError;
            _holderLauncher = new Thread(() =>
            {
                try
                {
                    _holderResult = JobLaunch.Run(command, directory, standardOut, standardError,
                        HolderLaunchBoundMs, IntPtr.Zero);
                }
                catch (Exception failure) { _holderLaunchFailure = failure; }
            });
            _holderLauncher.IsBackground = true;
            _holderLauncher.Start();
            WaitHolderAcquired();
        }

        //◆ Ask the holder to release. This is only a request: the observed exit and the Job's own cleanup are what
        //◆  JoinHolder and Dispose establish afterwards.
        internal void ReleaseHolder()
        {
            if (_holderControl != null) File.WriteAllText(Path.Combine(_holderControl, "release"), "release");
        }

        //◆ Join the launcher and hand the Job's own facts to the case, which keeps the decisive cleanup oracle. A
        //◆  launcher that never finished, or a launch that threw, is a setup failure and is reported as one.
        internal JobLaunchResult JoinHolder()
        {
            if (!_holderLauncher.Join(HolderJoinBound))
                throw new InvalidOperationException("the owned holder's launcher did not finish: " + HolderDiagnosis());
            if (_holderLaunchFailure != null)
                throw new InvalidOperationException("the owned holder's launch failed: " + HolderDiagnosis(),
                    _holderLaunchFailure);
            return _holderResult;
        }

        //◆ Bounded poll for the holder's own acquisition statement. A launcher that ended first, an unusable
        //◆  statement or an exhausted bound all fail here with the child's exit facts and output, so no later
        //◆  assertion can rest on an unheld file.
        //◇ No second identity is minted for correlation: this control directory is created fresh under the case's
        //◇ own GUID base, so no other case or earlier run can have left a statement here; only shape is checked.
        private void WaitHolderAcquired()
        {
            string acquired = Path.Combine(_holderControl, "acquired");
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < HolderAcquisitionBound)
            {
                if (File.Exists(acquired))
                {
                    string statement = Shared(acquired);
                    string[] parts = statement.Split('|');
                    if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
                        throw new InvalidOperationException(
                            "the owned holder published an unusable acquisition: " + statement);
                    HolderPid = int.Parse(parts[0], CultureInfo.InvariantCulture);
                    HolderHeldPath = parts[1];
                    return;
                }
                if (!_holderLauncher.IsAlive) break;
                Thread.Sleep(10);
            }
            //◆ End the launch before reporting: a child that is still running is asked to release and joined, so the
            //◆  diagnosis states its actual exit facts and no custody is left behind by this failure.
            try { ReleaseHolder(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            _holderLauncher.Join(HolderJoinBound);
            throw new InvalidOperationException("the owned holder never acquired the Commands file: "
                + HolderDiagnosis());
        }

        private string HolderDiagnosis()
        {
            return "launch=" + (_holderResult == null ? "unfinished" : _holderResult.Describe())
                + " launchFailure=" + (_holderLaunchFailure == null ? "none" : _holderLaunchFailure.Message)
                + " stderr=" + Shared(_holderError) + " stdout=" + Shared(_holderOut);
        }

        //◇ The child still holds its inherited output handles while it runs, and its control files do not exist until
        //◇ it writes them, so these reads share and treat absence as empty.
        private static string Shared(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                    return reader.ReadToEnd();
            }
            catch (FileNotFoundException) { return ""; }
            catch (DirectoryNotFoundException) { return ""; }
            catch (IOException) { return ""; }
        }

        //◆ Owner-first cleanup: a launched holder is released, joined and its Job cleanup confirmed, then readers,
        //◆  then courses, each close answer actually observed. An unopened Evidence stream is vacuously closed, so
        //◆  this needs no eager file creation, and the owned root is removed only when nothing is owed for diagnosis.
        public void Dispose()
        {
            MonotonicCut cut = Cut();
            var failures = new List<string>();
            if (_holderLauncher != null)
            {
                try { ReleaseHolder(); }
                catch (IOException failure) { failures.Add("holder release request failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { failures.Add("holder release request failed: " + failure.Message); }
                if (!_holderLauncher.Join(HolderJoinBound))
                    failures.Add("holder launcher did not finish within its bound: " + HolderDiagnosis());
                else if (_holderLaunchFailure != null) failures.Add("holder launch failed: " + HolderDiagnosis());
                else if (_holderResult == null) failures.Add("holder launch established no result: " + HolderDiagnosis());
                else if (!_holderResult.NormalCompletion || _holderResult.ExitCode != HolderReleasedExitCode)
                    failures.Add("holder child did not end normally: " + HolderDiagnosis());
            }
            foreach (ICommandFactReader reader in _commandReaders)
            {
                ReaderCloseAnswer answer = reader.Close(cut, CancellationToken.None);
                if (answer.Status != ReaderCloseStatus.Retired)
                    failures.Add("command reader close " + answer.Status + "/" + answer.Fault);
            }
            foreach (IRecordControl course in _courses)
            {
                RecordCloseAnswer answer = course.Close(cut, CancellationToken.None);
                if (!answer.CommandsClosed || !answer.EvidenceClosed)
                    failures.Add("course close did not succeed, CommandsClosed=" + answer.CommandsClosed
                        + " EvidenceClosed=" + answer.EvidenceClosed + " fault=" + answer.Fault);
            }
            _commandReaders.Clear();
            _courses.Clear();
            //◆ Only a case that reached its end with cleanup confirmed removes its own GUID root. Anything else keeps
            //◆  the child's output, the control files and the record bytes, which are the only raw diagnostics for a
            //◆  failed hold, close or append, and the report names the exact retained path.
            if (failures.Count == 0 && !_retainOwnedInputs)
            {
                try { Directory.Delete(_base, true); }
                catch (IOException failure)
                { failures.Add("owned root removal failed, retained at " + _base + ": " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { failures.Add("owned root removal failed, retained at " + _base + ": " + failure.Message); }
            }
            else if (failures.Count > 0) failures.Add("owned root retained for diagnosis at " + _base);
            if (failures.Count > 0)
                throw new InvalidOperationException("Owned Box cleanup was not confirmed: "
                    + string.Join("; ", failures));
        }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
