//◆ The original activation, external lookup references, policy and deadline; never renewed by recovery.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public sealed class ExternalReferences
    {
        public ExternalReferences(
            string run,
            string test,
            string attempt)
        {
            Run = run;
            Test = test;
            Attempt = attempt;
        }
        public string Run { get; }
        public string Test { get; }
        public string Attempt { get; }
    }

    public sealed class LifecycleSettings
    {
        public LifecycleSettings(
            TimeSpan executionDuration,
            bool durationOverridden,
            int softFailureMaximum,
            bool softFailureOverridden)
        {
            ExecutionDuration = executionDuration;
            DurationOverridden = durationOverridden;
            SoftFailureMaximum = softFailureMaximum;
            SoftFailureOverridden = softFailureOverridden;
        }
        public TimeSpan ExecutionDuration { get; }
        public bool DurationOverridden { get; }
        public int SoftFailureMaximum { get; }
        public bool SoftFailureOverridden { get; }
    }

    public enum FrozenPolicyKind { Resolved, NoConfiguredCoverage, Invalid, Incompatible, Unavailable }

    public sealed class FrozenPolicyResolution
    {
        public FrozenPolicyResolution(
            FrozenPolicyKind kind,
            string digest,
            PolicyTerms terms,
            InvalidSettingsReason invalidReason)
        {
            Kind = kind;
            Digest = digest;
            Terms = terms;
            InvalidReason = invalidReason;
        }
        public FrozenPolicyKind Kind { get; }
        public string Digest { get; }
        public PolicyTerms Terms { get; }
        public InvalidSettingsReason InvalidReason { get; }
    }

    public sealed class DeadlineCoordinates
    {
        public DeadlineCoordinates(
            long armedMonotonicTick,
            string clockDomain,
            TimeSpan duration)
        {
            ArmedMonotonicTick = armedMonotonicTick;
            ClockDomain = clockDomain;
            Duration = duration;
        }
        //◆ A persisted monotonic coordinate in ClockDomain, in the same 100 ns units as
        //◆  ObservationTime.ReceiptTick, which is what a live owner stamps here. It is never a raw TimeProvider
        //◆  timestamp, which is process-local and unserializable.
        //◆ Historical evidence of when the deadline was armed, never authority to re-arm: no reader rebuilds a
        //◆  live operation budget from it, and a later owner that reads it starts no timer and admits no work.
        public long ArmedMonotonicTick { get; }
        public string ClockDomain { get; }
        public TimeSpan Duration { get; }
    }

    public sealed class ActivationSnapshot
    {
        public ActivationSnapshot(
            ExecutionBinding binding,
            string invocationId,
            ExternalReferences externalReferences,
            LifecycleSettings settings,
            FrozenPolicyResolution policy,
            DeadlineCoordinates deadline,
            ParticipantIdentity host,
            ParticipantIdentity runner,
            ObservationTime activated,
            long revision,
            string meaningDigest)
        {
            Binding = binding;
            InvocationId = invocationId;
            ExternalReferences = externalReferences;
            Settings = settings;
            Policy = policy;
            Deadline = deadline;
            Host = host;
            Runner = runner;
            Activated = activated;
            Revision = revision;
            MeaningDigest = meaningDigest;
        }
        public ExecutionBinding Binding { get; }
        public string InvocationId { get; }
        public ExternalReferences ExternalReferences { get; }
        public LifecycleSettings Settings { get; }
        public FrozenPolicyResolution Policy { get; }
        public DeadlineCoordinates Deadline { get; }
        public ParticipantIdentity Host { get; }
        public ParticipantIdentity Runner { get; }
        public ObservationTime Activated { get; }
        public long Revision { get; }
        public string MeaningDigest { get; }
    }
}
