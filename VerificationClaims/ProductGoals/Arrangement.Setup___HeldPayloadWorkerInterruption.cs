// ◆ Holds this victim execution's committed frame payload open, witnesses the durable Processing attempt and the
//   exact own shared worker it blocks, interrupts only that worker and releases the hold; the case owns every oracle.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] One inert instance per Slim run; only Hold and Interrupt acquire anything. Hold is armed before the
    //   scripted EndExecution, so the hold already stands when the victim's own release kicks the shared worker.
    //   Interrupt releases the hold in its own finally and Dispose releases it again at the end of the run, so a
    //   faulted step, report or assertion never leaves a product read blocked.
    // [Constraint] Every read here is a shipping offline review over this child's own configured roots: locate with
    //   the case's own run/test/attempt labels, rows, and rows filtered by the accepted window. None of those views
    //   reads a payload (only the evidence view does), so selecting and witnessing cannot break this hold or qualify
    //   the held bytes. No product API, private unit, digest recomputation, test hook or fake grant is used.
    // [Constraint] The payload path is composed from this child's own MEGA_DATA_ROOT, the located execution folded by
    //   the single-writer authority's rule, the current InventoryStore segments inventory/payloads, and the generation
    //   the rows index line publishes. That layout is a stimulus dependency on the current file adapter, cited to
    //   InventoryStore, and is neither a public product contract nor an oracle: a different adapter or layout is an
    //   unsupported prerequisite, and every decisive answer below is a shipping read or an exact process observation.
    // [Constraint] Bound: both phases share the Slim run's original remaining step budget; the break wait is at most
    //   HoldBoundMs and the interrupted worker's exit at most ExitBoundMs, each clamped to what remains. There is no
    //   polling of a product state and no second process-control primitive: the rendezvous is the oplock break.
    internal sealed class HeldPayloadWorkerInterruption : IDisposable
    {
        private const string WorkerMode = "--mega-shared-worker";
        private const int ReadBoundMs = 60000;
        private const int HoldBoundMs = 90000;
        private const int ExitBoundMs = 30000;

        private readonly Func<int> _remaining;
        private readonly Action<string> _report;
        private readonly int _runnerPid;
        private readonly string _runnerImage;
        private readonly List<string> _unclassified = new List<string>();
        private FileOpenOplock _hold;
        private string _runtimeImage, _dataRoot, _payloadPath, _generation, _window, _pendingJob;
        private string _executionId, _activationId;
        private IntPtr _worker;
        private int _workerPid;
        private long _workerBirth, _length;
        private int _reads;
        private bool _released, _duringWrite;

        internal HeldPayloadWorkerInterruption(int runnerPid, string runnerImage, Func<int> remaining, Action<string> report)
        {
            _runnerPid = runnerPid;
            _runnerImage = runnerImage;
            _remaining = remaining;
            _report = report;
        }

        // [Constraint] Phase one, before EndExecution: locate exactly the execution the case's own labels name, read
        //   its rows, select one published accepted VideoInput reference among the window's candidates (Accepted),
        //   and hold that one payload. Exactly one job pinned to the selected frame's window, Pending with no output,
        //   is required; an absent file, a published length the file does not have, or a disposition past Pending
        //   refuses the arrangement instead of guessing. How many frames the product accepted is not a precondition:
        //   every other accepted input is left untouched. The length is read from the directory entry, never by
        //   opening the file, so nothing here consumes the grant the oplock then takes. duringWrite selects the
        //   mid-encode boundary (Accepted) and adds the scratch witness at the break (Interrupt).
        internal void Hold(string reportPath, string run, string test, string attempt, bool duringWrite)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            fields.Add("phase", "hold");
            fields.Add("boundary", duringWrite ? "mid-encode" : "first-read");
            try
            {
                if (_hold != null) throw new InvalidOperationException("this run already holds a payload open");
                _duringWrite = duringWrite;
                Inputs();
                string root = Path.GetDirectoryName(reportPath);
                CommandRun located = Read(root, reportPath, fields, "locate", "--mega-review", "locate", "--run", run, "--test", test, "--attempt", attempt, "--max-items", "20", "--max-bytes", "1048576");
                Binding(located.Output);
                fields.Add("execution", _executionId);
                fields.Add("activation", _activationId);
                CommandRun rows = Read(root, reportPath, fields, "rows", "--mega-review", "rows", "--execution", _executionId, _activationId, "--max-items", "4368");
                Accepted(rows.Output, fields);
                fields.Add("generation", _generation);
                fields.Add("window", _window);
                fields.Add("item-length", Number(_length));
                CommandRun pinned = Read(root, reportPath, fields, "window-rows", "--mega-review", "rows", "--execution", _executionId, _activationId, "--max-items", "4368", "--window", _window);
                _pendingJob = Job(pinned.Output, "Pending");
                fields.Add("pending-job", _pendingJob);
                _payloadPath = Path.Combine(_dataRoot, Folded(_executionId), "inventory", "payloads", _generation);
                fields.Add("payload-path", _payloadPath);
                if (!File.Exists(_payloadPath)) throw new FileNotFoundException("the published accepted frame has no committed payload under the current adapter layout", _payloadPath);
                long length = new FileInfo(_payloadPath).Length;
                fields.Add("payload-length", Number(length));
                if (length != _length) throw new InvalidDataException("the committed payload length disagrees with the published reference");
                _hold = FileOpenOplock.Open(_payloadPath);
                fields.Add("armed", "true");
                _report("held-payload armed " + ChildText.Encode(_payloadPath));
            }
            catch (Exception failure)
            {
                fields.Add("fault", failure.ToString());
            }
            Record(reportPath, fields, "hold");
        }

        // [Constraint] Phase two, after the victim's own EndExecution answered: wait for the break, which is the
        //   positive sign that a real open of this exact payload has arrived and is held. Only then read the durable
        //   rows once (the attempt's own Processing commit precedes its first frame read) and census this child's own
        //   Job for exactly one member whose argument vector is exactly this runtime image, WorkerMode, this data
        //   root and this located binding. A break alone names no phase and no process, so all three are required
        //   before anything is terminated; no break, an unknown identity, a worker that is not established live, or
        //   anything other than one exact candidate interrupts nothing and keeps the arrangement failed.
        // [Constraint] The census runs first, before the witness read, so the worker's handle pins its identity
        //   against pid reuse and no read child of this phase is exiting while the Job list is read; the private
        //   host's own retirement can still overlap it, and a member whose identity cannot be established is unknown
        //   and fails the phase rather than being passed over.
        // [Constraint] The hold is released in the finally, before the case reads any durable evidence, whether the
        //   witness, the interruption or the report threw. Release never replaces the primary failure.
        internal void Interrupt(string reportPath)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            fields.Add("phase", "interrupt");
            try
            {
                if (_hold == null) throw new InvalidOperationException("no payload hold was armed for this run");
                int wait = Math.Min(HoldBoundMs, _remaining());
                if (wait <= 0) throw new TimeoutException("the original step budget ended before the break wait");
                var waited = Stopwatch.StartNew();
                bool broke = _hold.WaitBreak(TimeSpan.FromMilliseconds(wait));
                fields.Add("break-bound-ms", Number(wait));
                fields.Add("break-ms", Number(waited.ElapsedMilliseconds));
                fields.Add("break-observed", broke ? "true" : "false");
                if (!broke) throw new TimeoutException("no open of the held payload arrived within the break bound");
                Census(fields);
                fields.Add("worker-pid", Number(_workerPid));
                fields.Add("worker-birth", Number(_workerBirth));
                string root = Path.GetDirectoryName(reportPath);
                CommandRun pinned = Read(root, reportPath, fields, "window-rows-at-break", "--mega-review", "rows", "--execution", _executionId, _activationId, "--max-items", "4368", "--window", _window);
                string processing = Job(pinned.Output, "Processing");
                fields.Add("processing-job", processing);
                if (!SameJob(_pendingJob, processing)) throw new InvalidDataException("the durably Processing job is not the job that was Pending at the hold");
                if (_duringWrite) Scratch(fields);
                Interrupted(fields);
            }
            catch (Exception failure)
            {
                fields.Add("fault", failure.ToString());
            }
            finally
            {
                try { Release(fields); }
                catch (Exception failure) { fields["release-fault"] = failure.ToString(); }
            }
            Record(reportPath, fields, "interrupt");
        }

        // [Constraint] The phase's own observations are written once, and a report that cannot be written is itself
        //   reported on the run's report line rather than lost; the case then sees a phase with no retained fields.
        private void Record(string reportPath, Dictionary<string, string> fields, string phase)
        {
            try { Write(reportPath, fields); }
            catch (Exception failure) { _report("held-payload report-fault " + ChildText.Encode(failure.ToString())); }
            _report("held-payload " + phase + " " + ChildText.Encode(reportPath));
        }

        // [Constraint] The mid-encode witness, taken while the worker is blocked at the held read: exactly one file
        //   in this data root's .video-scratch child (the current DataRootLayout.VideoScratchChild, a stimulus
        //   dependency like the payload path, never an oracle) and its actual length through a read handle that
        //   shares read, write and delete with the live sink writer. A directory entry's size can be stale while a
        //   writer holds the file, so it is not used. A missing, ambiguous, unreadable or empty scratch output fails
        //   the phase before anything is terminated.
        private void Scratch(Dictionary<string, string> fields)
        {
            string[] files = Directory.GetFiles(Path.Combine(_dataRoot, ".video-scratch"));
            fields.Add("scratch-files", Number(files.Length));
            if (files.Length != 1 || !files[0].EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("the data root's encoder scratch does not hold exactly one MP4 output at the break");
            long length;
            using (var output = new FileStream(files[0], FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) length = output.Length;
            fields.Add("scratch-length", Number(length));
            if (length <= 0) throw new InvalidDataException("the encoder scratch output was empty at the held read: no active encode session is shown");
        }

        // [Constraint] Terminates only the handle whose birth, image, vector and current own Job membership were
        //   revalidated through that same handle, so a reused pid is never ended, and then observes its actual exit.
        //   An exit that is not observed within the bound is reported as unestablished, never as a completed loss.
        private void Interrupted(Dictionary<string, string> fields)
        {
            Validate();
            if (SlimSteps.WaitForSingleObject(_worker, 0) != WaitTimeout) throw new InvalidOperationException("the exact own worker is not established live at the break");
            fields.Add("worker-live-at-break", "true");
            if (!SlimSteps.TerminateProcess(_worker, ExpectedExit)) throw new InvalidOperationException("the exact own worker could not be interrupted: " + Number(Marshal.GetLastWin32Error()));
            fields.Add("worker-interrupted", "true");
            int left = Math.Min(ExitBoundMs, _remaining());
            if (left <= 0 || SlimSteps.WaitForSingleObject(_worker, (uint)left) != 0) throw new TimeoutException("the interrupted worker's exit was not observed within the original remaining budget");
            uint code;
            if (!SlimSteps.GetExitCodeProcess(_worker, out code)) throw new InvalidOperationException("the interrupted worker's exit code is unknown");
            fields.Add("worker-exit-observed", "true");
            fields.Add("worker-exit", Number(code));
            long exitTicks;
            if (SlimSteps.CreatedTicks(_worker, out exitTicks) != _workerBirth || exitTicks <= 0)
                throw new InvalidOperationException("the pinned worker's exit occurrence was not independently established");
            fields.Add("worker-exit-utc-ticks", Number(exitTicks));
            _report("held-payload interrupted " + Number(_workerPid) + " " + Number(_workerBirth) + " " + Number(code));
        }

        // [Constraint] Closing the oplock handle completes the break, releasing the held open. Release is idempotent
        //   and records that it ran after the interruption, which is the order this arrangement promises.
        private void Release(Dictionary<string, string> fields)
        {
            if (_released) return;
            _released = true;
            fields.Add("hold-released", _hold == null ? "false" : "true");
            if (_hold == null) return;
            _hold.Close();
            _report("held-payload released " + ChildText.Encode(_payloadPath));
        }

        // [Constraint] Membership comes only from this child's actual Job. The stock runner, this child and the
        //   pinned browser are skipped; a runtime member whose second argument names a fixture endpoint is the private
        //   host, still retiring after its own release. Every other contained role is recorded as an untargeted
        //   observation. A member whose identity cannot be established fails the census rather than being passed over.
        private void Census(Dictionary<string, string> fields)
        {
            int self;
            using (Process process = Process.GetCurrentProcess()) self = process.Id;
            var candidates = new List<int>();
            foreach (int pid in SlimSteps.Members())
            {
                if (pid == self) continue;
                IntPtr handle = SlimSteps.OpenProcess(QueryLimited | Synchronize, false, pid);
                if (handle == IntPtr.Zero) throw new InvalidOperationException("an own Job member could not be opened: " + Number(pid));
                try
                {
                    long birth = SlimSteps.CreatedTicks(handle);
                    string image = SlimSteps.Image(handle);
                    string command = SlimSteps.CommandLine(handle);
                    if (birth <= 0 || string.IsNullOrEmpty(image) || string.IsNullOrEmpty(command)) throw new InvalidOperationException("an own Job member identity is unknown: " + Number(pid));
                    if (pid == _runnerPid && SameImage(image, _runnerImage)) continue;
                    if (SameImage(image, PinnedBrowserImage.Image)) continue;
                    if (!SameImage(image, _runtimeImage) || !ExactWorker(Arguments(command)))
                    {
                        _unclassified.Add(Number(pid) + " " + Number(birth) + " " + image + " " + command);
                        continue;
                    }
                    IntPtr target = SlimSteps.OpenProcess(QueryLimited | Synchronize | Terminate, false, pid);
                    if (target == IntPtr.Zero) throw new InvalidOperationException("the exact own worker's interruption handle could not be acquired: " + Number(pid));
                    if (_worker != IntPtr.Zero) { SlimSteps.CloseHandle(target); throw new InvalidOperationException("more than one own Job member names the exact worker vector"); }
                    _worker = target;
                    _workerPid = pid;
                    _workerBirth = birth;
                    candidates.Add(pid);
                }
                finally
                {
                    SlimSteps.CloseHandle(handle);
                }
            }
            fields.Add("worker-candidates", Number(candidates.Count));
            fields.Add("unclassified-count", Number(_unclassified.Count));
            for (int i = 0; i < _unclassified.Count; i++) fields.Add("unclassified-" + Number(i), _unclassified[i]);
            if (candidates.Count != 1) throw new InvalidOperationException("the census did not name exactly one own worker holding this binding");
        }

        // [Constraint] Revalidated through the terminating handle itself: the same birth and image, the same exact
        //   vector, and current membership of this child's own Job.
        private void Validate()
        {
            if (SlimSteps.CreatedTicks(_worker) != _workerBirth) throw new InvalidOperationException("the pinned worker's birth changed");
            if (!SameImage(SlimSteps.Image(_worker), _runtimeImage)) throw new InvalidOperationException("the pinned worker's image changed");
            if (!ExactWorker(Arguments(SlimSteps.CommandLine(_worker)))) throw new InvalidOperationException("the pinned worker's vector changed");
            if (!SlimSteps.Members().Contains(_workerPid)) throw new InvalidOperationException("the pinned worker left this child's own Job");
        }

        // [Constraint] Exactly five tokens: this runtime image, WorkerMode, this data root and the located execution
        //   and activation ids. The data root and activation id are exact text (the worker start refuses a root that
        //   differs at all); execution ids differing only in ASCII case name one execution.
        private bool ExactWorker(string[] arguments)
        {
            return arguments.Length == 5 && SameImage(arguments[0], _runtimeImage) && arguments[1] == WorkerMode &&
                arguments[2] == _dataRoot && string.Equals(arguments[3], _executionId, StringComparison.OrdinalIgnoreCase) && arguments[4] == _activationId;
        }

        // [Constraint] Exactly one listed execution answers the case's own run/test/attempt conjunction; a page that
        //   lists none or several is refused, never narrowed by this fixture.
        private void Binding(string output)
        {
            var listed = new List<string[]>();
            foreach (string line in output.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                string[] parts = line.Split(' ');
                if (parts.Length == 3 && parts[0] == "execution") listed.Add(parts);
            }
            if (listed.Count != 1) throw new InvalidDataException("the public locate listed " + Number(listed.Count) + " executions for the case's own labels");
            _executionId = listed[0][1];
            _activationId = listed[0][2];
        }

        // [Constraint] The published accepted frames of this execution: every index line whose payload is Present
        //   and which carries a VideoInput use with its window. Their reference and occurrence fields keep the
        //   evidence view's own spelling (EvidenceReference, then ObservationTime's nine fields after "captured"),
        //   so their positions are the review grammar's, not this fixture's invention. Each candidate is recorded
        //   before any judgement, so a refusal retains what was actually published.
        // [Constraint] One frame is selected, not required to be the only one: the candidate with the strictly
        //   smallest ReceiptTick. The encoder represents a window's frames ordered by ReceiptTick and compares them
        //   at that tick, never at SourceTick (EncodeTimeline.Represented), so this is the frame its first payload
        //   read reaches. Selection is a deterministic choice of which committed input to hold; it is not proof that
        //   the encoder read it, which only the actual oplock break establishes. At the mid-encode boundary the
        //   second-latest of at least three distinct ticks is held instead: a later frame bounds its interval, and
        //   every earlier interval is written before the encoder composes it.
        // [Constraint] Membership of the selected frame in the target job rests on the producer path, not on the
        //   window label alone: EvidenceSubmissionFromRegistrationToRetirement.SubmitWindow accepts each frame it
        //   read with a VideoInput use naming that window and then submits exactly those frames as the one job's
        //   window, and JobRules.Admit refuses any job frame whose item does not serve that window. The window is
        //   then pinned to exactly one Pending job by the caller's own window-filtered read.
        // [Constraint] Refusals, never a guess: no candidate; candidates naming more than one window, so the target
        //   job would be ambiguous; candidates not sharing one nonempty clock domain, which the encoder's timeline
        //   refuses outright; two candidates tied on the smallest ReceiptTick, where an equal next tick is an empty
        //   clipped interval the encoder does not show; or a candidate whose published shape is unexpected.
        private void Accepted(string output, Dictionary<string, string> fields)
        {
            var candidates = new List<string[]>();
            foreach (string line in output.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith("index --item-id ", StringComparison.Ordinal) || !line.Contains(" payload Present ")) continue;
                string[] tokens = line.Split(' ');
                int captured = Array.IndexOf(tokens, "captured");
                for (int at = 0; at + 3 < tokens.Length; at++)
                {
                    if (tokens[at] != "use" || tokens[at + 1] != "VideoInput" || tokens[at + 2] != "window") continue;
                    if (tokens.Length < 11 || tokens[3] != "--inventory-revision" || tokens[5] != "--generation" || tokens[7] != "--length" || tokens[9] != "--sha256")
                        throw new InvalidDataException("a published VideoInput reference has an unexpected shape: " + line);
                    if (captured < 0 || captured + 4 >= tokens.Length)
                        throw new InvalidDataException("a published VideoInput occurrence has no capture time: " + line);
                    candidates.Add(new[] { tokens[6], tokens[8], tokens[at + 3], tokens[2], tokens[captured + 4], tokens[captured + 1] });
                    break;
                }
            }
            fields.Add("candidate-count", Number(candidates.Count));
            for (int i = 0; i < candidates.Count; i++)
                fields.Add("candidate-" + Number(i), candidates[i][3] + " " + candidates[i][0] + " receipt-tick " + candidates[i][4] + " length " + candidates[i][1] + " window " + candidates[i][2]);
            if (candidates.Count == 0) throw new InvalidDataException("the public rows published no accepted VideoInput frame with a present payload");
            string window = candidates[0][2], domain = candidates[0][5];
            var ticks = new List<long>();
            foreach (string[] candidate in candidates)
            {
                if (!string.Equals(candidate[2], window, StringComparison.Ordinal))
                    throw new InvalidDataException("the published accepted VideoInput frames name more than one window, so the target job is ambiguous");
                if (string.IsNullOrEmpty(domain) || !string.Equals(candidate[5], domain, StringComparison.Ordinal))
                    throw new InvalidDataException("the published accepted VideoInput frames do not share one nonempty clock domain");
                ticks.Add(long.Parse(candidate[4], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
            }
            var ordered = new List<long>(ticks);
            ordered.Sort();
            long chosen;
            if (!_duringWrite)
            {
                if (ordered.Count > 1 && ordered[0] == ordered[1])
                    throw new InvalidDataException("two published accepted VideoInput frames share the earliest receipt tick, so the first represented frame is ambiguous");
                chosen = ordered[0];
            }
            else
            {
                int at = ordered.Count - 2;
                if (at < 1) throw new InvalidDataException("the mid-encode boundary needs at least three published accepted VideoInput frames");
                if (ordered[at - 1] == ordered[at] || ordered[at] == ordered[at + 1])
                    throw new InvalidDataException("the second-latest published accepted VideoInput frame shares a receipt tick with a neighbour, so its represented interval is ambiguous");
                chosen = ordered[at];
            }
            string[] selected = candidates[ticks.IndexOf(chosen)];
            _generation = selected[0];
            _length = long.Parse(selected[1], NumberStyles.None, CultureInfo.InvariantCulture);
            _window = window;
            fields.Add("selected-item", selected[3]);
            fields.Add("selected-receipt-tick", Number(chosen));
            fields.Add("clock-domain", domain);
        }

        // [Constraint] Exactly one job line in the window-filtered rows, of the expected disposition and with no
        //   output: the accepted frame this hold takes is pinned to that one retained obligation.
        private static string Job(string output, string disposition)
        {
            var found = new List<string>();
            foreach (string line in output.Split(new[] { "\r\n" }, StringSplitOptions.None))
                if (line.StartsWith("job ", StringComparison.Ordinal)) found.Add(line);
            if (found.Count != 1) throw new InvalidDataException("the window-filtered rows listed " + Number(found.Count) + " jobs");
            string[] parts = found[0].Split(' ');
            if (parts.Length != 8 || parts[2] != "trigger" || parts[5] != disposition || parts[6] != "output" || parts[7] != "none")
                throw new InvalidDataException("the pinned job is not " + disposition + " with no output: " + found[0]);
            return found[0];
        }

        private static bool SameJob(string left, string right)
        {
            string[] a = left.Split(' '), b = right.Split(' ');
            return a[1] == b[1] && a[3] == b[3] && a[4] == b[4];
        }

        // [Constraint] The single-writer authority's folding rule for an execution's directory segment (ASCII letters
        //   lowered, every other character kept), as InventoryStore locates its own folder.
        private static string Folded(string executionId)
        {
            var folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return new string(folded);
        }

        // [Constraint] One shipping read in its own owned Job, under this child's own inherited environment and the
        //   original remaining step budget; its exact command, output and launch facts are retained in the report,
        //   and a read that did not complete normally with exit 0 fails the phase.
        private CommandRun Read(string root, string prefix, Dictionary<string, string> fields, string name, params string[] arguments)
        {
            int remaining = _remaining();
            if (remaining <= 0) throw new TimeoutException("the original observation budget ended before a public read");
            int sequence = ++_reads;
            string output = prefix + ".read-" + Number(sequence) + ".out";
            string error = prefix + ".read-" + Number(sequence) + ".err";
            var line = new StringBuilder(Quote(_runtimeImage));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables()) environment.Add((string)entry.Key, (string)entry.Value);
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line.ToString(), root, environment, output, error, Math.Min(ReadBoundMs, remaining));
            var run = new CommandRun(launch, Text(output), Text(error));
            fields.Add(name + "-launch", launch.Describe());
            fields.Add(name + "-exit", Number(launch.ExitCode));
            fields.Add(name, run.Output);
            fields.Add(name + "-error", run.Error);
            _report("held-payload read " + ChildText.Encode(line.ToString()) + " " + ChildText.Encode(output) + " " + ChildText.Encode(launch.Describe()));
            if (!launch.NormalCompletion || launch.ExitCode != 0) throw new InvalidDataException("the public " + name + " read did not complete normally; its output is retained");
            return run;
        }

        private void Inputs()
        {
            if (_runtimeImage != null) return;
            string image = Environment.GetEnvironmentVariable("MEGA_RUNTIME_EXECUTABLE");
            string root = Environment.GetEnvironmentVariable("MEGA_DATA_ROOT");
            if (string.IsNullOrEmpty(image) || string.IsNullOrEmpty(root)) throw new InvalidDataException("the stock case environment has no exact runtime image and data root");
            _runtimeImage = image;
            _dataRoot = root;
        }

        internal static Dictionary<string, string> ReadFields(string path)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in File.ReadAllLines(path))
            {
                int space = line.IndexOf(' ');
                if (space <= 0) throw new InvalidDataException("a held-payload observation line has no field and value");
                fields.Add(line.Substring(0, space), ChildText.Decode(line.Substring(space + 1)));
            }
            return fields;
        }

        private static void Write(string path, Dictionary<string, string> fields)
        {
            using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)))
                foreach (KeyValuePair<string, string> field in fields) writer.WriteLine(field.Key + " " + ChildText.Encode(field.Value));
        }

        // [Constraint] A child's output file read while a contained descendant may still hold an inherited handle to
        //   it; empty when absent.
        private static string Text(string path)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }

        private static string[] Arguments(string command)
        {
            if (command == null) throw new InvalidDataException("the process command line is unknown");
            int count;
            IntPtr vector = CommandLineToArgvW(command, out count);
            if (vector == IntPtr.Zero) throw new InvalidDataException("the observed command line could not be tokenized");
            try
            {
                var arguments = new string[count];
                for (int i = 0; i < count; i++) arguments[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(vector, i * IntPtr.Size));
                return arguments;
            }
            finally { LocalFree(vector); }
        }

        private static bool SameImage(string left, string right) { return string.Equals(left, right, StringComparison.OrdinalIgnoreCase); }

        private static string Number(long value) { return value.ToString(CultureInfo.InvariantCulture); }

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

        public void Dispose()
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            try { Release(fields); }
            finally
            {
                if (_worker != IntPtr.Zero) SlimSteps.CloseHandle(_worker);
                _worker = IntPtr.Zero;
            }
        }

        private const uint QueryLimited = 0x1000, Synchronize = 0x100000, Terminate = 1, WaitTimeout = 258, ExpectedExit = 9;
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CommandLineToArgvW(string command, out int count);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
    }
}
