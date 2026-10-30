// ◆ Mechanics for the live-successor encoding-completion case: one runner driving execution A then successor B in one
//   owned Job, a delayed local page for B's wait, and one ordered observer that holds a frame payload, reads the live
//   views in order and releases it. It records what it read; the Fact owns every oracle.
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

    // [Constraint] One parsed "job " line of ReviewText.Slice:71, qualified by its own owning execution: the job's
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

        // [Constraint] ReviewText.Slice writes each job row as "job " + Job(JobRef) + " " + TriggerClass + " " +
        //   Disposition + " output " + Reference, where Job() is "<execution>/<job> trigger <trigger>". A row whose
        //   JobRef was null renders "job none ...", which fails the fixed token shape and is skipped, never guessed.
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

    // [Constraint] One parsed "index " line of ReviewText.Slice:66: the item's own exact EvidenceReference (the fixed
    //   --item-id.. shape up to the first " producer "), whether it carries a VideoInput or VideoOutput use, and its
    //   own capture ReceiptTick when one was rendered. ReviewText.Index writes " captured " +
    //   ObservationTimeText.Format, whose nine fields put ReceiptTick fourth, and which writes the single token
    //   "none" when the Captured time is absent; an unreadable or absent tick leaves ReceiptKnown false rather than
    //   inventing an order, and the case orders such frames last instead of rejecting them.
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

    // [Constraint] One parsed command row of a rows view. The producer emits it in exactly one place: ReviewText
    //   .Slice:64 writes "timeline " + Timeline(entry), and Timeline:158 writes "command " + <sequence> + " " +
    //   <admissionId> + " stage " + <Stage> + " continuation " + <Continuation> + " revision " + <Revision>, then
    //   CommandFactText.Format appends " execution " + <quoted ExecutionId> + " admission " + <quoted AdmissionId>
    //   and the rest of the fact. So a real row begins "timeline command " and its fixed head is
    //   [0] timeline [1] command [2] sequence [3] admission [4] "stage" [5] stage [6] "continuation" [7] continuation
    //   [8] "revision" [9] revision [10] "execution" [11] quoted execution [12] "admission" [13] quoted admission.
    //   A row whose CommandReference was null renders "command none stage ...", which fails this shape and is
    //   skipped. The bare "command " prefix never appears in the emission; its regression lives in
    //   Assertion.Tool___LiveSuccessorReadGrammar.cs.
    internal sealed class SuccessorCommandRow
    {
        private SuccessorCommandRow(long sequence, string admissionId, string stage, long revision, string executionId, bool selfConsistent)
        {
            Sequence = sequence; AdmissionId = admissionId; Stage = stage; Revision = revision; ExecutionId = executionId; SelfConsistent = selfConsistent;
        }

        internal long Sequence { get; }
        internal string AdmissionId { get; }
        internal string Stage { get; }

        // [Constraint] The CommandFact's own record revision as rendered, and the canonical home of what this case
        //   infers from it: CommandStages builds every transition as a new fact at commands.Revision + 1 while an
        //   exact idempotent re-call answers the existing fact unchanged, so the same admission read twice at an
        //   unchanged revision was never replaced in between. No stage ordering is assumed anywhere.
        internal long Revision { get; }

        // [Constraint] The execution id the row's own fact line carries, unquoted from FactValueText.Quote's
        //   double-quoted ASCII text, so a row can be qualified against the execution it was asked for.
        internal string ExecutionId { get; }

        // [Constraint] The row's two renderings of its own admission agree and name a real admission: the unquoted
        //   Timeline token equals the quoted fact-line one, and neither is the "none" a missing value renders.
        internal bool SelfConsistent { get; }

        internal static List<SuccessorCommandRow> Parse(string rowsOutput)
        {
            var commands = new List<SuccessorCommandRow>();
            foreach (string line in SuccessorJobRow.Lines(rowsOutput))
            {
                if (!line.StartsWith("timeline command ", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(' ');
                if (parts.Length < 14 || parts[4] != "stage" || parts[6] != "continuation" || parts[8] != "revision" ||
                    parts[10] != "execution" || parts[12] != "admission") continue;
                long sequence, revision;
                if (!long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out sequence)) continue;
                if (!long.TryParse(parts[9], NumberStyles.None, CultureInfo.InvariantCulture, out revision)) continue;
                string execution = Unquoted(parts[11]), quotedAdmission = Unquoted(parts[13]);
                bool consistent = parts[3] != "none" && quotedAdmission != null && string.Equals(quotedAdmission, parts[3], StringComparison.Ordinal);
                commands.Add(new SuccessorCommandRow(sequence, parts[3], parts[5], revision, execution, consistent));
            }
            return commands;
        }

        // [Constraint] A FactValueText double-quoted token's own text, or null when it is not one (its "none").
        private static string Unquoted(string token)
        {
            if (token == null || token.Length < 2 || token[0] != '"' || token[token.Length - 1] != '"') return null;
            return token.Substring(1, token.Length - 2);
        }

        internal string Describe()
        {
            return "row " + Sequence.ToString(CultureInfo.InvariantCulture) + " " + AdmissionId + " stage " + Stage +
                " revision " + Revision.ToString(CultureInfo.InvariantCulture) + " execution " + ExecutionId + " consistent " + SelfConsistent;
        }
    }

    // [Constraint] One shipping read as taken: its command run and the view's own status/final/continuation header
    //   facts, with nothing inferred. "rows: Found", a real "final:" flag, "continuation: none" and "unknown
    //   excluded: 0" are each required facts the Fact asserts; a partial or filtered page establishes nothing.
    internal sealed class SuccessorRead
    {
        internal SuccessorRead(string what, CommandRun run)
        {
            What = what;
            Run = run;
            if (run == null) return;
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
                return Run != null && Run.Launch.NormalCompletion && Run.Launch.ExitCode == 0 && Status == "Found" &&
                    (Final == "true" || Final == "false") && Continuation == "none" && UnknownExcluded == "0";
            }
        }

        internal string Describe()
        {
            return What + ": status " + Status + " final " + Final + " unknown-excluded " + UnknownExcluded +
                " continuation " + Continuation + " " + (Run == null ? "no read was launched" : Run.Describe());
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
    //   stopped its own course and, separately, any cleanup refusal from joining it. Each stage is recorded only
    //   when its own read actually established it; a stage left null is an unestablished prerequisite the Fact reds
    //   on, never a pass, and a stopped or deadlined course always leaves a refusal rather than a quiet success.
    internal sealed class LiveSuccessorWitness
    {
        internal string Refusal;
        internal string CleanupRefusal;
        internal SuccessorBinding VideoExecution;
        internal SuccessorBinding SuccessorExecution;
        internal SuccessorRead ArmRead;
        internal SuccessorIndexRow HeldFrame;
        internal string HeldPayloadPath;
        internal byte[] HeldFrameBytes;
        internal bool MarkerPublished;
        internal bool BreakObserved;
        internal long BreakWaitedMs = -1;
        internal SuccessorRead OutstandingRead;
        internal SuccessorCommandRow OutstandingCommand;
        internal SuccessorRead PreCompletionRead;
        internal SuccessorJobRow PreCompletionJob;
        internal bool HoldReleased;
        internal SuccessorRead CompletedRead;
        internal SuccessorJobRow CompletedJob;
        internal SuccessorRead StillOutstandingRead;
        internal SuccessorCommandRow StillOutstandingCommand;

        internal string Describe()
        {
            return "refusal [" + (Refusal ?? "none") + "] cleanup [" + (CleanupRefusal ?? "none") + "]" +
                " frame " + (HeldFrame == null ? "none" : HeldFrame.Generation) +
                " marker " + MarkerPublished + " break " + BreakObserved + "@" + BreakWaitedMs.ToString(CultureInfo.InvariantCulture) +
                " outstanding [" + (OutstandingCommand == null ? "none" : OutstandingCommand.Describe()) + "]" +
                " pre [" + (PreCompletionJob == null ? "none" : PreCompletionJob.Describe()) + "]" +
                " released " + HoldReleased +
                " completed [" + (CompletedJob == null ? "none" : CompletedJob.Describe()) + "]" +
                " still [" + (StillOutstandingCommand == null ? "none" : StillOutstandingCommand.Describe()) + "]";
        }
    }

    // [Constraint] Owns one StockRunnerCase (its own data root, publication root, TEMP/TMP, settings file and page),
    //   this case's own delayed page and marker, and the one observer thread with the one held oplock. Every bound
    //   here is this case's own case-local workload bound: no product policy, admission or driver budget is changed.
    // [Constraint] Lifetime and budget: the observer runs under ONE monotonic course deadline (CourseBoundMs) begun
    //   in Start. Every phase wait is clamped to what remains of that course, and every observer CLI read is both
    //   clamped to that remainder and refused outright once it is spent or a stop was requested, so the observer
    //   cannot launch a new child after Finish asks it to stop. ObserverJoinBoundMs is strictly greater than the
    //   course, so a slow but legal course is joined on its own terms instead of being misreported as a hung task.
    //   Finish stops new work, releases the hold first, then joins; an already-running read is bounded by its own
    //   clamped launch timeout. The observer's own refusal and any cleanup refusal are kept apart, and Finish never
    //   throws, so a primary assertion failure is never masked.
    internal sealed class LiveSuccessorEncodingCompletionCase : IDisposable
    {
        internal const string VideoRun = "runner-video-a";
        internal const string VideoTest = "script-live-successor-video";
        internal const string VideoAttempt = "attempt-video-a";
        internal const string SuccessorRun = "runner-successor-b";
        internal const string SuccessorTest = "script-live-successor-next";
        internal const string SuccessorAttempt = "attempt-successor-b";

        // [Constraint] The authored row this case keeps outstanding, and the canonical home of which stage carries
        //   that: B's third row is a supported wait, which performs no effect, so CommandStages.Issue refuses to
        //   issue it and Complete accepts it only from Admitted. Admitted is therefore its one durable outstanding
        //   stage, read on both sides of A's completion; Issued is unreachable for it and is never required.
        internal const int SuccessorWaitRow = 3;
        internal const string OutstandingStage = "Admitted";
        internal const string CompletedStage = "Completed";
        internal const int SuccessorWaitTimeoutMs = 60000;

        // [Constraint] The local page's own timer delay. It must outlast the observer's own read sequence between
        //   reading B's wait row outstanding and reading it outstanding again; it is this case's workload, not a
        //   product bound.
        internal const int LatePageDelayMs = 25000;
        internal const int BarrierBoundMs = 120000;

        // [Constraint] The observer's one course deadline and the join bound that must exceed it.
        private const int CourseBoundMs = 300000;
        internal const int ObserverJoinBoundMs = 360000;
        private const int PhaseBoundMs = 120000;
        private const int ObserverReadBoundMs = 60000;
        internal const int PostRunReadBoundMs = 120000;
        private const int PollMs = 250;

        private readonly StockRunnerCase _runner = new StockRunnerCase();
        private readonly string _nonce = Guid.NewGuid().ToString("N");
        private readonly LiveSuccessorWitness _witness = new LiveSuccessorWitness();
        private readonly object _gate = new object();
        private readonly Stopwatch _course = new Stopwatch();
        private FileOpenOplock _hold;
        private Task _observer;
        private int _stopping;
        private int _reads;

        internal StockRunnerCase Runner { get { return _runner; } }
        internal LiveSuccessorWitness Witness { get { return _witness; } }
        internal string MarkerPath { get { return _runner.NewFile("arm-marker.txt"); } }
        internal string Nonce { get { return _nonce; } }

        // [Constraint] This case's own page: the stock page's greeting plus one element a real local timer appends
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
            _course.Start();
            _observer = Task.Factory.StartNew(Observe, TaskCreationOptions.LongRunning);
        }

        // [Constraint] Stops new observer work first, so no further child is launched, then releases the hold so a
        //   blocked product read is freed even when the observer itself failed, then actually joins. Never throws: a
        //   join that does not return is recorded as a cleanup refusal, kept apart from the observer's own refusal.
        internal void Finish()
        {
            Volatile.Write(ref _stopping, 1);
            ReleaseHold();
            Task observer = _observer;
            if (observer == null) return;
            if (!observer.Wait(ObserverJoinBoundMs))
                _witness.CleanupRefusal = "the observer did not return within " + ObserverJoinBoundMs.ToString(CultureInfo.InvariantCulture) + " ms";
        }

        public void Dispose()
        {
            Volatile.Write(ref _stopping, 1);
            ReleaseHold();
        }

        // [Constraint] The one ordered observation course. Each step either establishes its own witness field from a
        //   real clean read or refuses; a refusal stops the course at once and leaves every later field null.
        private void Observe()
        {
            try
            {
                _witness.VideoExecution = AwaitBinding("A", References(VideoRun, VideoTest, VideoAttempt));
                if (_witness.VideoExecution == null) { Refuse("execution A never located by its own references"); return; }
                if (!ArmHold()) return;

                _witness.BreakWaitedMs = Wait(BreakArrived, PhaseBoundMs);
                _witness.BreakObserved = _witness.BreakWaitedMs >= 0;
                if (!_witness.BreakObserved) { Refuse("no real open of the held frame payload arrived within this case's own break bound"); return; }

                _witness.SuccessorExecution = AwaitBinding("B", References(SuccessorRun, SuccessorTest, SuccessorAttempt));
                if (_witness.SuccessorExecution == null) { Refuse("successor execution B never located by its own references"); return; }
                if (!AwaitOutstanding()) return;
                if (!ReadPreCompletion()) return;

                ReleaseHold();
                _witness.HoldReleased = true;

                if (!AwaitCompleted()) return;
                ReadStillOutstanding();
            }
            catch (Exception failure) { Refuse("the observer threw: " + failure); }
            finally { ReleaseHold(); }
        }

        // [Constraint] Arms the hold on one of A's own accepted VideoInput frames of one clean live page: the lowest
        //   recorded capture ReceiptTick first, frames whose tick was not rendered last, then by generation, so the
        //   choice is deterministic without depending on a field the renderer may omit. Every frame of the window is
        //   an input the encoder must read, so the stall does not depend on which one is held. The payload locator is
        //   composed from this case's own public accepted reference (its generation) and the current inventory
        //   adapter layout <data root>\<execution key>\inventory\payloads\<generation> (InventoryStore.Locate:817-823).
        //   That layout is a disclosed stimulus dependency of this case, not a product promise: a different storage
        //   adapter is an explicit unsupported prerequisite, and no inventory or history content is parsed here. The
        //   marker is published only after the oplock is actually granted.
        private bool ArmHold()
        {
            SuccessorRead read = null;
            SuccessorIndexRow frame = null;
            long waited = Wait(() =>
            {
                read = Rows("A arm", _witness.VideoExecution);
                if (read == null || !read.CleanPage) return false;
                frame = SuccessorIndexRow.Parse(read.Run.Output)
                    .Where(item => item.IsVideoInputUse && !string.IsNullOrEmpty(item.Generation) && item.Generation != "none")
                    .OrderBy(item => item.ReceiptKnown ? 0 : 1)
                    .ThenBy(item => item.ReceiptTick)
                    .ThenBy(item => item.Generation, StringComparer.Ordinal)
                    .FirstOrDefault();
                return frame != null;
            }, PhaseBoundMs);
            _witness.ArmRead = read;
            if (waited < 0 || frame == null) { Refuse("no accepted VideoInput frame appeared in A's own clean live page"); return false; }

            string payload = Path.Combine(_runner.DataRoot, _witness.VideoExecution.ExecutionId.ToLowerInvariant(), "inventory", "payloads", frame.Generation);
            _witness.HeldFrame = frame;
            _witness.HeldPayloadPath = payload;
            if (!File.Exists(payload)) { Refuse("the accepted frame's composed payload locator does not exist: " + payload); return false; }

            // [Constraint] The frame's accepted bytes come through the shipping evidence read before the hold is
            //   armed, so this read is never the break the observer waits for; the Fact judges the bytes.
            string exported = _runner.NewFile("held-frame.jpg");
            CommandRun export = ObserverRead("A held frame export", "--mega-review", "evidence", "--execution", _witness.VideoExecution.ExecutionId,
                _witness.VideoExecution.ActivationId, "--item-id", frame.ItemId, "--inventory-revision", frame.InventoryRevision,
                "--generation", frame.Generation, "--length", frame.Length, "--sha256", frame.Sha256, "--offset", "0",
                "--max-bytes", frame.Length, "--out-file", exported);
            if (export == null || !export.Launch.NormalCompletion || export.Launch.ExitCode != 0 || !File.Exists(exported))
            { Refuse("A's held frame was not exported through the shipping evidence read: " + (export == null ? "course ended" : export.Describe())); return false; }
            _witness.HeldFrameBytes = File.ReadAllBytes(exported);

            FileOpenOplock hold = FileOpenOplock.Open(payload);
            lock (_gate) _hold = hold;
            string temporary = _runner.NewFile("arm-marker.tmp");
            File.WriteAllText(temporary, _nonce, new UTF8Encoding(false));
            File.Move(temporary, MarkerPath);
            _witness.MarkerPublished = true;
            return true;
        }

        // [Constraint] B's own outstanding supported command: exactly one row of a clean live page at this case's own
        //   authored wait sequence, durably Admitted, self-consistent in its own two renderings of its admission and
        //   carrying B's own execution id. Exactly one, because one execution runs one authored line at a time; a
        //   second would be an unexplained fact rather than a choice to make.
        private bool AwaitOutstanding()
        {
            SuccessorRead read = null;
            SuccessorCommandRow outstanding = null;
            long waited = Wait(() =>
            {
                read = Rows("B outstanding", _witness.SuccessorExecution);
                if (read == null || !read.CleanPage) return false;
                List<SuccessorCommandRow> rows = SuccessorCommandRow.Parse(read.Run.Output)
                    .Where(command => command.Sequence == SuccessorWaitRow && command.Stage == OutstandingStage && command.SelfConsistent &&
                        string.Equals(command.ExecutionId, _witness.SuccessorExecution.ExecutionId, StringComparison.OrdinalIgnoreCase)).ToList();
                outstanding = rows.Count == 1 ? rows[0] : null;
                return outstanding != null;
            }, PhaseBoundMs);
            _witness.OutstandingRead = read;
            _witness.OutstandingCommand = outstanding;
            if (waited < 0 || outstanding == null) { Refuse("B's own authored wait row was never read durably outstanding exactly once on a clean live page"); return false; }
            return true;
        }

        // [Constraint] The before fact, waited for on the same phase and course bound as every other phase: A's own
        //   single job read positively Processing with no verified output while this case's hold still stands. A
        //   Pending read is a legal transient, since an EncodingAttempt defer route records Pending with the attempt
        //   still recorded, so it is neither accepted nor taken as a negative. Three outcomes end the wait at once
        //   instead of burning the bound: a Completed or output-bearing job and a released hold are negatives,
        //   because the before fact can no longer be established, and a Processing job with no output is the fact.
        private bool ReadPreCompletion()
        {
            SuccessorRead read = null;
            SuccessorJobRow processing = null;
            string negative = null;
            long waited = Wait(() =>
            {
                if (!HoldStanding()) { negative = "this case's own hold was released before A's job read Processing"; return true; }
                read = Rows("A pre-completion", _witness.VideoExecution);
                if (read == null || !read.CleanPage) return false;
                List<SuccessorJobRow> own = SuccessorJobRow.Parse(read.Run.Output)
                    .Where(job => string.Equals(job.ExecutionId, _witness.VideoExecution.ExecutionId, StringComparison.OrdinalIgnoreCase)).ToList();
                if (own.Count != 1) return false;
                if (own[0].Disposition == "Completed" || own[0].HasOutput)
                {
                    negative = "A's job was already settled before its outstanding overlap was established: " + own[0].Describe();
                    return true;
                }
                if (own[0].Disposition != "Processing") return false;
                processing = own[0];
                return true;
            }, PhaseBoundMs);
            _witness.PreCompletionRead = read;
            _witness.PreCompletionJob = processing;
            if (negative != null) { Refuse(negative); return false; }
            if (waited < 0 || processing == null) { Refuse("A's job never read positively Processing with no output on a clean page while the hold stood"); return false; }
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
                if (read == null || !read.CleanPage) return false;
                completed = SuccessorJobRow.Parse(read.Run.Output)
                    .FirstOrDefault(job => job.QualifiedJobId == _witness.PreCompletionJob.QualifiedJobId && job.Disposition == "Completed" && job.HasOutput);
                return completed != null;
            }, PhaseBoundMs);
            _witness.CompletedRead = read;
            _witness.CompletedJob = completed;
            if (waited < 0 || completed == null) { Refuse("A's same job never read Completed with a verified output after the hold was released"); return false; }
            return true;
        }

        // [Constraint] The same admission, read right after A's completion: same sequence, same admission id and the
        //   same rendered record revision, still Admitted, on the inference SuccessorCommandRow.Revision owns.
        private void ReadStillOutstanding()
        {
            SuccessorRead read = Rows("B still outstanding", _witness.SuccessorExecution);
            _witness.StillOutstandingRead = read;
            if (read == null || !read.CleanPage) { Refuse("B's re-read was not one clean complete page"); return; }
            _witness.StillOutstandingCommand = SuccessorCommandRow.Parse(read.Run.Output)
                .FirstOrDefault(command => command.Sequence == _witness.OutstandingCommand.Sequence &&
                    string.Equals(command.AdmissionId, _witness.OutstandingCommand.AdmissionId, StringComparison.Ordinal));
            if (_witness.StillOutstandingCommand == null) { Refuse("B's own admission was missing from the re-read"); return; }
            if (_witness.StillOutstandingCommand.Stage != OutstandingStage || _witness.StillOutstandingCommand.Revision != _witness.OutstandingCommand.Revision)
                Refuse("B's own admission did not read the same outstanding record at A's completion: " + _witness.StillOutstandingCommand.Describe());
        }

        private SuccessorBinding AwaitBinding(string what, string references)
        {
            SuccessorBinding binding = null;
            Wait(() =>
            {
                CommandRun run = ObserverRead("locate " + what, "--mega-review", "locate", "--run", ReferenceRun(references), "--test", ReferenceTest(references),
                    "--attempt", ReferenceAttempt(references), "--max-items", "20", "--max-bytes", "1048576");
                if (run == null || !run.Launch.NormalCompletion || run.Launch.ExitCode != 0) return false;
                binding = SuccessorBinding.Parse(run.Output, references);
                return binding != null;
            }, PhaseBoundMs);
            return binding;
        }

        private SuccessorRead Rows(string what, SuccessorBinding binding)
        {
            CommandRun run = ObserverRead(what, "--mega-review", "rows", "--execution", binding.ExecutionId, binding.ActivationId, "--max-items", "500");
            return run == null ? null : new SuccessorRead(what, run);
        }

        // [Constraint] One observer read, clamped to what remains of the one course deadline and refused outright
        //   once that is spent or a stop was requested: null, never a new child. So no observer child is launched
        //   after Finish asks the course to stop, and no single read can overrun the course the join bound covers.
        private CommandRun ObserverRead(string what, params string[] arguments)
        {
            int remaining = Remaining();
            if (remaining <= 0) return null;
            return Launch(what, Math.Min(ObserverReadBoundMs, remaining), arguments);
        }

        // [Constraint] One shipping read the Fact itself owns, after the course: its own explicit bound, never the
        //   observer's remaining course, and never cancelled by Finish.
        internal CommandRun Read(string what, int timeoutMs, params string[] arguments)
        {
            return Launch(what, timeoutMs, arguments);
        }

        // [Constraint] One shipping command over this case's own roots, in its own owned Job with its own output
        //   names, so it never shares StockRunnerCase's own run counter with the driver launch on the other thread.
        private CommandRun Launch(string what, int timeoutMs, string[] arguments)
        {
            int read = Interlocked.Increment(ref _reads);
            string stem = "obs-" + read.ToString(CultureInfo.InvariantCulture);
            var line = new StringBuilder(Quote(_runner.RuntimeImage));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            string stdout = _runner.NewFile(stem + ".out"), stderr = _runner.NewFile(stem + ".err");
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line.ToString(), _runner.NewFile(""), _runner.CompleteEnvironment(), stdout, stderr, timeoutMs);
            return new CommandRun(launch, Shared(stdout), Shared(stderr));
        }

        // [Constraint] What remains of the one course deadline, or 0 once it is spent or a stop was requested.
        private int Remaining()
        {
            if (Volatile.Read(ref _stopping) != 0) return 0;
            long left = CourseBoundMs - _course.ElapsedMilliseconds;
            return left <= 0 ? 0 : (int)Math.Min(int.MaxValue, left);
        }

        // [Constraint] true while this case's own oplock is still held, so the before fact cannot be credited to a
        //   read taken after the hold was released.
        private bool HoldStanding()
        {
            lock (_gate) return _hold != null;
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

        // [Constraint] The first refusal wins and is never overwritten. A refusal recorded while a stop was pending
        //   says so, so a cancelled course can never be read as a finished proof.
        private void Refuse(string refusal)
        {
            if (_witness.Refusal != null) return;
            _witness.Refusal = Volatile.Read(ref _stopping) != 0 ? "stopped before the course finished: " + refusal : refusal;
        }

        // [Constraint] Polls one condition on the lesser of its own phase bound and what remains of the one course
        //   deadline: the elapsed milliseconds when it first held, or -1 when that bound passed or a stop was
        //   requested first. Never a retry of a failed assertion; only a bounded wait for a fact to appear.
        private long Wait(Func<bool> established, int phaseBoundMs)
        {
            var waited = Stopwatch.StartNew();
            int bound = Math.Min(phaseBoundMs, Remaining());
            while (true)
            {
                if (Volatile.Read(ref _stopping) != 0) return -1;
                if (established()) return waited.ElapsedMilliseconds;
                if (waited.ElapsedMilliseconds >= bound || Remaining() <= 0) return -1;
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
