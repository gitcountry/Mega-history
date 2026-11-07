//◆ Drives actual stock Slim exchanges and records neutral observed answers and owned members.
//◆ Best-known arts: protocol testing; bounded structured cleanup.
//◇ Minimal sufficiency: One driver keeps course oracles out of transport mechanics.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    //◆ All actions share one caller-chosen steps budget (300000ms default); answers240s, then
    //◆  exit30s/stderr5s/drain60s run after it, independent of its value.
    //◆ Transport fault stops without replay/bye; flush known answers, identities, exits and drain facts.
    //◆ Exact nonce marker uses remaining cut; own driver clocks never name product occurrence times.
    //◆ Only explicit product actions construct owed schema observers; neutral transport stays independent.
    //◆ Kill only birth/image/owned-member matched handle; preserve its pin through later calls and cleanup.
    //◆ A host's own end is awaited on its pinned handle and reported observed or still running, never inferred
    //◆  from absence, and that wait ends nothing.
    //◆ ChildText keeps null distinct; actual encoder/parser defines the finite step/report grammar.
    internal static class SlimSteps
    {
        private const string Instance = "mega";
        private const string FixtureType = "Mega.Automation.RunnerIntegration.Mega";
        private const int StepsBudgetMs = 300000;
        private const int AnswerBoundMs = 240000;
        private const int RunnerExitBoundMs = 30000;
        private const int ErrorReadBoundMs = 5000;
        private const int DrainBoundMs = 60000;
        private const int MarkerPollMs = 50;

        internal static int Run(string runnerImage, string fixtureAssembly, string stepsPath, string reportPath)
        {
            return Run(runnerImage, fixtureAssembly, stepsPath, reportPath, StepsBudgetMs);
        }

        //◆ As Run, but with this caller's own explicit steps budget instead of the default StepsBudgetMs.
        //◆  The same one Stopwatch still gates every pause/marker/observer/exchange through Left, never
        //◆  refreshed per action; AnswerBoundMs/RunnerExitBoundMs/ErrorReadBoundMs/DrainBoundMs are unchanged.
        internal static int Run(string runnerImage, string fixtureAssembly, string stepsPath, string reportPath, int stepsBudgetMs)
        {
            string[] steps = File.ReadAllLines(stepsPath);
            string workersPath, afterPath;
            bool armed = NextTestReleaseObservation.TryParseAfterRunner(steps, out workersPath, out afterPath);
            var start = new ProcessStartInfo(runnerImage, "-r fitSharp.Slim.Service.Runner " + Quote(fixtureAssembly) + " 1")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(runnerImage),
            };
            using (var report = new ReportLines(reportPath))
            {
                using (var hostWatch = new WatchedHostExit(report.Add))
                using (var exitedMember = new ExitedMemberPin())
                using (var awaitedHost = new AwaitedHostPin())
                using (Process runner = Process.Start(start))
                {
                    var budget = Stopwatch.StartNew();
                    using (var nextRelease = NextTestReleaseObservation.IsNeeded(steps) ? new NextTestReleaseObservation(runner.Id, runnerImage, () => Left(budget, stepsBudgetMs, int.MaxValue), report.Add) : null)
                    using (var heldPayload = HeldPayloadWorkerInterruption.IsNeeded(steps) ? new HeldPayloadWorkerInterruption(runner.Id, runnerImage, () => Left(budget, stepsBudgetMs, int.MaxValue), report.Add, (image, mode, ownedRoot) => KillObservedWorker(image, mode, ownedRoot, exitedMember)) : null)
                    {
                        Exception primary = null;
                        string fault = null;
                        bool runnerKilled = false;
                        bool exited = false;
                        int? exitCode = null;
                        try
                        {
                            if (armed) report.Add(NextTestReleaseObservation.ArmedLine(workersPath, afterPath));
                            Task<string> errors = runner.StandardError.ReadToEndAsync();
                            report.Add("runner " + Number(runner.Id) + " " + Number(CreatedTicks(runner.Handle)));
                            Stream input = runner.StandardInput.BaseStream;
                            Stream output = runner.StandardOutput.BaseStream;
                            string handshake = Bounded(() => Handshake(output), Left(budget, stepsBudgetMs, AnswerBoundMs), out fault);
                            report.Add("handshake " + ChildText.Encode(handshake));
                            if (fault == null)
                            {
                                int id = 0;
                                string clockDomain = null;
                                List<SlimMember> observed = null;
                                var table = new List<List<string>>();
                                foreach (string step in steps)
                                {
                                    string[] parts = step.Split(' ');
                                    if (parts[0] == "observe-clock")
                                    {
                                        if (parts.Length != 2 || string.IsNullOrEmpty(ChildText.Decode(parts[1])))
                                            throw new InvalidDataException("observe-clock needs one nonempty label");
                                        if (clockDomain == null) clockDomain = Guid.NewGuid().ToString("N");
                                        long stamp = Stopwatch.GetTimestamp();
                                        report.Add("driver-clock " + parts[1] + " " + ChildText.Encode(clockDomain) + " " +
                                            ChildText.Encode(Number(stamp)) + " " + ChildText.Encode(Number(Stopwatch.Frequency)));
                                        continue;
                                    }
                                    if (parts[0] == "observe")
                                    {
                                        observed = Observe(runner, report);
                                        continue;
                                    }
                                    if (parts[0] == "pause")
                                    {
                                        int pause = int.Parse(ChildText.Decode(parts[1]), NumberStyles.None, CultureInfo.InvariantCulture);
                                        if (pause > Left(budget, stepsBudgetMs, int.MaxValue)) { fault = "the steps budget cannot hold a " + Number(pause) + " ms pause"; break; }
                                        System.Threading.Thread.Sleep(pause);
                                        continue;
                                    }
                                    if (parts[0] == "await-marker")
                                    {
                                        if (parts.Length != 4) throw new InvalidDataException("await-marker needs an owned marker path, the expected nonce and a bound in milliseconds");
                                        int markerBound = int.Parse(ChildText.Decode(parts[3]), NumberStyles.None, CultureInfo.InvariantCulture);
                                        string barrier = AwaitMarker(ChildText.Decode(parts[1]), ChildText.Decode(parts[2]), Math.Min(markerBound, Left(budget, stepsBudgetMs, int.MaxValue)), report);
                                        if (barrier != null) { fault = barrier; break; }
                                        continue;
                                    }
                                    if (parts[0] == "kill-host")
                                    {
                                        report.Add(KillHost(runner.Id, ChildText.Decode(parts[1])));
                                        continue;
                                    }
                                    //◆ Arms the one owned host observer from here on, for a host that both
                                    //◆  appears and exits inside a later single call, where await-host-exit
                                    //◆  can no longer select anything. It observes only; it starts, ends and
                                    //◆  signals nothing.
                                    if (parts[0] == "watch-host-exit")
                                    {
                                        if (parts.Length != 3) throw new InvalidDataException("watch-host-exit needs the host image and a bound in milliseconds");
                                        hostWatch.Arm(runner.Id, ChildText.Decode(parts[1]),
                                            int.Parse(ChildText.Decode(parts[2]), NumberStyles.None, CultureInfo.InvariantCulture),
                                            () => Left(budget, stepsBudgetMs, int.MaxValue));
                                        continue;
                                    }
                                    if (parts[0] == "await-host-exit")
                                    {
                                        if (parts.Length != 3) throw new InvalidDataException("await-host-exit needs the host image and a bound in milliseconds");
                                        int exitBound = int.Parse(ChildText.Decode(parts[2]), NumberStyles.None, CultureInfo.InvariantCulture);
                                        report.Add(AwaitHostExit(runner.Id, ChildText.Decode(parts[1]), Math.Min(exitBound, Left(budget, stepsBudgetMs, int.MaxValue)), awaitedHost));
                                        continue;
                                    }
                                    if (parts[0] == "kill-runner")
                                    {
                                        if (parts.Length != 1 || runnerKilled) throw new InvalidDataException("kill-runner is one exact owned-runner stimulus");
                                        long birth = CreatedTicks(runner.Handle);
                                        if (birth <= 0 || !Members().Contains(runner.Id) || WaitForSingleObject(runner.Handle, 0) != 258)
                                            throw new InvalidOperationException("the exact owned runner was not established live");
                                        int bound = Left(budget, stepsBudgetMs, RunnerExitBoundMs);
                                        if (bound <= 0 || !TerminateProcess(runner.Handle, KilledExitCode) || WaitForSingleObject(runner.Handle, (uint)bound) != 0)
                                            throw new InvalidOperationException("the owned runner's termination was not observed");
                                        uint code;
                                        if (!GetExitCodeProcess(runner.Handle, out code)) throw new InvalidOperationException("the owned runner's exit code was unavailable");
                                        long exit;
                                        if (CreatedTicks(runner.Handle, out exit) != birth || exit <= 0) throw new InvalidOperationException("the owned runner's exit occurrence was unavailable");
                                        report.Add("killed " + Number(runner.Id) + " " + Number(birth) + " " + Number(code));
                                        report.Add("runner-exit-occurrence " + Number(exit));
                                        runnerKilled = true;
                                        continue;
                                    }
                                    if (parts[0] == "kill-observed-browser")
                                    {
                                        report.Add(KillObservedBrowser(observed, ChildText.Decode(parts[1]), exitedMember));
                                        continue;
                                    }
                                    if (parts[0] == "next-release-checkpoint")
                                    {
                                        if (parts.Length != 3) throw new InvalidDataException("next-release-checkpoint needs a phase and owned report path");
                                        nextRelease.Checkpoint(ChildText.Decode(parts[1]), ChildText.Decode(parts[2]));
                                        continue;
                                    }
                                    if (parts[0] == "hold-payload")
                                    {
                                        if (parts.Length != 5) throw new InvalidDataException("hold-payload needs an owned report path and the case's run, test and attempt labels");
                                        heldPayload.Hold(ChildText.Decode(parts[1]), ChildText.Decode(parts[2]), ChildText.Decode(parts[3]), ChildText.Decode(parts[4]));
                                        continue;
                                    }
                                    if (parts[0] == "interrupt-held-worker")
                                    {
                                        if (parts.Length != 2) throw new InvalidDataException("interrupt-held-worker needs one owned report path");
                                        heldPayload.Interrupt(ChildText.Decode(parts[1]));
                                        continue;
                                    }
                                    if (parts[0] == "next-release-after-runner") continue;
                                    //◆ One row of the table the next call-table sends; nothing crosses yet. A cell
                                    //◆  is any text but null, because Slim carries no null cell and substituting
                                    //◆  empty text would hide which cell the author meant.
                                    if (parts[0] == "table-row")
                                    {
                                        var cells = new List<string>();
                                        for (int i = 1; i < parts.Length; i++)
                                        {
                                            string cell = ChildText.Decode(parts[i]);
                                            if (cell == null) throw new InvalidDataException("a table cell cannot be null");
                                            cells.Add(cell);
                                        }
                                        table.Add(cells);
                                        continue;
                                    }
                                    var instruction = new List<string> { "i" + Number(++id) };
                                    //◆ Trailing fields, when present, decode and forward unchanged as the stock
                                    //◆  Slim make's own constructor arguments; an exact zero-field "make"/
                                    //◆  "make-as instance" still sends no argument, so every existing noarg
                                    //◆  caller is unchanged.
                                    if (parts[0] == "make")
                                    {
                                        instruction.AddRange(new[] { "make", Instance, FixtureType });
                                        for (int i = 1; i < parts.Length; i++) instruction.Add(ChildText.Decode(parts[i]));
                                    }
                                    else if (parts[0] == "make-as")
                                    {
                                        if (parts.Length < 2) throw new InvalidDataException("make-as needs one ordinary Slim instance name");
                                        instruction.AddRange(new[] { "make", ChildText.Decode(parts[1]), FixtureType });
                                        for (int i = 2; i < parts.Length; i++) instruction.Add(ChildText.Decode(parts[i]));
                                        report.Add("next-make " + parts[1]);
                                    }
                                    //◆ One call whose single argument is the accumulated table, sent as a real
                                    //◆  nested Slim list: a list item whose own text is a list IS that nested list
                                    //◆  (stock Document.Read recurses on the item text), so the same List encoder
                                    //◆  serves both levels and no cell text is reinterpreted on the way out. The
                                    //◆  rows are consumed, so a later call-table sends its own table only.
                                    else if (parts[0] == "call-table")
                                    {
                                        if (parts.Length != 3) throw new InvalidDataException("call-table needs one instance and one method");
                                        var rows = new List<string>();
                                        foreach (List<string> row in table) rows.Add(List(row));
                                        table.Clear();
                                        instruction.AddRange(new[] { "call", ChildText.Decode(parts[1]), ChildText.Decode(parts[2]), List(rows) });
                                        report.Add("next-call " + parts[1] + " " + parts[2]);
                                    }
                                    else if (parts[0] == "call-as")
                                    {
                                        if (parts.Length < 3) throw new InvalidDataException("call-as needs an instance and method");
                                        instruction.AddRange(new[] { "call", ChildText.Decode(parts[1]) });
                                        for (int i = 2; i < parts.Length; i++) instruction.Add(ChildText.Decode(parts[i]));
                                        report.Add("next-call " + parts[1] + " " + parts[2]);
                                    }
                                    else
                                    {
                                        instruction.AddRange(new[] { "call", Instance });
                                        for (int i = 1; i < parts.Length; i++) instruction.Add(ChildText.Decode(parts[i]));
                                    }
                                    string result = Bounded(() => Exchange(input, output, instruction), Left(budget, stepsBudgetMs, AnswerBoundMs), out fault);
                                    if (fault != null) break;
                                    report.Add("answer " + ChildText.Encode(result));
                                }
                            }
                            if (fault == null && !runnerKilled) Send(input, Encoding.ASCII.GetBytes("bye"));
                            else if (fault != null) report.Add("transport " + ChildText.Encode(fault));
                            input.Close();
                            exited = runner.WaitForExit(RunnerExitBoundMs);
                            exitCode = exited ? (int?)runner.ExitCode : null;
                            report.Add("stderr " + ChildText.Encode(errors.Wait(ErrorReadBoundMs) ? errors.Result : null));
                            report.Add("runner-exit " + (exitCode.HasValue ? Number(exitCode.Value) : "none"));
                        }
                        catch (Exception failure)
                        {
                            primary = failure;
                            throw;
                        }
                        finally
                        {
                            if (armed) nextRelease.RunAfterRunner(workersPath, afterPath, primary, fault, exited, exitCode);
                        }
                    }
                }
                int left = Drain();
                report.Add("drained " + (left == 1 ? "true" : "false") + " " + Number(left));
            }
            return FixtureEntryChild.Completed;
        }

        //◆ What remains of the caller's own stepsBudgetMs, at most cap and never below zero.
        private static int Left(Stopwatch budget, int stepsBudgetMs, int cap)
        {
            long left = stepsBudgetMs - budget.ElapsedMilliseconds;
            return (int)Math.Max(0, Math.Min(cap, left));
        }

        //◆ Null once the marker holds the expected nonce; otherwise the refusal text, which stops the steps like
        //◆  any other fault. The caller already clamped boundMs to the one remaining step budget; no poll extends it.
        //◆  Each poll opens and closes the marker, holding nothing of the caller's.
        private static string AwaitMarker(string path, string nonce, int boundMs, ReportLines report)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(nonce)) return "await-marker needs a nonempty marker path and nonce";
            var waited = Stopwatch.StartNew();
            while (true)
            {
                string seen = ReadMarker(path);
                if (string.Equals(seen, nonce, StringComparison.Ordinal))
                {
                    report.Add("await-marker matched " + ChildText.Encode(path) + " " + ChildText.Encode(Number(waited.ElapsedMilliseconds)));
                    return null;
                }
                if (waited.ElapsedMilliseconds >= boundMs)
                {
                    report.Add("await-marker timeout " + ChildText.Encode(path) + " " + ChildText.Encode(Number(boundMs)) + " " + ChildText.Encode(seen));
                    return "await-marker saw no expected nonce at " + path + " within " + Number(boundMs) + " ms";
                }
                System.Threading.Thread.Sleep(MarkerPollMs);
            }
        }

        //◆ The marker's current text, trimmed, or null while it does not exist or cannot be read yet: a
        //◆  missing file or a transient sharing refusal is simply "not published yet", because only the exact nonce
        //◆  ever satisfies the barrier.
        private static string ReadMarker(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                    return reader.ReadToEnd().Trim();
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        //◆ The report file, created new and shared for reading; each line is written and flushed at once.
        private sealed class ReportLines : IDisposable
        {
            private readonly StreamWriter _writer;

            internal ReportLines(string path)
            {
                _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true };
            }

            internal void Add(string line)
            {
                _writer.WriteLine(line);
            }

            public void Dispose()
            {
                _writer.Dispose();
            }
        }

        private static string Handshake(Stream output)
        {
            var line = new List<byte>();
            while (true)
            {
                int b = output.ReadByte();
                if (b < 0) throw new EndOfStreamException("the runner closed its output before the Slim handshake");
                if (b == '\n') break;
                line.Add((byte)b);
            }
            return Encoding.UTF8.GetString(line.ToArray());
        }

        //◆ One Slim V0.5 message: six ASCII digits of the UTF-8 byte count, ':', then the instruction list
        //◆  holding this one instruction. A list is '[', its six-digit item count and ':', then per item its six-digit
        //◆  UTF-16 length, ':', the item and ':', then ']'. The whole message goes out in one write.
        //◇ The stock 2022.11.13 stdio port pads a short read with zero bytes instead of waiting for the rest.
        private static string Exchange(Stream input, Stream output, List<string> instruction)
        {
            Send(input, Encoding.UTF8.GetBytes(List(new List<string> { List(instruction) })));
            string header = Encoding.ASCII.GetString(ReadExactly(output, 7));
            if (header[6] != ':') throw new InvalidDataException("not a Slim message header: " + header);
            string answer = Encoding.UTF8.GetString(ReadExactly(output, int.Parse(header.Substring(0, 6), NumberStyles.None, CultureInfo.InvariantCulture)));
            List<string> results = Parse(answer);
            if (results.Count != 1) throw new InvalidDataException("expected one result, got " + Number(results.Count) + ": " + answer);
            List<string> pair = Parse(results[0]);
            if (pair.Count != 2 || pair[0] != instruction[0]) throw new InvalidDataException("unexpected result shape: " + results[0]);
            return pair[1];
        }

        private static void Send(Stream input, byte[] body)
        {
            byte[] header = Encoding.ASCII.GetBytes(Six(body.Length) + ":");
            var message = new byte[header.Length + body.Length];
            Array.Copy(header, message, header.Length);
            Array.Copy(body, 0, message, header.Length, body.Length);
            input.Write(message, 0, message.Length);
            input.Flush();
        }

        private static byte[] ReadExactly(Stream output, int count)
        {
            var bytes = new byte[count];
            int read = 0;
            while (read < count)
            {
                int now = output.Read(bytes, read, count - read);
                if (now == 0) throw new EndOfStreamException("the runner closed its output after " + Number(read) + " of " + Number(count) + " bytes");
                read += now;
            }
            return bytes;
        }

        private static string List(List<string> items)
        {
            var text = new StringBuilder("[").Append(Six(items.Count)).Append(':');
            foreach (string item in items) text.Append(Six(item.Length)).Append(':').Append(item).Append(':');
            return text.Append(']').ToString();
        }

        //◆ The one reader of that grammar, shared so a composed nested answer is read level by level here
        //◆  rather than by a second parser.
        internal static List<string> Parse(string list)
        {
            if (list.Length < 9 || list[0] != '[' || list[7] != ':' || list[list.Length - 1] != ']') throw new InvalidDataException("not a Slim list: " + list);
            int count = int.Parse(list.Substring(1, 6), NumberStyles.None, CultureInfo.InvariantCulture);
            var items = new List<string>();
            int at = 8;
            for (int i = 0; i < count; i++)
            {
                int length = int.Parse(list.Substring(at, 6), NumberStyles.None, CultureInfo.InvariantCulture);
                if (list[at + 6] != ':' || list[at + 7 + length] != ':') throw new InvalidDataException("malformed Slim item at " + Number(at) + ": " + list);
                items.Add(list.Substring(at + 7, length));
                at += 8 + length;
            }
            if (at != list.Length - 1) throw new InvalidDataException("trailing Slim text after " + Number(count) + " items: " + list);
            return items;
        }

        //◆ A bounded wait for one blocking stdio exchange: an expiry or fault is reported, never retried;
        //◆  the abandoned read ends when the runner exits or the owned Job closes.
        private static string Bounded(Func<string> exchange, int boundMs, out string fault)
        {
            Task<string> pending = Task.Run(exchange);
            fault = null;
            try
            {
                if (pending.Wait(boundMs)) return pending.Result;
                fault = "no answer within " + Number(boundMs) + " ms";
            }
            catch (AggregateException failure)
            {
                fault = "fault: " + failure.InnerException.Message;
            }
            return null;
        }

        private static List<SlimMember> Observe(Process runner, ReportLines report)
        {
            var observed = new List<SlimMember>();
            report.Add("observe");
            foreach (int pid in Members())
            {
                IntPtr process = OpenProcess(QueryLimited, false, pid);
                if (process == IntPtr.Zero)
                {
                    observed.Add(new SlimMember(pid, -1, null, null));
                    report.Add("member " + Number(pid) + " -1 ~ ~");
                    continue;
                }
                try
                {
                    var member = new SlimMember(pid, CreatedTicks(process), Image(process), CommandLine(process));
                    observed.Add(member);
                    report.Add("member " + Number(pid) + " " + Number(member.CreatedTicks) + " " + ChildText.Encode(member.Image) + " " + ChildText.Encode(member.CommandLine));
                }
                finally
                {
                    CloseHandle(process);
                }
            }
            foreach (string mapped in MappedFiles(runner.Handle)) report.Add("mapped " + ChildText.Encode(mapped));
            report.Add("observed");
            return observed;
        }

        //◆ Require one last-observed browser root with exact birth/image/live command line and current owned Job
        //◆ membership.
        //◆ Terminate only that pinned handle; observe bounded exit and retain pin through later Slim calls.
        //◆ Unknown identity refuses; every exit path closes the pin, never selects a process by name alone.
        private static string KillObservedBrowser(List<SlimMember> observed, string browserImage, ExitedMemberPin pin)
        {
            if (pin.Handle != IntPtr.Zero) return "killed none " + ChildText.Encode("an exited member is already pinned");
            if (observed == null || string.IsNullOrEmpty(browserImage)) return "killed none " + ChildText.Encode("no exact browser observation");
            var candidates = new List<SlimMember>();
            foreach (SlimMember member in observed)
            {
                if (member.Image == null) return "killed none " + ChildText.Encode("an observed member image is unknown");
                if (!string.Equals(member.Image, browserImage, StringComparison.OrdinalIgnoreCase)) continue;
                if (member.CreatedTicks <= 0 || member.CommandLine == null) return "killed none " + ChildText.Encode("an observed browser identity is unknown");
                if (!member.CommandLine.Contains("--type=")) candidates.Add(member);
            }
            if (candidates.Count != 1) return "killed none " + ChildText.Encode(Number(candidates.Count) + " observed browser roots");
            SlimMember selected = candidates[0];
            IntPtr process = OpenProcess(QueryLimited | Terminate | Synchronize, false, selected.Pid);
            if (process == IntPtr.Zero) return "killed none " + ChildText.Encode("the observed browser could not be opened: " + Number(Marshal.GetLastWin32Error()));
            try
            {
                if (CreatedTicks(process) != selected.CreatedTicks || !string.Equals(Image(process), browserImage, StringComparison.OrdinalIgnoreCase))
                    return "killed none " + ChildText.Encode("the observed browser identity changed");
                if (!Members().Contains(selected.Pid)) return "killed none " + ChildText.Encode("the observed browser is not in this child's current Job");
                if (WaitForSingleObject(process, 0) != 258) return "killed none " + ChildText.Encode("the observed browser is not established live");
                if (!TerminateProcess(process, KilledExitCode)) return "killed none " + ChildText.Encode("TerminateProcess failed: " + Number(Marshal.GetLastWin32Error()));
                pin.Handle = process;
                process = IntPtr.Zero;
                uint code = 0;
                bool exited = WaitForSingleObject(pin.Handle, 30000) == 0 && GetExitCodeProcess(pin.Handle, out code);
                return "killed " + Number(selected.Pid) + " " + Number(selected.CreatedTicks) + " " + (exited ? Number(code) : "none");
            }
            finally
            {
                if (process != IntPtr.Zero) CloseHandle(process);
            }
        }

        private sealed class ExitedMemberPin : IDisposable
        {
            internal IntPtr Handle;
            public void Dispose()
            {
                if (Handle != IntPtr.Zero) CloseHandle(Handle);
                Handle = IntPtr.Zero;
            }
        }

        //◆ Terminates the one owned shared worker: a current member of this child's Job whose image is image and
        //◆  whose command line, split by the one standard Windows parser, names mode at argument 1 and ownedRoot
        //◆  at argument 2 over at least five arguments, the fixed launch shape of a kicked worker. The runtime
        //◆  host runs the same image, so that mode position, not the image, is what tells a worker from a host,
        //◆  and ownedRoot is this case's own subject root. Exactly one such member is required; the handle is
        //◆  reopened and its birth, image, command line through the same parser, Job membership and live standing
        //◆  are all revalidated before that one handle is terminated, so a reused pid is never killed and nothing
        //◆  is selected from absence or from a value appearing anywhere in the text.
        //◆ A command line this parser cannot split is not a candidate: there is no looser match to fall back to.
        //◆ Answers the same "killed <pid> <creation UTC ticks> <exit code or none>" or "killed none <reason>" as
        //◆  the other owned kills; a refusal names the count at each filter so a mismatched root is visible.
        private static string KillObservedWorker(string image, string mode, string ownedRoot, ExitedMemberPin pin)
        {
            if (pin.Handle != IntPtr.Zero) return "killed none " + ChildText.Encode("an exited member is already pinned");
            if (string.IsNullOrEmpty(image) || string.IsNullOrEmpty(mode) || string.IsNullOrEmpty(ownedRoot))
                return "killed none " + ChildText.Encode("the owned worker's image, mode and root are all required");
            int sameImage = 0, parsed = 0, sameMode = 0;
            var found = new List<KeyValuePair<int, long>>();
            foreach (int pid in Members())
            {
                IntPtr listed = OpenProcess(QueryLimited, false, pid);
                if (listed == IntPtr.Zero) continue;
                try
                {
                    if (!string.Equals(Image(listed), image, StringComparison.OrdinalIgnoreCase)) continue;
                    sameImage++;
                    string[] arguments = Argv(CommandLine(listed));
                    if (arguments == null) continue;
                    parsed++;
                    if (!IsKickedWorker(arguments, mode, null)) continue;
                    sameMode++;
                    if (!IsKickedWorker(arguments, mode, ownedRoot)) continue;
                    found.Add(new KeyValuePair<int, long>(pid, CreatedTicks(listed)));
                }
                finally
                {
                    CloseHandle(listed);
                }
            }
            if (found.Count != 1)
                return "killed none " + ChildText.Encode("owned workers: image " + Number(sameImage) + ", parsed "
                    + Number(parsed) + ", mode " + Number(sameMode) + ", root " + Number(found.Count));
            IntPtr worker = OpenProcess(QueryLimited | Terminate | Synchronize, false, found[0].Key);
            if (worker == IntPtr.Zero) return "killed none " + ChildText.Encode("the owned worker could not be opened: " + Number(Marshal.GetLastWin32Error()));
            try
            {
                long created = CreatedTicks(worker);
                string[] arguments = Argv(CommandLine(worker));
                if (created != found[0].Value || created <= 0) return "killed none " + ChildText.Encode("the owned worker's identity changed");
                if (!string.Equals(Image(worker), image, StringComparison.OrdinalIgnoreCase)) return "killed none " + ChildText.Encode("the owned worker's image changed");
                if (!IsKickedWorker(arguments, mode, ownedRoot))
                    return "killed none " + ChildText.Encode("the owned worker's command line changed");
                if (!Members().Contains(found[0].Key)) return "killed none " + ChildText.Encode("the owned worker is not in this child's current Job");
                if (WaitForSingleObject(worker, 0) != 258) return "killed none " + ChildText.Encode("the owned worker is not established live");
                if (!TerminateProcess(worker, KilledExitCode)) return "killed none " + ChildText.Encode("TerminateProcess failed: " + Number(Marshal.GetLastWin32Error()));
                pin.Handle = worker;
                worker = IntPtr.Zero;
                uint code = 0;
                bool exited = WaitForSingleObject(pin.Handle, 30000) == 0 && GetExitCodeProcess(pin.Handle, out code);
                return "killed " + Number(found[0].Key) + " " + Number(created) + " " + (exited ? Number(code) : "none");
            }
            finally
            {
                if (worker != IntPtr.Zero) CloseHandle(worker);
            }
        }

        //◆ The kicked worker's own launch shape: mode exactly at argument 1 and, when asked, ownedRoot exactly at
        //◆  argument 2, over at least the five the kick always passes. A position is compared whole, never searched
        //◆  for in the text, so an argument that merely contains the mode cannot stand in for it.
        private static bool IsKickedWorker(string[] arguments, string mode, string ownedRoot)
        {
            if (arguments == null || arguments.Length < 5) return false;
            if (!string.Equals(arguments[1], mode, StringComparison.Ordinal)) return false;
            return ownedRoot == null || string.Equals(arguments[2], ownedRoot, StringComparison.OrdinalIgnoreCase);
        }

        //◆ The one standard Windows split, from the neutral process mechanics that own it; null when there is
        //◆  no command line or Windows itself cannot split this one, which makes the member no candidate at all.
        private static string[] Argv(string commandLine)
        {
            try { return JobLaunch.Arguments(commandLine); }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        //◆ Waits for the one private host to end by itself: the single member of this Job whose image is
        //◆  hostImage (ordinal, ignoring case) and whose parent is the runner, pinned by pid and creation time
        //◆  through the very handle that waits, so a reused pid is never watched. Answers six encoded fields,
        //◆  "host-exit <pid> <creation UTC ticks> <waited ms> <standing> <exit code> <reason>": standing is
        //◆  exited for an actually signalled exit (with its code), running when that exact host is still
        //◆  running at the bound, or unavailable with its reason and null fields when no single such host is a
        //◆  current member. An absent member is reported as that absence, never as an observed exit.
        //◆ The first call of this script selects and pins one handle in pin; every later call of this same
        //◆  script waits and reads exit on that exact retained handle, never a fresh PID lookup, so a host that
        //◆  already left this Job's own active membership by a later call is still the same observed object.
        //◆  A later call naming a different image than the one already pinned is a refused substitution, not a
        //◆  fresh selection.
        //◇ It holds only QueryLimitedInformation and Synchronize, so it observes; it ends nothing and asks
        //◇  nothing of the host.
        private static string AwaitHostExit(int runnerPid, string hostImage, int boundMs, AwaitedHostPin pin)
        {
            if (string.IsNullOrEmpty(hostImage)) return HostExitUnavailable("no host image was named");
            IntPtr host;
            int pid;
            long created;
            if (pin.Handle != IntPtr.Zero)
            {
                if (!string.Equals(pin.Image, hostImage, StringComparison.OrdinalIgnoreCase))
                    return HostExitUnavailable("a different host image was named after one was already pinned");
                host = pin.Handle;
                pid = pin.Pid;
                created = pin.Created;
            }
            else
            {
                var found = new List<KeyValuePair<int, long>>();
                foreach (int candidate in Members())
                {
                    IntPtr listed = OpenProcess(QueryLimited, false, candidate);
                    if (listed == IntPtr.Zero) continue;
                    try
                    {
                        if (string.Equals(Image(listed), hostImage, StringComparison.OrdinalIgnoreCase) && Parent(listed) == runnerPid)
                            found.Add(new KeyValuePair<int, long>(candidate, CreatedTicks(listed)));
                    }
                    finally
                    {
                        CloseHandle(listed);
                    }
                }
                if (found.Count != 1) return HostExitUnavailable(Number(found.Count) + " matching hosts");
                IntPtr opened = OpenProcess(QueryLimited | Synchronize, false, found[0].Key);
                if (opened == IntPtr.Zero) return HostExitUnavailable("the host could not be opened: " + Number(Marshal.GetLastWin32Error()));
                long openedCreated = CreatedTicks(opened);
                if (openedCreated != found[0].Value || openedCreated <= 0)
                {
                    CloseHandle(opened);
                    return HostExitUnavailable("the host's identity changed");
                }
                pin.Handle = opened;
                pin.Pid = found[0].Key;
                pin.Created = openedCreated;
                pin.Image = hostImage;
                host = pin.Handle;
                pid = pin.Pid;
                created = pin.Created;
            }
            string pinnedLine = "host-exit " + ChildText.Encode(Number(pid)) + " " + ChildText.Encode(Number(created)) + " ";
            var waited = Stopwatch.StartNew();
            uint signalled = WaitForSingleObject(host, (uint)Math.Max(0, boundMs));
            string elapsed = ChildText.Encode(Number(waited.ElapsedMilliseconds));
            //◆ Only an actual timeout is still running; a failed wait established nothing and says so.
            if (signalled == 258) return pinnedLine + elapsed + " " + ChildText.Encode("running") + " ~ ~";
            if (signalled != 0) return HostExitUnavailable("the wait on the owned host failed: "
                + Number(Marshal.GetLastWin32Error()));
            uint code;
            string exitCode = GetExitCodeProcess(host, out code) ? ChildText.Encode(Number(code)) : "~";
            return pinnedLine + elapsed + " " + ChildText.Encode("exited") + " " + exitCode + " ~";
        }

        private static string HostExitUnavailable(string reason)
        {
            return "host-exit ~ ~ ~ " + ChildText.Encode("unavailable") + " ~ " + ChildText.Encode(reason);
        }

        //◆ The one owned observer of a host whose whole life falls inside a single call, which no step can
        //◆  select afterwards: once armed it polls this child's own Job on its own Task for the single member
        //◆  whose image is hostImage and whose parent is the runner, opens that exact pid, confirms its
        //◆  creation time through the very handle it will wait on (so a reused pid is never watched), then
        //◆  waits for that handle and reads its exit code.
        //◆ It holds QueryLimitedInformation and Synchronize only, so it can observe and wait but cannot
        //◆  start, end or signal anything, and it never sleeps in place of an observation: the poll only
        //◆  looks for the member, and the exit itself comes from the handle.
        //◆ Every outcome, including its own fault or a host it never found, becomes exactly one host-exit
        //◆  report line in the existing grammar, written once by Dispose on the caller's own thread. Dispose
        //◆  stops and joins on every path and never throws, so an unobserved exit is visible evidence rather
        //◆  than a replaced failure.
        private sealed class WatchedHostExit : IDisposable
        {
            private readonly Action<string> _report;
            //◆ Completed by the observer itself as its first act, so Arm can establish that it is actually
            //◆  polling before the subject is dispatched. Nothing waits on it after Arm returns.
            //◇ A completion source rather than an event: there is no handle to own, release or race against,
            //◇  so a late signal after a failed Arm or a Dispose cannot touch a disposed object.
            private readonly TaskCompletionSource<bool> _polling = new TaskCompletionSource<bool>();
            private Task _task;
            private volatile bool _stopped;
            private int _boundMs;
            private IntPtr _handle;
            private int _pid;
            private long _created;
            private long _waited;
            private string _standing;
            private string _exitCode = "~";
            private string _reason;

            internal WatchedHostExit(Action<string> report)
            {
                _report = report;
            }

            //◆ One armed observer per script, from the step that names the host image and its own bound. It
            //◆  does not return, and so the steps that dispatch the subject do not run, until the observer is
            //◆  actually polling: an observer that has not begun cannot witness a host whose whole life is
            //◆  short, and a subject launched before it began would be unobserved while looking armed.
            //◆ The wait is bounded by this step's own declared bound and the script's remaining budget, with
            //◆  no new deadline and nothing padded. An observer that cannot be established refuses the step,
            //◆  so the subject is never dispatched as if it were being watched.
            internal void Arm(int runnerPid, string image, int boundMs, Func<int> remaining)
            {
                if (_task != null) throw new InvalidDataException("watch-host-exit arms one owned observer per script");
                if (string.IsNullOrEmpty(image) || boundMs <= 0) throw new InvalidDataException("watch-host-exit needs a host image and a positive bound");
                if (remaining == null) throw new InvalidDataException("watch-host-exit needs the script's own remaining budget");
                _boundMs = boundMs;
                _task = Task.Run(() => Watch(runnerPid, image, remaining));
                if (!_polling.Task.Wait(Math.Min(_boundMs, Math.Max(0, remaining()))))
                    throw new InvalidDataException("watch-host-exit did not begin observing within its bound and the remaining budget; nothing was dispatched for it to watch");
            }

            private void Watch(int runnerPid, string image, Func<int> remaining)
            {
                var waited = Stopwatch.StartNew();
                _polling.TrySetResult(true);
                try
                {
                    while (!Pinned(runnerPid, image))
                    {
                        if (_stopped) { Unavailable("the observer was stopped before its host appeared"); return; }
                        if (Left(waited, remaining) <= 0) { Unavailable("no single matching host appeared within the bound"); return; }
                        System.Threading.Thread.Sleep(MarkerPollMs);
                    }
                    uint signalled = WaitForSingleObject(_handle, (uint)Left(waited, remaining));
                    _waited = waited.ElapsedMilliseconds;
                    if (signalled == 258) { _standing = "running"; return; }
                    if (signalled != 0) { Unavailable("the wait on the owned host failed: " + Number(Marshal.GetLastWin32Error())); return; }
                    uint code;
                    _standing = "exited";
                    if (GetExitCodeProcess(_handle, out code)) _exitCode = Number(code);
                }
                catch (Exception failure)
                {
                    Unavailable("the owned host observer failed: " + failure.Message);
                }
            }

            //◆ What is left of this observer's own bound and of the script's remaining budget, so it can
            //◆  never outlive either.
            private int Left(Stopwatch waited, Func<int> remaining)
            {
                long elapsed = waited.ElapsedMilliseconds;
                return (int)Math.Max(0, Math.Min(_boundMs - Math.Min(_boundMs, elapsed), remaining()));
            }

            //◆ True once this observer holds the one matching host's handle, with its creation time read back
            //◆  through that handle. A member whose identity changed between the list and the open is no
            //◆  candidate at all, and nothing is pinned until exactly one candidate survives every check.
            private bool Pinned(int runnerPid, string image)
            {
                var found = new List<KeyValuePair<int, long>>();
                foreach (int candidate in Members())
                {
                    IntPtr listed = OpenProcess(QueryLimited, false, candidate);
                    if (listed == IntPtr.Zero) continue;
                    try
                    {
                        if (string.Equals(Image(listed), image, StringComparison.OrdinalIgnoreCase) && Parent(listed) == runnerPid)
                            found.Add(new KeyValuePair<int, long>(candidate, CreatedTicks(listed)));
                    }
                    finally
                    {
                        CloseHandle(listed);
                    }
                }
                if (found.Count != 1) return false;
                IntPtr opened = OpenProcess(QueryLimited | Synchronize, false, found[0].Key);
                if (opened == IntPtr.Zero) return false;
                long created = CreatedTicks(opened);
                if (created != found[0].Value || created <= 0)
                {
                    CloseHandle(opened);
                    return false;
                }
                _handle = opened;
                _pid = found[0].Key;
                _created = created;
                return true;
            }

            private void Unavailable(string reason)
            {
                _standing = "unavailable";
                _reason = reason;
            }

            //◆ Stops the poll, joins the owned Task within this observer's own declared bound, releases the
            //◆  pin and writes the one line. An observer that will not end is reported as exactly that, from
            //◆  this thread alone: nothing it may still be writing is read, so a late finish can never be
            //◆  reported as an observed exit, and its handle is not closed while it may still be waiting.
            public void Dispose()
            {
                _stopped = true;
                if (_task == null) return;
                bool ended;
                try { ended = _task.Wait(_boundMs); }
                catch (AggregateException) { ended = _task.IsCompleted; }
                if (!ended)
                {
                    _report(Unobserved("the owned host observer did not end within its own bound and may still be waiting"));
                    return;
                }
                if (_handle != IntPtr.Zero)
                {
                    CloseHandle(_handle);
                    _handle = IntPtr.Zero;
                }
                _report(_standing == "exited" || _standing == "running"
                    ? "host-exit " + ChildText.Encode(Number(_pid)) + " " + ChildText.Encode(Number(_created)) + " "
                        + ChildText.Encode(Number(_waited)) + " " + ChildText.Encode(_standing) + " "
                        + (_exitCode == "~" ? "~" : ChildText.Encode(_exitCode)) + " ~"
                    : Unobserved(_reason));
            }

            private static string Unobserved(string reason)
            {
                return "host-exit ~ ~ ~ " + ChildText.Encode("unavailable") + " ~ "
                    + (reason == null ? "~" : ChildText.Encode(reason));
            }
        }

        //◆ Retains the one host handle this script observes across every await-host-exit call, so a host that
        //◆  physically exits between two calls is still the exact same observed OS object, never re-selected by
        //◆  PID. One invocation pins at most one host; Dispose releases it at script exit on every path,
        //◆  including a failed setup or assertion.
        private sealed class AwaitedHostPin : IDisposable
        {
            internal IntPtr Handle;
            internal int Pid;
            internal long Created;
            internal string Image;
            public void Dispose()
            {
                if (Handle != IntPtr.Zero) CloseHandle(Handle);
                Handle = IntPtr.Zero;
            }
        }

        //◆ Kills the one private host: the single member of this Job whose image is hostImage (ordinal,
        //◆  ignoring case) and whose parent is the runner. Its creation time is read again through the handle that
        //◆  terminates it, so a reused pid is never killed; then it waits up to 30 s for the exit. Answers "killed
        //◆  <pid> <creation UTC ticks> <exit code or none>", or "killed none <reason>" when no single such host exists
        //◆  or its identity changed; nothing else is ever terminated.
        private static string KillHost(int runnerPid, string hostImage)
        {
            var found = new List<KeyValuePair<int, long>>();
            foreach (int pid in Members())
            {
                IntPtr listed = OpenProcess(QueryLimited, false, pid);
                if (listed == IntPtr.Zero) continue;
                try
                {
                    if (string.Equals(Image(listed), hostImage, StringComparison.OrdinalIgnoreCase) && Parent(listed) == runnerPid)
                        found.Add(new KeyValuePair<int, long>(pid, CreatedTicks(listed)));
                }
                finally
                {
                    CloseHandle(listed);
                }
            }
            if (found.Count != 1) return "killed none " + ChildText.Encode(Number(found.Count) + " matching hosts");
            IntPtr host = OpenProcess(QueryLimited | Terminate | Synchronize, false, found[0].Key);
            if (host == IntPtr.Zero) return "killed none " + ChildText.Encode("the host could not be opened: " + Number(Marshal.GetLastWin32Error()));
            try
            {
                long created = CreatedTicks(host);
                if (created != found[0].Value || created < 0) return "killed none " + ChildText.Encode("the host's identity changed");
                if (!TerminateProcess(host, KilledExitCode)) return "killed none " + ChildText.Encode("TerminateProcess failed: " + Number(Marshal.GetLastWin32Error()));
                uint code = 0;
                bool exited = WaitForSingleObject(host, 30000) == 0 && GetExitCodeProcess(host, out code);
                return "killed " + Number(found[0].Key) + " " + Number(created) + " " + (exited ? Number(code) : "none");
            }
            finally
            {
                CloseHandle(host);
            }
        }

        //◇ PROCESS_BASIC_INFORMATION (class 0): six pointer-sized fields, the parent pid the last one.
        private static long Parent(IntPtr process)
        {
            int size = 6 * IntPtr.Size;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                int returned;
                if (NtQueryInformationProcess(process, 0, buffer, size, out returned) != 0) return -1;
                return Marshal.ReadIntPtr(buffer, 5 * IntPtr.Size).ToInt64();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        //◆ Every distinct file the runner process has mapped (image or data views, as the device path
        //◆  GetMappedFileName answers), walking its address space once with VirtualQueryEx. The CLR maps IL-only
        //◆  assemblies itself, so they appear here although the loader's module list omits them. A 64-bit layout of
        //◆  MEMORY_BASIC_INFORMATION; a fault is reported as one null entry followed by its text.
        private static List<string> MappedFiles(IntPtr process)
        {
            var files = new List<string>();
            try
            {
                if (IntPtr.Size != 8) throw new PlatformNotSupportedException("the mapped-file walk reads the 64-bit layout");
                long address = 0;
                MemoryBasicInformation region;
                var name = new StringBuilder(1024);
                while (VirtualQueryEx(process, new IntPtr(address), out region, (IntPtr)Marshal.SizeOf(typeof(MemoryBasicInformation))) != IntPtr.Zero)
                {
                    if (region.State == MemCommit && (region.Type == MemImage || region.Type == MemMapped) && region.BaseAddress == region.AllocationBase)
                    {
                        name.Length = 0;
                        if (GetMappedFileName(process, region.BaseAddress, name, name.Capacity) > 0 && !files.Contains(name.ToString())) files.Add(name.ToString());
                    }
                    long next = region.BaseAddress.ToInt64() + region.RegionSize.ToInt64();
                    if (next <= address) break;
                    address = next;
                }
            }
            catch (Exception failure)
            {
                files.Add(null);
                files.Add("fault: " + failure.Message);
            }
            return files;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryBasicInformation
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public ushort PartitionId;
            public IntPtr RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
        }

        //◆ Waits, polling the owned Job's own process list, until this process is its only member or the
        //◆  bound passes; answers the member count last seen. It observes; it ends nothing.
        private static int Drain()
        {
            var watch = Stopwatch.StartNew();
            int count = Members().Count;
            while (count != 1 && watch.ElapsedMilliseconds < DrainBoundMs)
            {
                System.Threading.Thread.Sleep(250);
                count = Members().Count;
            }
            return count;
        }

        //◆ The process ids of the Job this process belongs to (a NULL job handle names it), nested Jobs'
        //◆  members included.
        internal static List<int> Members()
        {
            const int Capacity = 4096;
            int size = 8 + Capacity * IntPtr.Size;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (!QueryInformationJobObject(IntPtr.Zero, JobObjectBasicProcessIdList, buffer, (uint)size, IntPtr.Zero))
                    throw new InvalidOperationException("the owned Job's process list could not be read: " + Number(Marshal.GetLastWin32Error()));
                int listed = Marshal.ReadInt32(buffer, 4);
                var pids = new List<int>();
                for (int i = 0; i < listed; i++) pids.Add((int)Marshal.ReadIntPtr(buffer, 8 + i * IntPtr.Size).ToInt64());
                return pids;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        internal static long CreatedTicks(IntPtr process)
        {
            long exited;
            return CreatedTicks(process, out exited);
        }

        //◆ Retain the exit field of the same existing exact-handle query; this adds no observer or pin.
        internal static long CreatedTicks(IntPtr process, out long exitTicks)
        {
            long created, exited, kernel, user;
            bool read = GetProcessTimes(process, out created, out exited, out kernel, out user);
            exitTicks = read && exited > 0 ? DateTime.FromFileTimeUtc(exited).Ticks : -1;
            return read ? DateTime.FromFileTimeUtc(created).Ticks : -1;
        }

        internal static string Image(IntPtr process)
        {
            var name = new StringBuilder(1024);
            int size = name.Capacity;
            return QueryFullProcessImageName(process, 0, name, ref size) ? name.ToString() : null;
        }

        //◇ ProcessCommandLineInformation (60): a UNICODE_STRING (Length, MaximumLength, then a pointer
        //◇  aligned to IntPtr.Size) followed by its text in the same buffer.
        internal static string CommandLine(IntPtr process)
        {
            const int Size = 65536;
            IntPtr buffer = Marshal.AllocHGlobal(Size);
            try
            {
                int returned;
                if (NtQueryInformationProcess(process, ProcessCommandLineInformation, buffer, Size, out returned) != 0) return null;
                int length = (ushort)Marshal.ReadInt16(buffer, 0);
                IntPtr text = Marshal.ReadIntPtr(buffer, IntPtr.Size);
                return Marshal.PtrToStringUni(text, length / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static string Quote(string argument)
        {
            return "\"" + argument + "\"";
        }

        private static string Six(int value)
        {
            return value.ToString("D6", CultureInfo.InvariantCulture);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private const int JobObjectBasicProcessIdList = 3;
        private const int ProcessCommandLineInformation = 60;
        private const uint QueryLimited = 0x1000;
        [DllImport("kernel32", SetLastError = true)] private static extern bool QueryInformationJobObject(IntPtr job, int cls, IntPtr info, uint size, IntPtr returned);
        [DllImport("kernel32", SetLastError = true)] internal static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
        [DllImport("kernel32")] internal static extern bool CloseHandle(IntPtr handle);
        [DllImport("ntdll")] private static extern int NtQueryInformationProcess(IntPtr process, int cls, IntPtr info, int size, out int returned);
        private const uint Terminate = 0x0001;
        private const uint Synchronize = 0x100000;
        private const uint KilledExitCode = 9;
        [DllImport("kernel32", SetLastError = true)] internal static extern bool TerminateProcess(IntPtr process, uint exitCode);
        [DllImport("kernel32", SetLastError = true)] internal static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32", SetLastError = true)] internal static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);
        private const uint MemCommit = 0x1000;
        private const uint MemImage = 0x1000000;
        private const uint MemMapped = 0x40000;
        [DllImport("kernel32", SetLastError = true)] private static extern IntPtr VirtualQueryEx(IntPtr process, IntPtr address, out MemoryBasicInformation buffer, IntPtr length);
        [DllImport("kernel32", EntryPoint = "K32GetMappedFileNameW", CharSet = CharSet.Unicode)] private static extern int GetMappedFileName(IntPtr process, IntPtr address, StringBuilder name, int size);
    }
}
