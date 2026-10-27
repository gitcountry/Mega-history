// ◆ Frozen activation: identity, lifecycle settings, policy resolution and deadline coordinates.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public sealed class LifecycleSettings
    {
        public LifecycleSettings(TimeSpan executionDuration, bool durationOverridden, int softFailureMaximum, bool softFailureOverridden)
        { ExecutionDuration = executionDuration; DurationOverridden = durationOverridden; SoftFailureMaximum = softFailureMaximum; SoftFailureOverridden = softFailureOverridden; }
        public TimeSpan ExecutionDuration { get; }
        public bool DurationOverridden { get; }
        public int SoftFailureMaximum { get; }
        public bool SoftFailureOverridden { get; }
    }

    public enum FrozenPolicyKind { Resolved, NoConfiguredCoverage, Invalid, Incompatible, Unavailable }

    // [Constraint] the one resolution an execution froze (REQ-035), exactly as ResolvePolicy answered it at S2; it is
    //   final: no later deployment, default or retry rewrites it, and nothing waits for terms a non-Resolved freeze can
    //   never gain.
    public sealed class FrozenPolicyResolution
    {
        public FrozenPolicyResolution(FrozenPolicyKind kind, string digest, PolicyTerms terms, InvalidSettingsReason invalidReason) { Kind = kind; Digest = digest; Terms = terms; InvalidReason = invalidReason; }
        public FrozenPolicyKind Kind { get; }
        // [Constraint] the content digest of the settings file that was read, where one was read (Resolved, Invalid,
        //   Incompatible).
        public string Digest { get; }
        // [Constraint] the complete validated terms; present only for Resolved.
        public PolicyTerms Terms { get; }
        // [Constraint] why the file was Invalid; None for every other kind.
        public InvalidSettingsReason InvalidReason { get; }
    }

    public sealed class DeadlineCoordinates
    {
        public DeadlineCoordinates(long armedMonotonicTick, string clockDomain, TimeSpan duration) { ArmedMonotonicTick = armedMonotonicTick; ClockDomain = clockDomain; Duration = duration; }
        // [Constraint] history of the one deadline: the live cut's entry timestamp in persisted monotonic units of
        //   ClockDomain, the producing clock context of the TimeProvider that stamped the cut (ObservedDuration), and
        //   its duration. The live bound is only that process-local cut; these coordinates never arm or restamp a
        //   deadline, and no later writer runs one. An empty ClockDomain gives no duration from the tick. The stored
        //   domain text is kept as written; nothing is retagged on read.
        public long ArmedMonotonicTick { get; }
        public string ClockDomain { get; }
        public TimeSpan Duration { get; }
    }

    public sealed class ActivateRequest
    {
        public ActivateRequest(WriterGrant grant, string invocationId, ExternalReferences externalReferences, LifecycleSettings settings, FrozenPolicyResolution policy, DeadlineCoordinates deadline, ObservationTime observed, MonotonicCut cut)
        { Grant = grant; InvocationId = invocationId; ExternalReferences = externalReferences; Settings = settings; Policy = policy; Deadline = deadline; Observed = observed; Cut = cut; }
        public WriterGrant Grant { get; }
        public string InvocationId { get; }
        public ExternalReferences ExternalReferences { get; }
        public LifecycleSettings Settings { get; }
        public FrozenPolicyResolution Policy { get; }
        public DeadlineCoordinates Deadline { get; }
        public ObservationTime Observed { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class ActivationSnapshot
    {
        public ActivationSnapshot(ExecutionBinding binding, string invocationId, ExternalReferences externalReferences, LifecycleSettings settings, FrozenPolicyResolution policy, DeadlineCoordinates deadline, ObservationTime activated, long revision, string meaningDigest, long liveEpoch)
        { Binding = binding; InvocationId = invocationId; ExternalReferences = externalReferences; Settings = settings; Policy = policy; Deadline = deadline; Activated = activated; Revision = revision; MeaningDigest = meaningDigest; LiveEpoch = liveEpoch; }
        public ExecutionBinding Binding { get; }
        public string InvocationId { get; }
        public ExternalReferences ExternalReferences { get; }
        public LifecycleSettings Settings { get; }
        public FrozenPolicyResolution Policy { get; }
        public DeadlineCoordinates Deadline { get; }
        public ObservationTime Activated { get; }
        public long Revision { get; }
        public string MeaningDigest { get; }
        // [Constraint] the authority epoch of the original live tenure, the grant under which the activation was
        //   frozen. Only that tenure may run the execution live; any later epoch is a later writer that reconciles and
        //   never replays commands.
        public long LiveEpoch { get; }
    }

    public enum ActivateStatus { Accepted, Existing, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class ActivateResult
    {
        public ActivateResult(ActivateStatus status, ActivationSnapshot activation, RefusalExplanation refusal) { Status = status; Activation = activation; Refusal = refusal; }
        public ActivateStatus Status { get; }
        public ActivationSnapshot Activation { get; }
        public RefusalExplanation Refusal { get; }
    }

    public sealed class ReadActivationRequest
    {
        public ReadActivationRequest(ExecutionBinding binding, string assertedDigest, MonotonicCut cut) { Binding = binding; AssertedDigest = assertedDigest; Cut = cut; }
        public ExecutionBinding Binding { get; }
        // [Constraint] empty when the reader holds no digest (capture reads by the binding of its own grant); then
        //   Found answers the frozen activation and its digest without authentication. A non-empty digest that differs
        //   is Refused(DigestMismatch).
        public string AssertedDigest { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReadActivationStatus { Found, Absent, Refused, Unavailable, Expired, Cancelled }

    public sealed class ReadActivationResult
    {
        public ReadActivationResult(ReadActivationStatus status, ActivationSnapshot activation, RefusalExplanation refusal) { Status = status; Activation = activation; Refusal = refusal; }
        public ReadActivationStatus Status { get; }
        public ActivationSnapshot Activation { get; }
        public RefusalExplanation Refusal { get; }
    }
}
