// ◆ The FitNesse-side child: drives the stock FitSharp runner over stdio Slim inside this process's owned Job and
//   reports each Slim answer and the participants it observed; the case decides what they mean.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Steps, one per line, the action then its fields in ChildText form: make (the pinned fixture type
    //   becomes the Slim instance "mega"), call <method> <arguments...> (one Slim call on that instance), observe (this
    //   Job's members and the runner's mapped files), pause <milliseconds> (the script author idles; nothing is
    //   sent), kill-host <host image> (KillHost; its one report line), kill-observed-browser <browser image> (the
    //   one exact browser root from the last observation, pinned through subsequent calls). kill-runner terminates
    //   only the exact already-owned runner handle and retains it through later local marker steps; its "killed"
    //   and "runner-exit-occurrence" rows retain the native identity and exit UTC ticks. It skips bye. Otherwise,
    //   after the last step: bye, the runner's exit,
    //   then the Job drained to this process alone. A transport fault stops the steps (nothing is resent) and skips
    //   bye.
    // [Constraint] make-as <instance> and call-as <instance> <method> <arguments...> use ordinary distinct Slim
    //   instance names. next-release-checkpoint <phase> <report path> performs this REQ017 case's public reads.
    //   Its sole final next-release-after-runner <workers path> <after path> instruction is armed before any
    //   exchange: after bye and the actual runner exit it performs the fixed worker cleanup and final public read.
    //   The same observer and remaining step budget survive through that tail; an earlier fault still attempts safe
    //   owned cleanup, with failed prerequisites retained. Other runs have no tail.
    // [Constraint] await-marker <owned marker path> <expected nonce> <bound milliseconds> is a generic bounded
    //   test-owned file barrier: the script waits until that path holds exactly that nonce, so a case whose own
    //   observer must arm something before a later step can wait for it instead of guessing a pause. It sends
    //   nothing, reads no product state and expects no outcome; its bound is clamped to the one remaining step
    //   budget and a timeout is a reported fault that stops the steps like any other. Every field of its two report
    //   lines is ChildText, including the two spans, so the report reader decodes them like any other value.
    // [Constraint] observe-clock <label> sends nothing: it flushes a driver-clock row with four ChildText fields
    //   (label, lazily created driver domain, Stopwatch timestamp, frequency). It observes this script boundary only;
    //   it never identifies an internal product instant or shares a clock domain with the parent.
    // [Constraint] hold-payload <report path> <run> <test> <attempt> and interrupt-held-worker <report path> perform
    //   this retained-video loss case's two phases (HeldPayloadWorkerInterruption owns both). hold-payload is
    //   scripted before EndExecution and interrupt-held-worker after it; the hold is released by the second phase and
    //   again when the run's observer is disposed, so no step, fault or report can leave a product read blocked.
    // [Constraint] Report, appended and flushed one fact per line as each becomes known, so a run ended from outside
    //   keeps every line written before: "runner <pid> <creation UTC ticks>", "handshake <text>", per make or call
    //   "answer <result>", per observe "member <pid> <creation UTC ticks or -1> <image> <command line>" and "mapped
    //   <device path>" lines between "observe" and "observed", per kill-host its "killed" line, per held-payload step
    //   its own "held-payload ..." lines, per await-marker its "await-marker matched|timeout ..." line, then "transport
    //   <reason>" when one occurred, "stderr <text>", "runner-exit <code or none>" and "drained <true|false>
    //   <members left>". Text fields are ChildText; a value that could not be read is null.
    // [Constraint] Bound: the handshake and every step share one StepsBudgetMs (each answer also at most
    //   AnswerBoundMs; a pause or an answer that cannot fit is a transport fault), then the runner's exit, its
    //   stderr and the drain have their own bounds; the worst case, 300 + 30 + 5 + 60 s, stays inside the 420 s Job
    //   bound StockRunnerCase sets.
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
            string[] steps = File.ReadAllLines(stepsPath);
            string workersPath = null, afterPath = null;
            for (int at = 0; at < steps.Length; at++)
            {
                string[] tail = steps[at].Split(' ');
                if (tail[0] != "next-release-after-runner") continue;
                if (workersPath != null || tail.Length != 3 || at != steps.Length - 1)
                    throw new InvalidDataException("next-release-after-runner is one final fixed worker/after-read pair");
                workersPath = ChildText.Decode(tail[1]);
                afterPath = ChildText.Decode(tail[2]);
                if (string.IsNullOrEmpty(workersPath) || string.IsNullOrEmpty(afterPath))
                    throw new InvalidDataException("next-release-after-runner needs two owned report paths");
            }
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
                using (var exitedMember = new ExitedMemberPin())
                using (Process runner = Process.Start(start))
                {
                    var budget = Stopwatch.StartNew();
                    using (var nextRelease = new NextTestReleaseObservation(runner.Id, runnerImage, () => Left(budget, int.MaxValue), report.Add))
                    using (var heldPayload = new HeldPayloadWorkerInterruption(runner.Id, runnerImage, () => Left(budget, int.MaxValue), report.Add))
                    {
                        Exception primary = null;
                        string fault = null;
                        bool runnerKilled = false;
                        bool exited = false;
                        int? exitCode = null;
                        try
                        {
                            if (workersPath != null) report.Add("next-after-runner armed " + ChildText.Encode(workersPath) + " " + ChildText.Encode(afterPath));
                            Task<string> errors = runner.StandardError.ReadToEndAsync();
                            report.Add("runner " + Number(runner.Id) + " " + Number(CreatedTicks(runner.Handle)));
                            Stream input = runner.StandardInput.BaseStream;
                            Stream output = runner.StandardOutput.BaseStream;
                            string handshake = Bounded(() => Handshake(output), Left(budget, AnswerBoundMs), out fault);
                            report.Add("handshake " + ChildText.Encode(handshake));
                            if (fault == null)
                            {
                                int id = 0;
                                string clockDomain = null;
                                List<SlimMember> observed = null;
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
                                        if (pause > Left(budget, int.MaxValue)) { fault = "the steps budget cannot hold a " + Number(pause) + " ms pause"; break; }
                                        System.Threading.Thread.Sleep(pause);
                                        continue;
                                    }
                                    if (parts[0] == "await-marker")
                                    {
                                        if (parts.Length != 4) throw new InvalidDataException("await-marker needs an owned marker path, the expected nonce and a bound in milliseconds");
                                        int markerBound = int.Parse(ChildText.Decode(parts[3]), NumberStyles.None, CultureInfo.InvariantCulture);
                                        string barrier = AwaitMarker(ChildText.Decode(parts[1]), ChildText.Decode(parts[2]), Math.Min(markerBound, Left(budget, int.MaxValue)), report);
                                        if (barrier != null) { fault = barrier; break; }
                                        continue;
                                    }
                                    if (parts[0] == "kill-host")
                                    {
                                        report.Add(KillHost(runner.Id, ChildText.Decode(parts[1])));
                                        continue;
                                    }
                                    if (parts[0] == "kill-runner")
                                    {
                                        if (parts.Length != 1 || runnerKilled) throw new InvalidDataException("kill-runner is one exact owned-runner stimulus");
                                        long birth = CreatedTicks(runner.Handle);
                                        if (birth <= 0 || !Members().Contains(runner.Id) || WaitForSingleObject(runner.Handle, 0) != 258)
                                            throw new InvalidOperationException("the exact owned runner was not established live");
                                        int bound = Left(budget, RunnerExitBoundMs);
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
                                    var instruction = new List<string> { "i" + Number(++id) };
                                    if (parts[0] == "make") instruction.AddRange(new[] { "make", Instance, FixtureType });
                                    else if (parts[0] == "make-as")
                                    {
                                        if (parts.Length != 2) throw new InvalidDataException("make-as needs one ordinary Slim instance name");
                                        instruction.AddRange(new[] { "make", ChildText.Decode(parts[1]), FixtureType });
                                        report.Add("next-make " + parts[1]);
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
                                    string result = Bounded(() => Exchange(input, output, instruction), Left(budget, AnswerBoundMs), out fault);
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
                            if (workersPath != null)
                            {
                                string prerequisiteFailure = primary != null ? primary.ToString() : fault != null ? "Slim transport failed: " + fault
                                    : !exited || exitCode != 0 ? "the stock runner's normal exit is unestablished" : null;
                                Exception cleanup = null;
                                try { report.Add("next-after-runner " + (prerequisiteFailure == null ? "normal" : "failed " + ChildText.Encode(prerequisiteFailure))); }
                                catch (Exception failure) { cleanup = failure; }
                                try { nextRelease.EndWorkers(workersPath, prerequisiteFailure); }
                                catch (Exception failure) { cleanup = cleanup == null ? failure : new AggregateException(cleanup, failure); }
                                try { nextRelease.Checkpoint("after", afterPath); }
                                catch (Exception failure) { cleanup = cleanup == null ? failure : new AggregateException(cleanup, failure); }
                                try { report.Add("next-after-runner completed"); }
                                catch (Exception failure) { cleanup = cleanup == null ? failure : new AggregateException(cleanup, failure); }
                                if (cleanup != null)
                                    throw primary == null ? new AggregateException("the fixed after-runner cleanup failed", cleanup) : new AggregateException(primary, cleanup);
                            }
                        }
                    }
                }
                int left = Drain();
                report.Add("drained " + (left == 1 ? "true" : "false") + " " + Number(left));
            }
            return FixtureEntryChild.Completed;
        }

        // [Constraint] What remains of StepsBudgetMs, at most cap and never below zero.
        private static int Left(Stopwatch budget, int cap)
        {
            long left = StepsBudgetMs - budget.ElapsedMilliseconds;
            return (int)Math.Max(0, Math.Min(cap, left));
        }

        // [Constraint] A bounded test-owned file barrier and nothing else: it polls one marker path for the exact
        //   expected nonce, calls no product member, decides no outcome and reads no product state. Null once the
        //   marker holds that nonce; otherwise the refusal text, which stops the steps like any other fault. Its
        //   caller already clamped boundMs to the run's one remaining step budget, so no poll resets or extends the
        //   budget. Each poll opens and closes the marker, holding nothing of the caller's.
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

        // [Constraint] The marker's current text, trimmed, or null while it does not exist or cannot be read yet: a
        //   missing file or a transient sharing refusal is simply "not published yet", because only the exact nonce
        //   ever satisfies the barrier.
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

        // [Constraint] The report file, created new and shared for reading; each line is written and flushed at once.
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

        // [Constraint] One Slim V0.5 message: six ASCII digits of the UTF-8 byte count, ':', then the instruction list
        //   holding this one instruction. A list is '[', its six-digit item count and ':', then per item its six-digit
        //   UTF-16 length, ':', the item and ':', then ']'. The whole message goes out in one write, because the
        //   stock 2022.11.13 stdio port pads a short read with zero bytes instead of waiting for the rest.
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

        private static List<string> Parse(string list)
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

        // [Constraint] A bounded wait for one blocking stdio exchange: an expiry or fault is reported, never retried;
        //   the abandoned read ends when the runner exits or the owned Job closes.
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

        // [Constraint] A controlled live-scope stimulus: the last actual observation must name exactly one browser
        //   root with a known image, command line and birth. Unknown images, or unknown browser fields, refuse.
        //   The terminating handle must still match that exact birth/image and this child's current OWN Job list.
        //   Only that handle is terminated; its exit is bounded at 30 s and its pin remains held through every later
        //   Slim call, letting the real runtime observe the exited object before retirement releases its own pins.
        //   The pin owner closes it even when transport, a step or reporting throws. No process is selected by name alone.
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

        // [Constraint] Kills the one private host: the single member of this Job whose image is hostImage (ordinal,
        //   ignoring case) and whose parent is the runner. Its creation time is read again through the handle that
        //   terminates it, so a reused pid is never killed; then it waits up to 30 s for the exit. Answers "killed
        //   <pid> <creation UTC ticks> <exit code or none>", or "killed none <reason>" when no single such host exists
        //   or its identity changed; nothing else is ever terminated.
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

        // [Constraint] PROCESS_BASIC_INFORMATION (class 0): six pointer-sized fields, the parent pid the last one.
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

        // [Constraint] Every distinct file the runner process has mapped (image or data views, as the device path
        //   GetMappedFileName answers), walking its address space once with VirtualQueryEx. The CLR maps IL-only
        //   assemblies itself, so they appear here although the loader's module list omits them. A 64-bit layout of
        //   MEMORY_BASIC_INFORMATION; a fault is reported as one null entry followed by its text.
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

        // [Constraint] Waits, polling the owned Job's own process list, until this process is its only member or the
        //   bound passes; answers the member count last seen. It observes; it ends nothing.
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

        // [Constraint] The process ids of the Job this process belongs to (a NULL job handle names it), nested Jobs'
        //   members included.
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

        // [Constraint] One independent physical witness before recovery: valid87/different birth establishes absence;
        //   same birth needs a signalled native exit, readable code and known exit UTC, then retains this own pin.
        //   No product output chooses the branch. Alive/denied/unreadable/malformed refuses without retry or sleep.
        //   Unknown/absent setup closes its query; an exited witness owns its exact handle until Dispose, so the
        //   replacement reader can observe that same exited object. It acts on no process and grants no cleanup authority.
        internal sealed class ClosedIdentityWitness : IDisposable
        {
            private IntPtr _process;
            private ClosedIdentityWitness(bool absent, long exitUtcTicks, uint? exitCode, IntPtr process, string refusal, string detail)
            { IsAbsent = absent; ExitUtcTicks = exitUtcTicks; ExitCode = exitCode; _process = process; Refusal = refusal; Detail = detail; }
            internal bool IsAbsent { get; }
            internal long ExitUtcTicks { get; }
            internal uint? ExitCode { get; }
            internal string Refusal { get; }
            private string Detail { get; }

            internal string Describe()
            {
                return Refusal != null ? "Unknown: " + Refusal : IsAbsent ? "NotPresent: " + Detail :
                    "Exited: " + Detail + "; code " + Number(ExitCode.Value) + "; exit UTC ticks " + Number(ExitUtcTicks);
            }

            internal static ClosedIdentityWitness Read(int pid, long birthUtcTicks)
            {
                long epoch = DateTime.FromFileTimeUtc(0).Ticks;
                if (pid <= 0 || birthUtcTicks <= epoch || birthUtcTicks > DateTime.MaxValue.Ticks)
                    return Unknown("malformed exact identity");
                IntPtr process = OpenProcess(QueryLimited | Synchronize, false, pid);
                int error = Marshal.GetLastWin32Error();
                if (process == IntPtr.Zero)
                    return error == 87 ? new ClosedIdentityWitness(true, 0, null, IntPtr.Zero, null, "no such PID (87)") :
                        Unknown("OpenProcess refused, Win32 " + Number(error));
                try
                {
                    long created, exited, kernel, user;
                    bool read = GetProcessTimes(process, out created, out exited, out kernel, out user);
                    int timeError = Marshal.GetLastWin32Error();
                    if (!read) return Unknown("GetProcessTimes refused, Win32 " + Number(timeError));
                    if (created <= 0 || created > DateTime.MaxValue.Ticks - epoch) return Unknown("malformed creation time");
                    if (created != birthUtcTicks - epoch)
                        return new ClosedIdentityWitness(true, 0, null, IntPtr.Zero, null, "different birth FILETIME " + Number(created));
                    uint state = WaitForSingleObject(process, 0);
                    if (state != 0) return Unknown(state == 258 ? "the exact process is still alive" : "native exit state unreadable");
                    uint code;
                    if (!GetExitCodeProcess(process, out code)) return Unknown("exit code unreadable, Win32 " + Number(Marshal.GetLastWin32Error()));
                    if (exited <= 0 || exited > DateTime.MaxValue.Ticks - epoch) return Unknown("exit UTC unavailable");
                    var witness = new ClosedIdentityWitness(false, exited + epoch, code, process, null, "same birth and native signalled exit");
                    process = IntPtr.Zero;
                    return witness;
                }
                finally
                {
                    if (process != IntPtr.Zero && !CloseHandle(process))
                        throw new InvalidOperationException("the closed-identity setup query could not be closed");
                }
            }

            private static ClosedIdentityWitness Unknown(string refusal)
            { return new ClosedIdentityWitness(false, 0, null, IntPtr.Zero, refusal, null); }

            public void Dispose()
            {
                if (_process == IntPtr.Zero) return;
                if (!CloseHandle(_process)) throw new InvalidOperationException("the closed-identity witness pin could not be closed");
                _process = IntPtr.Zero;
            }
        }

        internal static long CreatedTicks(IntPtr process)
        {
            long exited;
            return CreatedTicks(process, out exited);
        }

        // [Constraint] Retain the exit field of the same existing exact-handle query; this adds no observer or pin.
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

        // [Constraint] ProcessCommandLineInformation (60): a UNICODE_STRING (Length, MaximumLength, then a pointer
        //   aligned to IntPtr.Size) followed by its text in the same buffer.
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
