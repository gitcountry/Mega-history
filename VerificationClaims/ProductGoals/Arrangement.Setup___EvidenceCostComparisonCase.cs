// ◆ Owns one evidence-cost sample: a fresh stock runner and fixed page, post-work public reads, a neutral tail
//   rendezvous and an actual join. Records raw observations and keeps unknown resource values unchanged.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    internal sealed class EvidenceCostComparisonCase
    {
        private readonly StockRunnerCase _runner = new StockRunnerCase();
        private readonly string _sampleRoot;
        private readonly string _nonce = Guid.NewGuid().ToString("N");
        private readonly Stopwatch _reads = new Stopwatch();
        private int _readNumber;
        private bool _clockMeasured;

        internal EvidenceCostComparisonCase(string courseRoot, int index, bool videoEnabled)
        {
            VideoEnabled = videoEnabled;
            _sampleRoot = Path.Combine(courseRoot, index.ToString("00", CultureInfo.InvariantCulture) + (videoEnabled ? "-on" : "-off"));
            Directory.CreateDirectory(_sampleRoot);
            if (videoEnabled)
            {
                var terms = new List<string>(StockRunnerCase.EvidenceSettings);
                terms.Insert(terms.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
                File.WriteAllText(_runner.SettingsFile, string.Join("\n", terms) + "\n", new UTF8Encoding(false));
            }
            PageHash = Hash(File.ReadAllBytes(new Uri(_runner.Page).LocalPath));
            File.WriteAllText(Path.Combine(_sampleRoot, "inputs.txt"), "case=" + _runner.NewFile("") + "\npublication=" +
                _runner.PublicationRoot + "\nvideo=" + videoEnabled + "\npage-sha256=" + PageHash + "\nsettings-sha256=" +
                Hash(File.ReadAllBytes(_runner.SettingsFile)) + "\nstate=unqualified\n", new UTF8Encoding(false));
            File.Copy(_runner.SettingsFile, Path.Combine(_sampleRoot, "settings.txt"));
        }

        internal bool VideoEnabled { get; }
        internal string PageHash { get; }
        internal EvidenceCostExecution[] Executions { get; private set; }
        internal double EndToBeginMilliseconds { get; private set; }
        internal double DriverWorkMilliseconds { get; private set; }
        internal long ExpectedVideoLength { get; private set; }
        internal long ExportedLength { get; private set; }
        internal string ExpectedVideoHash { get; private set; }
        internal string ExportedHash { get; private set; }
        internal bool OwnedCleanupEstablished { get; private set; }

        internal SlimRun Run()
        {
            var wall = Stopwatch.StartNew();
            Task<SlimRun> driver = Task.Run(() => _runner.Run(Script()));
            SlimRun result = null;
            Exception primary = null, cleanup = null;
            try
            {
                // [Constraint] Only this flushed test report is polled during timed work. Shipping CLI observers start
                //   after B's final clock mark and Dispose; their cost is outside the measured driver interval.
                string[] report = WaitForReadTail(driver);
                string[] answers = report.Where(line => line.StartsWith("answer ", StringComparison.Ordinal))
                    .Select(line => ChildText.Decode(line.Substring(7))).ToArray();
                if (answers.Length != 15 || !answers[1].StartsWith("Mega ", StringComparison.Ordinal) ||
                    !answers[8].StartsWith("Mega ", StringComparison.Ordinal))
                    throw new InvalidDataException("the measurement tail has no two complete execution answers");
                EndToBeginMilliseconds = DriverClockObservation.MillisecondsBetween(
                    DriverClockObservation.Read(report, "A-End-replied"), DriverClockObservation.Read(report, "B-Begin-replied"));
                DriverWorkMilliseconds = DriverClockObservation.MillisecondsBetween(
                    DriverClockObservation.Read(report, "A-Begin-request-next"), DriverClockObservation.Read(report, "B-End-replied"));
                _clockMeasured = true;
                _reads.Start();
                CommandRun locate = Read("--mega-review", "locate", "--max-items", "20", "--max-bytes", "1048576");
                if (!locate.Output.StartsWith("locate: Page\r\n", StringComparison.Ordinal) ||
                    !locate.Output.Contains("traversal complete: true\r\n") || !locate.Output.Contains("continuation: none\r\n"))
                    throw new InvalidDataException("the fresh sample's public locate is incomplete: " + locate.Describe());
                Executions = new[] { Observe(locate.Output, answers[1].Substring(5), "A", 3),
                    Observe(locate.Output, answers[8].Substring(5), "B", 4) };
                if (VideoEnabled && Executions[0].Jobs.Length == 1) Export(Executions[0]);
            }
            catch (Exception error) { primary = error; }
            finally
            {
                try { File.WriteAllText(_runner.NewFile("release-measurement.txt"), _nonce, new UTF8Encoding(false)); }
                catch (Exception error) { cleanup = error; }
                try
                {
                    if (!driver.Wait(TimeSpan.FromSeconds(450))) throw new TimeoutException("the bounded measurement driver did not join");
                    result = driver.GetAwaiter().GetResult();
                    OwnedCleanupEstablished = result.Launch.CleanupConfirmed && result.Launch.LiveMembers == 0 && result.Launch.Unestablished == null;
                }
                catch (Exception error) { cleanup = cleanup == null ? error : new AggregateException(cleanup, error); }
                wall.Stop();
                try { File.WriteAllText(Path.Combine(_sampleRoot, "measurements.txt"),
                    "driver-end-to-next-begin-reply-ms=" + (_clockMeasured ? Number(EndToBeginMilliseconds) : "unestablished") + "\n" +
                    "driver-before-A-begin-to-B-end-reply-ms=" + (_clockMeasured ? Number(DriverWorkMilliseconds) : "unestablished") + "\n" +
                    "whole-harness-with-post-work-reads-and-join-ms=" + Number(wall.Elapsed.TotalMilliseconds) + "\n" +
                    "retained-data-bytes=" + Bytes(_runner.DataRoot) + "\nretained-publication-bytes=" + Bytes(_runner.PublicationRoot) + "\n" +
                    "primary=" + (primary == null ? "none" : primary.ToString()) + "\ncleanup=" + (cleanup == null ? "none" : cleanup.ToString()) + "\n",
                    new UTF8Encoding(false)); }
                catch (Exception error) { cleanup = cleanup == null ? error : new AggregateException(cleanup, error); }
            }
            if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
            if (primary != null) throw new AggregateException("measurement prerequisite failed; raw sample retained", primary);
            if (cleanup != null) throw new AggregateException("measurement owned join failed; raw sample retained", cleanup);
            return result;
        }

        private string[] WaitForReadTail(Task<SlimRun> driver)
        {
            var waited = Stopwatch.StartNew();
            while (waited.ElapsedMilliseconds < 240000)
            {
                string[] report = Shared(_runner.NewFile("slim-report-1.txt")).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                if (report.Any(line => line.StartsWith("driver-clock " + ChildText.Encode("ready-for-reads") + " ", StringComparison.Ordinal))) return report;
                if (driver.IsCompleted) throw new InvalidDataException("driver ended before the measurement read tail: " + driver.GetAwaiter().GetResult().Describe());
                Thread.Sleep(100);
            }
            throw new TimeoutException("the measurement read-tail prerequisite was not established");
        }

        private EvidenceCostExecution Observe(string located, string execution, string label, int expectedCommands)
        {
            string[] bindings = Lines(located).Where(line => line.StartsWith("execution " + execution + " ", StringComparison.Ordinal)).ToArray();
            if (bindings.Length != 1) throw new InvalidDataException("public locate must uniquely bind " + execution);
            string activation = bindings[0].Split(' ')[2];
            string waitReport = Path.Combine(_sampleRoot, label + "-final-wait.txt");
            Read("--mega-final-wait", "--execution", execution, activation, "--timeout-seconds", "45", "--poll-ms", "500", "--report-file", waitReport);
            if (!File.ReadAllText(waitReport).Contains("readiness: Published")) throw new InvalidDataException("the execution did not publish: " + waitReport);
            CommandRun overview = Review(execution, activation, "overview");
            if (!overview.Output.StartsWith("overview: Found\r\n", StringComparison.Ordinal) || !overview.Output.Contains("final: true\r\n"))
                throw new InvalidDataException("no final public overview: " + overview.Describe());
            var rows = new StringBuilder();
            string after = null;
            int unknown = 0;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            do
            {
                var args = new List<string> { "--max-items", "100" };
                if (after != null) args.AddRange(new[] { "--after", after });
                CommandRun page = Review(execution, activation, "rows", args.ToArray());
                if (!page.Output.StartsWith("rows: Found\r\n", StringComparison.Ordinal) || !page.Output.Contains("final: true\r\n"))
                    throw new InvalidDataException("no final public rows: " + page.Describe());
                unknown += int.Parse(One(page.Output, "unknown excluded: "), CultureInfo.InvariantCulture);
                rows.Append(page.Output);
                string continuation = One(page.Output, "continuation: ");
                after = continuation == "none" ? null : continuation.StartsWith("--after ", StringComparison.Ordinal) ? continuation.Substring(8) : throw new InvalidDataException("invalid rows continuation");
                if (after != null && !seen.Add(after)) throw new InvalidDataException("rows continuation made no progress");
            } while (after != null);
            string pin = One(overview.Output, "series: ");
            string[] flags = pin.Split(' ');
            if (flags.Length != 6 || flags[0] != "--series-count" || flags[2] != "--series-sha256" || flags[4] != "--series-revision")
                throw new InvalidDataException("the final resource series has no qualified public pin");
            long count = long.Parse(flags[1], CultureInfo.InvariantCulture), from = 0;
            int own = 0;
            bool exhausted;
            do
            {
                var args = new List<string>(flags);
                args.AddRange(new[] { "--from-index", from.ToString(CultureInfo.InvariantCulture), "--max-items", "100" });
                CommandRun page = Review(execution, activation, "series", args.ToArray());
                if (!page.Output.StartsWith("series: Read\r\n", StringComparison.Ordinal)) throw new InvalidDataException("the pinned resource page did not read");
                Match header = Regex.Match(page.Output, @"(?m)^total: ([0-9]+), exhausted: (true|false), returned: ([0-9]+)\r?$");
                if (!header.Success || long.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture) != count) throw new InvalidDataException("resource series total changed");
                string[] samples = Lines(page.Output).Where(line => line.StartsWith("sample ", StringComparison.Ordinal)).ToArray();
                if (int.Parse(header.Groups[3].Value, CultureInfo.InvariantCulture) != samples.Length) throw new InvalidDataException("series returned count differs from samples");
                for (int i = 0; i < samples.Length; i++)
                    if (!samples[i].StartsWith("sample " + (from + i).ToString(CultureInfo.InvariantCulture) + " ", StringComparison.Ordinal)) throw new InvalidDataException("resource sample indexes are not contiguous");
                own += Lines(page.Output).Count(line => line.StartsWith("own-processes ", StringComparison.Ordinal));
                exhausted = header.Groups[2].Value == "true";
                if (!exhausted && samples.Length == 0) throw new InvalidDataException("resource series made no progress");
                from += samples.Length;
            } while (!exhausted);
            var timings = new StringBuilder("sequence\tcommand\tprovider-elapsed-ticks\n");
            foreach (TimelineCommand command in TimelineText.Commands(rows.ToString()))
            {
                TimelineNode elapsed = command.Fact["result"].IsNone ? TimelineNode.None : command.Fact["result"]["observations"]["elapsed-ticks"];
                timings.Append(command.Sequence).Append('\t').Append(command.Fact["meaning"]["command"].Value).Append('\t')
                    .Append(elapsed.IsNone ? "unavailable" : elapsed.Value).Append('\n');
            }
            File.WriteAllText(Path.Combine(_sampleRoot, label + "-provider-timings.tsv"), timings.ToString(), new UTF8Encoding(false));
            return new EvidenceCostExecution(execution, activation, overview.Output, rows.ToString(), count, from, own, unknown, expectedCommands);
        }

        private void Export(EvidenceCostExecution execution)
        {
            string[] fields = execution.Jobs[0].Split(' ');
            if (fields.Length != 17 || fields[6] != "output" || fields[7] != "--item-id" || fields[9] != "--inventory-revision" ||
                fields[11] != "--generation" || fields[13] != "--length" || fields[15] != "--sha256") throw new InvalidDataException("no qualified video reference");
            ExpectedVideoLength = long.Parse(fields[14], CultureInfo.InvariantCulture);
            ExpectedVideoHash = fields[16];
            if (ExpectedVideoLength > 23592960) throw new InvalidDataException("the measurement's short video exceeds its one-read export prerequisite");
            var args = new List<string>(fields.Skip(7));
            string output = Path.Combine(_sampleRoot, "video.mp4");
            args.AddRange(new[] { "--offset", "0", "--max-bytes", "23592960", "--out-file", output });
            Review(execution.Execution, execution.Activation, "evidence", args.ToArray());
            byte[] bytes = File.ReadAllBytes(output);
            ExportedLength = bytes.LongLength;
            ExportedHash = Hash(bytes);
        }

        private CommandRun Review(string execution, string activation, string view, params string[] extra)
        {
            var args = new List<string> { "--mega-review", view, "--execution", execution, activation };
            args.AddRange(extra);
            return Read(args.ToArray());
        }

        private CommandRun Read(params string[] arguments)
        {
            long remaining = 150000 - _reads.ElapsedMilliseconds;
            if (remaining <= 0) throw new TimeoutException("post-work measurement reads exceeded their course bound");
            string prefix = Path.Combine(_sampleRoot, "read-" + (++_readNumber).ToString("000", CultureInfo.InvariantCulture));
            string command = Quote(_runner.RuntimeImage) + " " + string.Join(" ", arguments.Select(Quote));
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(command, _sampleRoot, _runner.CompleteEnvironment(), prefix + ".out", prefix + ".err", (int)Math.Min(60000, remaining));
            var run = new CommandRun(launch, Shared(prefix + ".out"), Shared(prefix + ".err"));
            File.WriteAllText(prefix + ".command.txt", command + "\n" + launch.Describe(), new UTF8Encoding(false));
            if (!launch.NormalCompletion || launch.ExitCode != 0) throw new InvalidDataException("measurement public read failed: " + run.Describe());
            return run;
        }

        internal void RecordQualified()
        {
            File.WriteAllText(Path.Combine(_sampleRoot, "qualified.txt"), "functional sample qualified; no numeric budget verdict\n");
        }

        private string[] Script()
        {
            return new[]
            {
                StockRunnerCase.Step("make"), StockRunnerCase.Step("observe-clock", "A-Begin-request-next"),
                StockRunnerCase.Step("call", "BeginExecution", "1", "", "cost-a", "cost-run-a", "cost-test-a", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "A", "1", "Session", "SetOperationTimeout", "\t2000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "A", "2", "Session", "EstablishSession", _runner.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "A", "3", "Session", "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "EndExecution"), StockRunnerCase.Step("observe-clock", "A-End-replied"), StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("make-as", "successor"),
                StockRunnerCase.Step("call-as", "successor", "BeginExecution", "1", "", "cost-b", "cost-run-b", "cost-test-b", "", "", ""),
                StockRunnerCase.Step("observe-clock", "B-Begin-replied"),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "B", "1", "Session", "SetOperationTimeout", "\t2000"),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "B", "2", "Session", "EstablishSession", _runner.Page),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "B", "3", "Session", "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "B", "4", "Session", "EndSession", ""),
                StockRunnerCase.Step("call-as", "successor", "EndExecution"), StockRunnerCase.Step("observe-clock", "B-End-replied"),
                StockRunnerCase.Step("call-as", "successor", "Dispose"), StockRunnerCase.Step("observe-clock", "ready-for-reads"),
                StockRunnerCase.Step("await-marker", _runner.NewFile("release-measurement.txt"), _nonce, "180000"),
            };
        }

        private static IEnumerable<string> Lines(string text) { return text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries); }
        private static string One(string text, string prefix) { return Lines(text).Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).Select(line => line.Substring(prefix.Length)).Single(); }
        private static string Shared(string path)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }
        private static string Quote(string value)
        {
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char character in value)
            {
                if (character == '\\') { slashes++; continue; }
                text.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                text.Append(character);
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }
        private static string Number(double value) { return value.ToString("R", CultureInfo.InvariantCulture); }
        private static long Bytes(string root) { return Directory.GetFiles(root, "*", SearchOption.AllDirectories).Sum(path => new FileInfo(path).Length); }
        private static string Hash(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create()) return string.Concat(hash.ComputeHash(bytes).Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }

    internal sealed class EvidenceCostExecution
    {
        internal EvidenceCostExecution(string execution, string activation, string overview, string rows, long seriesCount,
            long sampleRows, int ownProjectionRows, int unknownExcluded, int expectedCommands)
        {
            Execution = execution; Activation = activation; Overview = overview; Rows = rows; SeriesCount = seriesCount;
            SampleRows = sampleRows; OwnProjectionRows = ownProjectionRows; UnknownExcluded = unknownExcluded; ExpectedCommands = expectedCommands;
            Jobs = rows.Split(new[] { "\r\n" }, StringSplitOptions.None).Where(line => line.StartsWith("job ", StringComparison.Ordinal)).ToArray();
        }
        internal string Execution { get; }
        internal string Activation { get; }
        internal string Overview { get; }
        internal string Rows { get; }
        internal long SeriesCount { get; }
        internal long SampleRows { get; }
        internal int OwnProjectionRows { get; }
        internal int UnknownExcluded { get; }
        internal int ExpectedCommands { get; }
        internal string[] Jobs { get; }
    }
}
