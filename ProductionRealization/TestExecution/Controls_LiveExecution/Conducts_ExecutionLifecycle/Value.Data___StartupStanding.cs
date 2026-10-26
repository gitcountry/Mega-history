// ◆ Immutable observed startup facts, never a live State reference or admission permission.
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal enum StartupStage { Acquired, Prepared, ActivationDurable, Complete }

    // [Constraint] RunStanding creates one consistent snapshot under its own memory gate. DeadlineHeld is explicit
    //   because the deadline can be held while Stage is still Acquired; default cut never means both missing and
    //   actually expired. Inputs is null until held. Prepared or later implies deadline and inputs held. Retries retain
    //   their semantic facts, original grant, policy, observed time and execution deadline; a new caller operation cut
    //   is only a retry envelope.
    internal sealed class StartupStanding
    {
        internal StartupStanding(ExecutionBinding binding, WriterGrant grant, ProcessRef runner, bool deadlineHeld, MonotonicCut deadlineCut, ActivateRequest inputs, StartupStage stage)
        { Binding = binding; Grant = grant; Runner = runner; DeadlineHeld = deadlineHeld; DeadlineCut = deadlineCut; Inputs = inputs; Stage = stage; }
        internal ExecutionBinding Binding { get; }
        internal WriterGrant Grant { get; }
        internal ProcessRef Runner { get; }
        internal bool DeadlineHeld { get; }
        internal MonotonicCut DeadlineCut { get; }
        internal ActivateRequest Inputs { get; }
        internal StartupStage Stage { get; }

        // [Constraint] whether `asked` names this startup's binding, by the binding identity ExecutionDeadline uses.
        internal bool Names(ExecutionBinding asked)
        {
            return SameBinding(Binding, asked);
        }

        // [Constraint] that binding identity: the same storage root, execution id (ignoring case) and activation id;
        //   false when either is missing.
        internal static bool SameBinding(ExecutionBinding held, ExecutionBinding asked)
        {
            if (held == null || asked == null || held.Root == null || asked.Root == null) return false;
            return string.Equals(held.Root.Identity, asked.Root.Identity, StringComparison.Ordinal)
                && string.Equals(held.ExecutionId, asked.ExecutionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(held.ActivationId, asked.ActivationId, StringComparison.Ordinal);
        }

        // [Constraint] whether the held execution cut was stamped for `duration` (its bound), so a retry before the
        //   inputs are held cannot change the duration the deadline already runs with.
        internal bool StampedFor(TimeSpan duration)
        {
            return DeadlineHeld && DeadlineCut.Bound == duration;
        }

        // [Constraint] whether a retry's external references and overrides equal the held inputs' (ordinal text,
        //   exact durations and counts); false while no inputs are held. Anything else is a conflicting reuse.
        internal bool AgreesWith(ExternalReferences references, bool durationOverridden, TimeSpan duration, bool softMaximumOverridden, int softMaximum)
        {
            LifecycleSettings settings = Inputs == null ? null : Inputs.Settings;
            if (settings == null) return false;
            if (settings.DurationOverridden != durationOverridden || settings.ExecutionDuration != duration) return false;
            if (settings.SoftFailureOverridden != softMaximumOverridden || settings.SoftFailureMaximum != softMaximum) return false;
            ExternalReferences held = Inputs.ExternalReferences;
            if (held == null || references == null) return held == null && references == null;
            return string.Equals(held.Run, references.Run, StringComparison.Ordinal)
                && string.Equals(held.Test, references.Test, StringComparison.Ordinal)
                && string.Equals(held.Attempt, references.Attempt, StringComparison.Ordinal);
        }
    }
}
