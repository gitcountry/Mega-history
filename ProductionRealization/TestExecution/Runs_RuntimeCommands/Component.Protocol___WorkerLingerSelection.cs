// ◆ One exact kicked binding's bounded frozen-policy selection and cursor-release obligations.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Uses the received clock and original reconciliation cut to qualify the exact kicked Summary and
    //   progress. An established frozen WorkerIdleBound survives a failed memory-only release call; release-call
    //   observations are returned separately. Entry owns reporting and the worker's physical process exit.
    internal sealed class WorkerLingerSelectionProtocol : IWorkerLingerSelection
    {
        private readonly IExecutionRead _execution;
        private readonly TimeProvider _time;
        internal WorkerLingerSelectionProtocol(IExecutionRead execution, TimeProvider time)
        {
            _execution = execution;
            _time = time;
        }

        public WorkerLingerSelection Select(ExecutionBinding kicked, TimeSpan readBudget, ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget)
        {
            string reason = "the kicked binding's read did not establish a frozen policy";
            WorkerLingerSelection selected = null;
            int unconfirmedReleases = 0;
            ExecutionReadCursor cursor = null, progressCursor = null, commandCursor = null, lifecycleCursor = null;
            try
            {
                var cut = new MonotonicCut(_time.GetTimestamp(), readBudget);
                ExecutionReadSelection selection = ExecutionReadSelection.ForSummary();
                ExecutionHistoryPin captured = null;
                long passes = -1, offset = -1;
                while (true)
                {
                    ReadExecutionResult read = _execution.ReadExecution(new ReadExecutionRequest(kicked, null, selection, pageBudget, workBudget, cursor, cut), CancellationToken.None);
                    progressCursor = read == null || read.Progress == null ? null : read.Progress.Continuation;
                    commandCursor = read == null || read.Page == null || read.Page.Commands == null ? null : read.Page.Commands.Continuation;
                    lifecycleCursor = read == null || read.Page == null || read.Page.Lifecycle == null ? null : read.Page.Lifecycle.Continuation;
                    if (read == null)
                    {
                        reason = "the kicked binding's read gave no answer";
                        break;
                    }

                    if (cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp)))
                    {
                        reason = "the kicked binding's read outlived its original cut";
                        break;
                    }

                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        ExecutionReadProgress progress = read.Progress;
                        if (read.Page != null || progress == null || progressCursor == null || progress.CompletedPasses < 0 || progress.NextOffset < 0 || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextOffset <= offset)
                        {
                            reason = "the kicked binding's read gave invalid or nonadvancing progress";
                            break;
                        }

                        if (progress.CapturedPin != null)
                        {
                            if (!SameBinding(progress.CapturedPin.Binding, kicked) || captured != null && !SamePin(captured, progress.CapturedPin))
                            {
                                reason = "the kicked binding's read progress changed its source pin";
                                break;
                            }

                            captured = progress.CapturedPin;
                        }

                        passes = progress.CompletedPasses;
                        offset = progress.NextOffset;
                        if (cursor != null && !SameCursor(cursor, progressCursor) && !ReleaseCursor(_execution, cursor))
                        {
                            unconfirmedReleases++;
                            reason = "the kicked binding's policy read stopped when releasing its previous cursor threw";
                            break;
                        }

                        cursor = progressCursor;
                        progressCursor = null;
                        continue;
                    }

                    if (read.Status != ReadExecutionStatus.Ready)
                    {
                        reason = "the kicked binding's read answered " + read.Status;
                        break;
                    }

                    ExecutionReadPage page = read.Page;
                    if (read.Progress != null || page == null || page.Selection == null || page.Selection.Kind != ExecutionReadKind.Summary || page.Commands != null || page.Lifecycle != null || page.Summary == null || page.Pin == null || !SameBinding(page.Pin.Binding, kicked) || captured != null && !SamePin(captured, page.Pin) || page.Summary.Activation == null || !SameBinding(page.Summary.Activation.Binding, kicked))
                    {
                        reason = "the kicked binding's read gave no matching qualified summary";
                        break;
                    }

                    FrozenPolicyResolution policy = page.Summary.Activation.Policy;
                    if (policy == null)
                        reason = "the kicked binding has no frozen policy";
                    else if (policy.Kind != FrozenPolicyKind.Resolved)
                        reason = "the kicked binding's frozen policy is " + policy.Kind;
                    else if (policy.Terms == null || policy.Terms.Admission == null)
                        reason = "the kicked binding's frozen policy has no admission terms";
                    else if (policy.Terms.Admission.WorkerIdleBound < TimeSpan.Zero || policy.Terms.Admission.WorkerIdleBound == TimeSpan.MaxValue)
                        reason = "the kicked binding's frozen WorkerIdleBound is not a nonnegative finite span";
                    else
                    {
                        reason = "the kicked binding's frozen admission terms";
                        selected = new WorkerLingerSelection(policy.Terms.Admission.WorkerIdleBound, WorkerLingerOrigin.KickedFrozenPolicy, reason, 0);
                    }

                    break;
                }
            }
            catch (Exception)
            {
                reason = "the kicked binding's read threw";
            }
            finally
            {
                {
                    if (!ReleaseCursor(_execution, cursor))
                        unconfirmedReleases++;
                }

                {
                    if (!ReleaseCursor(_execution, progressCursor))
                        unconfirmedReleases++;
                }

                {
                    if (!ReleaseCursor(_execution, commandCursor))
                        unconfirmedReleases++;
                }

                {
                    if (!ReleaseCursor(_execution, lifecycleCursor))
                        unconfirmedReleases++;
                }
            }

            WorkerLingerSelection choice = selected ?? new WorkerLingerSelection(new TimeSpan(WorkerLingerSelection.OperationalDefaultMilliseconds * TimeSpan.TicksPerMillisecond), WorkerLingerOrigin.OperationalDefault, reason, 0);
            return new WorkerLingerSelection(choice.Bound, choice.Origin, choice.Reason, unconfirmedReleases);
        }

        private static bool ReleaseCursor(IExecutionRead execution, ExecutionReadCursor cursor)
        {
            if (cursor == null)
                return true;
            try
            {
                execution.ReleaseRead(cursor);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool SameCursor(ExecutionReadCursor a, ExecutionReadCursor b)
        {
            return a != null && b != null && string.Equals(a.Token, b.Token, StringComparison.Ordinal);
        }

        private static bool SamePin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        {
            return SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest, StringComparison.Ordinal);
        }

        private static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        {
            if (a == null || b == null || a.Root == null || b.Root == null || a.ExecutionId == null || b.ExecutionId == null || a.Root.Identity != b.Root.Identity || a.ActivationId != b.ActivationId || a.ExecutionId.Length != b.ExecutionId.Length)
                return false;
            for (int at = 0; at < a.ExecutionId.Length; at++)
            {
                char x = a.ExecutionId[at], y = b.ExecutionId[at];
                if (x >= 'A' && x <= 'Z')
                    x = (char)(x + 32);
                if (y >= 'A' && y <= 'Z')
                    y = (char)(y + 32);
                if (x != y)
                    return false;
            }

            return true;
        }
    }
}
