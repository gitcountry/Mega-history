//◆ Scope: Owns one isolated Box-level storage root, every course this case opened and their confirmed cleanup.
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
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    internal sealed class BoxArrangement : IDisposable
    {
        //◆ Invariant:    The child holds the exact path with production access and sharing, reports its acquisition and
        //◆               waits for the owner's release request.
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
        //◆ Invariant:    The child hold is shorter than the launcher wait, and the bounded join outlasts both the
        //◆               launcher wait and owned cleanup.
        private const int HolderHoldSeconds = 60;
        private const int HolderLaunchBoundMs = 120000;
        private static readonly TimeSpan HolderJoinBound = TimeSpan.FromSeconds(180);
        private static readonly TimeSpan HolderAcquisitionBound = TimeSpan.FromSeconds(30);
        private const int HolderReleasedExitCode = 0;

        //◆ Invariant:    One read-back page bound serves every case in this box: it exceeds the largest record any
        //◆               of them writes, so the page it returns is that record's whole accepted extent.
        private const int ReadBackFacts = 50;
        private const int ReadBackRowFactor = 8;

        //◆ Precondition: Observe the oplock break within the native hold bound before asserting held custody.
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

        internal ExecutionBinding Bind(string invocation)
        {
            return ExecutionIdentity.BindInvocation(Root, invocation + "-" + Token());
        }

        internal ExecutionFactsOffer Offer() { return Offer(MaximumRowBytes); }

        internal ExecutionFactsOffer Offer(long maximumRowBytes)
        {
            ExecutionFactsOffer offer = ExecutionFactsBox.Create(Clock, maximumRowBytes);
            _courses.Add(offer.Control);
            return offer;
        }

        //◆ Scope:        Use the public Box with a manual clock to place cut expiry while native work is held.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance the arranged clock during the native hold.
        //◇   Because:    The case can end the product cut without spending the oplock's real-time wait.
        internal void Advance(TimeSpan elapsed) { _scheduled.Advance(elapsed); }

        //◆ Scope:        Hold an existing exact Record file with a real Windows oplock.
        internal void HoldNativeOpen(string path)
        {
            if (_nativeHold != null)
                throw new InvalidOperationException("this arrangement already holds " + _nativeHeldPath);
            _nativeHeldPath = path;
            _nativeHold = FileOpenOplock.Open(path);
        }

        //◆ BoundInference:
        //◆   From:       The break notification.
        //◆   Warrants:   A conflicting native open reached this exact file.
        //◆   LeavesOpen: Which opener reached it and whether the case's activity is still pending.
        internal void WaitNativeBreak()
        {
            if (_nativeHold == null) throw new InvalidOperationException("no native hold was taken");
            if (!_nativeHold.WaitBreak(NativeBreakBound))
                throw new InvalidOperationException("no real open reached the held file within " + NativeBreakBound
                    + ": " + _nativeHeldPath);
        }

        internal bool StillOutstanding(Task activity) { return !activity.Wait(NativeQuiet); }

        //◆ Duty:
        //◆   Actor:      The setup owner.
        //◆   Do:         Release the oplock to let the held open proceed. Repeated disposal is safe.
        internal void ReleaseNativeHold()
        {
            if (_nativeHold == null) return;
            _nativeHold.Close();
            _nativeHold = null;
        }

        internal Task Begin(Action work)
        {
            if (_activity != null && !_activity.IsCompleted)
                throw new InvalidOperationException("this arrangement already runs one activity");
            _activity = Task.Factory.StartNew(work, TaskCreationOptions.LongRunning);
            return _activity;
        }

        //◆ Duty:
        //◆   Actor:      The setup owner.
        //◆   Do:         Join the test activity within its bound and propagate its own failure.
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

        //◆ Scope:
        //◆   Covers:     Read one accepted page back through the box's public read surface and hand the facts to
        //◆               the case, with the reader retained for confirmed cleanup.
        //◆   Excludes:   Every decisive expectation about the facts, which stays in the assertion.
        internal ImmutableArray<RecordedCommand> ReadBackCommands(ExecutionFactsOffer offer,
            ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(Root, binding, Cut(), CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenCommands(Root, sources.Commands,
                out ICommandFactReader reader, Cut(), CancellationToken.None));
            Retain(reader);
            CommandPage page = reader.ReadNext(ReadBackFacts, MaximumRowBytes * ReadBackRowFactor, Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(sources.Commands.LastSequence + 1L, page.NextSequence);
            Assert.Equal(ReaderCloseStatus.Retired, reader.Close(Cut(), CancellationToken.None).Status);
            return page.Facts;
        }

        internal ImmutableArray<RecordedEvidence> ReadBackEvidence(ExecutionFactsOffer offer,
            ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(Root, binding, Cut(), CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, Cut(), CancellationToken.None));
            Retain(reader);
            EvidencePage page = reader.ReadNext(ReadBackFacts, MaximumRowBytes * ReadBackRowFactor, Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(sources.Evidence.LastSequence + 1L, page.NextSequence);
            Assert.Equal(ReaderCloseStatus.Retired, reader.Close(Cut(), CancellationToken.None).Status);
            return page.Facts;
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Run the case body and then dispose. On a body failure retain the owned inputs, and report
        //◆               the body failure together with a cleanup failure rather than letting either replace the
        //◆               other.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Rethrow the body failure unchanged when cleanup did confirm.
        //◇   Because:    Combining unconditionally would bury every ordinary assertion failure in this lane one
        //◇               level deeper, while the hazard is only the double failure.
        internal void Run(Action body)
        {
            try { body(); }
            catch (Exception primary)
            {
                RetainOwnedInputs();
                try { Dispose(); }
                catch (Exception cleanup)
                {
                    throw new AggregateException("the case failed and its owned cleanup was not confirmed; its "
                        + "owned inputs are retained at " + _base, primary, cleanup);
                }
                throw;
            }
            Dispose();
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
            //◆ Invariant:    NoReadSelection distinguishes an explicit null from the default populated selection.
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

        //◆ Scope:        Build independent fixed-width frame identities and payload bindings in producer order, with
        //◆               distinct values for each frame.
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
                        source = RawTime("clock-domain-source-raw", true, 0L, 60L, Disposition.Observed,
                            Moment(13), Moment(13), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 100L, 160L, Disposition.Observed,
                            Moment(14), Moment(14), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 2:
                        source = RawTime("clock-domain-source-raw", false, 0L, 70L, Disposition.Observed,
                            Moment(15), Moment(15), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 110L, 170L, Disposition.Observed,
                            Moment(16), Moment(16), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 3:
                        source = RawTime("clock-domain-source-raw", true, 9007199254741007L, 9007199254741107L,
                            Disposition.Observed, Moment(17), Moment(17), TimeShape.Point,
                            TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 120L, 180L, Disposition.Observed,
                            Moment(18), Moment(18), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 4:
                        source = RawTime("clock-domain-source-raw", true, 700000L, 1700000L, Disposition.Observed,
                            Moment(19), Moment(19), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        represented = RawTime("clock-domain-window-host", true, 130L, 190L, Disposition.Observed,
                            Moment(20), Moment(20), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 5:
                        source = RawTime("clock-domain-source-raw", true, 800000L, 800500L, Disposition.Unavailable,
                            Moment(1), Moment(23), TimeShape.Interval, TimeSpan.FromSeconds(5));
                        represented = RawTime("clock-domain-window-host", true, 140L, 200L, Disposition.Observed,
                            Moment(10), Moment(10), TimeShape.Point, TimeSpan.FromMilliseconds(1));
                        break;
                    case 6:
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

        //◆ Scope:        Supply all nine ObservationTime fields directly so an oracle can vary each persisted
        //◆               coordinate.
        internal ObservationTime RawTime(string clockDomain, bool sourceKnown, long sourceTick, long receiptTick,
            Disposition utcDisposition, DateTimeOffset utcBefore, DateTimeOffset utcAfter, TimeShape shape,
            TimeSpan precision)
        {
            return new ObservationTime(clockDomain, sourceKnown, sourceTick, receiptTick, utcDisposition, utcBefore,
                utcAfter, shape, precision);
        }

        internal ObjectiveResult LocallyFailed(string message)
        {
            var diagnostics = ImmutableArray.Create(new ResultDiagnostic("validation", message, 0,
                Observed(42345670L)));
            var observations = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, diagnostics,
                DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, null, null, false, false, null,
                Observed(42345671L));
            return new ObjectiveResult(ObjectiveResultKind.Failed, observations);
        }

        //◆ BoundInference:
        //◆   From:       Holder PID and path.
        //◆   Warrants:   The child itself reports the process and resolved file it actually opened.
        internal int HolderPid { get; private set; }
        internal string HolderHeldPath { get; private set; }

        internal string OwnedRoot { get { return _base; } }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Request diagnostic retention when it observes a failure the setup owner cannot see.
        internal void RetainOwnedInputs() { _retainOwnedInputs = true; }

        //◆ Scope:        Return only after the owned Job's child publishes its acquisition of the exact file.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run the launcher on an arrangement-owned thread.
        //◇   Because:    JobLaunch.Run waits for child exit, while the hold must outlive this method.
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

        //◆ BoundInference:
        //◆   From:       Release request.
        //◆   Warrants:   It asks the child to stop holding the file.
        //◆   LeavesOpen: Observed exit or completed Job cleanup.
        internal void ReleaseHolder()
        {
            if (_holderControl != null) File.WriteAllText(Path.Combine(_holderControl, "release"), "release");
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Check the joined launcher's own Job facts for actual cleanup.
        internal JobLaunchResult JoinHolder()
        {
            if (!_holderLauncher.Join(HolderJoinBound))
                throw new InvalidOperationException("the owned holder's launcher did not finish: " + HolderDiagnosis());
            if (_holderLaunchFailure != null)
                throw new InvalidOperationException("the owned holder's launch failed: " + HolderDiagnosis(),
                    _holderLaunchFailure);
            return _holderResult;
        }

        //◆ Precondition: Wait for the child's acquisition report within the bound. An early launcher end or unusable
        //◆               report cannot establish the hold.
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

        //◆ Invariant:    The child owns inherited output handles until it ends, and its control files appear only after
        //◆               acquisition.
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

        //◆ Duty:
        //◆   Actor:      The setup owner.
        //◆   Do:         Release and join the child and confirm Job cleanup, then close readers and courses.
        public void Dispose()
        {
            MonotonicCut cut = Cut();
            var failures = new List<string>();
            //◆ Invariant:    Release native holds before joining test activity, including on failure.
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
                { failures.Add("the owned activity failed: " + failure.ToString()); }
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
            for (int index = _commandReaders.Count - 1; index >= 0; index--)
            {
                try
                {
                    ReaderCloseAnswer answer = _commandReaders[index].Close(cut, CancellationToken.None);
                    if (answer.Status == ReaderCloseStatus.Retired) _commandReaders.RemoveAt(index);
                    else failures.Add("command reader close " + answer.Status + "/" + answer.Fault);
                }
                catch (Exception failure) { failures.Add("command reader close failed: " + failure.ToString()); }
            }
            for (int index = _evidenceReaders.Count - 1; index >= 0; index--)
            {
                try
                {
                    ReaderCloseAnswer answer = _evidenceReaders[index].Close(cut, CancellationToken.None);
                    if (answer.Status == ReaderCloseStatus.Retired) _evidenceReaders.RemoveAt(index);
                    else failures.Add("evidence reader close " + answer.Status + "/" + answer.Fault);
                }
                catch (Exception failure) { failures.Add("evidence reader close failed: " + failure.ToString()); }
            }
            for (int index = _courses.Count - 1; index >= 0; index--)
            {
                try
                {
                    RecordCloseAnswer answer = _courses[index].Close(cut, CancellationToken.None);
                    if (answer.CommandsClosed && answer.EvidenceClosed) _courses.RemoveAt(index);
                    else failures.Add("course close commands=" + answer.CommandsClosed + " evidence="
                        + answer.EvidenceClosed + " fault=" + answer.Fault);
                }
                catch (Exception failure) { failures.Add("course close failed: " + failure.ToString()); }
            }
            //◆ Invariant:    Remove the owned root only after successful confirmed cleanup. Preserve the path for
            //◆               diagnostics otherwise.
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

        //◆ Invariant:    The manual clock is read on the Record activity thread and advanced by the arranging thread.
        private sealed class ScheduledTime : TimeProvider
        {
            private long _ticks;

            public override long GetTimestamp() { return Interlocked.Read(ref _ticks); }

            public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

            internal void Advance(TimeSpan elapsed) { Interlocked.Add(ref _ticks, elapsed.Ticks); }
        }
    }
}
