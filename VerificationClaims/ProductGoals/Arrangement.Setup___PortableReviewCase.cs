// ◆ One THIS-host staged portable-review case: explicit immutable deployment inputs, independent retained roots,
//   stock Slim/public read mechanics, whole copies and isolated faults. The Product assertion owns every oracle.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    internal sealed class PortableReviewCase
    {
        private const int CommandBoundMs = 60000;
        private static readonly bool AnimatedProducer = true;
        private const long PageBytes = 23592960;
        private readonly string _root;
        private readonly string _stage;
        private readonly string _manifest;
        private readonly List<string> _roots = new List<string>();
        private readonly List<JobLaunchResult> _jobs = new List<JobLaunchResult>();
        private readonly string _run, _test, _attempt;
        private readonly Dictionary<string, string> _stageBefore;
        private StockRunnerCase _producer;
        private LocatedExecution _execution;
        private PortableReviewSnapshot _source;
        private string _data, _publication, _policyHash;
        private Dictionary<string, string> _sourceDataBefore, _sourcePublicationBefore, _copyBefore;
        private int _files;

        private PortableReviewCase()
        {
            _root = ShippingRuntimeCommand.NewDirectory(Path.GetTempPath().TrimEnd('\\'), 45, "mega-portable-");
            _roots.Add(_root);
            try
            {
                Console.WriteLine("portable-case-root: " + _root);
                _stage = RequiredDirectory("MEGA_TEST_STAGE_ROOT");
                _manifest = Environment.GetEnvironmentVariable("MEGA_TEST_STAGE_MANIFEST_SHA256");
                if (_manifest == null || !Regex.IsMatch(_manifest, "^[0-9a-f]{64}$") ||
                    Hash(Path.Combine(_stage, "stage-manifest.json")) != _manifest)
                    throw new InvalidDataException("the mandatory stage manifest must equal its separately carried lowercase SHA256");
                RuntimeImage = Path.Combine(_stage, "Runs_RuntimeCommands.Entry", ShippingRuntimeCommand.Executable);
                if (!File.Exists(RuntimeImage)) throw new FileNotFoundException("the explicit staged runtime is absent", RuntimeImage);
                _stageBefore = Tree(_stage);
                SaveMap("stage-before.map", _stage, _stageBefore);
                string identity = Guid.NewGuid().ToString("N");
                _run = "portable-run-" + identity;
                _test = "portable-test-" + identity;
                _attempt = "portable-attempt-" + identity;
                References = "run " + _run + ", test " + _test + ", attempt " + _attempt;
                Directory.CreateDirectory(Path.Combine(_root, "temp"));
            }
            catch (Exception failure)
            {
                failure.Data["PortableReviewRetainedRoot"] = _root;
                throw;
            }
        }

        // [Constraint] Every process call is synchronous and joins its Job before returning. Retention is separate
        //   from live-resource cleanup. Failure reporting cannot replace a primary assertion or process failure.
        internal static void WithCase(Action<PortableReviewCase> body)
        {
            PortableReviewCase owner = null;
            Exception failure = null;
            try { owner = new PortableReviewCase(); body(owner); }
            catch (Exception primary) { failure = primary; }
            finally
            {
                if (owner != null)
                {
                    try { owner.SaveState(); }
                    catch (Exception evidence) { failure = failure == null ? evidence : new AggregateException("case and retained reporting failed", failure, evidence); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        internal string RuntimeImage { get; }
        internal string References { get; }
        internal IReadOnlyList<JobLaunchResult> Jobs { get { return _jobs; } }
        internal int StageChangedFiles { get; private set; }
        internal int PayloadChangedFiles { get; private set; }
        internal int PayloadChangedBytes { get; private set; }
        internal int SeriesChangedFiles { get; private set; }
        internal int SeriesChangedBytes { get; private set; }
        internal bool OriginalUnchanged { get; private set; }
        internal bool HealthyCopyUnchanged { get; private set; }
        internal bool StageUnchanged { get; private set; }
        internal string FinalWaitReport { get; private set; }

        internal CommandRun VerifyStage() { return Verify(_stage); }

        internal CommandRun VerifyFaultedStage()
        {
            string fault = CopyOwned(_stage, "stage-");
            var before = Tree(fault);
            string file = Path.Combine(fault, "Runs_RuntimeCommands.Entry", "Mega.TestExecutionEvidence.Encodes_EvidenceVideos.dll");
            ChangeByte(file);
            StageChangedFiles = Changed(before, Tree(fault));
            return Verify(fault);
        }

        private CommandRun Verify(string stage)
        {
            string prefix = NewOutput("verify");
            string image = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
            string command = Quote(image) + " -NoProfile -ExecutionPolicy Bypass -File " + Quote(Path.Combine(stage, "Stage-ShippingFolders.ps1")) +
                " -Verify -StageRoot " + Quote(stage) + " -ExpectedManifestSha256 " + _manifest + " -ChromeImage " + Quote(PinnedBrowserImage.Image);
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                { "windir", Environment.GetEnvironmentVariable("windir") },
                { "TEMP", Path.Combine(_root, "temp") }, { "TMP", Path.Combine(_root, "temp") },
                { "PATH", Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32") },
            };
            JobLaunchResult job = JobLaunch.RunWithEnvironment(command, _root, environment, prefix + ".out", prefix + ".err", CommandBoundMs);
            Track(job);
            return new CommandRun(job, File.ReadAllText(prefix + ".out"), File.ReadAllText(prefix + ".err"));
        }

        private StockRunnerCase NewStockCase()
        {
            string runner = Path.Combine(_stage, "runner"), fixture = Path.Combine(_stage, "Exposes_FitSharpFixture.Entry");
            var live = new StockRunnerCase(runner, fixture, RuntimeImage);
            _roots.Add(Path.GetDirectoryName(live.DataRoot));
            _roots.Add(live.PublicationRoot);
            SavePointers();
            var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(runner)) expected[Path.GetFileName(file)] = Hash(file);
            foreach (string file in Directory.GetFiles(fixture)) expected[Path.GetFileName(file)] = Hash(file);
            string[] actual = Directory.GetFiles(live.Deployment);
            if (Directory.GetDirectories(live.Deployment).Length != 0 || actual.Length != expected.Count ||
                actual.Any(file => !expected.ContainsKey(Path.GetFileName(file)) || expected[Path.GetFileName(file)] != Hash(file)))
                throw new IOException("the owned stock runner deployment differs from the whole staged runner/fixture inputs");
            return live;
        }

        internal SlimRun Produce()
        {
            _producer = NewStockCase();
            var terms = new List<string>(StockRunnerCase.EvidenceSettings.Where(line => line != "end"));
            terms.Add("obligation=VerificationStills,Required,run");
            terms.Add("obligation=ResourceSeries,Required,run");
            terms.Add("obligation=FailureVideo,Required,ContinuedFailure");
            terms.Add("end");
            File.WriteAllText(_producer.SettingsFile, string.Join("\n", terms) + "\n", new UTF8Encoding(false));
            _policyHash = Hash(_producer.SettingsFile);
            File.WriteAllText(Path.Combine(_root, "policy-before.sha256"), _policyHash, new UTF8Encoding(false));
            string page = _producer.NewFile("portable-producer.html");
            string changes = AnimatedProducer ? "<script>let n=0;setInterval(()=>{n++;document.getElementById('scene').style.background=n%2?'#993366':'#336699';document.getElementById('counter').textContent=String(n)},250)</script>" : "";
            File.WriteAllText(page, "<!doctype html><meta charset=utf-8><title>Portable producer</title><h1>Retained shipping artifacts</h1><div id=scene style='width:500px;height:350px;background:#336699'><span id=counter>0</span></div><div id=hidden style='display:none'>hidden</div>" + changes, new UTF8Encoding(false));
            var rows = new[]
            {
                new[] { "SetOperationTimeout", "\t60000" },
                new[] { "EstablishSession", new Uri(page).AbsoluteUri },
                new[] { "SetOperationTimeout", "\t12000" },
                new[] { "WaitCondition", "#hidden\tNeutral\tvisible/v1" },
                new[] { "SetOperationTimeout", "\t2000" },
                new[] { "WaitCondition", "#hidden\tVerification\tvisible/v1" },
                new[] { "EndSession", "" },
            };
            SlimRun run = _producer.Run(Steps("portable", _run, _test, _attempt, rows));
            Track(run.Launch);
            return run;
        }

        private static string[] Steps(string name, string run, string test, string attempt, string[][] rows)
        {
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", attempt, "", "invocation-" + attempt, run, test, "", "", ""),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", name, (i + 1).ToString(CultureInfo.InvariantCulture), "media", rows[i][0], rows[i][1]));
                if (rows[i][0] == "EstablishSession") steps.Add(StockRunnerCase.Step("observe"));
            }
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            return steps.ToArray();
        }

        internal Located Locate() { Located located = _producer.Locate(); Track(located.Run.Launch); return located; }
        internal void SetExecution(LocatedExecution execution) { _execution = execution; }

        internal CommandRun FinalWait()
        {
            string report = _producer.NewFile("portable-final-wait.txt");
            CommandRun run = Command(_producer.CompleteEnvironment(), "--mega-final-wait", "--report-file", report, "--execution", _execution.ExecutionId, _execution.ActivationId, "--timeout-seconds", "45", "--poll-ms", "500");
            FinalWaitReport = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
            return run;
        }

        private CommandRun Command(IDictionary<string, string> environment, params string[] arguments)
        {
            CommandRun run = _producer.Command(environment, arguments);
            Track(run.Launch);
            return run;
        }

        private Dictionary<string, string> EnvironmentFor(string data, string publication)
        {
            Dictionary<string, string> environment = _producer.CompleteEnvironment();
            environment["MEGA_DATA_ROOT"] = Path.GetFullPath(data);
            environment["MEGA_PUBLICATION_ROOT"] = Path.GetFullPath(publication);
            return environment;
        }

        internal PortableReviewSnapshot ReadSource()
        {
            _source = Snapshot(_producer.CompleteEnvironment());
            File.WriteAllText(Path.Combine(_root, "selected-source.txt"), _execution.ExecutionId + Environment.NewLine + _execution.ActivationId + Environment.NewLine +
                _source.ManifestDigest + Environment.NewLine + _source.FoundationDigest + Environment.NewLine +
                (_source.SeriesFlags == null ? "none" : string.Join(" ", _source.SeriesFlags)) + Environment.NewLine +
                (_source.Still == null ? "none" : _source.Still.Flags) + Environment.NewLine + (_source.Video == null ? "none" : _source.Video.Flags), new UTF8Encoding(false));
            return _source;
        }

        internal PortableReviewSnapshot ReadReceiving() { return Snapshot(EnvironmentFor(_data, _publication)); }

        private PortableReviewSnapshot Snapshot(IDictionary<string, string> environment)
        {
            var watchdog = Stopwatch.StartNew();
            CommandRun overview = Review(environment, "overview");
            RequirePublished(overview, "overview");
            var pages = new List<CommandRun>();
            List<string> lines = Rows(environment, watchdog, pages, null);
            string pin = Lines(overview.Output).Where(line => line.StartsWith("series: --series-count ", StringComparison.Ordinal)).Select(line => line.Substring("series: ".Length)).SingleOrDefault();
            var snapshot = new PortableReviewSnapshot(overview, pages, lines, pin);
            snapshot.ObserveFrameWitness();
            File.WriteAllText(Path.Combine(_root, "frame-witness-" + _files.ToString(CultureInfo.InvariantCulture) + ".txt"), snapshot.FrameWitnessDescription, new UTF8Encoding(false));
            if (snapshot.FrameWindow != null)
                snapshot.FrameWindowRows = Rows(environment, watchdog, snapshot.FrameWindowPages, snapshot.FrameWindow);
            if (pin != null)
            {
                long from = 0;
                bool exhausted;
                do
                {
                    WithinReadWatchdog(watchdog);
                    CommandRun page = Series(environment, snapshot.SeriesFlags, from);
                    snapshot.SeriesPages.Add(page);
                    if (page.Launch.ExitCode != 0 || !page.Output.StartsWith("series: Read\r\n", StringComparison.Ordinal))
                        throw new InvalidDataException("a positive series read failed before another child: " + page.Describe());
                    Match header = Regex.Match(page.Output, @"(?m)^total: ([0-9]+), exhausted: (true|false), returned: ([0-9]+)\r?$");
                    if (!header.Success) throw new InvalidDataException("the series page has no exact total/end header: " + page.Describe());
                    long total = long.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture);
                    int returned = int.Parse(header.Groups[3].Value, CultureInfo.InvariantCulture);
                    string[] samples = Lines(page.Output).Where(line => line.StartsWith("sample ", StringComparison.Ordinal)).ToArray();
                    if (total != snapshot.SeriesCount || returned != samples.Length) throw new InvalidDataException("the series page count changed: " + page.Describe());
                    for (int i = 0; i < samples.Length; i++)
                        if (!samples[i].StartsWith("sample " + (from + i).ToString(CultureInfo.InvariantCulture) + " ", StringComparison.Ordinal)) throw new InvalidDataException("series indexes are not contiguous");
                    snapshot.Samples.AddRange(samples);
                    snapshot.OwnProcesses.AddRange(OwnRowsOfPage(page, from, samples, returned));
                    exhausted = header.Groups[2].Value == "true";
                    if (!exhausted && returned == 0) throw new InvalidDataException("a nonexhausted series page made no progress");
                    from += returned;
                } while (!exhausted);
            }
            WithinReadWatchdog(watchdog);
            return snapshot;
        }

        private List<string> Rows(IDictionary<string, string> environment, Stopwatch watchdog, List<CommandRun> pages, string window)
        {
            var lines = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string after = null;
            do
            {
                WithinReadWatchdog(watchdog);
                var args = Binding("rows");
                args.AddRange(new[] { "--max-items", "7" });
                if (window != null) args.AddRange(new[] { "--window", window });
                if (after != null) args.AddRange(new[] { "--after", after });
                CommandRun page = Command(environment, args.ToArray());
                pages.Add(page);
                RequirePublished(page, "rows");
                foreach (string line in Lines(page.Output))
                    if (line.StartsWith("timeline ", StringComparison.Ordinal) || line.StartsWith("index ", StringComparison.Ordinal) ||
                        line.StartsWith("job ", StringComparison.Ordinal) || line.StartsWith("job-attempts ", StringComparison.Ordinal) ||
                        line.StartsWith("trigger ", StringComparison.Ordinal) || line.StartsWith("gap ", StringComparison.Ordinal)) lines.Add(line);
                after = Lines(page.Output).Where(line => line.StartsWith("continuation: --after ", StringComparison.Ordinal)).Select(line => line.Substring("continuation: --after ".Length)).SingleOrDefault();
                if (after != null && !seen.Add(after)) throw new InvalidDataException("a rows continuation repeated: " + page.Describe());
            } while (after != null);
            return lines;
        }

        // [Constraint] A test-owned whole-read watchdog, separate from every product read cut. It is checked only
        //   between synchronous, already-joined Jobs; timeout cannot strand an in-flight public read or claim expiry.
        private static void WithinReadWatchdog(Stopwatch watchdog)
        {
            if (watchdog.ElapsedMilliseconds >= CommandBoundMs) throw new TimeoutException("portable whole-read fixture watchdog ended between joined public commands");
        }

        private static void RequirePublished(CommandRun run, string view)
        {
            if (run.Launch.ExitCode != 0 || !run.Output.StartsWith(view + ": Found\r\nfinal: true\r\n", StringComparison.Ordinal))
                throw new InvalidDataException("a positive published read failed before another child: " + run.Describe());
        }

        private List<string> Binding(string view) { return new List<string> { "--mega-review", view, "--execution", _execution.ExecutionId, _execution.ActivationId }; }
        private CommandRun Review(IDictionary<string, string> environment, string view) { return Command(environment, Binding(view).ToArray()); }
        private CommandRun Series(IDictionary<string, string> environment, string[] pin, long from)
        {
            var args = Binding("series"); args.AddRange(pin);
            args.AddRange(new[] { "--from-index", from.ToString(CultureInfo.InvariantCulture), "--max-items", "3" });
            return Command(environment, args.ToArray());
        }

        internal PortableExport ExportSource(PortableEvidenceReference reference, string name) { return Export(_producer.CompleteEnvironment(), reference, name, true); }
        internal PortableExport ExportReceiving(PortableEvidenceReference reference, string name) { return Export(EnvironmentFor(_data, _publication), reference, name, true); }

        private PortableExport Export(IDictionary<string, string> environment, PortableEvidenceReference reference, string name, bool whole)
        {
            string output = Path.Combine(_root, name);
            if (File.Exists(output) || Directory.Exists(output)) throw new IOException("output is not a new leaf: " + output);
            if (!whole || reference.Length <= PageBytes)
                return new PortableExport(Evidence(environment, reference, 0, Math.Min(reference.Length, PageBytes), output), output);
            CommandRun last = null;
            using (var destination = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                for (long offset = 0; offset < reference.Length;)
                {
                    long count = Math.Min(PageBytes, reference.Length - offset);
                    string part = output + ".part-" + offset.ToString(CultureInfo.InvariantCulture);
                    last = Evidence(environment, reference, offset, count, part);
                    if (last.Launch.ExitCode != 0 || !last.Output.StartsWith("evidence: Bytes\r\n", StringComparison.Ordinal) ||
                        !File.Exists(part) || new FileInfo(part).Length != count)
                        throw new InvalidDataException("whole extraction stopped at a failed part: " + last.Describe());
                    using (var input = File.OpenRead(part)) input.CopyTo(destination);
                    offset += count;
                }
            }
            return new PortableExport(last, output);
        }

        private CommandRun Evidence(IDictionary<string, string> environment, PortableEvidenceReference reference, long offset, long count, string path)
        {
            var args = Binding("evidence"); args.AddRange(reference.Tokens);
            args.AddRange(new[] { "--offset", offset.ToString(CultureInfo.InvariantCulture), "--max-bytes", count.ToString(CultureInfo.InvariantCulture), "--out-file", path });
            return Command(environment, args.ToArray());
        }

        internal void FreezeOriginalAndCopy()
        {
            if (_jobs.Any(job => !job.NormalCompletion || job.LiveMembers != 0 || job.ForcedCleanup || !job.CleanupConfirmed))
                throw new InvalidOperationException("original owners are not normally ended; publication will not be copied");
            _sourceDataBefore = Tree(_producer.DataRoot);
            _sourcePublicationBefore = Tree(_producer.PublicationRoot);
            SaveMap("source-data-before.map", _producer.DataRoot, _sourceDataBefore);
            SaveMap("source-publication-before.map", _producer.PublicationRoot, _sourcePublicationBefore);
            _publication = CopyOwned(_producer.PublicationRoot, "published-");
            _copyBefore = Tree(_publication);
            SaveMap("healthy-publication-before.map", _publication, _copyBefore);
            _data = NewOwned("empty-");
        }

        internal bool ReceivingSourceIsEmpty() { return _data != null && Directory.Exists(_data) && Directory.GetFileSystemEntries(_data).Length == 0; }

        internal PortableAbsentReads ReadEmptyPublication()
        {
            string empty = NewOwned("absent-");
            var environment = EnvironmentFor(_data, empty);
            var rows = Binding("rows"); rows.AddRange(new[] { "--max-items", "7" });
            return new PortableAbsentReads
            {
                Overview = Review(environment, "overview"), Rows = Command(environment, rows.ToArray()),
                Series = Series(environment, _source.SeriesFlags, 0), Evidence = Export(environment, _source.Still, "absent-evidence.jpg", false),
            };
        }

        internal PortableExport SubstituteReference()
        {
            string changed = (_source.Still.Sha256[0] == '0' ? "1" : "0") + _source.Still.Sha256.Substring(1);
            return Export(EnvironmentFor(_data, _publication), _source.Still.WithSha(changed), "substituted.jpg", false);
        }

        internal PortableExport ReadFaultedPayload()
        {
            string fault = CopyOwned(_publication, "payload-");
            var before = Tree(fault);
            SaveMap("payload-fault-before.map", fault, before);
            string file = Directory.GetFiles(fault, "*", SearchOption.AllDirectories)
                .Single(path => new FileInfo(path).Length == _source.Video.Length && Hash(path) == _source.Video.Sha256);
            PayloadChangedBytes = ChangeByte(file);
            PayloadChangedFiles = Changed(before, Tree(fault));
            SaveMap("payload-fault-after.map", fault, Tree(fault));
            return Export(EnvironmentFor(_data, fault), _source.Video, "faulted-video.mp4", false);
        }

        internal CommandRun ReadFaultedSeries()
        {
            string fault = CopyOwned(_publication, "series-");
            var before = Tree(fault);
            SaveMap("series-fault-before.map", fault, before);
            // [Constraint] This is the pinned current publication layout's series file; no private codec is used.
            string file = Directory.GetFiles(fault, "series", SearchOption.AllDirectories).Single();
            SeriesChangedBytes = ChangeByte(file);
            SeriesChangedFiles = Changed(before, Tree(fault));
            SaveMap("series-fault-after.map", fault, Tree(fault));
            return Series(EnvironmentFor(_data, fault), _source.SeriesFlags, 0);
        }

        internal SlimRun Decode(string stillPath, string videoPath, bool invalid)
        {
            StockRunnerCase decoder = NewStockCase();
            if (invalid)
            {
                stillPath = decoder.NewFile("invalid.jpg"); videoPath = decoder.NewFile("invalid.mp4");
                File.WriteAllText(stillPath, "not an image", new UTF8Encoding(false));
                File.WriteAllText(videoPath, "not a video", new UTF8Encoding(false));
            }
            string page = decoder.NewFile("decode.html");
            string image = new Uri(stillPath).AbsoluteUri, video = new Uri(videoPath).AbsoluteUri;
            string html = "<!doctype html><meta charset=utf-8><p id=still>pending</p><p id=video>pending</p>" +
                "<img id=image src='" + image + "'><video id=movie src='" + video + "' preload=auto></video><button id=play>Play</button><script>" +
                "const i=document.getElementById('image'),v=document.getElementById('movie'),s=document.getElementById('still'),r=document.getElementById('video');" +
                "i.decode().then(()=>{s.textContent=i.naturalWidth>0&&i.naturalHeight>0&&i.naturalWidth<=960&&i.naturalHeight<=600?'decoded-still:within-960x600':'decode-failed-still'}).catch(()=>{s.textContent='decode-failed-still'});" +
                "v.onerror=()=>{r.textContent='decode-failed-video'};document.getElementById('play').onclick=()=>{try{" +
                "v.requestVideoFrameCallback((now,m)=>{r.textContent=Number.isFinite(v.duration)&&v.duration>0&&v.videoWidth===960&&v.videoHeight===600&&m.presentedFrames>0?'decoded-video:960x600':'decode-failed-video'});" +
                "v.play().catch(()=>{r.textContent='decode-failed-video'});}catch(e){r.textContent='decode-failed-video'}};</script>";
            File.WriteAllText(page, html, new UTF8Encoding(false));
            string identity = Guid.NewGuid().ToString("N");
            var rows = new[]
            {
                new[] { "SetOperationTimeout", "\t60000" }, new[] { "EstablishSession", new Uri(page).AbsoluteUri },
                new[] { "WaitCondition", "#still\tVerification\ttext_equals/v1\t" + (invalid ? "decode-failed-still" : "decoded-still:within-960x600") },
                new[] { "ActivateTarget", "#play" },
                new[] { "WaitCondition", "#video\tVerification\ttext_equals/v1\t" + (invalid ? "decode-failed-video" : "decoded-video:960x600") },
                new[] { "EndSession", "" },
            };
            SlimRun run = decoder.Run(Steps("decoder", "decoder-run-" + identity, "decoder-test-" + identity, "decoder-attempt-" + identity, rows));
            Track(run.Launch);
            return run;
        }

        internal void Audit()
        {
            var data = Tree(_producer.DataRoot);
            var publication = Tree(_producer.PublicationRoot);
            var copy = Tree(_publication);
            var stage = Tree(_stage);
            OriginalUnchanged = Same(_sourceDataBefore, data) && Same(_sourcePublicationBefore, publication) && Hash(_producer.SettingsFile) == _policyHash;
            HealthyCopyUnchanged = Same(_copyBefore, copy);
            StageUnchanged = Same(_stageBefore, stage);
            SaveMap("source-data-after.map", _producer.DataRoot, data);
            SaveMap("source-publication-after.map", _producer.PublicationRoot, publication);
            SaveMap("healthy-publication-after.map", _publication, copy);
            SaveMap("stage-after.map", _stage, stage);
            File.WriteAllText(Path.Combine(_root, "receiving-source-membership.txt"), _data + Environment.NewLine +
                string.Join(Environment.NewLine, Directory.GetFileSystemEntries(_data)), new UTF8Encoding(false));
        }

        // [Constraint] Register the actual result before reporting. Adverse identity/normal/cleanup facts stop the
        //   case before another child, even if diagnostic I/O also fails. Normally joined exit1 controls stay legal.
        private void Track(JobLaunchResult job)
        {
            if (job == null) throw new InvalidOperationException("the owned process answered no result; no next child is admitted");
            _jobs.Add(job);
            bool safe = job.NormalCompletion && job.LauncherConsoleAttached && !job.MembershipChanged &&
                job.ChildPid > 0 && job.ChildCreatedUtc.HasValue && job.ChildExitedUtc != default(DateTime);
            string actual = job.Describe();
            Exception diagnostic = null;
            try { File.AppendAllText(Path.Combine(_root, "actual-jobs.txt"), actual + Environment.NewLine, new UTF8Encoding(false)); }
            catch (Exception reporting) { diagnostic = reporting; }
            if (!safe)
            {
                var adverse = new InvalidOperationException("owned process did not establish normal cleanup/identity; no next child is admitted: " + actual);
                if (diagnostic != null) throw new AggregateException("adverse owned process and diagnostic reporting failed", adverse, diagnostic);
                throw adverse;
            }
            if (diagnostic != null) ExceptionDispatchInfo.Capture(diagnostic).Throw();
        }

        private void SavePointers() { File.WriteAllLines(Path.Combine(_root, "retained-roots.txt"), _roots, new UTF8Encoding(false)); }
        private void SaveState()
        {
            SavePointers();
            File.WriteAllText(Path.Combine(_root, "stage-input.txt"), _stage + Environment.NewLine + _manifest + Environment.NewLine + RuntimeImage, new UTF8Encoding(false));
            File.WriteAllLines(Path.Combine(_root, "actual-jobs.txt"), _jobs.Select(job => job.Describe()), new UTF8Encoding(false));
        }

        private void SaveMap(string name, string root, Dictionary<string, string> map)
        {
            File.WriteAllLines(Path.Combine(_root, name), new[] { "root\t" + root, "entries\t" + map.Count.ToString(CultureInfo.InvariantCulture) }
                .Concat(map.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "\t" + pair.Value)), new UTF8Encoding(false));
        }

        private string NewOutput(string name) { return Path.Combine(_root, name + "-" + (++_files).ToString(CultureInfo.InvariantCulture)); }
        private string NewOwned(string prefix)
        {
            // [Constraint] A 24-character leaf at required short TEMP fits this profile's publication/stage budgets.
            string root = ShippingRuntimeCommand.NewDirectory(Path.GetTempPath().TrimEnd('\\'), 24, prefix);
            _roots.Add(root);
            try { Console.WriteLine("portable-retained-root: " + root); SavePointers(); }
            catch (Exception failure) { failure.Data["PortableReviewRetainedRoot"] = root; throw; }
            return root;
        }
        private string CopyOwned(string source, string prefix)
        {
            string copy = NewOwned(prefix);
            var before = Tree(source);
            Copy(source, copy);
            if (!Same(before, Tree(copy))) throw new IOException("the complete owned copy does not match its source: " + source + " -> " + copy);
            return copy;
        }
        private static void Copy(string source, string target)
        {
            foreach (string entry in Directory.GetFileSystemEntries(source))
            {
                FileAttributes attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("a copied tree contains a reparse point: " + entry);
                string path = Path.Combine(target, Path.GetFileName(entry));
                if ((attributes & FileAttributes.Directory) != 0) { Directory.CreateDirectory(path); Copy(entry, path); }
                else File.Copy(entry, path);
            }
        }

        private int ChangeByte(string file)
        {
            byte[] before = File.ReadAllBytes(file);
            if (before.Length == 0) throw new InvalidDataException("the selected fault file is empty");
            string saved = NewOutput("fault-original") + ".bin";
            File.Copy(file, saved);
            byte[] after = (byte[])before.Clone(); after[after.Length / 2] ^= 1;
            File.WriteAllBytes(file, after);
            byte[] actual = File.ReadAllBytes(file);
            if (actual.Length != before.Length) throw new IOException("fault changed file length");
            int count = 0; for (int i = 0; i < before.Length; i++) if (before[i] != actual[i]) count++;
            File.AppendAllText(Path.Combine(_root, "controlled-byte-faults.txt"), file + "\t" + saved + "\t" +
                (before.Length / 2).ToString(CultureInfo.InvariantCulture) + "\t" + count.ToString(CultureInfo.InvariantCulture) + Environment.NewLine, new UTF8Encoding(false));
            return count;
        }

        private static string RequiredDirectory(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value) || !Path.IsPathRooted(value)) throw new InvalidOperationException("the mandatory immutable deployment profile is missing: " + name);
            string path = Path.GetFullPath(value);
            if (!Directory.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("the stage is not an existing ordinary directory");
            return path;
        }
        private static string[] Lines(string text) { return text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries); }

        // [Constraint] the page's own-process projection, joined to the page's own sample indexes: every sample the
        //   page returned declares its recorded own-process count or that the array was missing, and each declared
        //   entry has one row whose ordinal is contiguous from zero. A row naming an index the page did not return,
        //   a count without its rows, or a row without its count, fails the read before any assertion. The rows keep
        //   their own prefixes, so the "sample " selectors above neither see nor double-count them.
        private static List<string> OwnRowsOfPage(CommandRun page, long from, string[] samples, int returned)
        {
            var kept = new List<string>();
            string[] lines = Lines(page.Output);
            for (int i = 0; i < returned; i++)
            {
                long index = from + i;
                string head = "own-processes " + index.ToString(CultureInfo.InvariantCulture) + " ";
                string declared = lines.SingleOrDefault(line => line.StartsWith(head, StringComparison.Ordinal));
                if (declared == null) throw new InvalidDataException("sample " + index + " declared no own-process count: " + page.Describe());
                string tail = declared.Substring(head.Length);
                int expected;
                if (tail == "missing") expected = -1;
                else if (!tail.StartsWith("count ", StringComparison.Ordinal) || !int.TryParse(tail.Substring("count ".Length), NumberStyles.None, CultureInfo.InvariantCulture, out expected))
                    throw new InvalidDataException("sample " + index + " has no exact own-process count: " + declared);
                string rowHead = "own-process " + index.ToString(CultureInfo.InvariantCulture) + " ";
                string[] rows = lines.Where(line => line.StartsWith(rowHead, StringComparison.Ordinal)).ToArray();
                if (expected < 0 && rows.Length != 0) throw new InvalidDataException("sample " + index + " is missing its own-process array yet has rows: " + declared);
                if (expected >= 0 && rows.Length != expected) throw new InvalidDataException("sample " + index + " declared " + expected + " own processes and rendered " + rows.Length);
                for (int r = 0; r < rows.Length; r++)
                    if (!rows[r].StartsWith(rowHead + r.ToString(CultureInfo.InvariantCulture) + " ", StringComparison.Ordinal))
                        throw new InvalidDataException("own-process ordinals are not contiguous at sample " + index + ": " + rows[r]);
                kept.Add(declared);
                kept.AddRange(rows);
            }
            foreach (string line in lines)
            {
                if (!line.StartsWith("own-process", StringComparison.Ordinal)) continue;
                if (!kept.Contains(line)) throw new InvalidDataException("an own-process row names no sample this page returned: " + line);
            }
            if (samples.Length != returned) throw new InvalidDataException("the page's sample count moved while its own rows were read");
            return kept;
        }
        internal static string Hash(string path)
        {
            using (SHA256 sha = SHA256.Create()) using (FileStream input = File.OpenRead(path))
                return string.Concat(sha.ComputeHash(input).Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
        }
        private static Dictionary<string, string> Tree(string root)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string entry in Directory.GetFileSystemEntries(root))
            {
                FileAttributes attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("a bound tree contains a reparse point: " + entry);
                string key = Path.GetFileName(entry);
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    map.Add(key + "/", "directory");
                    foreach (var pair in Tree(entry)) map.Add(key + "/" + pair.Key, pair.Value);
                }
                else map.Add(key, new FileInfo(entry).Length.ToString(CultureInfo.InvariantCulture) + ":" + Hash(entry));
            }
            return map;
        }
        private static int Changed(Dictionary<string, string> before, Dictionary<string, string> after)
        {
            return before.Keys.Union(after.Keys, StringComparer.Ordinal).Count(key => !before.ContainsKey(key) || !after.ContainsKey(key) || before[key] != after[key]);
        }
        private static bool Same(Dictionary<string, string> before, Dictionary<string, string> after) { return before != null && Changed(before, after) == 0; }
        private static string Quote(string value)
        {
            if (value.Length > 0 && value.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return value;
            var result = new StringBuilder("\""); int slashes = 0;
            foreach (char character in value)
            {
                if (character == '\\') { slashes++; continue; }
                result.Append('\\', character == '"' ? slashes * 2 + 1 : slashes); slashes = 0; result.Append(character);
            }
            return result.Append('\\', slashes * 2).Append('"').ToString();
        }
    }

    internal sealed class PortableReviewSnapshot
    {
        internal PortableReviewSnapshot(CommandRun overview, List<CommandRun> pages, List<string> lines, string pin)
        {
            Overview = overview; RowPages = pages; Lines = lines; Rows = string.Join("\r\n", lines);
            Commands = TimelineText.Commands(Rows);
            ManifestDigest = Value(overview.Output, "source manifest digest: "); FoundationDigest = Value(overview.Output, "foundation digest: ");
            SeriesFlags = pin == null ? null : pin.Split(' ');
            if (SeriesFlags != null)
            {
                if (SeriesFlags.Length != 6 || SeriesFlags[0] != "--series-count" || SeriesFlags[2] != "--series-sha256" || SeriesFlags[4] != "--series-revision") throw new InvalidDataException("unexpected public series pin shape");
                SeriesCount = long.Parse(SeriesFlags[1], CultureInfo.InvariantCulture);
            }
            Still = lines.Where(line => line.StartsWith("index ", StringComparison.Ordinal) && line.Contains(" payload Present review-copy true") && line.Contains(" use AdmittedStill ")).Select(PortableEvidenceReference.Parse).FirstOrDefault();
            Video = lines.Where(line => line.StartsWith("index ", StringComparison.Ordinal) && line.Contains(" payload Present review-copy true") && line.Contains(" use VideoOutput ")).Select(PortableEvidenceReference.Parse).SingleOrDefault();
        }
        internal CommandRun Overview;
        internal List<CommandRun> RowPages;
        internal List<CommandRun> SeriesPages = new List<CommandRun>();
        internal List<string> Lines;
        internal string Rows, ManifestDigest, FoundationDigest;
        internal List<TimelineCommand> Commands;
        internal string[] SeriesFlags;
        internal long SeriesCount;
        internal List<string> Samples = new List<string>();
        // [Constraint] every own-process row of the whole series in page order, each already joined to its own
        //   sample index by OwnRowsOfPage; a source, copy and reload comparison asserts the same list.
        internal List<string> OwnProcesses = new List<string>();
        internal PortableEvidenceReference Still, Video;
        internal string FrameDomain, FrameWindow, FrameInput, FrameWitnessDescription;
        internal long FrameStartedReceipt, FrameTimeout, FrameInteriorFrom, FrameInteriorTo, FrameReceipt;
        internal long? FrameElapsed;
        internal string FrameIntent, FrameClassification, FrameResult;
        internal List<CommandRun> FrameWindowPages = new List<CommandRun>();
        internal List<string> FrameWindowRows = new List<string>();

        // [Constraint] Public command/time and index fields only. Persisted coordinates use ObservedDuration's
        //   TimeSpan units, not the native stopwatch frequency. The middle half of the configured two-second course
        //   is strictly inside its clamped failure window; an observation after that cap is not a witness.
        internal void ObserveFrameWitness()
        {
            TimelineCommand verification = Commands.Single(command => command.Sequence == 6);
            string[] started = verification.Fact["started"].TimeFields;
            FrameDomain = started[0];
            FrameStartedReceipt = long.Parse(started[3], CultureInfo.InvariantCulture);
            FrameTimeout = long.Parse(verification.Fact["meaning"]["timeout-ticks"].Value, CultureInfo.InvariantCulture);
            FrameIntent = verification.Fact["meaning"]["intent"].Value;
            FrameClassification = verification.Fact["classification"].Value;
            FrameResult = verification.Fact["result"]["kind"].Value;
            TimelineNode elapsed = verification.Fact["result"]["observations"]["elapsed-ticks"];
            FrameElapsed = elapsed.IsNone ? (long?)null : long.Parse(elapsed.Value, CultureInfo.InvariantCulture);
            FrameInteriorFrom = checked(FrameStartedReceipt + FrameTimeout / 4);
            FrameInteriorTo = checked(FrameStartedReceipt + FrameTimeout * 3 / 4);
            var candidates = new List<string>();
            foreach (string line in Lines)
            {
                if (!line.StartsWith("index ", StringComparison.Ordinal)) continue;
                Match use = Regex.Match(line, @" use VideoInput window (\S+)(?: |$)");
                if (!use.Success || use.Groups[1].Value == "none") continue;
                Match captured = Regex.Match(line, @" captured (\S+) (?:true|false) -?[0-9]+ (-?[0-9]+) (?:Observed|Absent|Unavailable) \S+ \S+ (Point|Interval) -?[0-9]+(?: |$)");
                if (!captured.Success) throw new InvalidDataException("a public VideoInput has no exact captured fields: " + line);
                long receipt = long.Parse(captured.Groups[2].Value, CultureInfo.InvariantCulture);
                string reason = captured.Groups[1].Value != FrameDomain ? "different-domain" : captured.Groups[3].Value != "Point" ? "not-point" :
                    receipt <= FrameInteriorFrom || receipt >= FrameInteriorTo ? "outside-strict-interior" : "inside";
                candidates.Add(reason + " " + line);
                if (reason == "inside" && FrameInput == null) { FrameWindow = use.Groups[1].Value; FrameInput = line; FrameReceipt = receipt; }
            }
            FrameWitnessDescription = "command " + verification.Sequence + " domain " + FrameDomain + " started-receipt " + FrameStartedReceipt.ToString(CultureInfo.InvariantCulture) +
                " timeout-timespan-ticks " + FrameTimeout.ToString(CultureInfo.InvariantCulture) + " strict-interior " + FrameInteriorFrom.ToString(CultureInfo.InvariantCulture) + ".." + FrameInteriorTo.ToString(CultureInfo.InvariantCulture) +
                " elapsed-timespan-ticks " + (FrameElapsed.HasValue ? FrameElapsed.Value.ToString(CultureInfo.InvariantCulture) : "none") +
                Environment.NewLine + "candidates " + candidates.Count.ToString(CultureInfo.InvariantCulture) + Environment.NewLine + string.Join(Environment.NewLine, candidates) +
                Environment.NewLine + "input " + (FrameInput ?? "none") + Environment.NewLine + "window " + (FrameWindow ?? "none");
        }
        private static string Value(string text, string prefix)
        {
            return text.Split(new[] { "\r\n" }, StringSplitOptions.None).Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).Select(line => line.Substring(prefix.Length)).SingleOrDefault();
        }
    }

    internal sealed class PortableEvidenceReference
    {
        internal string[] Tokens;
        internal string IndexLine;
        internal long Length { get { return long.Parse(Tokens[7], CultureInfo.InvariantCulture); } }
        internal string Sha256 { get { return Tokens[9]; } }
        internal string Flags { get { return string.Join(" ", Tokens); } }
        internal static PortableEvidenceReference Parse(string line)
        {
            string[] tokens = line.Split(' ');
            if (tokens.Length < 11 || tokens[0] != "index" || tokens[1] != "--item-id" || tokens[3] != "--inventory-revision" || tokens[5] != "--generation" || tokens[7] != "--length" || tokens[9] != "--sha256")
                throw new InvalidDataException("the real producer's public evidence reference has an unexpected shape: " + line);
            return new PortableEvidenceReference { Tokens = tokens.Skip(1).Take(10).ToArray(), IndexLine = line };
        }
        internal PortableEvidenceReference WithSha(string sha) { var tokens = (string[])Tokens.Clone(); tokens[9] = sha; return new PortableEvidenceReference { Tokens = tokens, IndexLine = IndexLine }; }
    }

    internal sealed class PortableExport
    {
        internal PortableExport(CommandRun command, string path)
        {
            Command = command; Path = path; Exists = File.Exists(path);
            Length = Exists ? new FileInfo(path).Length : -1;
            Sha256 = Exists ? PortableReviewCase.Hash(path) : null;
        }
        internal readonly CommandRun Command;
        internal readonly string Path, Sha256;
        internal readonly bool Exists;
        internal readonly long Length;
    }

    internal sealed class PortableAbsentReads
    {
        internal CommandRun Overview, Rows, Series;
        internal PortableExport Evidence;
    }
}
