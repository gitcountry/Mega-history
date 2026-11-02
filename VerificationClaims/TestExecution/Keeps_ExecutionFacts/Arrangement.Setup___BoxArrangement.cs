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
using System.Threading.Tasks;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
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

        //◆ Bounds of the one owned native hold. The break notification must arrive well inside its wait; a genuinely
        //◆  held operation must still be outstanding after its quiet window; and the join outlasts the system's own
        //◆  oplock break-acknowledgement timeout, so a released hold always ends in a joined activity.
        private static readonly TimeSpan NativeBreakBound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan NativeQuiet = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan ActivityJoinBound = TimeSpan.FromSeconds(120);

        private readonly List<IRecordControl> _courses = new List<IRecordControl>();
        private readonly List<ICommandFactReader> _commandReaders = new List<ICommandFactReader>();
        private readonly List<IEvidenceFactReader> _evidenceReaders = new List<IEvidenceFactReader>();
        private readonly string _base;
        private bool _retainOwnedInputs;
        private string _holderControl;
        private string _holderOut;
        private string _holderError;
        private Thread _holderLauncher;
        private JobLaunchResult _holderResult;
        private Exception _holderLaunchFailure;
        private readonly ScheduledTime _scheduled = new ScheduledTime();
        private FileOpenOplock _nativeHold;
        private string _nativeHeldPath;
        private Task _activity;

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
        internal ExecutionFactsOffer Offer() { return Offer(MaximumRowBytes); }

        //◆ The same public factory under a caller-chosen row bound, for a case that must locate its own exact
        //◆  configured capacity rather than inherit this arrangement's ordinary one.
        internal ExecutionFactsOffer Offer(long maximumRowBytes)
        {
            ExecutionFactsOffer offer = ExecutionFactsBox.Create(Clock, maximumRowBytes);
            _courses.Add(offer.Control);
            return offer;
        }

        //◆ One course composed through the same public Box factory on this arrangement's manual reading, for a case
        //◆  whose claim is a native return arriving after the caller's own cut ended. The cut a case hands in and the
        //◆  clock the record measures it against are then the one instance MonotonicCut's own contract requires.
        internal ExecutionFactsOffer ScheduledOffer()
        {
            ExecutionFactsOffer offer = ExecutionFactsBox.Create(_scheduled, MaximumRowBytes);
            _courses.Add(offer.Control);
            return offer;
        }

        internal MonotonicCut ScheduledCut(TimeSpan bound)
        {
            return new MonotonicCut(_scheduled.GetTimestamp(), bound);
        }

        //◆ Spend that reading. Windows completes an unacknowledged oplock break on its own after its acknowledgement
        //◆  timeout, so a real hold cannot be asked to consume a minutes-long budget: the kernel hold establishes that
        //◆  the return is late, and this call supplies the elapsed quantity. The two are never substituted.
        internal void Advance(TimeSpan elapsed) { _scheduled.Advance(elapsed); }

        //◆ Take a real Windows oplock on one existing record file, so the next open of that exact file is held inside
        //◆  the kernel until the hold is released. The facility grants it only while no other handle holds that file,
        //◆  so the course that created it must have closed first. Nothing here writes a record byte or imitates Mega.
        //◇ Every open of a file with an unacknowledged break pends, this process's own included: between this call and
        //◇ ReleaseNativeHold a case reaches that file only through the one subject operation it means to hold.
        internal void HoldNativeOpen(string path)
        {
            if (_nativeHold != null)
                throw new InvalidOperationException("this arrangement already holds " + _nativeHeldPath);
            _nativeHeldPath = path;
            _nativeHold = FileOpenOplock.Open(path);
        }

        //◆ The break notification is the positive sign that a real open reached that file and Windows is holding it.
        //◆  It establishes that some open is held, never whose: any opener, a scanner's read included, breaks this
        //◆  oplock. A case therefore attributes the hold to its own subject through that operation's own unreturned
        //◆  call and the stream slot it still occupies, not through this answer alone.
        internal void WaitNativeBreak()
        {
            if (_nativeHold == null) throw new InvalidOperationException("no native hold was taken");
            if (!_nativeHold.WaitBreak(NativeBreakBound))
                throw new InvalidOperationException("no real open reached the held file within " + NativeBreakBound
                    + ": " + _nativeHeldPath);
        }

        //◆ True while the started activity has not returned within its own quiet window, so a case can state that the
        //◆  operation it holds is actually still outstanding rather than already finished.
        internal bool StillOutstanding(Task activity) { return !activity.Wait(NativeQuiet); }

        //◆ Closing the oplock handle completes the break and lets the held open proceed. Idempotent, because Dispose
        //◆  releases on every path as well.
        internal void ReleaseNativeHold()
        {
            if (_nativeHold == null) return;
            _nativeHold.Close();
            _nativeHold = null;
        }

        //◆ One bounded activity, so a case can call a public Box operation that will be held in the kernel while it
        //◆  keeps asserting on its own thread. Exactly one at a time; the work records its answers in the case's own
        //◆  locals, and the join below is what publishes them.
        internal Task Begin(Action work)
        {
            if (_activity != null && !_activity.IsCompleted)
                throw new InvalidOperationException("this arrangement already runs one activity");
            _activity = Task.Factory.StartNew(work, TaskCreationOptions.LongRunning);
            return _activity;
        }

        //◆ Join that activity, so its answers are the case's to assert and its failure is the case's failure: Wait
        //◆  itself raises a faulted activity's own error. An exhausted bound is a setup failure naming the held path,
        //◆  never a silent pass.
        internal void Join(Task activity)
        {
            if (!activity.Wait(ActivityJoinBound))
                throw new InvalidOperationException("the owned activity did not return within " + ActivityJoinBound
                    + " while holding " + (_nativeHeldPath == null ? "nothing" : _nativeHeldPath));
        }

        internal ICommandFactReader Retain(ICommandFactReader reader)
        {
            if (reader != null) _commandReaders.Add(reader);
            return reader;
        }

        internal IEvidenceFactReader Retain(IEvidenceFactReader reader)
        {
            if (reader != null) _evidenceReaders.Add(reader);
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

        //◆ Exactly frameCount independently authored frames -- each its own fixed-width identity, path, content
        //◆  digest, session, both times and sequence, every field varying by index -- bound into one window. No
        //◆  field here is a native-captured JPEG or job claim; it is this case's own authored literal set, shaped
        //◆  so a per-frame array-copy, reused-content or last-element defect in the production codec cannot hide
        //◆  behind identical literals shared across frames.
        //◆ The first seven frames each carry a genuinely distinct ObservationTime shape for Source/Represented:
        //◆  a raw source clock domain distinct from the represented host/window domain, a known-zero versus an
        //◆  unknown-zero SourceTick, a SourceTick past 2^53, a receipt far from its own source, an explicit
        //◆  Unavailable UTC bracket, and an Interval shape with a materially nonzero precision -- so the one
        //◆  shared ObservationTime codec (PutTime/TakeTime, identical for every fact kind) has real content to
        //◆  round-trip beyond a bare tick number. Remaining frames keep the simple per-index Observed() shape.
        internal WindowFact Window(string windowId, int frameCount)
        {
            var frames = new FrameReference[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                string suffix = i.ToString("D4");
                ObservationTime source;
                ObservationTime represented;
                switch (i)
                {
                    case 0:
                        source = RawTime("clock-domain-source-raw", true, 500000L, 500050L, Disposition.Observed,
                            Moment(11), Moment(11), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 500100L, 500150L,
                            Disposition.Observed, Moment(12), Moment(12), TimeShape.Point,
                            TimeSpan.FromMilliseconds(1));
                        break;
                    case 1:
                        //◆ A literal known zero: SourceKnown true, SourceTick genuinely zero.
                        source = RawTime("clock-domain-source-raw", true, 0L, 60L, Disposition.Observed,
                            Moment(13), Moment(13), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 100L, 160L, Disposition.Observed,
                            Moment(14), Moment(14), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 2:
                        //◆ The opposite zero: SourceKnown false, with a zero SourceTick that is honestly unmeaning.
                        source = RawTime("clock-domain-source-raw", false, 0L, 70L, Disposition.Observed,
                            Moment(15), Moment(15), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 110L, 170L, Disposition.Observed,
                            Moment(16), Moment(16), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 3:
                        //◆ A known raw SourceTick past 2^53.
                        source = RawTime("clock-domain-source-raw", true, 9007199254741007L, 9007199254741107L,
                            Disposition.Observed, Moment(17), Moment(17), TimeShape.Point,
                            TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 120L, 180L, Disposition.Observed,
                            Moment(18), Moment(18), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 4:
                        //◆ A receipt far from its own source -- a genuine delayed-receipt shape, not merely +5.
                        source = RawTime("clock-domain-source-raw", true, 700000L, 1700000L, Disposition.Observed,
                            Moment(19), Moment(19), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 130L, 190L, Disposition.Observed,
                            Moment(20), Moment(20), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 5:
                        //◆ An explicit Unavailable UTC bracket (UtcBefore/UtcAfter genuinely apart), beside the
                        //◆  ordinary Observed shape every other frame uses.
                        source = RawTime("clock-domain-source-raw", true, 800000L, 800500L, Disposition.Unavailable,
                            Moment(1), Moment(23), TimeShape.Interval, TimeSpan.FromSeconds(5));
                        represented = RawTime("clock-domain-window-host", true, 140L, 200L, Disposition.Observed,
                            Moment(10), Moment(10), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 6:
                        //◆ Interval shape with a materially nonzero precision, contrasted with the Point-shaped
                        //◆  1ms precision every other frame uses.
                        source = RawTime("clock-domain-source-raw", true, 900000L, 900900L, Disposition.Observed,
                            Moment(8), Moment(9), TimeShape.Interval, TimeSpan.FromSeconds(1));
                        represented = RawTime("clock-domain-window-host", true, 150L, 210L, Disposition.Observed,
                            Moment(6), Moment(7), TimeShape.Interval, TimeSpan.FromMilliseconds(250));
                        break;
                    default:
                        source = Observed(2000000L + i);
                        represented = Observed(3000000L + i);
                        break;
                }
                frames[i] = new FrameReference("frame-" + suffix, "frames/frame-" + suffix + ".jpg",
                    new ContentBinding(1000L + i, suffix + new string('a', 60)),
                    new ObservedSession("session-" + suffix, i), source, represented, FrameRepresentation.Observed,
                    i);
            }
            return new WindowFact(windowId, null, TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                "profile-digest-window-max",
                RawTime("clock-domain-window-span", true, 1000000L, 1000010L, Disposition.Observed, Moment(5),
                    Moment(5), TimeShape.Point, TimeSpan.FromMilliseconds(1)),
                RawTime("clock-domain-window-span", true, 1000000L + frameCount, 1000000L + frameCount + 20,
                    Disposition.Observed, Moment(6), Moment(6), TimeShape.Interval, TimeSpan.FromSeconds(1)),
                false,
                RawTime("clock-domain-window-span", true, 1000000L, 1000015L, Disposition.Unavailable, Moment(2),
                    Moment(9), TimeShape.Point, TimeSpan.FromSeconds(10)),
                ImmutableArray.Create(frames), ImmutableArray<MissingExtent>.Empty, "lifecycle-window-max");
        }

        //◆ A raw ObservationTime exposing every one of its own nine persisted fields explicitly, so a case can
        //◆  state a source clock domain, known/unknown tick, disposition, UTC bracket, shape and precision
        //◆  independently of this arrangement's own uniform Observed() helper.
        internal ObservationTime RawTime(string clockDomain, bool sourceKnown, long sourceTick, long receiptTick,
            Disposition utcDisposition, DateTimeOffset utcBefore, DateTimeOffset utcAfter, TimeShape shape,
            TimeSpan precision)
        {
            return new ObservationTime(clockDomain, sourceKnown, sourceTick, receiptTick, utcDisposition, utcBefore,
                utcAfter, shape, precision);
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
            //◆ The native hold goes first on every path, a failed case included: an activity this case started may be
            //◆  waiting for it inside the kernel, and nothing can be joined, closed or removed while it is held.
            try { ReleaseNativeHold(); }
            catch (IOException failure) { failures.Add("native hold release failed: " + failure.Message); }
            catch (UnauthorizedAccessException failure)
            { failures.Add("native hold release failed: " + failure.Message); }
            if (_activity != null)
            {
                try
                {
                    if (!_activity.Wait(ActivityJoinBound))
                        failures.Add("the owned activity did not return after its native hold was released: "
                            + (_nativeHeldPath == null ? "nothing held" : _nativeHeldPath));
                }
                catch (AggregateException failure)
                { failures.Add("the owned activity failed: " + failure.Message); }
            }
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
            foreach (IEvidenceFactReader reader in _evidenceReaders)
            {
                ReaderCloseAnswer answer = reader.Close(cut, CancellationToken.None);
                if (answer.Status != ReaderCloseStatus.Retired)
                    failures.Add("evidence reader close " + answer.Status + "/" + answer.Fault);
            }
            foreach (IRecordControl course in _courses)
            {
                RecordCloseAnswer answer = course.Close(cut, CancellationToken.None);
                if (!answer.CommandsClosed || !answer.EvidenceClosed)
                    failures.Add("course close did not succeed, CommandsClosed=" + answer.CommandsClosed
                        + " EvidenceClosed=" + answer.EvidenceClosed + " fault=" + answer.Fault);
            }
            _commandReaders.Clear();
            _evidenceReaders.Clear();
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

        //◆ A manual monotonic reading in ticks, read by the record from the activity's thread and advanced from the
        //◆  case's own, so both are interlocked. It reads no real clock and arms no timer.
        //◇ This box's own close reads no cut, so composing a course on this reading leaves owner-driven cleanup
        //◇ unaffected by a scheduled elapse.
        private sealed class ScheduledTime : TimeProvider
        {
            private long _ticks;

            public override long GetTimestamp() { return Interlocked.Read(ref _ticks); }

            public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

            internal void Advance(TimeSpan elapsed) { Interlocked.Add(ref _ticks, elapsed.Ticks); }
        }
    }
}
