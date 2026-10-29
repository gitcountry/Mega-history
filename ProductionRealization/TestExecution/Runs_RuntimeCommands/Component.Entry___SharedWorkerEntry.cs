// ◆ The exact-kick shared-worker startup helper and its once-selected process linger.
using System;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static partial class RuntimeCommandEntry
    {
        // [Constraint] Accept exactly WorkerLaunchTerms' unchanged vector/refusal rule before any construction; no
        //   malformed-vector census fallback. Compose one CreateSharedWorker root with Main's one clock/context.
        //   Before RunDispatch, read only its exact kicked binding through the already-constructed ExecutionRead offer:
        //   a bounded Summary selection with the configured settlement read page/work budgets and one original
        //   finite cut from deployment.ReconciliationBudget. Progress is never policy; release every issued cursor.
        //   Select IdleBound once from that binding's resolved frozen Policy.Terms.Admission.WorkerIdleBound, when
        //   valid nonnegative finite terms were actually read. Otherwise use PRODUCT's 60000-ms operational default
        //   and disclose the selection origin/reason. Never reread the deployed policy, select an arbitrary census row,
        //   override a frozen term, or create a second environment knob. This is process linger, not any job's expiry;
        //   pending/unknown or CPU-paused work still prevents idle exit and dispatch still performs its final census.
        //   A memory-only cursor release failure is disclosed separately and never overrides an established term.
        //   Pass the required positive finite ReconciliationBudget unchanged to RunDispatchRequest, with configured
        //   WaiterBound and that selection. After the one RunDispatch returns, retain its summary and enter the
        //   arranged Processes, Video, Qualification exit. Summary/Idle is not physical retirement or settlement.
        // [Constraint] Exit code, after retirement: 0 when dispatch ended Idle or found a waiter already present, 1 for
        //   any other DispatchExit, no summary or a throw; it never says what was settled.
        private static class SharedWorkerEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time)
            {
                if (arguments.Length != 4 || arguments[0] != WorkerLaunchTerms.SharedWorkerMode) return Refuse("shared worker takes exactly the mode, root, execution and activation");
                if (arguments[1].Length == 0 || arguments[2].Length == 0 || arguments[3].Length == 0) return Refuse("shared worker root, execution and activation must be nonempty");
                if (!OperatorArgumentText.ExecutionId(arguments[2])) return Refuse("shared worker EXECUTION is not a valid ExecutionId");
                if (!string.Equals(arguments[1], deployment.DataRoot)) return Refuse("shared worker root differs from " + RuntimeDeployment.DataRootSetting);
                var root = new StorageRoot(deployment.DataRoot);
                var kicked = new ExecutionBinding(root, arguments[2], arguments[3]);
                SharedWorkerOffer worker;
                IProcessExit exit;
                ObligationsEntryOptions options;
                try
                {
                    Guid context = RuntimeHostComposition.CreateClockContextSource().Acquire();
                    options = Obligations(deployment, root, context, time);
                    worker = RuntimeHostComposition.CreateSharedWorker(options);
                    exit = RuntimeHostComposition.CreateSharedWorkerExit(worker, time, deployment.RetirementBudget, Report);
                }
                catch (Exception) { return Refuse("shared-worker construction threw before dispatch admission"); }
                int code = 1;
                try
                {
                    WorkerLingerSelection linger = SelectLinger(worker.ExecutionRead, kicked, deployment.ReconciliationBudget, time,
                        options.Obligations.ReadPageBudget, options.Obligations.ReadWorkBudget);
                    Report("worker linger " + (linger.Bound.Ticks / TimeSpan.TicksPerMillisecond).ToString(CultureInfo.InvariantCulture) + " ms, origin " + linger.Origin + ": " + linger.Reason);
                    DispatchSummary summary = worker.Dispatch.RunDispatch(new RunDispatchRequest(root, linger.Bound, deployment.WorkerWaiterBudget, deployment.ReconciliationBudget, kicked), CancellationToken.None);
                    if (summary != null)
                    {
                        Report("dispatch ended " + summary.Exit + ", reconciliation attempts " +
                            (summary.Reconciled.HasValue ? summary.Reconciled.Value.ToString(CultureInfo.InvariantCulture) : "unknown") +
                            ", last sweep pending " + (summary.LastSweepPending.HasValue ? summary.LastSweepPending.Value.ToString(CultureInfo.InvariantCulture) : "unknown"));
                        if (summary.Exit == DispatchExit.Idle || summary.Exit == DispatchExit.WaiterAlreadyPresent) code = 0;
                    }
                }
                catch (Exception) { Report("shared worker dispatch threw; exit 1 after retirement"); }
                finally { exit.AwaitRetired(); }
                return code;
            }

            private static WorkerLingerSelection SelectLinger(IExecutionRead execution, ExecutionBinding kicked,
                TimeSpan readBudget, TimeProvider time, ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget)
            {
                string reason = "the kicked binding's read did not establish a frozen policy";
                WorkerLingerSelection selected = null;
                ExecutionReadCursor cursor = null, progressCursor = null, commandCursor = null, lifecycleCursor = null;
                try
                {
                    var cut = Stamp(time, readBudget);
                    ExecutionReadSelection selection = ExecutionReadSelection.ForSummary();
                    ExecutionHistoryPin captured = null;
                    long passes = -1, offset = -1;
                    while (true)
                    {
                        ReadExecutionResult read = execution.ReadExecution(new ReadExecutionRequest(kicked, null,
                            selection, pageBudget, workBudget, cursor, cut), CancellationToken.None);
                        progressCursor = read == null || read.Progress == null ? null : read.Progress.Continuation;
                        commandCursor = read == null || read.Page == null || read.Page.Commands == null ? null : read.Page.Commands.Continuation;
                        lifecycleCursor = read == null || read.Page == null || read.Page.Lifecycle == null ? null : read.Page.Lifecycle.Continuation;
                        if (read == null) { reason = "the kicked binding's read gave no answer"; break; }
                        if (cut.Lapsed(time.GetElapsedTime(cut.EntryTimestamp))) { reason = "the kicked binding's read outlived its original cut"; break; }
                        if (read.Status == ReadExecutionStatus.Scanning)
                        {
                            ExecutionReadProgress progress = read.Progress;
                            if (read.Page != null || progress == null || progressCursor == null
                                || progress.CompletedPasses < 0 || progress.NextOffset < 0
                                || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextOffset <= offset)
                            { reason = "the kicked binding's read gave invalid or nonadvancing progress"; break; }
                            if (progress.CapturedPin != null)
                            {
                                if (!SameBinding(progress.CapturedPin.Binding, kicked)
                                    || captured != null && !SamePin(captured, progress.CapturedPin))
                                { reason = "the kicked binding's read progress changed its source pin"; break; }
                                captured = progress.CapturedPin;
                            }
                            passes = progress.CompletedPasses; offset = progress.NextOffset;
                            if (cursor != null && !SameCursor(cursor, progressCursor) && !ReleaseCursor(execution, cursor))
                            { reason = "the kicked binding's policy read stopped when releasing its previous cursor threw"; break; }
                            cursor = progressCursor; progressCursor = null;
                            continue;
                        }
                        if (read.Status != ReadExecutionStatus.Ready) { reason = "the kicked binding's read answered " + read.Status; break; }
                        ExecutionReadPage page = read.Page;
                        if (read.Progress != null || page == null || page.Selection == null || page.Selection.Kind != ExecutionReadKind.Summary
                            || page.Commands != null || page.Lifecycle != null || page.Summary == null || page.Pin == null
                            || !SameBinding(page.Pin.Binding, kicked) || captured != null && !SamePin(captured, page.Pin)
                            || page.Summary.Activation == null || !SameBinding(page.Summary.Activation.Binding, kicked))
                        { reason = "the kicked binding's read gave no matching qualified summary"; break; }
                        FrozenPolicyResolution policy = page.Summary.Activation.Policy;
                        if (policy == null) reason = "the kicked binding has no frozen policy";
                        else if (policy.Kind != FrozenPolicyKind.Resolved) reason = "the kicked binding's frozen policy is " + policy.Kind;
                        else if (policy.Terms == null || policy.Terms.Admission == null) reason = "the kicked binding's frozen policy has no admission terms";
                        else if (policy.Terms.Admission.WorkerIdleBound < TimeSpan.Zero || policy.Terms.Admission.WorkerIdleBound == TimeSpan.MaxValue) reason = "the kicked binding's frozen WorkerIdleBound is not a nonnegative finite span";
                        else
                        {
                            reason = "the kicked binding's frozen admission terms";
                            selected = new WorkerLingerSelection(policy.Terms.Admission.WorkerIdleBound,
                                WorkerLingerOrigin.KickedFrozenPolicy, reason);
                        }
                        break;
                    }
                }
                catch (Exception) { reason = "the kicked binding's read threw"; }
                finally
                {
                    ReleaseCursor(execution, cursor);
                    ReleaseCursor(execution, progressCursor);
                    ReleaseCursor(execution, commandCursor);
                    ReleaseCursor(execution, lifecycleCursor);
                }
                return selected ?? new WorkerLingerSelection(Milliseconds(WorkerLingerSelection.OperationalDefaultMilliseconds), WorkerLingerOrigin.OperationalDefault, reason);
            }

            private static bool ReleaseCursor(IExecutionRead execution, ExecutionReadCursor cursor)
            {
                if (cursor == null) return true;
                try { execution.ReleaseRead(cursor); return true; }
                catch (Exception) { Report("worker linger cursor release threw; that call did not confirm cleanup"); return false; }
            }
            private static bool SameCursor(ExecutionReadCursor a, ExecutionReadCursor b)
            { return a != null && b != null && string.Equals(a.Token, b.Token, StringComparison.Ordinal); }
            private static bool SamePin(ExecutionHistoryPin a, ExecutionHistoryPin b)
            { return SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset
                && string.Equals(a.TailDigest, b.TailDigest, StringComparison.Ordinal); }
            private static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
            {
                if (a == null || b == null || a.Root == null || b.Root == null || a.ExecutionId == null || b.ExecutionId == null
                    || a.Root.Identity != b.Root.Identity || a.ActivationId != b.ActivationId || a.ExecutionId.Length != b.ExecutionId.Length) return false;
                for (int at = 0; at < a.ExecutionId.Length; at++)
                { char x = a.ExecutionId[at], y = b.ExecutionId[at]; if (x >= 'A' && x <= 'Z') x = (char)(x + 32); if (y >= 'A' && y <= 'Z') y = (char)(y + 32); if (x != y) return false; }
                return true;
            }
        }
    }
}
