//◆ Scope: The exact requested failure window and its original trigger, before capture chooses frame membership.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class FailureTailWindow
    {
        internal FailureTailWindow(CommandReference command, TriggerClass trigger, EvidenceObligation obligation,
            ObservationTime observed, WindowDecision extent)
        { Command = command; Trigger = trigger; Obligation = obligation; Observed = observed; Extent = extent; }
        internal CommandReference Command { get; }
        internal TriggerClass Trigger { get; }
        internal EvidenceObligation Obligation { get; }
        internal ObservationTime Observed { get; }
        internal WindowDecision Extent { get; }
    }
}
