// ◆ Closed values for capture box cases: one execution's binding and live grant, frozen terms with footage for two
//   classes, sample-point observations of one test clock, cuts and terminals.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal static class CaptureValues
    {
        internal const string ExecutionId = "Exec-Capture-1";
        internal const string Domain = "test-clock";
        internal const long Epoch = 3;

        internal static readonly ExecutionBinding Binding = new ExecutionBinding(new StorageRoot("root-capture"), ExecutionId, "activation-1");
        internal static readonly WriterGrant Grant = new WriterGrant(Binding, "holder-1", Epoch, "fence-1", GrantPurpose.Live);
        internal static readonly OwnedScope Scope = new OwnedScope("scope-capture-1", OwnedScopeKind.Execution);

        internal static readonly EvidenceObligation BlockingVideo = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
        internal static readonly EvidenceObligation TimeoutVideo = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout);
        internal static readonly EvidenceObligation Series = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
        internal static readonly EvidenceObligation RunStill = new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);

        // [Constraint] footage for BlockingFailure and ExecutionTimeout only and an Optional per-run verification
        //   still; a 10 s lead-in and 90 s active part; room for four windows of 50 frames and 16 owed records.
        internal static PolicyTerms Terms()
        {
            return Terms(1000000, 16, BlockingVideo, TimeoutVideo, Series, RunStill);
        }

        // [Constraint] the same capture terms with this byte bound (frames here are 4 bytes each), owed-record bound
        //   and obligations.
        internal static PolicyTerms Terms(long evidenceByteBound, int maxOwedRecords, params EvidenceObligation[] obligations)
        {
            return Terms(evidenceByteBound, maxOwedRecords, 4, obligations);
        }

        // [Constraint] the same, with the frozen bound on this execution's video jobs.
        internal static PolicyTerms Terms(long evidenceByteBound, int maxOwedRecords, int maxVideoJobs, params EvidenceObligation[] obligations)
        {
            return Terms(evidenceByteBound, maxOwedRecords, maxVideoJobs, 4, obligations);
        }

        // [Constraint] the same, with this many protection windows (MaxWindows).
        internal static PolicyTerms Terms(long evidenceByteBound, int maxOwedRecords, int maxVideoJobs, int maxWindows, params EvidenceObligation[] obligations)
        {
            var capture = new CaptureTerms(TimeSpan.FromSeconds(1), 64, 48, 80, 10000, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 50, maxWindows, 100, evidenceByteBound, 0, TimeSpan.FromSeconds(1), maxOwedRecords);
            var video = new VideoSpecification(64, 48, 1, 100000, 1000000, 10, 1000000, maxVideoJobs);
            var admission = new AdmissionTerms(80, 95, "machine", TimeSpan.Zero);
            return new PolicyTerms("1", ImmutableArray.Create(obligations), capture, video, admission);
        }

        internal static ActivationSnapshot Activation(PolicyTerms terms)
        {
            return Activation(terms, Binding);
        }

        // [Constraint] the frozen activation of `binding` with these terms, as the execution record answers it.
        internal static ActivationSnapshot Activation(PolicyTerms terms, ExecutionBinding binding)
        {
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "settings-digest", terms, InvalidSettingsReason.None);
            var settings = new LifecycleSettings(TimeSpan.FromMinutes(10), false, 3, false);
            var deadline = new DeadlineCoordinates(0, Domain, TimeSpan.FromMinutes(10));
            return new ActivationSnapshot(binding, "invocation-1", new ExternalReferences("run-1", "test-1", "attempt-1"), settings, policy, deadline, At(0), 1, "meaning-1", Epoch);
        }

        // [Constraint] a known sample point `seconds` into the test clock, in 100 ns units.
        internal static ObservationTime At(double seconds)
        {
            long tick = (long)(seconds * TimeSpan.TicksPerSecond);
            return new ObservationTime(Domain, true, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, new TimeSpan(1));
        }

        // [Constraint] a receipt-only host reading `seconds` into the test clock, in the shape the host clock's finding
        //   has on the real line path (ClockCoordinates.Finding): no source time (SourceKnown false, SourceTick 0),
        //   the receipt tick, an observed UTC bracket, a point. `domain` is its clock domain (empty: none established).
        internal static ObservationTime Received(double seconds, string domain = Domain)
        {
            long tick = (long)(seconds * TimeSpan.TicksPerSecond);
            DateTimeOffset utc = new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero).AddTicks(tick);
            return new ObservationTime(domain, false, 0, tick, Disposition.Observed, utc, utc.AddTicks(1), TimeShape.Point, new TimeSpan(1));
        }

        internal static CommandReference Command(string admissionId, long sequence) { return new CommandReference(ExecutionId, admissionId, sequence); }

        internal static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        // [Constraint] an execution cut already lapsed: the series admits no tick, so no sampling thread runs and its
        //   Stop answers Stopped at once (sampling itself is the Samples unit's case).
        internal static MonotonicCut LapsedExecutionCut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero); }

        // [Constraint] an elected terminal with its committed basis, as the record states it.
        internal static TerminalSnapshot Terminal(TerminalOutcome outcome, BasisKind kind, string factId, double seconds)
        {
            return new TerminalSnapshot("terminal-1", outcome, 2, 7, At(seconds), new TerminalBasis(kind, factId));
        }

        // [Constraint] the shared TriggerFact convention, computed here from its declaration: ValueDigest.Of([execution
        //   id with ASCII letters lowered, "trigger", source kind name, source id]).
        internal static string TriggerId(string kindName, string sourceId)
        {
            return ValueDigest.Of(ImmutableArray.Create(ExecutionId.ToLowerInvariant(), "trigger", kindName, sourceId));
        }
    }
}
