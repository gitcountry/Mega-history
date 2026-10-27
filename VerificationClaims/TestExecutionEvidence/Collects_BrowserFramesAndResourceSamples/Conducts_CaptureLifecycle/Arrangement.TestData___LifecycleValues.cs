// ◆ Closed values for the capture lifecycle's unit cases: sample-point observations, commands, obligations and terms
//   built from a chosen obligation list, and one execution's binding, live grant and frozen activation.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal static class LifecycleValues
    {
        internal const string ExecutionId = "Exec-Life-1";

        internal static ObservationTime At(double seconds)
        {
            long tick = (long)(seconds * TimeSpan.TicksPerSecond);
            return new ObservationTime("test-clock", true, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, new TimeSpan(1));
        }

        internal static CommandReference Command(string admissionId, long sequence) { return new CommandReference(ExecutionId, admissionId, sequence); }

        internal static readonly ExecutionBinding Binding = new ExecutionBinding(new StorageRoot("root-life"), ExecutionId, "activation-1");
        internal static readonly WriterGrant Grant = new WriterGrant(Binding, "holder-1", 3, "fence-1", GrantPurpose.Live);

        // [Constraint] the frozen activation of Binding with these resolved terms, as the execution record answers it.
        internal static ActivationSnapshot Activation(PolicyTerms terms)
        {
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "settings-digest", terms, InvalidSettingsReason.None);
            var settings = new LifecycleSettings(TimeSpan.FromMinutes(10), false, 3, false);
            var deadline = new DeadlineCoordinates(0, "test-clock", TimeSpan.FromMinutes(10));
            return new ActivationSnapshot(Binding, "invocation-1", new ExternalReferences("run-1", "test-1", "attempt-1"), settings, policy, deadline, At(0), 1, "meaning-1", 3);
        }

        internal static EvidenceObligation Obligation(EvidenceSourceKind source, EvidenceRequirement requirement, TriggerClass? triggerClass)
        {
            return new EvidenceObligation(source, requirement, triggerClass);
        }

        internal static PolicyTerms Terms(params EvidenceObligation[] obligations)
        {
            var capture = new CaptureTerms(TimeSpan.FromSeconds(1), 64, 48, 80, 10000, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 50, 4, 100, 1000000, 0, TimeSpan.FromSeconds(1), 16);
            return new PolicyTerms("1", ImmutableArray.Create(obligations), capture, new VideoSpecification(64, 48, 1, 100000, 1000000, 10, 1000000, 4), new AdmissionTerms(80, 95, "machine", TimeSpan.Zero));
        }
    }
}
