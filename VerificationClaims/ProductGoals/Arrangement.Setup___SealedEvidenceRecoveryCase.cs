// ◆ Owns the fresh stock still/series corpus and the bounded damaged-head recovery encounter, exact restoration
//   and diagnostic retention for one preservation case.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.ProductGoals
{
    internal sealed class SealedEvidenceRecoveryCase
    {
        private readonly StockRunnerCase _live = new StockRunnerCase();
        private readonly string _tag = Guid.NewGuid().ToString("N");
        private readonly StringBuilder _journal = new StringBuilder();
        private LocatedExecution _execution;
        private Dictionary<string, string> _baseline;
        private byte[] _originalHead;
        private string _head, _authority;
        private bool _restoreNeeded, _breakObserved;
        private FileOpenOplock _oplock;
        private FileStream _probe;
        private Task<CommandRun> _worker;
        private Stopwatch _scope;

        internal bool EncounterEstablished { get; private set; }
        internal bool FaultSnapshotPreserved { get; private set; }
        internal bool RestoredSnapshotPreserved { get; private set; }
        internal SealedEvidenceRead FaultedCorpus { get; private set; }
        internal string Journal { get { return _journal.ToString(); } }

        // [Constraint] StockRunnerCase retains the complete case and publication roots. Every partial live gate,
        //   restored-head duty and worker task belongs here even when setup or the assertion throws. Cleanup errors
        //   are added to the primary; no failed root is deleted and no timed-out task is reported joined.
        internal static void WithCase(Action<SealedEvidenceRecoveryCase> body)
        {
            SealedEvidenceRecoveryCase subject = null;
            Exception failure = null;
            try
            {
                subject = new SealedEvidenceRecoveryCase();
                subject.Note("case data=" + subject._live.DataRoot + " publication=" + subject._live.PublicationRoot);
                body(subject);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                if (subject != null)
                {
                    var errors = new List<Exception>();
                    subject.Cleanup(errors);
                    if (errors.Count != 0)
                    {
                        if (failure != null) errors.Insert(0, failure);
                        failure = new AggregateException("preservation case and independent cleanup", errors);
                    }
                    if (failure != null) failure.Data["H03CaseRoot"] = subject._live.NewFile("");
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        internal SlimRun Produce()
        {
            var terms = new List<string>(StockRunnerCase.EvidenceSettings);
            terms.Insert(terms.Count - 1, "obligation=VerificationStills,Required,run");
            terms.Insert(terms.Count - 1, "obligation=ResourceSeries,Required,run");
            File.WriteAllText(_live.SettingsFile, string.Join("\n", terms) + "\n", new UTF8Encoding(false));
            Note("policy sha256=" + HashFile(_live.SettingsFile));
            SlimRun run = _live.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-" + _tag, "", "invoke-" + _tag,
                    "runner-" + _tag, "script-" + _tag, "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Preservation", "1", "Session",
                    "SetOperationTimeout", "\t60000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Preservation", "2", "Session",
                    "EstablishSession", _live.Page),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Preservation", "3", "Session",
                    "SetOperationTimeout", "\t2000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Preservation", "4", "Session",
                    "WaitCondition", "#greeting\tVerification\ttext_equals/v1\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Preservation", "5", "Session", "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Note("producer " + run.Describe());
            Need(run.Launch.NormalCompletion && run.Launch.LauncherConsoleAttached && run.RunnerExit == "0"
                && run.Transport == null && run.Drained, "producer did not complete normally");
            Need(run.Observations.Length == 1 && run.Observations[0].Members.Any(m =>
                string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase)),
                "no actual owned pinned Chrome observation");
            Need(run.Observations[0].Members.Any(m =>
                string.Equals(m.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase)),
                "no actual owned private runtime observation");
            Located located = _live.Locate();
            Check(located.Run);
            _execution = located.ByReferences("run runner-" + _tag + ", test script-" + _tag + ", attempt attempt-" + _tag);
            Need(located.Executions.Count == 1 && _execution != null, "fresh corpus has no exact unique execution");
            Need(run.Answers.Length == 9 && run.Answers[1] == "Mega " + _execution.ExecutionId,
                "the produced execution differs from the exact located binding");
            string directory = Path.Combine(_live.DataRoot, FoldExecution(_execution.ExecutionId));
            _head = Path.Combine(directory, "inventory", "head");
            _authority = Path.Combine(directory, "authority.lock");
            Note("binding execution=" + _execution.ExecutionId + " activation=" + _execution.ActivationId);
            string report = _live.NewFile("preservation-final-wait.txt");
            CommandRun wait = _live.Command("--mega-final-wait", "--report-file", report, "--execution",
                _execution.ExecutionId, _execution.ActivationId, "--timeout-seconds", "45", "--poll-ms", "500");
            Check(wait);
            Need(File.Exists(report) && File.ReadAllText(report).Contains("readiness: Published"),
                "fresh corpus did not become Published");
            return run;
        }

        // [Constraint] These are real fresh shipped reads. A still must be Present, copied and entirely exported to
        //   a new file under its exact public reference; a nonempty pinned series must be paged to exhaustion.
        internal SealedEvidenceRead ReadCorpus(string label)
        {
            Need(_execution != null, "no produced execution");
            CommandRun overview = Review("overview");
            Need(overview.Output.Contains("overview: Found\r\nfinal: true\r\n")
                && overview.Output.Contains("readiness: Published") && overview.Output.Contains(", policy Resolved"),
                "corpus is not a final resolved publication");
            string spine = OneLine(overview.Output, "spine: ");
            Need(spine.StartsWith("spine: execution " + _execution.ExecutionId + ", references "
                + _execution.References + ", terminal ", StringComparison.Ordinal)
                && spine.Contains(" Failed, completeness "), "public spine lost the produced execution or failed terminal");
            Need(Digest(OneLine(overview.Output, "source manifest digest: ").Substring("source manifest digest: ".Length))
                && Digest(OneLine(overview.Output, "foundation digest: ").Substring("foundation digest: ".Length)),
                "published source/foundation digests are absent or malformed");
            string[] pin = OneLine(overview.Output, "series: --series-count ").Substring("series: ".Length).Split(' ');
            Need(pin.Length == 6 && pin[0] == "--series-count" && pin[2] == "--series-sha256"
                && pin[4] == "--series-revision" && Digest(pin[3]), "published series pin is incomplete");
            long total = Number(pin[1]);
            Need(total > 0, "fresh corpus has an empty series");
            var rows = new StringBuilder();
            string after = null;
            var continuations = new HashSet<string>(StringComparer.Ordinal);
            do
            {
                CommandRun page = after == null ? Review("rows", "--max-items", "100")
                    : Review("rows", "--max-items", "100", "--after", after);
                Need(page.Output.Contains("rows: Found\r\nfinal: true\r\n"), "rows are not a final page");
                foreach (string line in Lines(page.Output))
                    if (line.StartsWith("timeline ", StringComparison.Ordinal) || line.StartsWith("index ", StringComparison.Ordinal)
                        || line.StartsWith("job ", StringComparison.Ordinal) || line.StartsWith("trigger ", StringComparison.Ordinal)
                        || line.StartsWith("gap ", StringComparison.Ordinal)) rows.AppendLine(line);
                string next = OneLine(page.Output, "continuation: ").Substring("continuation: ".Length);
                after = next == "none" ? null : next.StartsWith("--after ", StringComparison.Ordinal)
                    ? next.Substring("--after ".Length) : throw new InvalidDataException("unknown rows continuation");
                if (after != null) Need(continuations.Add(after), "rows continuation did not progress");
            } while (after != null);

            var payloads = new StringBuilder();
            int stills = 0;
            foreach (string row in Lines(rows.ToString()))
            {
                if (!row.StartsWith("index --item-id ", StringComparison.Ordinal) || !row.Contains(" use AdmittedStill ")) continue;
                Need(row.Contains(" payload Present review-copy true"), "an admitted still is not a present review copy");
                string[] tokens = row.Split(' ');
                Need(tokens.Length > 11 && tokens[3] == "--inventory-revision" && tokens[5] == "--generation"
                    && tokens[7] == "--length" && tokens[9] == "--sha256", "still reference has an unknown shape");
                long length = Number(tokens[8]);
                Need(length > 0 && length <= 196608, "still has no whole bounded JPEG payload");
                string path = _live.NewFile(label + "-still-" + stills.ToString(CultureInfo.InvariantCulture) + ".jpg");
                Need(!File.Exists(path) && !Directory.Exists(path), "export destination already exists");
                string[] flags = tokens.Skip(1).Take(10).Concat(new[] { "--offset", "0", "--max-bytes",
                    length.ToString(CultureInfo.InvariantCulture), "--out-file", path }).ToArray();
                CommandRun exported = Review("evidence", flags);
                Need(exported.Output.Contains("evidence: Bytes") && File.Exists(path)
                    && new FileInfo(path).Length == length && HashFile(path) == tokens[10], "whole still export was not Written exactly");
                payloads.AppendLine(string.Join(" ", tokens.Skip(1).Take(10)) + " exported=" + HashFile(path));
                stills++;
            }
            Need(stills > 0, "fresh corpus has no qualified nonempty admitted still");

            var series = new StringBuilder();
            long index = 0;
            while (index < total)
            {
                CommandRun page = Review("series", new[] { "--from-index", index.ToString(CultureInfo.InvariantCulture),
                    "--max-items", "128" }.Concat(pin).ToArray());
                Need(page.Output.StartsWith("series: Read\r\n", StringComparison.Ordinal), "pinned series read failed");
                string tally = OneLine(page.Output, "total: ");
                string[] counts = tally.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                Need(counts.Length == 6 && Number(counts[1]) == total, "series count changed");
                bool exhausted = counts[3] == "true";
                int count = 0;
                foreach (string sample in Lines(page.Output).Where(s => s.StartsWith("sample ", StringComparison.Ordinal)))
                {
                    string[] fields = sample.Split(' ');
                    Need(fields.Length > 2 && Number(fields[1]) == index + count && fields[2] != "none",
                        "series indexes or sample presence are incomplete");
                    series.AppendLine(sample);
                    count++;
                }
                Need(count > 0 && Number(counts[5]) == count && index + count <= total,
                    "series page made no exact progress");
                index += count;
                Need(exhausted == (index == total), "series exhaustion contradicts the exact pin");
            }
            var read = new SealedEvidenceRead(overview.Output, rows.ToString(), series.ToString(), payloads.ToString(), stills, total);
            File.WriteAllText(_live.NewFile(label + "-public-snapshot.txt"), read.Identity, new UTF8Encoding(false));
            Note(label + " stills=" + stills + " samples=" + total + " public-sha256=" + HashBytes(Encoding.UTF8.GetBytes(read.Identity)));
            return read;
        }

        internal CommandRun RunHealthyWorker()
        {
            CommandRun run = _live.Command("--mega-shared-worker", _live.DataRoot, _execution.ExecutionId, _execution.ActivationId);
            Check(run);
            return run;
        }

        internal void FreezeSource()
        {
            _baseline = Snapshot(true);
            Need(_baseline.ContainsKey("inventory/head") && _baseline.ContainsKey("inventory/log")
                && _baseline.ContainsKey("inventory/series") && _baseline.ContainsKey("history/head"),
                "closed source snapshot is missing committed truth");
            SaveSnapshot("closed-source", _baseline);
        }

        // [Constraint] Establish the worker's actual open and first free authority before starting any public reader.
        //   The exact bad head remains installed through those readers; sealed publication may serve them but cannot
        //   make dispatch's inventory census clean. Restore before joining the same worker's healthy idle course.
        internal CommandRun EncounterCorruptHead()
        {
            Need(_baseline != null, "no closed source baseline");
            CalibrateAuthority();
            _originalHead = File.ReadAllBytes(_head);
            Need(_originalHead.Length > 0, "inventory head is empty");
            byte[] bad = new byte[_originalHead.Length];
            Array.Copy(_originalHead, bad, bad.Length);
            bad[0] ^= 1;
            File.WriteAllBytes(_live.NewFile("original-inventory-head.bin"), _originalHead);
            File.WriteAllBytes(_live.NewFile("fault-inventory-head.bin"), bad);
            _restoreNeeded = true;
            ReplaceHead(bad);
            Need(File.ReadAllBytes(_head).SequenceEqual(bad), "bad head was not installed exactly");
            Note("fault head sha256=" + HashBytes(bad) + " original=" + HashBytes(_originalHead));
            _oplock = FileOpenOplock.Open(_head);
            _scope = Stopwatch.StartNew();
            _worker = Task.Run(() => _live.Command("--mega-shared-worker", _live.DataRoot,
                _execution.ExecutionId, _execution.ActivationId));
            _breakObserved = _oplock.WaitBreak(TimeSpan.FromSeconds(10));
            Need(_breakObserved, "no actual held head-open notification");
            Need(HeldByOther(), "authority was not held while the head open was stopped");
            Note("head-open-held authority=sharing32 elapsed-ms=" + _scope.ElapsedMilliseconds);
            Need(_scope.ElapsedMilliseconds < 20000, "held observation exceeded the unchanged reconciliation cut");
            Dictionary<string, string> held = Snapshot(false);
            EqualSnapshot(WithoutHead(_baseline), held, "held-source");
            CloseOplock();
            while (_probe == null && _scope.ElapsedMilliseconds < 20000)
            {
                try { _probe = OpenAuthority(); }
                catch (IOException busy) when (busy.HResult == unchecked((int)0x80070020)) { Thread.Sleep(10); }
            }
            Need(_probe != null && _scope.ElapsedMilliseconds < 20000, "no first known-free authority scope inside the cut");
            Note("authority-free-pinned elapsed-ms=" + _scope.ElapsedMilliseconds);
            EncounterEstablished = true;
            var expected = new Dictionary<string, string>(_baseline, StringComparer.Ordinal);
            expected["inventory/head"] = bad.Length.ToString(CultureInfo.InvariantCulture) + " " + HashBytes(bad);
            Dictionary<string, string> faulted = Snapshot(true);
            SaveSnapshot("fault-source", faulted);
            EqualSnapshot(expected, faulted, "fault-source");
            FaultSnapshotPreserved = true;
            CloseProbe();
            FaultedCorpus = ReadCorpus("faulted");
            Need(File.ReadAllBytes(_head).SequenceEqual(bad), "fault head changed during the qualified public reads");
            Dictionary<string, string> readWhileFaulted = Snapshot(true);
            SaveSnapshot("fault-public-read-source", readWhileFaulted);
            EqualSnapshot(expected, readWhileFaulted, "fault-public-read-source");
            RestoreHead();
            CommandRun run = JoinWorker();
            Check(run);
            VerifyRestoredSource("restored");
            return run;
        }

        internal void VerifyRestoredSource(string label)
        {
            Need(_baseline != null && !_restoreNeeded, "source restoration is still owed");
            Dictionary<string, string> restored = Snapshot(true);
            SaveSnapshot(label + "-source", restored);
            EqualSnapshot(_baseline, restored, label + "-source");
            RestoredSnapshotPreserved = true;
        }

        // [Constraint] Calibration is on this exact real lock before the adverse worker: FREE, exact sharing32
        //   against a known owned exclusive handle, then FREE. Other errors and an absent file never mean HELD.
        private void CalibrateAuthority()
        {
            using (OpenAuthority()) { Note("calibration free-before"); }
            using (FileStream calibrator = OpenAuthority())
            {
                Need(HeldByOther(), "probe missed the known exclusive calibrator");
                Note("calibration held=sharing32");
            }
            using (OpenAuthority()) { Note("calibration free-after"); }
        }

        private FileStream OpenAuthority()
        {
            return new FileStream(_authority, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        private bool HeldByOther()
        {
            try { using (OpenAuthority()) { return false; } }
            catch (IOException busy) when (busy.HResult == unchecked((int)0x80070020)) { return true; }
        }

        private Dictionary<string, string> Snapshot(bool head)
        {
            var snapshot = new Dictionary<string, string>(StringComparer.Ordinal);
            string execution = Path.Combine(_live.DataRoot, FoldExecution(_execution.ExecutionId));
            foreach (string part in new[] { "history", "inventory", "publication" })
            {
                string root = part == "publication" ? _live.PublicationRoot : Path.Combine(execution, part);
                Need(Directory.Exists(root), "missing snapshot directory " + root);
                foreach (string path in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    string key = part + "/" + path.Substring(root.Length + 1).Replace('\\', '/');
                    if (!head && key == "inventory/head") continue;
                    snapshot.Add(key, new FileInfo(path).Length.ToString(CultureInfo.InvariantCulture) + " " + HashFile(path));
                }
            }
            return snapshot;
        }

        private static Dictionary<string, string> WithoutHead(Dictionary<string, string> snapshot)
        {
            var copy = new Dictionary<string, string>(snapshot, StringComparer.Ordinal);
            copy.Remove("inventory/head");
            return copy;
        }

        private static string SnapshotText(Dictionary<string, string> snapshot)
        {
            return string.Join("\n", snapshot.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + " " + p.Value)) + "\n";
        }

        private void EqualSnapshot(Dictionary<string, string> expected, Dictionary<string, string> actual, string stage)
        {
            Need(SnapshotText(expected) == SnapshotText(actual), stage + " changed sealed accepted bytes or paths");
        }

        private void SaveSnapshot(string label, Dictionary<string, string> snapshot)
        {
            File.WriteAllText(_live.NewFile(label + "-files.txt"), SnapshotText(snapshot), new UTF8Encoding(false));
        }

        // [Constraint] Restore uses exact saved bytes, never decoding/re-encoding a private format or changing a
        //   source digest. The temporary is uniquely owned, flushed and retained on failure; replacement is atomic.
        private void ReplaceHead(byte[] bytes)
        {
            string temporary = _live.NewFile("head-replacement-" + Guid.NewGuid().ToString("N") + ".bin");
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.WriteThrough))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
            File.Replace(temporary, _head, null);
        }

        private void RestoreHead()
        {
            if (!_restoreNeeded) return;
            ReplaceHead(_originalHead);
            Need(File.ReadAllBytes(_head).SequenceEqual(_originalHead), "original head restoration is unestablished");
            _restoreNeeded = false;
            Note("original-head-restored sha256=" + HashBytes(_originalHead));
        }

        private void CloseProbe()
        {
            if (_probe == null) return;
            _probe.Dispose();
            _probe = null;
        }

        private void CloseOplock()
        {
            if (_oplock == null) return;
            _oplock.Close();
            _oplock = null;
        }

        // [Constraint] StockRunnerCase keeps the worker's 60 s Job bound. This 90 s wait observes that launch call
        //   including its independent containment/cleanup tail; it grants the worker no additional execution budget.
        private CommandRun JoinWorker()
        {
            Need(_worker != null, "no owned worker task");
            Need(_worker.Wait(TimeSpan.FromSeconds(90)), "worker task did not join; containment/cleanup remains unestablished");
            Task<CommandRun> finished = _worker;
            _worker = null;
            CommandRun run = finished.GetAwaiter().GetResult();
            Note("worker " + run.Describe() + " stdout=" + run.Output);
            return run;
        }

        private void Cleanup(List<Exception> errors)
        {
            if (_oplock != null && !_breakObserved)
                errors.Add(new IOException("unbroken oplock request-memory completion is unestablished after close"));
            try { CloseOplock(); } catch (Exception close) { errors.Add(close); }
            try { RestoreHead(); } catch (Exception restore) { errors.Add(restore); }
            try { CloseProbe(); } catch (Exception close) { errors.Add(close); }
            if (_worker != null)
            {
                try { Check(JoinWorker()); } catch (Exception join) { errors.Add(join); }
            }
            try { Note("cleanup errors=" + errors.Count + " restore-owed=" + _restoreNeeded); }
            catch (Exception report) { errors.Add(report); }
        }

        private CommandRun Review(string view, params string[] flags)
        {
            string[] args = new[] { "--mega-review", view, "--execution", _execution.ExecutionId,
                _execution.ActivationId }.Concat(flags).ToArray();
            CommandRun run = _live.Command(args);
            Check(run);
            return run;
        }

        private void Check(CommandRun run)
        {
            Note("command " + run.Launch.Describe());
            Need(run.Launch.NormalCompletion && run.Launch.LauncherConsoleAttached && run.Launch.ExitCode == 0
                && run.Launch.ChildPid > 0 && run.Launch.ChildCreatedUtc.HasValue, run.Describe());
        }

        private void Note(string message)
        {
            _journal.AppendLine(message);
            File.AppendAllText(_live.NewFile("preservation-journal.txt"), message + "\n", new UTF8Encoding(false));
            Console.WriteLine("H03 " + message);
        }

        private void Need(bool established, string message)
        {
            if (!established) throw new InvalidDataException(message + "\n" + Journal);
        }

        private static string[] Lines(string text)
        {
            return text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static string OneLine(string text, string prefix)
        {
            string[] found = Lines(text).Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (found.Length != 1) throw new InvalidDataException("expected one public line: " + prefix);
            return found[0];
        }

        private static long Number(string text)
        {
            return long.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        private static bool Digest(string text)
        {
            return text.Length == 64 && text.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f');
        }

        private static string FoldExecution(string text)
        {
            char[] chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++) if (chars[i] >= 'A' && chars[i] <= 'Z') chars[i] = (char)(chars[i] + ('a' - 'A'));
            return new string(chars);
        }

        private static string HashFile(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (SHA256 hash = SHA256.Create()) return Hex(hash.ComputeHash(file));
        }

        private static string HashBytes(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create()) return Hex(hash.ComputeHash(bytes));
        }

        private static string Hex(byte[] bytes)
        {
            return string.Concat(bytes.Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }

    internal sealed class SealedEvidenceRead
    {
        internal SealedEvidenceRead(string overview, string rows, string series, string payloads, int stillCount, long seriesCount)
        {
            Rows = rows;
            StillCount = stillCount;
            SeriesCount = seriesCount;
            Identity = overview + rows + series + payloads;
        }
        internal string Rows { get; }
        internal string Identity { get; }
        internal int StillCount { get; }
        internal long SeriesCount { get; }
    }
}
