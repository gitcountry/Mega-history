//◆ Scope: Drives actual stock Slim exchanges and records neutral observed answers and owned members.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     The finite neutral step/report grammar, observed replies, process identities and Job cleanup.
    //◆   Excludes:   Business verdicts or product occurrence time inferred from driver-clock marks.
    //◆ Invariant:    One caller-selected steps budget covers every step, with separate finite exchange, runner exit,
    //◆               stderr and drain limits. A transport fault stops dispatch without replay or bye. Retain known
    //◆               report facts.
    //◆ Duty:
    //◆   Actor:      Slim driver.
    //◆   Do:         Check a nonce under the remaining steps cut. Create observers only for explicit actions. Intervene
    //◆               only on an exact revalidated owned process. Observe a host's exit on its pinned handle without
    //◆               ending it or guessing from absence.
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

        //◆ Invariant:    The explicit budget replaces the steps duration only. One Stopwatch supplies every action's
        //◆               remaining time. The separate exchange and cleanup caps stay fixed.
        internal static int Run(string runnerImage, string fixtureAssembly, string stepsPath, string reportPath, int stepsBudgetMs)
        {
            return Run(runnerImage, fixtureAssembly, stepsPath, reportPath, stepsBudgetMs, 0, null);
        }

        //◆ Invariant:    The stock runner starts through the facility's isolated-console launcher, which sets the
        //◆               fresh console it alone is on to the code page and starts the runner there with these pipes.
        //◆               Every runner step then acts on the runner the launcher names, never on the launcher.
        internal static int RunOnConsole(int codePage, string consoleReport, string runnerImage, string fixtureAssembly, string stepsPath, string reportPath)
        {
            return Run(runnerImage, fixtureAssembly, stepsPath, reportPath, StepsBudgetMs, codePage, consoleReport);
        }

        private static int Run(string runnerImage, string fixtureAssembly, string stepsPath, string reportPath, int stepsBudgetMs, int codePage, string consoleReport)
        {
            string[] steps = File.ReadAllLines(stepsPath);
            string runnerArguments = "-r fitSharp.Slim.Service.Runner " + Quote(fixtureAssembly) + " 1";
            var start = codePage == 0
                ? new ProcessStartInfo(runnerImage, runnerArguments)
                : new ProcessStartInfo(IsolatedConsole.ExecutablePath, "own " + Number(codePage) + " " + Quote(consoleReport) + " " + Quote(runnerImage) + " " + runnerArguments);
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardInput = true;
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            start.WorkingDirectory = Path.GetDirectoryName(runnerImage);
            var report = new ReportLines(reportPath);
            var failures = new List<Exception>();
            var hostWatch = new WatchedHostExit(report.Add);
            var workerWindows = new WorkerWindowWatch(report.Add);
            var exitedMember = new ExitedMemberPin();
            var awaitedHost = new AwaitedHostPin();
            bool traceDrain = false;
            try
            {
                using (Process runner = Process.Start(start))
                using (var stock = codePage == 0 ? new StockRunner(runner) : StockRunner.Named(runner, consoleReport, RunnerExitBoundMs))
                {
                    var budget = Stopwatch.StartNew();
                    Func<int> remaining = () => Left(budget, stepsBudgetMs, int.MaxValue);
                    var heldPayload = HeldPayloadWorkerInterruption.IsNeeded(steps)
                        ? new HeldPayloadWorkerInterruption(stock.Pid, runnerImage, remaining, report.Add,
                            (image, mode, ownedRoot) => KillObservedWorker(image, mode, ownedRoot, exitedMember, remaining))
                        : null;
                    try
                    {
                        string fault = null;
                        bool runnerKilled = false;
                        bool closeAfterMarkerDenial = false;
                        bool exited = false;
                        int? exitCode = null;
                        Task<string> errors = runner.StandardError.ReadToEndAsync();
                        WitWatch.StartWatcher();
                        WitWatch.Mark("runner " + Number(stock.Pid));
                        report.Add("runner " + Number(stock.Pid) + " " + Number(CreatedTicks(stock.Handle)));
                        Stream input = runner.StandardInput.BaseStream;
                        Stream output = runner.StandardOutput.BaseStream;
                        string handshake = Bounded(() => Handshake(output), Left(budget, stepsBudgetMs, AnswerBoundMs), out fault);
                        report.Add("handshake " + ChildText.Encode(handshake));
                        if (fault == null)
                        {
                            int id = 0;
                            bool replyUncollected = false;
                            string clockDomain = null;
                            List<SlimMember> observed = null;
                            var table = new List<List<string>>();
                            foreach (string step in steps)
                            {
                                if (remaining() <= 0) { fault = "the steps budget ended before the next step"; break; }
                                string[] parts = step.Split(' ');
                                if (parts[0] == "await-marker" || parts[0] == "pause") WitWatch.Mark("step " + parts[0]);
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
                                    traceDrain = true;
                                    observed = Observe(stock.Handle, report);
                                    continue;
                                }
                                if (parts[0] == "observe-member-exits")
                                {
                                    if (parts.Length != 2 || observed == null)
                                        throw new InvalidDataException("observe-member-exits needs the prior observation and an image");
                                    ObserveMemberExits(observed, ChildText.Decode(parts[1]), report);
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
                                    if (barrier != null)
                                    {
                                        fault = barrier;
                                        closeAfterMarkerDenial = !replyUncollected && !runnerKilled;
                                        break;
                                    }
                                    continue;
                                }
                                if (parts[0] == "kill-host")
                                {
                                    report.Add(KillHost(stock.Pid, ChildText.Decode(parts[1]), remaining));
                                    continue;
                                }
                                //◆ Invariant:    Each console is read from inside by attaching this console-less child
                                //◆               to it and leaving it again; the host is the one member matching
                                //◆               image and runner parent, else its line names the match count.
                                if (parts[0] == "observe-console")
                                {
                                    if (parts.Length != 2) throw new InvalidDataException("observe-console needs the host image");
                                    report.Add("console runner " + Number(stock.Pid) + " " + ChildText.Encode(IsolatedConsole.Of(stock.Pid).Describe()));
                                    int matches;
                                    int host = HostOf(stock.Pid, ChildText.Decode(parts[1]), out matches);
                                    report.Add(host == 0
                                        ? "console host ~ " + ChildText.Encode(Number(matches) + " matching hosts")
                                        : "console host " + Number(host) + " " + ChildText.Encode(IsolatedConsole.Of(host).Describe()));
                                    continue;
                                }
                                //◇ JustifyNonobviousChoice:
                                //◇   Choice:     Arm the worker-window observer before the call that kicks the worker.
                                //◇   Because:    A console window appears as the worker starts; only an observer
                                //◇               already polling can sample from the worker's first rounds.
                                if (parts[0] == "watch-worker-window")
                                {
                                    if (parts.Length != 4) throw new InvalidDataException("watch-worker-window needs the worker image, its mode and a bound in milliseconds");
                                    workerWindows.Arm(ChildText.Decode(parts[1]), ChildText.Decode(parts[2]),
                                        int.Parse(ChildText.Decode(parts[3]), NumberStyles.None, CultureInfo.InvariantCulture),
                                        () => Left(budget, stepsBudgetMs, int.MaxValue));
                                    continue;
                                }
                                //◇ JustifyNonobviousChoice:
                                //◇   Choice:     Arm the observer before dispatching the short-lived host's subject.
                                //◇   Because:    A host that starts and exits during one call cannot be selected
                                //◇               afterwards. The observer only reads and waits.
                                if (parts[0] == "watch-host-exit")
                                {
                                    if (parts.Length != 3) throw new InvalidDataException("watch-host-exit needs the host image and a bound in milliseconds");
                                    hostWatch.Arm(stock.Pid, ChildText.Decode(parts[1]),
                                        int.Parse(ChildText.Decode(parts[2]), NumberStyles.None, CultureInfo.InvariantCulture),
                                        () => Left(budget, stepsBudgetMs, int.MaxValue));
                                    continue;
                                }
                                if (parts[0] == "await-host-exit")
                                {
                                    if (parts.Length != 3) throw new InvalidDataException("await-host-exit needs the host image and a bound in milliseconds");
                                    int exitBound = int.Parse(ChildText.Decode(parts[2]), NumberStyles.None, CultureInfo.InvariantCulture);
                                    report.Add(AwaitHostExit(stock.Pid, ChildText.Decode(parts[1]), Math.Min(exitBound, Left(budget, stepsBudgetMs, int.MaxValue)), awaitedHost));
                                    continue;
                                }
                                if (parts[0] == "kill-runner")
                                {
                                    if (parts.Length != 1 || runnerKilled) throw new InvalidDataException("kill-runner is one exact owned-runner stimulus");
                                    long birth = CreatedTicks(stock.Handle);
                                    if (birth <= 0 || !Members().Contains(stock.Pid) || WaitForSingleObject(stock.Handle, 0) != 258)
                                        throw new InvalidOperationException("the exact owned runner was not established live");
                                    int bound = Left(budget, stepsBudgetMs, RunnerExitBoundMs);
                                    if (bound <= 0 || !TerminateProcess(stock.Handle, KilledExitCode) || WaitForSingleObject(stock.Handle, (uint)bound) != 0)
                                        throw new InvalidOperationException("the owned runner's termination was not observed");
                                    uint code;
                                    if (!GetExitCodeProcess(stock.Handle, out code)) throw new InvalidOperationException("the owned runner's exit code was unavailable");
                                    long exit;
                                    if (CreatedTicks(stock.Handle, out exit) != birth || exit <= 0) throw new InvalidOperationException("the owned runner's exit occurrence was unavailable");
                                    report.Add("killed " + Number(stock.Pid) + " " + Number(birth) + " " + Number(code));
                                    report.Add("runner-exit-occurrence " + Number(exit));
                                    runnerKilled = true;
                                    continue;
                                }
                                //◆ Invariant:    A completed member kill also reports that member's own exit
                                //◆               occurrence, read through the same retained handle.
                                if (parts[0] == "kill-observed-browser" || parts[0] == "kill-observed-driver")
                                {
                                    if (parts.Length != 2) throw new InvalidDataException(parts[0] + " needs the member image");
                                    string image = ChildText.Decode(parts[1]);
                                    string killed = parts[0] == "kill-observed-driver"
                                        ? KillObservedDriver(observed, image, exitedMember, remaining)
                                        : KillObservedBrowser(observed, image, exitedMember, remaining);
                                    report.Add(killed);
                                    if (!killed.StartsWith("killed none ", StringComparison.Ordinal)) report.Add(ExitOccurrence(exitedMember));
                                    continue;
                                }
                                //◆ Precondition: One prior send-call reply is uncollected under the last id.
                                if (parts[0] == "collect")
                                {
                                    if (parts.Length != 1 || !replyUncollected || runnerKilled)
                                        throw new InvalidDataException("collect reads one uncollected send-call reply from a live runner");
                                    string pending = "i" + Number(id);
                                    string collected = Bounded(() => Receive(output, pending), Left(budget, stepsBudgetMs, AnswerBoundMs), out fault);
                                    if (fault != null) break;
                                    replyUncollected = false;
                                    report.Add("answer " + ChildText.Encode(collected));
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
                                //◆ Precondition:
                                //◆   Requires:   Each table cell is text, not null.
                                //◆   By:         Stock Slim carries no null cell. Refuse it before call-table instead
                                //◆               of converting it to empty.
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
                                if (replyUncollected) throw new InvalidDataException("the prior Slim reply is still uncollected");
                                var instruction = new List<string> { "i" + Number(++id) };
                                //◆ Invariant:    Forward decoded trailing fields unchanged as the stock constructor's
                                //◆               arguments. Without fields, make sends no arguments.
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
                                //◇ CiteReliedOnFact:
                                //◇   Source:     Stock Document.Read recursion.
                                //◇   Fact:       An item whose text is itself a list carries the nested table. Reuse
                                //◇               List at both levels and consume the accumulated rows once.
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
                                if (parts[0] == "send-call")
                                {
                                    //◆ Precondition: The course kills the exact runner or collects this reply
                                    //◆               before any next exchange.
                                    Bounded(() =>
                                    {
                                        SendInstruction(input, instruction);
                                        return null;
                                    }, Left(budget, stepsBudgetMs, AnswerBoundMs), out fault);
                                    if (fault != null) break;
                                    replyUncollected = true;
                                    continue;
                                }
                                string witStep = WitWatch.Label(instruction);
                                WitWatch.Mark("slim.send " + witStep);
                                string result = Bounded(() => Exchange(input, output, instruction), Left(budget, stepsBudgetMs, AnswerBoundMs), out fault);
                                WitWatch.Mark("slim.answer " + witStep + " => " + WitWatch.Answer(result));
                                WitWatch.Alive(instruction[0]);
                                if (fault != null) break;
                                report.Add("answer " + ChildText.Encode(result));
                            }
                            if (replyUncollected && !runnerKilled && fault == null)
                                fault = "a sent-only call was not followed by the expected runner kill";
                        }
                        if (fault != null) report.Add("transport " + ChildText.Encode(fault));
                        if (fault == null && !runnerKilled) Send(input, Encoding.ASCII.GetBytes("bye"));
                        else if (closeAfterMarkerDenial && WaitForSingleObject(stock.Handle, 0) == 258)
                        {
                            //◇ JustifyNonobviousChoice:
                            //◇   Choice:     Keep observing teardown if the pipe closes before bye.
                            //◇   Because:    The denial is already recorded. Runner exit can race this write.
                            try { Send(input, Encoding.ASCII.GetBytes("bye")); }
                            catch (IOException) { }
                        }
                        input.Close();
                        exited = runner.WaitForExit(RunnerExitBoundMs);
                        exitCode = exited ? (int?)runner.ExitCode : null;
                        report.Add("stderr " + ChildText.Encode(errors.Wait(ErrorReadBoundMs) ? errors.Result : null));
                        report.Add("runner-exit " + (exitCode.HasValue ? Number(exitCode.Value) : "none"));
                    }
                    catch (Exception failure) { failures.Add(failure); }
                    try { if (heldPayload != null) heldPayload.Dispose(); }
                    catch (Exception cleanup) { failures.Add(cleanup); }
                }
            }
            catch (Exception failure) { failures.Add(failure); }
            try { awaitedHost.Dispose(); }
            catch (Exception cleanup) { failures.Add(cleanup); }
            try { exitedMember.Dispose(); }
            catch (Exception cleanup) { failures.Add(cleanup); }
            try { workerWindows.Dispose(); }
            catch (Exception cleanup) { failures.Add(cleanup); }
            try { hostWatch.Dispose(); }
            catch (Exception cleanup) { failures.Add(cleanup); }
            WitWatch.Mark("runner.exited");
            try
            {
                int left = Drain(traceDrain ? report : null);
                WitWatch.Mark("drained " + Number(left));
                WitWatch.StopWatcher();
                report.Add("drained " + (left == 1 ? "true" : "false") + " " + Number(left));
                if (left != 1) ObserveMembers(report, "drain-member ");
            }
            catch (Exception cleanup) { failures.Add(cleanup); }
            try { report.Dispose(); }
            catch (Exception cleanup) { failures.Add(cleanup); }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("Slim steps and owned cleanup failed", failures);
            return FixtureEntryChild.Completed;
        }

        private static int Left(Stopwatch budget, int stepsBudgetMs, int cap)
        {
            long left = stepsBudgetMs - budget.ElapsedMilliseconds;
            return (int)Math.Max(0, Math.Min(cap, left));
        }

        //◆ Invariant:    Only the expected nonce satisfies the marker. Each poll opens and closes the file under the
        //◆               remaining steps cut. Otherwise a refusal stops the steps.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Flush each line of the exclusively created report.
        //◇   Because:    A live observer can read complete retained facts while the child still runs.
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

        //◆ Invariant:    Slim V0.5 uses six ASCII digits of UTF-8 byte count, a colon and the instruction list. A list
        //◆               carries brackets, a six-digit count and six-digit UTF-16 lengths delimiting its elements.
        //◇ CiteReliedOnFact:
        //◇   Source:     Stock FitSharp 2022.11.13 stdio.
        //◇   Fact:       A short read pads with zeros, so write each complete message together.
        private static string Exchange(Stream input, Stream output, List<string> instruction)
        {
            SendInstruction(input, instruction);
            return Receive(output, instruction[0]);
        }

        private static string Receive(Stream output, string instructionId)
        {
            string header = Encoding.ASCII.GetString(ReadExactly(output, 7));
            if (header[6] != ':') throw new InvalidDataException("not a Slim message header: " + header);
            string answer = Encoding.UTF8.GetString(ReadExactly(output, int.Parse(header.Substring(0, 6), NumberStyles.None, CultureInfo.InvariantCulture)));
            List<string> results = Parse(answer);
            if (results.Count != 1) throw new InvalidDataException("expected one result, got " + Number(results.Count) + ": " + answer);
            List<string> pair = Parse(results[0]);
            if (pair.Count != 2 || pair[0] != instructionId) throw new InvalidDataException("unexpected result shape: " + results[0]);
            return pair[1];
        }

        private static void SendInstruction(Stream input, List<string> instruction)
        { Send(input, Encoding.UTF8.GetBytes(List(new List<string> { List(instruction) }))); }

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

        //◆ Invariant:    A failed or expired blocking stdio exchange is reported without retry. The runner's exit or
        //◆               owned Job close ends an abandoned read.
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

        private static List<SlimMember> Observe(IntPtr runner, ReportLines report)
        {
            report.Add("observe");
            List<SlimMember> observed = ObserveMembers(report, "member ");
            foreach (string mapped in MappedFiles(runner)) report.Add("mapped " + ChildText.Encode(mapped));
            report.Add("observed");
            return observed;
        }

        //◆ Scope: Snapshot only this driver's own Job membership, releasing every temporary process handle.
        private static List<SlimMember> ObserveMembers(ReportLines report, string prefix)
        {
            var observed = new List<SlimMember>();
            foreach (int pid in Members())
            {
                IntPtr process = OpenProcess(QueryLimited, false, pid);
                if (process == IntPtr.Zero)
                {
                    observed.Add(new SlimMember(pid, -1, null, null));
                    report.Add(prefix + Number(pid) + " -1 ~ ~");
                    continue;
                }
                try
                {
                    var member = new SlimMember(pid, CreatedTicks(process), Image(process), CommandLine(process));
                    observed.Add(member);
                    report.Add(prefix + Number(pid) + " " + Number(member.CreatedTicks) + " " + ChildText.Encode(member.Image) + " " + ChildText.Encode(member.CommandLine));
                }
                finally
                {
                    CloseHandle(process);
                }
            }
            return observed;
        }

        //◆ Invariant:    Compare the previous birth on the reopened handle before judging it. An inaccessible
        //◆               handle is unknown unless Windows identifies the PID as absent.
        private static void ObserveMemberExits(List<SlimMember> observed, string image, ReportLines report)
        {
            foreach (SlimMember member in observed)
            {
                if (!string.Equals(member.Image, image, StringComparison.OrdinalIgnoreCase)) continue;
                string status = "unknown";
                IntPtr handle = OpenProcess(QueryLimited | Synchronize, false, member.Pid);
                if (handle == IntPtr.Zero)
                {
                    if (Marshal.GetLastWin32Error() == ErrorInvalidParameter) status = "absent";
                }
                else
                {
                    try
                    {
                        long created = CreatedTicks(handle);
                        if (created > 0 && created != member.CreatedTicks) status = "reused";
                        else if (created > 0)
                        {
                            uint wait = WaitForSingleObject(handle, 0);
                            if (wait == 0) status = "signalled";
                            else if (wait == 258) status = "alive";
                        }
                    }
                    finally { CloseHandle(handle); }
                }
                report.Add("observed-member-exit " + Number(member.Pid) + " " + Number(member.CreatedTicks) + " " + status);
            }
        }

        //◆ Duty:
        //◆   Actor:      Owned browser intervention.
        //◆   Do:         Select one last-observed root by birth, image, live command line and current Job membership.
        //◆               Revalidate and terminate only that handle, observe exit within the bound and retain the pin
        //◆               through later calls. Unknown identity refuses.
        private static string KillObservedBrowser(List<SlimMember> observed, string browserImage, ExitedMemberPin pin,
            Func<int> remaining)
        {
            return KillObservedRoot(observed, browserImage, "browser",
                commandLine => !commandLine.Contains("--type="), pin, remaining);
        }

        //◆ Duty:
        //◆   Actor:      Owned driver intervention.
        //◆   Do:         Select the one last-observed member of the exact staged driver image whose argument vector
        //◆               names that stage's driver bundle followed by run-driver. Then act as the browser intervention.
        //◇ CiteReliedOnFact:
        //◇   Source:     The staged Playwright distribution and DriverSettlementChild.IsDriver.
        //◇   Fact:       The interpreter is .playwright\node\win32_x64\node.exe; the bundle is
        //◇               .playwright\package\cli.js under the same stage.
        private static string KillObservedDriver(List<SlimMember> observed, string driverImage, ExitedMemberPin pin,
            Func<int> remaining)
        {
            if (string.IsNullOrEmpty(driverImage)) return "killed none " + ChildText.Encode("no exact driver image");
            string bundle = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(driverImage), "..", "..", "package", "cli.js"));
            return KillObservedRoot(observed, driverImage, "driver", commandLine =>
            {
                string[] arguments = Argv(commandLine);
                if (arguments == null) return false;
                for (int at = 1; at + 1 < arguments.Length; at++)
                    if (string.Equals(arguments[at], bundle, StringComparison.OrdinalIgnoreCase) && arguments[at + 1] == "run-driver")
                        return true;
                return false;
            }, pin, remaining);
        }

        private static string KillObservedRoot(List<SlimMember> observed, string rootImage, string role,
            Func<string, bool> isRoot, ExitedMemberPin pin, Func<int> remaining)
        {
            if (pin.Handle != IntPtr.Zero) return "killed none " + ChildText.Encode("an exited member is already pinned");
            if (observed == null || string.IsNullOrEmpty(rootImage)) return "killed none " + ChildText.Encode("no exact " + role + " observation");
            var candidates = new List<SlimMember>();
            foreach (SlimMember member in observed)
            {
                if (member.Image == null) return "killed none " + ChildText.Encode("an observed member image is unknown");
                if (!string.Equals(member.Image, rootImage, StringComparison.OrdinalIgnoreCase)) continue;
                if (member.CreatedTicks <= 0 || member.CommandLine == null) return "killed none " + ChildText.Encode("an observed " + role + " identity is unknown");
                if (isRoot(member.CommandLine)) candidates.Add(member);
            }
            if (candidates.Count != 1) return "killed none " + ChildText.Encode(Number(candidates.Count) + " observed " + role + " roots");
            SlimMember selected = candidates[0];
            IntPtr process = OpenProcess(QueryLimited | Terminate | Synchronize, false, selected.Pid);
            if (process == IntPtr.Zero) return "killed none " + ChildText.Encode("the observed " + role + " could not be opened: " + Number(Marshal.GetLastWin32Error()));
            try
            {
                if (CreatedTicks(process) != selected.CreatedTicks || !string.Equals(Image(process), rootImage, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(CommandLine(process), selected.CommandLine, StringComparison.Ordinal))
                    return "killed none " + ChildText.Encode("the observed " + role + " identity changed");
                if (!Members().Contains(selected.Pid)) return "killed none " + ChildText.Encode("the observed " + role + " is not in this child's current Job");
                if (WaitForSingleObject(process, 0) != 258) return "killed none " + ChildText.Encode("the observed " + role + " is not established live");
                if (remaining() <= 0) return "killed none " + ChildText.Encode("the steps budget ended before intervention");
                if (!TerminateProcess(process, KilledExitCode)) return "killed none " + ChildText.Encode("TerminateProcess failed: " + Number(Marshal.GetLastWin32Error()));
                pin.Handle = process;
                process = IntPtr.Zero;
                uint code = 0;
                bool exited = WaitForSingleObject(pin.Handle, (uint)Math.Min(30000, remaining())) == 0
                    && GetExitCodeProcess(pin.Handle, out code);
                return "killed " + Number(selected.Pid) + " " + Number(selected.CreatedTicks) + " " + (exited ? Number(code) : "none");
            }
            finally
            {
                if (process != IntPtr.Zero) CloseHandle(process);
            }
        }

        private static string ExitOccurrence(ExitedMemberPin pin)
        {
            long exit;
            CreatedTicks(pin.Handle, out exit);
            return "member-exit-occurrence " + (exit > 0 ? Number(exit) : "none");
        }

        private sealed class ExitedMemberPin : IDisposable
        {
            internal IntPtr Handle;
            public void Dispose()
            {
                if (Handle != IntPtr.Zero && !CloseHandle(Handle))
                    throw new InvalidOperationException("exited member pin close failed: " + Marshal.GetLastWin32Error());
                Handle = IntPtr.Zero;
            }
        }

        //◆ Precondition:
        //◆   Requires:   Exactly one live member of this child's Job matches the image, worker mode and subject root at
        //◆               the required Windows argument positions.
        //◆   By:         An unsplittable command line never qualifies.
        //◆ Duty:
        //◆   Actor:      Owned worker intervention.
        //◆   Do:         Reopen and revalidate birth, image, exact command line and membership before ending only that
        //◆               handle. Report PID, creation ticks and observed exit code, or a refusal with filter counts.
        private static string KillObservedWorker(string image, string mode, string ownedRoot, ExitedMemberPin pin,
            Func<int> remaining)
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
                if (remaining() <= 0) return "killed none " + ChildText.Encode("the steps budget ended before intervention");
                if (!TerminateProcess(worker, KilledExitCode)) return "killed none " + ChildText.Encode("TerminateProcess failed: " + Number(Marshal.GetLastWin32Error()));
                pin.Handle = worker;
                worker = IntPtr.Zero;
                uint code = 0;
                bool exited = WaitForSingleObject(pin.Handle, (uint)Math.Min(30000, remaining())) == 0
                    && GetExitCodeProcess(pin.Handle, out code);
                return "killed " + Number(found[0].Key) + " " + Number(created) + " " + (exited ? Number(code) : "none");
            }
            finally
            {
                if (worker != IntPtr.Zero) CloseHandle(worker);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The worker launch vector.
        //◇   Fact:       At least five arguments, with whole mode at argument 1 and requested ownedRoot at argument 2.
        //◇               A textual substring does not match.
        internal static bool IsKickedWorker(string[] arguments, string mode, string ownedRoot)
        {
            if (arguments == null || arguments.Length < 5) return false;
            if (!string.Equals(arguments[1], mode, StringComparison.Ordinal)) return false;
            return ownedRoot == null || string.Equals(arguments[2], ownedRoot, StringComparison.OrdinalIgnoreCase);
        }

        internal static string[] Argv(string commandLine)
        {
            try { return JobLaunch.Arguments(commandLine); }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        //◆ Duty:
        //◆   Actor:      Host-exit observation.
        //◆   Do:         Pin one owned member whose exact image and parent identify the private host. Read creation
        //◆               through the handle used to wait. Keep that same pin for later calls and refuse image
        //◆               substitution.
        //◆ BoundInference:
        //◆   From:       The host-exit report.
        //◆   Warrants:   Exited needs the signaled pin and its exit code when readable. Running is a timed-out wait.
        //◆               Unavailable covers selection or wait failure. Absence is no exit; rights are query/wait only.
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

        //◆ Duty:
        //◆   Actor:      Armed host observer.
        //◆   Do:         Poll for one exact owned host of the runner, recheck birth on its handle and observe exit on
        //◆               that handle. Publish one report line, even for an unobserved host or observer failure. Dispose
        //◆               stops and joins the observer and never replaces the primary case failure.
        //◆ Scope:
        //◆   Covers:     Positive native host observation across a single authored call.
        //◆   Excludes:   Starting, ending or signaling the host. Polling locates the pin and cannot establish exit.
        private sealed class WatchedHostExit : IDisposable
        {
            private readonly Action<string> _report;
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Signal polling readiness with a completion source.
            //◇   Because:    Arm needs a positive rendezvous. A late signal must not touch a disposed native event.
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

            //◆ Duty:
            //◆   Actor:      Arm.
            //◆   Do:         Start one observer under its declared bound and the remaining steps budget. Return only
            //◆               after polling is established, or refuse without dispatching the subject.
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

            private int Left(Stopwatch waited, Func<int> remaining)
            {
                long elapsed = waited.ElapsedMilliseconds;
                return (int)Math.Max(0, Math.Min(_boundMs - Math.Min(_boundMs, elapsed), remaining()));
            }

            //◆ Invariant:    A host pin is accepted only after one candidate survives all checks and creation time is
            //◆               read through the same handle. Identity changes during listing/opening refuse.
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

            //◆ Duty:
            //◆   Actor:      Observer disposal.
            //◆   Do:         Stop and join the poll within its bound. If it joins, release its pin and report the
            //◆               result. If it still acts, report the owed observation without reading its incomplete
            //◆               result or closing its active handle.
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
                    if (!CloseHandle(_handle))
                        throw new InvalidOperationException("watched host pin close failed: " + Marshal.GetLastWin32Error());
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

        //◆ Invariant:    Each script retains at most one exact host pin across waits until Dispose, including when it
        //◆               leaves active Job membership. Never reselect by PID.
        private sealed class AwaitedHostPin : IDisposable
        {
            internal IntPtr Handle;
            internal int Pid;
            internal long Created;
            internal string Image;
            public void Dispose()
            {
                if (Handle != IntPtr.Zero && !CloseHandle(Handle))
                    throw new InvalidOperationException("awaited host pin close failed: " + Marshal.GetLastWin32Error());
                Handle = IntPtr.Zero;
            }
        }

        //◆ Duty:
        //◆   Actor:      Owned private-host intervention.
        //◆   Do:         Select the one owned member matching image and runner parent. Confirm creation time through
        //◆               the handle before terminating it and observe exit within the remaining steps budget, capped
        //◆               at 30 seconds. Refuse missing, multiple or changed identities and an ended budget.
        private static string KillHost(int runnerPid, string hostImage, Func<int> remaining)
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
                if (created != found[0].Value || created <= 0
                    || !string.Equals(Image(host), hostImage, StringComparison.OrdinalIgnoreCase)
                    || Parent(host) != runnerPid || !Members().Contains(found[0].Key))
                    return "killed none " + ChildText.Encode("the host's identity changed");
                if (WaitForSingleObject(host, 0) != 258)
                    return "killed none " + ChildText.Encode("the host is not established live");
                if (remaining() <= 0) return "killed none " + ChildText.Encode("the steps budget ended before intervention");
                if (!TerminateProcess(host, KilledExitCode)) return "killed none " + ChildText.Encode("TerminateProcess failed: " + Number(Marshal.GetLastWin32Error()));
                uint code = 0;
                bool exited = WaitForSingleObject(host, (uint)Math.Min(30000, remaining())) == 0
                    && GetExitCodeProcess(host, out code);
                return "killed " + Number(found[0].Key) + " " + Number(created) + " " + (exited ? Number(code) : "none");
            }
            finally
            {
                CloseHandle(host);
            }
        }

        private static int HostOf(int runnerPid, string hostImage, out int matches)
        {
            var found = new List<int>();
            foreach (int pid in Members())
            {
                IntPtr listed = OpenProcess(QueryLimited, false, pid);
                if (listed == IntPtr.Zero) continue;
                try
                {
                    if (string.Equals(Image(listed), hostImage, StringComparison.OrdinalIgnoreCase) && Parent(listed) == runnerPid) found.Add(pid);
                }
                finally
                {
                    CloseHandle(listed);
                }
            }
            matches = found.Count;
            return found.Count == 1 ? found[0] : 0;
        }

        //◆ Invariant:    The stock runner every step acts on. Started directly, it is the started process. Through the
        //◆               console launcher it is the child the launcher named, opened by pid and accepted only with the
        //◆               named birth. Only a handle opened here is closed here.
        private sealed class StockRunner : IDisposable
        {
            private const uint Access = 0x0400 | 0x0010 | QueryLimited | Synchronize | Terminate;
            private readonly bool _opened;

            internal StockRunner(Process started) : this(started.Id, started.Handle, false) { }

            private StockRunner(int pid, IntPtr handle, bool opened)
            {
                Pid = pid;
                Handle = handle;
                _opened = opened;
            }

            internal int Pid { get; }
            internal IntPtr Handle { get; }

            //◆ Duty:
            //◆   Actor:      Console route.
            //◆   Do:         Poll for the launcher's child file while the launcher lives, at most the bound, then open
            //◆               the named runner and check its birth. Refuse anything else.
            internal static StockRunner Named(Process launcher, string consoleReport, int boundMs)
            {
                string file = IsolatedConsole.ChildFile(consoleReport);
                var waited = Stopwatch.StartNew();
                while (!File.Exists(file))
                {
                    if (launcher.HasExited) throw new InvalidOperationException("the console launcher ended with " + Number(launcher.ExitCode) + " before naming a runner");
                    if (waited.ElapsedMilliseconds >= boundMs) throw new TimeoutException("the console launcher named no runner within " + Number(boundMs) + " ms");
                    System.Threading.Thread.Sleep(MarkerPollMs);
                }
                string[] identity = File.ReadAllText(file).Trim().Split(' ');
                int pid = int.Parse(identity[0], NumberStyles.None, CultureInfo.InvariantCulture);
                long created = long.Parse(identity[1], NumberStyles.None, CultureInfo.InvariantCulture);
                IntPtr handle = OpenProcess(Access, false, pid);
                if (handle == IntPtr.Zero) throw new InvalidOperationException("the named runner could not be opened: " + Number(Marshal.GetLastWin32Error()));
                if (CreatedTicks(handle) != created)
                {
                    CloseHandle(handle);
                    throw new InvalidOperationException("the named runner's identity changed");
                }
                return new StockRunner(pid, handle, true);
            }

            public void Dispose()
            {
                if (_opened) CloseHandle(Handle);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows PROCESS_BASIC_INFORMATION (0).
        //◇   Fact:       The parent PID is the last of six pointer-sized fields.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Walk mapped addresses with VirtualQueryEx and resolve device paths with GetMappedFileName.
        //◇   Because:    CLR-mapped IL assemblies need not appear in the loader list. Preserve a mapping fault
        //◇               explicitly.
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

        //◆ Scope:
        //◆   Covers:     Bounded Job drain, last seen member count and member-set changes after an explicit observe.
        //◆   Excludes:   Terminating a member.
        private static int Drain(ReportLines report)
        {
            var watch = Stopwatch.StartNew();
            var members = new HashSet<int>(Members());
            if (report != null) report.Add("drain-clock " + Number(Stopwatch.GetTimestamp()) + " " + Number(Stopwatch.Frequency));
            if (report != null) report.Add("drain-set 0 " + string.Join(",", members));
            while (members.Count != 1 && watch.ElapsedMilliseconds < DrainBoundMs)
            {
                System.Threading.Thread.Sleep(250);
                var next = new HashSet<int>(Members());
                if (report != null && !members.SetEquals(next))
                    report.Add("drain-set " + Number(watch.ElapsedMilliseconds) + " " + string.Join(",", next));
                members = next;
            }
            return members.Count;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows JobObjectBasicProcessIdList.
        //◇   Fact:       A null handle selects this process's Job and includes nested members.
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

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows ProcessCommandLineInformation (60).
        //◇   Fact:       The returned UNICODE_STRING has two length fields and a pointer aligned to IntPtr.Size, with
        //◇               its text in the same buffer.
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
        private const int ErrorInvalidParameter = 87;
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
