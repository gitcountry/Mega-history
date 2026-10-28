// ◆ Scenario-local mechanics for the live-successor encoding-completion case: one stock runner driving execution A
//   (accepted FailureVideo) then successor execution B in the same owned Job, a delayed local page for B's supported
//   wait, and ONE ordered observer that arms a held frame payload, reads the shipping live views in a fixed order and
//   releases the hold. It records what it read; the Fact owns every oracle.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] The case's own evidence terms: the unmodified StockRunnerCase defaults plus exactly one
    //   FailureVideo obligation for ContinuedFailure, inserted before "end" (PolicyTermsGrammar's own spellings).
    //   Shared defaults and admission (CPU 90/95, worker idle 0) are never rewritten here.
    internal static class LiveSuccessorEncodingCompletionTerms
    {
        internal const string FailureVideoObligation = "obligation=FailureVideo,Required,ContinuedFailure";

        internal static void Apply(StockRunnerCase runner)
        {
            var terms = new List<string>(StockRunnerCase.EvidenceSettings);
            terms.Insert(terms.Count - 1, FailureVideoObligation);
            File.WriteAllText(runner.SettingsFile, string.Join("\n", terms) + "\n", new UTF8Encoding(false));
        }
    }

    // [Constraint] One parsed "job " line of ReviewText.Slice, qualified by its own owning execution: the job's
    //   identity, trigger class, disposition and, when present, its verified output's exact EvidenceReference fields.
    //   Item and job names are execution-scoped (JobRules), so nothing here is compared across executions.
    internal sealed class SuccessorJobRow
    {
        private SuccessorJobRow(string executionId, string jobId, string triggerId, string triggerClass, string disposition,
            string itemId, string inventoryRevision, string generation, string length, string sha256)
        {
            ExecutionId = executionId; JobId = jobId; TriggerId = triggerId; TriggerClass = triggerClass; Disposition = disposition;
            ItemId = itemId; InventoryRevision = inventoryRevision; Generation = generation; Length = length; Sha256 = sha256;
        }

        internal string ExecutionId { get; }
        internal string JobId { get; }
        internal string TriggerId { get; }
        internal string TriggerClass { get; }
        internal string Disposition { get; }
        internal bool HasOutput { get { return ItemId != null; } }
        internal string ItemId { get; }
        internal string InventoryRevision { get; }
        internal string Generation { get; }
        internal string Length { get; }
        internal string Sha256 { get; }
        internal string QualifiedJobId { get { return ExecutionId + "/" + JobId; } }

        internal static List<SuccessorJobRow> Parse(string rowsOutput)
        {
            var jobs = new List<SuccessorJobRow>();
            foreach (string line in Lines(rowsOutput))
            {
                if (!line.StartsWith("job ", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(' ');
                if (parts.Length < 7 || parts[2] != "trigger" || parts[6] != "output") continue;
                int slash = parts[1].IndexOf('/');
                if (slash < 0) continue;
                string execution = parts[1].Substring(0, slash), job = parts[1].Substring(slash + 1);
                if (parts.Length == 8 && parts[7] == "none")
                {
                    jobs.Add(new SuccessorJobRow(execution, job, parts[3], parts[4], parts[5], null, null, null, null, null));
                    continue;
                }
                if (parts.Length == 17 && parts[7] == "--item-id" && parts[9] == "--inventory-revision" &&
                    parts[11] == "--generation" && parts[13] == "--length" && parts[15] == "--sha256")
                    jobs.Add(new SuccessorJobRow(execution, job, parts[3], parts[4], parts[5], parts[8], parts[10], parts[12], parts[14], parts[16]));
            }
            return jobs;
        }

        internal string Describe()
        {
            return QualifiedJobId + " " + TriggerClass + " " + Disposition + " output " + (HasOutput ? ItemId + "/" + Generation + " len " + Length : "none");
        }

        internal static IEnumerable<string> Lines(string text)
        {
            return text.Split(new[] { "\r\n" }, StringSplitOptions.None);
        }
    }

    // [Constraint] One parsed "index " line of ReviewText.Slice: the item's own exact EvidenceReference (the fixed
    //   --item-id.. shape up to the first " producer "), whether it carries a VideoInput or VideoOutput use, and its
    //   own recorded capture ReceiptTick when an Occurrence was rendered (ObservationTimeText field 3 after
    //   " captured "). The receipt tick orders this case's choice of frame; it is never compared to another clock.
    internal sealed class SuccessorIndexRow
    {
        private SuccessorIndexRow(string itemId, string inventoryRevision, string generation, string length, string sha256,
            bool videoInput, bool videoOutput, long receiptTick, bool receiptKnown)
        {
            ItemId = itemId; InventoryRevision = inventoryRevision; Generation = generation; Length = length; Sha256 = sha256;
            IsVideoInputUse = videoInput; IsVideoOutputUse = videoOutput; ReceiptTick = receiptTick; ReceiptKnown = receiptKnown;
        }

        internal string ItemId { get; }
        internal string InventoryRevision { get; }
        internal string Generation { get; }
        internal string Length { get; }
        internal string Sha256 { get; }
        internal bool IsVideoInputUse { get; }
        internal bool IsVideoOutputUse { get; }
        internal long ReceiptTick { get; }
        internal bool ReceiptKnown { get; }

        internal static List<SuccessorIndexRow> Parse(string rowsOutput)
        {
            var items = new List<SuccessorIndexRow>();
            foreach (string line in SuccessorJobRow.Lines(rowsOutput))
            {
                if (!line.StartsWith("index ", StringComparison.Ordinal)) continue;
                string rest = line.Substring("index ".Length);
                int producerAt = rest.IndexOf(" producer ", StringComparison.Ordinal);
                if (producerAt < 0) continue;
                string[] reference = rest.Substring(0, producerAt).Split(' ');
                if (reference.Length != 10 || reference[0] != "--item-id" || reference[2] != "--inventory-revision" ||
                    reference[4] != "--generation" || reference[6] != "--length" || reference[8] != "--sha256") continue;
                long receipt = 0;
                bool known = false;
                int capturedAt = rest.IndexOf(" captured ", StringComparison.Ordinal);
                if (capturedAt >= 0)
                {
                    string[] fields = rest.Substring(capturedAt + " captured ".Length).Split(' ');
                    known = fields.Length > 3 && long.TryParse(fields[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out receipt);
                }
                items.Add(new SuccessorIndexRow(reference[1], reference[3], reference[5], reference[7], reference[9],
                    rest.Contains("use VideoInput "), rest.Contains("use VideoOutput "), receipt, known));
            }
            return items;
        }
    }

    // [Constraint] One parsed "command " line of ReviewText.Slice: its authored sequence, admission id and durable
    //   CommandStage. CommandStage is monotone for one admission (Admitted, Issued, Completed, Uncertain), which is
    //   the only ordering this case reads from it.
    internal sealed class SuccessorCommandRow
    {
        private SuccessorCommandRow(long sequence, string admissionId, string stage) { Sequence = sequence; AdmissionId = admissionId; Stage = stage; }
        internal long Sequence { get; }
        internal string AdmissionId { get; }
        internal string Stage { get; }

        internal static List<SuccessorCommandRow> Parse(string rowsOutput)
        {
            var commands = new List<SuccessorCommandRow>();
            foreach (string line in SuccessorJobRow.Lines(rowsOutput))
            {
                if (!line.StartsWith("command ", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(' ');
                if (parts.Length < 5 || parts[3] != "stage") continue;
                long sequence;
                if (!long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out sequence)) continue;
                commands.Add(new SuccessorCommandRow(sequence, parts[2], parts[4]));
            }
            return commands;
        }

        internal string Describe()
        {
            return "command " + Sequence.ToString(CultureInfo.InvariantCulture) + " " + AdmissionId + " stage " + Stage;
        }
    }

    // [Constraint] One shipping read as taken: its command run, the view's own status/final/continuation header
    //   facts, and nothing inferred. A page that named a continuation is incomplete and is never read as the whole
    //   view; "rows: Found", "final: <flag>" and "continuation: none" are each required facts, asserted by the Fact.
    internal sealed class SuccessorRead
    {
        internal SuccessorRead(string what, CommandRun run)
        {
            What = what;
            Run = run;
            foreach (string line in SuccessorJobRow.Lines(run.Output))
            {
                if (Status == null && line.StartsWith("rows: ", StringComparison.Ordinal)) Status = line.Substring("rows: ".Length);
                else if (Final == null && line.StartsWith("final: ", StringComparison.Ordinal)) Final = line.Substring("final: ".Length);
                else if (UnknownExcluded == null && line.StartsWith("unknown excluded: ", StringComparison.Ordinal)) UnknownExcluded = line.Substring("unknown excluded: ".Length);
                else if (Continuation == null && line.StartsWith("continuation: ", StringComparison.Ordinal)) Continuation = line.Substring("continuation: ".Length);
            }
        }

        internal string What { get; }
        internal CommandRun Run { get; }
        internal string Status { get; }
        internal string Final { get; }
        internal string UnknownExcluded { get; }
        internal string Continuation { get; }

        internal bool CleanPage
        {
            get
            {
                return Run.Launch.NormalCompletion && Run.Launch.ExitCode == 0 && Status == "Found" &&
                    (Final == "true" || Final == "false") && Continuation == "none" && UnknownExcluded == "0";
            }
        }

        internal string Describe()
        {
            return What + ": status " + Status + " final " + Final + " unknown-excluded " + UnknownExcluded +
                " continuation " + Continuation + " " + Run.Describe();
        }
    }

    // [Constraint] One located execution of this case's own labels: exactly one item of a completed traversal, with
    //   its own execution and activation ids. A traversal that is not complete, or that names another or a second
    //   execution, is no identity at all and stays null.
    internal sealed class SuccessorBinding
    {
        private SuccessorBinding(string executionId, string activationId) { ExecutionId = executionId; ActivationId = activationId; }
        internal string ExecutionId { get; }
        internal string ActivationId { get; }

        internal static SuccessorBinding Parse(string locateOutput, string references)
        {
            string status = null, complete = null, items = null, execution = null, activation = null, seen = null;
            foreach (string line in SuccessorJobRow.Lines(locateOutput))
            {
                if (status == null && line.StartsWith("locate: ", StringComparison.Ordinal)) status = line.Substring("locate: ".Length);
                else if (complete == null && line.StartsWith("traversal complete: ", StringComparison.Ordinal)) complete = line.Substring("traversal complete: ".Length);
                else if (items == null && line.StartsWith("items: ", StringComparison.Ordinal)) items = line.Substring("items: ".Length);
                else if (execution == null && line.StartsWith("execution ", StringComparison.Ordinal))
                {
                    string[] parts = line.Split(' ');
                    if (parts.Length == 3) { execution = parts[1]; activation = parts[2]; }
                }
                else if (seen == null && line.StartsWith("  references: ", StringComparison.Ordinal)) seen = line.Substring("  references: ".Length);
            }
            if (status != "Page" || complete != "true" || items != "1" || execution == null || activation == null) return null;
            return seen == references ? new SuccessorBinding(execution, activation) : null;
        }
    }

    // [Constraint] Everything this case's ONE observer read, in the exact order it read it, plus the refusal that
    //   stopped it. Each stage is recorded only when its own read actually established it; a stage left null is an
    //   unestablished prerequisite the Fact reds on, never a pass.
    internal sealed class LiveSuccessorWitness
    {
        internal string Refusal;
        internal SuccessorBinding VideoExecution;
        internal SuccessorBinding SuccessorExecution;
        internal SuccessorRead ArmRead;
        internal SuccessorIndexRow HeldFrame;
        internal string HeldPayloadPath;
        internal bool MarkerPublished;
        internal bool BreakObserved;
        internal long BreakWaitedMs = -1;
        internal SuccessorRead IssuedRead;
        internal SuccessorCommandRow IssuedCommand;
        internal SuccessorRead PreCompletionRead;
        internal SuccessorJobRow PreCompletionJob;
        internal bool HoldReleased;
        internal SuccessorRead CompletedRead;
        internal SuccessorJobRow CompletedJob;
        internal SuccessorRead StillIssuedRead;
        internal SuccessorCommandRow StillIssuedCommand;

        internal string Describe()
        {
            return "refusal [" + (Refusal ?? "none") + "] frame " + (HeldFrame == null ? "none" : HeldFrame.Generation) +
                " marker " + MarkerPublished + " break " + BreakObserved + "@" + BreakWaitedMs.ToString(CultureInfo.InvariantCulture) +
                " issued [" + (IssuedCommand == null ? "none" : IssuedCommand.Describe()) + "]" +
                " pre [" + (PreCompletionJob == null ? "none" : PreCompletionJob.Describe()) + "]" +
                " released " + HoldReleased +
                " completed [" + (CompletedJob == null ? "none" : CompletedJob.Describe()) + "]" +
                " still [" + (StillIssuedCommand == null ? "none" : StillIssuedCommand.Describe()) + "]";
        }
    }

    // [Constraint] Owns one StockRunnerCase (its own data root, publication root, TEMP/TMP, settings file and page),
    //   this case's own delayed page and marker, and the one observer thread with the one held oplock. Every bound
    //   here is this case's own case-local workload bound: no product policy, admission or driver budget is changed.
    // [Constraint] Lifetime: Start begins the observer before the Slim child is launched, because the observer must
    //   arm the hold before the script's await-marker barrier lets A reach EndExecution. Finish always closes the
    //   oplock and joins the observer within ObserverJoinBoundMs, including after a failed setup or assertion, so no
    //   product read stays blocked and no worker is stranded. The case and publication roots are retained run-owned
    //   diagnostic evidence; removal belongs to the run owner.
    internal sealed class LiveSuccessorEncodingCompletionCase : IDisposable
    {
        internal const string VideoRun = "runner-video-a";
        internal const string VideoTest = "script-live-successor-video";
        internal const string VideoAttempt = "attempt-video-a";
        internal const string SuccessorRun = "runner-successor-b";
        internal const string SuccessorTest = "script-live-successor-next";
        internal const string SuccessorAttempt = "attempt-successor-b";

        // [Constraint] The authored row this case's successor keeps outstanding: B's third row, its supported wait.
        internal const int SuccessorWaitRow = 3;
        internal const int SuccessorWaitTimeoutMs = 60000;

        // [Constraint] The local page's own timer delay. It must outlast the observer's own read sequence between
        //   reading B's wait Issued and reading it Issued again; it is this case's workload, not a product bound.
        internal const int LatePageDelayMs = 25000;
        internal const int BarrierBoundMs = 120000;
        private const int ArmBoundMs = 120000;
        private const int BreakBoundMs = 120000;
        private const int IssuedBoundMs = 120000;
        private const int CompletedBoundMs = 120000;
        private const int ReadBoundMs = 60000;
        private const int PollMs = 250;
        internal const int ObserverJoinBoundMs = 420000;

        private readonly StockRunnerCase _runner = new StockRunnerCase();
        private readonly string _nonce = Guid.NewGuid().ToString("N");
        private readonly LiveSuccessorWitness _witness = new LiveSuccessorWitness();
        private readonly object _gate = new object();
        private FileOpenOplock _hold;
        private Task _observer;
        private int _reads;

        internal StockRunnerCase Runner { get { return _runner; } }
        internal LiveSuccessorWitness Witness { get { return _witness; } }
        internal string MarkerPath { get { return _runner.NewFile("arm-marker.txt"); } }
        internal string Nonce { get { return _nonce; } }

        // [Constraint] This case's own page: the stock page's markup plus one element a real local timer appends
        //   after LatePageDelayMs, which is what B's supported wait actually polls for. No product timing changes.
        internal string LatePage
        {
            get
            {
                string path = _runner.NewFile("late-page.html");
                if (!File.Exists(path))
                    File.WriteAllText(path,
                        "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega live successor</title></head><body>" +
                        "<h1 id=\"greeting\">Hello Mega</h1><script>setTimeout(function(){var p=document.createElement('p');" +
                        "p.id='late';p.appendChild(document.createTextNode('Ready Mega'));document.body.appendChild(p);}," +
                        LatePageDelayMs.ToString(CultureInfo.InvariantCulture) + ");</script></body></html>",
                        new UTF8Encoding(false));
                return new Uri(path).AbsoluteUri;
            }
        }

        internal static string References(string run, string test, string attempt)
        {
            return "run " + run + ", test " + test + ", attempt " + attempt;
        }

        internal void Start()
        {
            LiveSuccessorEncodingCompletionTerms.Apply(_runner);
            _observer = Task.Factory.StartNew(Observe, TaskCreationOptions.LongRunning);
        }

        // [Constraint] Always closes the hold first, so a blocked product read is released even when the observer
        //   itself failed, then joins the observer within its own bound. A join that does not complete is recorded as
        //   a refusal rather than silently abandoned.
        internal void Finish()
        {
            ReleaseHold();
            Task observer = _observer;
            if (observer == null) return;
            if (!observer.Wait(ObserverJoinBoundMs)) Refuse("the observer did not return within " + ObserverJoinBoundMs.ToString(CultureInfo.InvariantCulture) + " ms");
        }

        public void Dispose()
        {
            ReleaseHold();
        }

        // [Constraint] The one ordered observation course. Each step either establishes its own witness field from a
        //   real clean read or refuses; a refusal stops the course at once and leaves every later field null.
        private void Observe()
        {
            try
            {
                string videoReferences = References(VideoRun, VideoTest, VideoAttempt);
                _witness.VideoExecution = AwaitBinding("A", videoReferences, ArmBoundMs);
                if (_witness.VideoExecution == null) { Refuse("execution A never located by its own references"); return; }
                if (!ArmHold()) return;

                _witness.BreakWaitedMs = Wait(BreakArrived, BreakBoundMs);
                _witness.BreakObserved = _witness.BreakWaitedMs >= 0;
                if (!_witness.BreakObserved) { Refuse("no real open of the held frame payload arrived within " + BreakBoundMs.ToString(CultureInfo.InvariantCulture) + " ms"); return; }

                _witness.SuccessorExecution = AwaitBinding("B", References(SuccessorRun, SuccessorTest, SuccessorAttempt), IssuedBoundMs);
                if (_witness.SuccessorExecution == null) { Refuse("successor execution B never located by its own references"); return; }
                if (!AwaitIssued()) return;
                if (!ReadPreCompletion()) return;

                ReleaseHold();
                _witness.HoldReleased = true;

                if (!AwaitCompleted()) return;
                ReadStillIssued();
            }
            catch (Exception failure) { Refuse("the observer threw: " + failure); }
            finally { ReleaseHold(); }
        }

        // [Constraint] Arms the hold on exactly one of A's own accepted VideoInput frames: the one with the lowest
        //   recorded capture ReceiptTick of that one clean live page, so the encoder stalls at its first input read.
        //   The payload locator is composed from this case's own public accepted reference (its generation) and the
        //   current inventory adapter layout <data root>\<execution key>\inventory\payloads\<generation>. That layout
        //   is a disclosed stimulus dependency of this case, not a product promise: a different storage adapter is an
        //   explicit unsupported prerequisite, and no inventory or history content is parsed here. The marker is
        //   published only after the oplock is actually granted.
        private bool ArmHold()
        {
            SuccessorRead read = null;
            SuccessorIndexRow frame = null;
            long waited = Wait(() =>
            {
                read = Rows("A arm", _witness.VideoExecution);
                if (!read.CleanPage) return false;
                frame = SuccessorIndexRow.Parse(read.Run.Output)
                    .Where(item => item.IsVideoInputUse && item.ReceiptKnown && !string.IsNullOrEmpty(item.Generation) && item.Generation != "none")
                    .OrderBy(item => item.ReceiptTick).FirstOrDefault();
                return frame != null;
            }, ArmBoundMs);
            _witness.ArmRead = read;
            if (waited < 0 || frame == null) { Refuse("no accepted VideoInput frame with a recorded receipt tick appeared in A's own clean live page"); return false; }

            string payload = Path.Combine(_runner.DataRoot, _witness.VideoExecution.ExecutionId.ToLowerInvariant(), "inventory", "payloads", frame.Generation);
            _witness.HeldFrame = frame;
            _witness.HeldPayloadPath = payload;
            if (!File.Exists(payload)) { Refuse("the accepted frame's composed payload locator does not exist: " + payload); return false; }

            FileOpenOplock hold = FileOpenOplock.Open(payload);
            lock (_gate) _hold = hold;
            string temporary = _runner.NewFile("arm-marker.tmp");
            File.WriteAllText(temporary, _nonce, new UTF8Encoding(false));
            File.Move(temporary, MarkerPath);
            _witness.MarkerPublished = true;
            return true;
        }

        // [Constraint] B's own outstanding supported command: exactly one Issued row of a clean live page, whose
        //   authored sequence is this case's own wait row. Exactly one, because one execution runs one authored line
        //   at a time; a second would be an unexplained fact, not a choice to make.
        private bool AwaitIssued()
        {
            SuccessorRead read = null;
            SuccessorCommandRow issued = null;
            long waited = Wait(() =>
            {
                read = Rows("B issued", _witness.SuccessorExecution);
                if (!read.CleanPage) return false;
                List<SuccessorCommandRow> rows = SuccessorCommandRow.Parse(read.Run.Output)
                    .Where(command => command.Stage == "Issued" && command.Sequence == SuccessorWaitRow).ToList();
                issued = rows.Count == 1 ? rows[0] : null;
                return issued != null;
            }, IssuedBoundMs);
            _witness.IssuedRead = read;
            _witness.IssuedCommand = issued;
            if (waited < 0 || issued == null) { Refuse("B's own authored wait row was never read Issued exactly once on a clean live page"); return false; }
            return true;
        }

        // [Constraint] The required before fact, read while the hold still stands: A's own job, not yet Completed and
        //   with no verified output. JobDisposition as a whole is not monotone (Processing may defer back to Pending),
        //   so only this positive pre-completion read, taken after B's wait was read Issued, establishes it.
        private bool ReadPreCompletion()
        {
            SuccessorRead read = Rows("A pre-completion", _witness.VideoExecution);
            _witness.PreCompletionRead = read;
            if (!read.CleanPage) { Refuse("A's pre-completion read was not one clean complete page"); return false; }
            List<SuccessorJobRow> jobs = SuccessorJobRow.Parse(read.Run.Output)
                .Where(job => string.Equals(job.ExecutionId, _witness.VideoExecution.ExecutionId, StringComparison.OrdinalIgnoreCase)).ToList();
            if (jobs.Count != 1) { Refuse("A does not list exactly one own job before completion: " + jobs.Count.ToString(CultureInfo.InvariantCulture)); return false; }
            _witness.PreCompletionJob = jobs[0];
            if (jobs[0].Disposition == "Completed" || jobs[0].HasOutput) { Refuse("A's job was already Completed before its wait-row overlap was established: " + jobs[0].Describe()); return false; }
            return true;
        }

        // [Constraint] The same job, now Completed with a verified output reference, after the hold was released.
        private bool AwaitCompleted()
        {
            SuccessorRead read = null;
            SuccessorJobRow completed = null;
            long waited = Wait(() =>
            {
                read = Rows("A completed", _witness.VideoExecution);
                if (!read.CleanPage) return false;
                completed = SuccessorJobRow.Parse(read.Run.Output)
                    .FirstOrDefault(job => job.QualifiedJobId == _witness.PreCompletionJob.QualifiedJobId && job.Disposition == "Completed" && job.HasOutput);
                return completed != null;
            }, CompletedBoundMs);
            _witness.CompletedRead = read;
            _witness.CompletedJob = completed;
            if (waited < 0 || completed == null) { Refuse("A's same job never read Completed with a verified output after the hold was released"); return false; }
            return true;
        }

        // [Constraint] The same admission, read Issued again right after A's completion was read: positively Issued,
        //   never merely absent, unknown or "not Completed".
        private void ReadStillIssued()
        {
            SuccessorRead read = Rows("B still issued", _witness.SuccessorExecution);
            _witness.StillIssuedRead = read;
            if (!read.CleanPage) { Refuse("B's re-read was not one clean complete page"); return; }
            _witness.StillIssuedCommand = SuccessorCommandRow.Parse(read.Run.Output)
                .FirstOrDefault(command => command.AdmissionId == _witness.IssuedCommand.AdmissionId && command.Sequence == _witness.IssuedCommand.Sequence);
            if (_witness.StillIssuedCommand == null) { Refuse("B's own admission was missing from the re-read"); return; }
            if (_witness.StillIssuedCommand.Stage != "Issued") Refuse("B's own admission was no longer Issued at A's completion: " + _witness.StillIssuedCommand.Describe());
        }

        private SuccessorBinding AwaitBinding(string what, string references, int boundMs)
        {
            SuccessorBinding binding = null;
            Wait(() =>
            {
                CommandRun run = Read("locate " + what, "--mega-review", "locate", "--run", ReferenceRun(references), "--test", ReferenceTest(references),
                    "--attempt", ReferenceAttempt(references), "--max-items", "20", "--max-bytes", "1048576");
                if (!run.Launch.NormalCompletion || run.Launch.ExitCode != 0) return false;
                binding = SuccessorBinding.Parse(run.Output, references);
                return binding != null;
            }, boundMs);
            return binding;
        }

        private SuccessorRead Rows(string what, SuccessorBinding binding)
        {
            return new SuccessorRead(what, Read(what, "--mega-review", "rows", "--execution", binding.ExecutionId, binding.ActivationId, "--max-items", "500"));
        }

        // [Constraint] One shipping read over this case's own roots, in its own owned Job with its own output names,
        //   so it never shares StockRunnerCase's own run counter with the driver launch on the other thread.
        internal CommandRun Read(string what, params string[] arguments)
        {
            int read = Interlocked.Increment(ref _reads);
            string stem = "obs-" + read.ToString(CultureInfo.InvariantCulture);
            var line = new StringBuilder(Quote(_runner.RuntimeImage));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            string stdout = _runner.NewFile(stem + ".out"), stderr = _runner.NewFile(stem + ".err");
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line.ToString(), _runner.NewFile(""), _runner.CompleteEnvironment(), stdout, stderr, ReadBoundMs);
            return new CommandRun(launch, Shared(stdout), Shared(stderr));
        }

        // [Constraint] One short poll of the oplock's own break notification. False once the hold is gone, so a
        //   release from this case's own Finish while the observer still waits ends the wait as "no break observed"
        //   rather than as a thrown fault.
        private bool BreakArrived()
        {
            FileOpenOplock hold;
            lock (_gate) hold = _hold;
            if (hold == null) return false;
            try { return hold.WaitBreak(TimeSpan.FromMilliseconds(PollMs)); }
            catch (ObjectDisposedException) { return false; }
        }

        private void ReleaseHold()
        {
            FileOpenOplock hold;
            lock (_gate)
            {
                hold = _hold;
                _hold = null;
            }
            if (hold != null) hold.Dispose();
        }

        private void Refuse(string refusal)
        {
            if (_witness.Refusal == null) _witness.Refusal = refusal;
        }

        // [Constraint] Polls one condition on this case's own bound: the elapsed milliseconds when it first held, or
        //   -1 when the bound passed first. Never a retry of a failed assertion; only a bounded wait for a fact to
        //   appear, and every call site records what it did or did not establish.
        private static long Wait(Func<bool> established, int boundMs)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                if (established()) return waited.ElapsedMilliseconds;
                if (waited.ElapsedMilliseconds >= boundMs) return -1;
                Thread.Sleep(PollMs);
            }
        }

        private static string ReferenceRun(string references) { return Field(references, "run "); }
        private static string ReferenceTest(string references) { return Field(references, ", test "); }
        private static string ReferenceAttempt(string references) { return Field(references, ", attempt "); }

        private static string Field(string references, string marker)
        {
            int at = references.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0) return references;
            int from = at + marker.Length;
            int end = references.IndexOf(',', from);
            return end < 0 ? references.Substring(from) : references.Substring(from, end - from);
        }

        private static string Shared(string path)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        // [Constraint] The standard Windows argument quoting CommandLineToArgvW inverts exactly.
        private static string Quote(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return argument;
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\') { slashes++; continue; }
                text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                text.Append(c);
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }

        internal static string Sha256Hex(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(bytes).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
