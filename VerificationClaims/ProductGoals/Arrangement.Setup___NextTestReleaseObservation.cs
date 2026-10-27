// ◆ Captures this stock next-test case's shipping reads, exact worker exits and untargeted own-Job observations;
//   observation failures are retained for the final assertion while scripted fixture cleanup continues.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] One inert instance per Slim run. Only explicit next-release actions acquire anything. All command
    //   Jobs share the original remaining step budget; recorded mismatches never short-circuit End/Dispose. No
    //   product effect, policy change, principal substitute or worker-stop endpoint is supplied here.
    // [Constraint] Before/during checkpoints read public durable evidence only. The first worker census is after
    //   the stock runner exit. Required fixture/browser origins must close; unclassified contained roles receive no
    //   target authority. Uncertain observations and malformed/foreign runtime vectors fail. Final whole-Job closure
    //   is the separate existing child drain and outer normal-completion observation, never an inferred member exit.
    internal sealed class NextTestReleaseObservation : IDisposable
    {
        private readonly Func<int> _remaining;
        private readonly Action<string> _report;
        private readonly int _runnerPid;
        private readonly string _runnerImage;
        private readonly List<NextWorkerPin> _workers = new List<NextWorkerPin>();
        private readonly List<ContainedObservation> _unclassified = new List<ContainedObservation>();
        private LocatedExecution _predecessor, _successor;
        private NextInput _input;
        private string _runtimeImage, _dataRoot;
        private int _commands;

        internal NextTestReleaseObservation(int runnerPid, string runnerImage, Func<int> remaining, Action<string> report)
        {
            _runnerPid = runnerPid;
            _runnerImage = runnerImage;
            _remaining = remaining;
            _report = report;
        }

        internal void Checkpoint(string phase, string path)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            fields.Add("phase", phase);
            try
            {
                Inputs();
                string root = Path.GetDirectoryName(path);
                CommandRun located = Command(root, path, "--mega-review", "locate", "--max-items", "20", "--max-bytes", "1048576");
                Capture(fields, "locate", located);
                LocatedExecution a = Locate(located.Output, NextTestReleaseCase.PredecessorTest, NextTestReleaseCase.PredecessorAttempt);
                if (a == null) throw new InvalidDataException("the public locate did not name predecessor A");
                if (_predecessor != null && !Same(_predecessor, a)) throw new InvalidDataException("the observed predecessor binding changed");
                _predecessor = a;
                if (phase != "before")
                {
                    LocatedExecution c = Locate(located.Output, NextTestReleaseCase.SuccessorTest, NextTestReleaseCase.SuccessorAttempt);
                    if (c == null) throw new InvalidDataException("the public locate did not name successor C");
                    if (_successor != null && !Same(_successor, c)) throw new InvalidDataException("the observed successor binding changed");
                    _successor = c;
                    fields.Add("successor", c.ExecutionId);
                    fields.Add("successor-activation", c.ActivationId);
                }
                fields.Add("execution", a.ExecutionId);
                fields.Add("activation", a.ActivationId);
                CommandRun overview = Command(root, path, "--mega-review", "overview", "--execution", a.ExecutionId, a.ActivationId);
                Capture(fields, "overview", overview);
                CommandRun rows = Command(root, path, "--mega-review", "rows", "--execution", a.ExecutionId, a.ActivationId, "--max-items", "4368");
                Capture(fields, "rows", rows);
                NextInput input = _input ?? NextInput.FromRows(rows.Output);
                if (input == null) throw new InvalidDataException("no available public VideoInput reference/window was observed");
                fields.Add("input-flags", input.Flags);
                fields.Add("input-window", input.Window);
                fields.Add("input-sha", input.Sha256);
                fields.Add("input-length", Number(input.Length));
                CommandRun selected = Command(root, path, "--mega-review", "rows", "--execution", a.ExecutionId, a.ActivationId, "--max-items", "4368", "--window", input.Window);
                Capture(fields, "selected", selected);
                fields.Add("input-index-line", input.RelatedLine(selected.Output));
                string job = selected.Output.Split(new[] { "\r\n" }, StringSplitOptions.None)
                    .FirstOrDefault(line => line.StartsWith("job " + a.ExecutionId + "/", StringComparison.Ordinal) && line.Contains(" BlockingFailure Pending output none"));
                if (job == null) throw new InvalidDataException("no Pending job pinned the selected public VideoInput/window");
                fields.Add("job", job);
                if (phase == "before")
                {
                    WaitForCpuBusy(fields, root, path, a, job);
                    CommandRun atBracket = Command(root, path, "--mega-review", "rows", "--execution", a.ExecutionId, a.ActivationId, "--max-items", "4368", "--window", input.Window);
                    Capture(fields, "selected-at-bracket", atBracket);
                    fields.Add("input-index-at-bracket", input.RelatedLine(atBracket.Output));
                    if (!atBracket.Output.Split(new[] { "\r\n" }, StringSplitOptions.None).Contains(job, StringComparer.Ordinal))
                        throw new InvalidDataException("the same job was not Pending after its observed admission decision");
                }
                else
                {
                    string reason = PendingReason(fields["overview"], job);
                    if (reason == null) throw new InvalidDataException("readiness did not name the same public Pending job");
                    fields.Add("pending-reason", reason);
                }
                string payload = path + ".input.jpg";
                var arguments = new List<string> { "--mega-review", "evidence", "--execution", a.ExecutionId, a.ActivationId };
                arguments.AddRange(input.Tokens);
                arguments.AddRange(new[] { "--offset", "0", "--max-bytes", Number(input.Length), "--out-file", payload });
                CommandRun extracted = Command(root, path, arguments.ToArray());
                Capture(fields, "evidence", extracted);
                fields.Add("input-path", payload);
                if (File.Exists(payload))
                {
                    fields.Add("actual-input-length", Number(new FileInfo(payload).Length));
                    fields.Add("actual-input-sha", NextTestReleaseCase.Hash(payload));
                }
                _input = input;
            }
            catch (Exception failure)
            {
                fields.Add("fault", failure.ToString());
            }
            Write(path, fields);
            _report("next-checkpoint " + phase + " " + ChildText.Encode(path));
        }

        private CommandRun Command(string root, string prefix, params string[] arguments)
        {
            return CommandWithin(root, prefix, 60000, arguments);
        }

        private CommandRun CommandWithin(string root, string prefix, int bound, params string[] arguments)
        {
            int remaining = _remaining();
            if (remaining <= 0 || bound <= 0) throw new TimeoutException("the original observation budget ended before a public read");
            int sequence = ++_commands;
            string output = prefix + ".read-" + Number(sequence) + ".out";
            string error = prefix + ".read-" + Number(sequence) + ".err";
            var line = new StringBuilder(Quote(_runtimeImage));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables()) environment.Add((string)entry.Key, (string)entry.Value);
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line.ToString(), root, environment, output, error, Math.Min(bound, remaining));
            _report("next-read " + ChildText.Encode(line.ToString()) + " " + ChildText.Encode(output) + " " + ChildText.Encode(launch.Describe()));
            return new CommandRun(launch, Read(output), Read(error));
        }

        // [Constraint] Priming NotStarted is not admission. Observe an actual CpuBusy decision for this exact job
        //   under the frozen zero threshold, retaining every public read. The local observation limit and each read
        //   are clamped to the original remaining Slim budget; no product cut or policy is renewed.
        private void WaitForCpuBusy(Dictionary<string, string> fields, string root, string path, LocatedExecution execution, string job)
        {
            string reason = PendingReason(fields["overview"], job);
            var waited = Stopwatch.StartNew();
            int observation = 0;
            while (reason != "CpuBusy")
            {
                int left = Math.Min(_remaining(), 30000 - (int)Math.Min(30000, waited.ElapsedMilliseconds));
                if (left <= 0) throw new TimeoutException("no actual CpuBusy decision was observed; last public reason: " + (reason ?? "unestablished"));
                System.Threading.Thread.Sleep(Math.Min(500, left));
                left = Math.Min(_remaining(), 30000 - (int)Math.Min(30000, waited.ElapsedMilliseconds));
                CommandRun read = CommandWithin(root, path, left, "--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                Capture(fields, "admission-" + Number(++observation), read);
                if (!read.Launch.NormalCompletion || read.Launch.ExitCode != 0)
                    throw new InvalidDataException("the actual admission read did not complete normally; its output is retained");
                reason = PendingReason(read.Output, job);
            }
            fields.Add("pending-reason", reason);
        }

        private static string PendingReason(string overview, string job)
        {
            string[] identity = job.Split(' ');
            if (identity.Length != 8 || identity[0] != "job" || identity[2] != "trigger" || identity[5] != "Pending")
                throw new InvalidDataException("the public Pending job has an unexpected shape");
            foreach (string line in overview.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith("  readiness: TerminalPendingWork", StringComparison.Ordinal)) continue;
                string[] tokens = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i + 4 < tokens.Length; i++)
                    if (tokens[i] == "job" && tokens[i + 1] == identity[1] && tokens[i + 2] == "trigger" && tokens[i + 3] == identity[3]) return tokens[i + 4];
            }
            return null;
        }

        private static void Capture(Dictionary<string, string> fields, string name, CommandRun run)
        {
            fields.Add(name + "-normal", run.Launch.NormalCompletion ? "true" : "false");
            fields.Add(name + "-exit", Number(run.Launch.ExitCode));
            fields.Add(name + "-launch", run.Launch.Describe());
            fields.Add(name, run.Output);
            fields.Add(name + "-error", run.Error);
        }

        private static LocatedExecution Locate(string output, string test, string attempt)
        {
            string expected = "  references: run " + NextTestReleaseCase.RunnerLabel + ", test " + test + ", attempt " + attempt;
            string[] lines = output.Split(new[] { "\r\n" }, StringSplitOptions.None);
            for (int i = 0; i + 1 < lines.Length; i++)
            {
                string[] identity = lines[i].Split(' ');
                if (identity.Length == 3 && identity[0] == "execution" && lines[i + 1] == expected)
                    return new LocatedExecution(identity[1], identity[2], expected.Substring("  references: ".Length));
            }
            return null;
        }

        private static bool Same(LocatedExecution first, LocatedExecution second)
        {
            return first.ExecutionId == second.ExecutionId && first.ActivationId == second.ActivationId;
        }

        internal static Dictionary<string, string> ReadFields(string path)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in File.ReadAllLines(path))
            {
                int space = line.IndexOf(' ');
                if (space <= 0) throw new InvalidDataException("a next-test observation line has no field/value");
                fields.Add(line.Substring(0, space), ChildText.Decode(line.Substring(space + 1)));
            }
            return fields;
        }

        private static void Write(string path, Dictionary<string, string> fields)
        {
            using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)))
                foreach (KeyValuePair<string, string> field in fields) writer.WriteLine(field.Key + " " + ChildText.Encode(field.Value));
        }

        private static string Read(string path)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }

        private static string Number(long number) { return number.ToString(CultureInfo.InvariantCulture); }

        private static string Quote(string value)
        {
            var quoted = new StringBuilder("\"");
            int slashes = 0;
            foreach (char character in value)
            {
                if (character == '\\') { slashes++; continue; }
                quoted.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                quoted.Append(character);
            }
            return quoted.Append('\\', slashes * 2).Append('"').ToString();
        }

        private void Inputs()
        {
            if (_runtimeImage != null) return;
            string image = Environment.GetEnvironmentVariable("MEGA_RUNTIME_EXECUTABLE");
            string root = Environment.GetEnvironmentVariable("MEGA_DATA_ROOT");
            if (string.IsNullOrEmpty(image) || string.IsNullOrEmpty(root)) throw new InvalidDataException("the stock case environment has no exact runtime/data root");
            _runtimeImage = image;
            _dataRoot = root;
        }

        // [Constraint] Membership comes only from this child's actual Job. Only complete matching worker vectors
        //   acquire an intervention pin, retained through its exit. Other contained roles are read-only observations,
        //   not targets or an assertion of individual exit; final Job closure is observed separately.
        private List<Exception> PinWorkers(bool requireProductOriginClosure)
        {
            var failures = new List<Exception>();
            int self;
            List<int> members;
            try
            {
                using (Process process = Process.GetCurrentProcess()) self = process.Id;
                members = SlimSteps.Members();
            }
            catch (Exception failure) { failures.Add(failure); return failures; }
            foreach (int pid in members)
            {
                try
                {
                    if (pid == self) continue;
                    NextWorkerPin retained = _workers.FirstOrDefault(worker => worker.Pid == pid);
                    if (retained != null)
                    {
                        if (SlimSteps.WaitForSingleObject(retained.Handle, 0) == 0) continue;
                        Validate(retained);
                        continue;
                    }
                    IntPtr handle = SlimSteps.OpenProcess(QueryLimited | Synchronize, false, pid);
                    if (handle == IntPtr.Zero) throw new InvalidOperationException("an own Job member could not be pinned: " + Number(pid));
                    try
                    {
                        long birth = SlimSteps.CreatedTicks(handle);
                        string image = SlimSteps.Image(handle);
                        string command = SlimSteps.CommandLine(handle);
                        if (birth <= 0 || string.IsNullOrEmpty(image) || string.IsNullOrEmpty(command)) throw new InvalidOperationException("an own Job member identity is unknown: " + Number(pid));
                        string[] arguments = Arguments(command);
                        uint state = SlimSteps.WaitForSingleObject(handle, 0);
                        if (state != 0 && state != WaitTimeout) throw new InvalidOperationException("an own Job member liveness is unknown: " + Number(pid));
                        if (SlimSteps.CreatedTicks(handle) != birth || !SlimSteps.Members().Contains(pid))
                            throw new InvalidOperationException("an observed member's identity/current own Job membership changed: " + Number(pid));
                        if (pid == _runnerPid && SameImage(image, _runnerImage)) continue;
                        if (SameImage(image, PinnedBrowserImage.Image))
                        {
                            if (requireProductOriginClosure && state == WaitTimeout) throw new OriginsActing("a case browser is still live: " + Number(pid));
                            continue;
                        }
                        if (!SameImage(image, _runtimeImage))
                        {
                            _unclassified.Add(new ContainedObservation { Pid = pid, Birth = birth, Image = image, Command = command, Arguments = arguments, State = state == 0 ? "exited-at-observation" : "live-at-observation" });
                            _report("next-contained-observed " + Number(pid) + " " + Number(birth) + " " + ChildText.Encode(image) + " " + ChildText.Encode(command));
                            continue;
                        }
                        if (arguments.Length != 5 || !SameImage(arguments[0], _runtimeImage)) throw new InvalidOperationException("a runtime member has an unrecognized closed vector: " + Number(pid));
                        if (arguments[1] != "--mega-shared-worker")
                        {
                            if (!arguments[1].StartsWith("Mega.Fixture.", StringComparison.Ordinal)) throw new InvalidOperationException("an own runtime member is neither the exact worker nor a fixture host");
                            if (requireProductOriginClosure && state == WaitTimeout) throw new OriginsActing("a fixture origin is still live: " + Number(pid));
                            continue;
                        }
                        if (!ExpectedVector(arguments)) throw new InvalidOperationException("an own worker does not name the exact observed A/C binding");
                        IntPtr target = SlimSteps.OpenProcess(QueryLimited | Synchronize | Terminate, false, pid);
                        if (target == IntPtr.Zero) throw new InvalidOperationException("the exact worker intervention handle could not be acquired: " + Number(pid));
                        try
                        {
                            var worker = new NextWorkerPin { Handle = target, Pid = pid, Birth = birth, Image = image, Command = command, Arguments = arguments };
                            Validate(worker);
                            _workers.Add(worker);
                            target = IntPtr.Zero;
                        }
                        finally { if (target != IntPtr.Zero) SlimSteps.CloseHandle(target); }
                        _report("next-worker-observed " + Number(pid) + " " + Number(birth) + " " + ChildText.Encode(command));
                    }
                    finally { if (handle != IntPtr.Zero) SlimSteps.CloseHandle(handle); }
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            return failures;
        }

        private bool ExpectedVector(string[] arguments)
        {
            return arguments.Length == 5 && SameImage(arguments[0], _runtimeImage) && arguments[1] == "--mega-shared-worker" && arguments[2] == _dataRoot &&
                (Names(arguments, _predecessor) || Names(arguments, _successor));
        }

        private static bool Names(string[] arguments, LocatedExecution execution)
        {
            return execution != null && arguments[3] == execution.ExecutionId && arguments[4] == execution.ActivationId;
        }

        private void Validate(NextWorkerPin worker)
        {
            if (SlimSteps.CreatedTicks(worker.Handle) != worker.Birth) throw new InvalidOperationException("the pinned worker birth changed");
            if (SlimSteps.WaitForSingleObject(worker.Handle, 0) == 0) return;
            if (!SameImage(SlimSteps.Image(worker.Handle), worker.Image) || !SameImage(worker.Image, _runtimeImage))
                throw new InvalidOperationException("the pinned live worker image changed");
            string[] arguments = Arguments(SlimSteps.CommandLine(worker.Handle));
            if (!ExpectedVector(arguments) || !arguments.SequenceEqual(worker.Arguments, StringComparer.Ordinal) || !SlimSteps.Members().Contains(worker.Pid))
                throw new InvalidOperationException("the pinned live worker vector/current own Job membership changed");
        }

        internal void EndWorkers(string path, string prerequisiteFailure)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            var failures = new List<Exception>();
            if (prerequisiteFailure != null) failures.Add(new InvalidOperationException(prerequisiteFailure));
            bool requiredOriginsClosed = false;
            try { _report("next-worker-census"); }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                Inputs();
                var waited = Stopwatch.StartNew();
                while (true)
                {
                    List<Exception> census = PinWorkers(true);
                    if (census.Count == 0) { requiredOriginsClosed = prerequisiteFailure == null; break; }
                    if (census.Any(failure => !(failure is OriginsActing))) { failures.AddRange(census); break; }
                    int left = Math.Min(_remaining(), 30000 - (int)Math.Min(30000, waited.ElapsedMilliseconds));
                    if (left <= 0)
                    {
                        failures.AddRange(census);
                        break;
                    }
                    System.Threading.Thread.Sleep(Math.Min(50, left));
                }
            }
            catch (Exception failure) { failures.Add(failure); }
            // [Constraint] One failed identity/intervention/exit observation never skips another safely validated
            //   owned worker. A late safe discovery is still ended, but it disproves the required-product-origin
            //   premise and remains failed. Unclassified contained observations never enter the worker collection.
            while (true)
            {
                foreach (NextWorkerPin worker in _workers.Where(candidate => !candidate.Attempted).ToArray())
                {
                    worker.Attempted = true;
                    try { EndWorker(worker); }
                    catch (Exception failure) { failures.Add(new InvalidOperationException("owned worker " + Number(worker.Pid) + "/" + Number(worker.Birth) + " exit unestablished", failure)); }
                }
                List<Exception> census = PinWorkers(true);
                if (census.Count > 0) { requiredOriginsClosed = false; failures.AddRange(census); }
                if (!_workers.Any(worker => !worker.Attempted)) break;
                requiredOriginsClosed = false;
                failures.Add(new InvalidOperationException("an additional safely owned worker appeared after the closed-origin census; its exit is attempted separately"));
                if (_remaining() <= 0)
                {
                    foreach (NextWorkerPin worker in _workers.Where(candidate => !candidate.Attempted).ToArray())
                    {
                        worker.Attempted = true;
                        try { EndWorker(worker); }
                        catch (Exception failure) { failures.Add(new InvalidOperationException("the final known worker could not be joined within the original budget", failure)); }
                    }
                    failures.Add(new TimeoutException("the original worker cleanup observation ended; final owned Job containment must report any remaining or unknown members"));
                    break;
                }
            }
            fields.Add("required-product-origins-closed", requiredOriginsClosed ? "true" : "false");
            fields.Add("tail-prerequisites-established", prerequisiteFailure == null ? "true" : "false");
            fields.Add("intervention-scope", failures.Count == 0 ? "scripted-after-runner-exit" : "failed-case-cleanup");
            if (failures.Count > 0) fields.Add("fault", new AggregateException("next-test worker closure failed; all safely known workers were independently attempted", failures).ToString());
            fields.Add("worker-count", Number(_workers.Count));
            fields.Add("stimulated-count", Number(_workers.Count(worker => worker.Terminated)));
            fields.Add("known-workers-exited", _workers.All(worker => worker.Exited) ? "true" : "false");
            for (int i = 0; i < _workers.Count; i++)
            {
                NextWorkerPin worker = _workers[i];
                string key = "worker-" + Number(i) + "-";
                fields.Add(key + "pid", Number(worker.Pid));
                fields.Add(key + "birth", Number(worker.Birth));
                fields.Add(key + "image", worker.Image);
                fields.Add(key + "command", worker.Command);
                fields.Add(key + "exited", worker.Exited ? "true" : "false");
                fields.Add(key + "stimulated", worker.Terminated ? "true" : "false");
                if (worker.Exited) fields.Add(key + "exit", Number(worker.ExitCode));
            }
            fields.Add("unclassified-observation-count", Number(_unclassified.Count));
            for (int i = 0; i < _unclassified.Count; i++)
            {
                ContainedObservation observation = _unclassified[i];
                string key = "unclassified-" + Number(i) + "-";
                fields.Add(key + "role", "unclassified");
                fields.Add(key + "pid", Number(observation.Pid));
                fields.Add(key + "birth", Number(observation.Birth));
                fields.Add(key + "image", observation.Image);
                fields.Add(key + "command", observation.Command);
                fields.Add(key + "state", observation.State);
                fields.Add(key + "membership", "observed-current-own-job");
                fields.Add(key + "targeted", "false");
                fields.Add(key + "argv-count", Number(observation.Arguments.Length));
                for (int argument = 0; argument < observation.Arguments.Length; argument++)
                    fields.Add(key + "argv-" + Number(argument), observation.Arguments[argument]);
            }
            Write(path, fields);
            _report("next-workers " + ChildText.Encode(path));
        }

        private void EndWorker(NextWorkerPin worker)
        {
            Validate(worker);
            uint state = SlimSteps.WaitForSingleObject(worker.Handle, 0);
            if (state == WaitTimeout)
            {
                if (_remaining() <= 0) throw new TimeoutException("the original remaining budget ended before the worker stimulus");
                if (SlimSteps.TerminateProcess(worker.Handle, ExpectedExit)) worker.Terminated = true;
                else if (SlimSteps.WaitForSingleObject(worker.Handle, 0) != 0) throw new InvalidOperationException("the exact live worker exit stimulus failed");
                int left = Math.Min(30000, _remaining());
                if (left <= 0 || SlimSteps.WaitForSingleObject(worker.Handle, (uint)left) != 0) throw new TimeoutException("the exact worker exit was not observed within the original remaining budget");
            }
            else if (state != 0) throw new InvalidOperationException("the pinned worker liveness is unknown");
            uint code;
            if (!SlimSteps.GetExitCodeProcess(worker.Handle, out code)) throw new InvalidOperationException("the pinned worker exit code is unknown");
            worker.ExitCode = code;
            worker.Exited = true;
            if (worker.Terminated && code != ExpectedExit) throw new InvalidOperationException("the worker did not report the expected exit code");
            _report("next-worker-exited " + Number(worker.Pid) + " " + Number(worker.Birth) + " " + Number(code) + " " + (worker.Terminated ? "stimulated" : "observed"));
        }

        private static bool SameImage(string left, string right) { return string.Equals(left, right, StringComparison.OrdinalIgnoreCase); }

        private static string[] Arguments(string command)
        {
            if (command == null) throw new InvalidDataException("the process command line is unknown");
            int count;
            IntPtr vector = CommandLineToArgvW(command, out count);
            if (vector == IntPtr.Zero) throw new InvalidDataException("the actual worker command line could not be tokenized");
            try
            {
                var arguments = new string[count];
                for (int i = 0; i < count; i++) arguments[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(vector, i * IntPtr.Size));
                return arguments;
            }
            finally { LocalFree(vector); }
        }

        private sealed class OriginsActing : Exception { internal OriginsActing(string message) : base(message) { } }
        private sealed class ContainedObservation
        {
            internal int Pid;
            internal long Birth;
            internal string Image, Command, State;
            internal string[] Arguments;
        }
        private const uint QueryLimited = 0x1000, Synchronize = 0x100000, Terminate = 1, WaitTimeout = 258, ExpectedExit = 9;
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CommandLineToArgvW(string command, out int count);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);

        public void Dispose()
        {
            foreach (NextWorkerPin worker in _workers) worker.Dispose();
            _workers.Clear();
        }

        private sealed class NextInput
        {
            internal string[] Tokens;
            internal string Flags;
            internal string Window;
            internal string Sha256;
            internal long Length;

            internal string RelatedLine(string rows)
            {
                var related = new List<string>();
                foreach (string line in rows.Split(new[] { "\r\n" }, StringSplitOptions.None))
                {
                    if (!line.StartsWith("index " + Flags + " ", StringComparison.Ordinal)) continue;
                    string[] tokens = line.Split(' ');
                    for (int i = 0; i + 3 < tokens.Length; i++)
                        if (tokens[i] == "use" && tokens[i + 1] == "VideoInput" && tokens[i + 2] == "window" && tokens[i + 3] == Window)
                        {
                            related.Add(line);
                            break;
                        }
                }
                if (related.Count != 1) throw new InvalidDataException("the exact original input reference no longer has one observed VideoInput/window relation");
                return related[0];
            }

            internal static NextInput FromRows(string rows)
            {
                foreach (string line in rows.Split(new[] { "\r\n" }, StringSplitOptions.None))
                {
                    if (!line.StartsWith("index --item-id ", StringComparison.Ordinal) || !line.Contains(" payload Present ")) continue;
                    string[] tokens = line.Split(' ');
                    int use = Array.FindIndex(tokens, token => token == "use");
                    while (use >= 0)
                    {
                        if (use + 3 < tokens.Length && tokens[use + 1] == "VideoInput" && tokens[use + 2] == "window")
                        {
                            if (tokens.Length < 11 || tokens[3] != "--inventory-revision" || tokens[5] != "--generation" || tokens[7] != "--length" || tokens[9] != "--sha256")
                                throw new InvalidDataException("the public VideoInput reference has an unexpected shape");
                            long length = long.Parse(tokens[8], NumberStyles.None, CultureInfo.InvariantCulture);
                            if (length <= 0 || length > 196608) throw new InvalidDataException("the observed frame length is outside this frozen profile");
                            string[] reference = tokens.Skip(1).Take(10).ToArray();
                            return new NextInput { Tokens = reference, Flags = string.Join(" ", reference), Window = tokens[use + 3], Sha256 = tokens[10], Length = length };
                        }
                        use = Array.FindIndex(tokens, use + 1, token => token == "use");
                    }
                }
                return null;
            }
        }

        private sealed class NextWorkerPin : IDisposable
        {
            internal IntPtr Handle;
            internal int Pid;
            internal long Birth;
            internal string Image, Command;
            internal string[] Arguments;
            internal bool Terminated, Exited, Attempted;
            internal uint ExitCode;
            public void Dispose() { if (Handle != IntPtr.Zero) SlimSteps.CloseHandle(Handle); Handle = IntPtr.Zero; }
        }
    }
}
