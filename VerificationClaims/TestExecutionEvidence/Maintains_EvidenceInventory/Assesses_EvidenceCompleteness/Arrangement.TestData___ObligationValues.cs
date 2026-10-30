// ◆ Closed per-row and exact-pin values for the pure obligation decisions; no aggregate compatibility adapter.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    internal static class ObligationValues
    {
        internal const string Execution = "exec-1";
        internal static readonly ExecutionBinding Binding = new ExecutionBinding(new StorageRoot("obligation-root"), Execution, "activation-1");
        internal static readonly InventoryReadPin Inventory = new InventoryReadPin(Binding, 5, 500, "inventory-prefix");
        internal static readonly ExecutionHistoryPin History = new ExecutionHistoryPin(Binding, 9, 900, "history-prefix");
        internal static ObservationTime Time(long tick)
        { var at = new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.Zero); return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, at, at, TimeShape.Interval, TimeSpan.FromTicks(1)); }
        internal static string Digest(params string[] values) { return ValueDigest.Of(ImmutableArray.Create(values)); }
        internal static string TriggerId(string kind, string sourceId) { return Digest(Execution, "trigger", kind, sourceId); }
        internal static string FootageId(string id) { return Digest(id, "footage"); }
        internal static CommandReference Command(int n) { return new CommandReference(Execution, "adm-" + n, n); }
        internal static EvidenceObligation Obligation(EvidenceSourceKind source, EvidenceRequirement requirement, TriggerClass? cls = null) { return new EvidenceObligation(source, requirement, cls); }
        internal static FrozenPolicyResolution Resolved(params EvidenceObligation[] obligations)
        { return new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest", new PolicyTerms("1", ImmutableArray.Create(obligations), null, null, null), InvalidSettingsReason.None); }
        internal static FrozenPolicyResolution Unresolved(FrozenPolicyKind kind) { return new FrozenPolicyResolution(kind, null, null, InvalidSettingsReason.None); }
        internal static LifecycleSettings Settings(int softFailureMaximum = 4) { return new LifecycleSettings(TimeSpan.FromMinutes(20), false, softFailureMaximum, false); }
        internal static CommandFact Fact(int n, ObjectiveResultKind? result, ContinuationKind continuation = ContinuationKind.Continue,
            EffectiveClassification classification = EffectiveClassification.ContinuationPermitted, CommandIntent intent = CommandIntent.ActivateTarget,
            WaitIntent wait = WaitIntent.NotAWait, DiagnosticsCollection collection = DiagnosticsCollection.Observed, int softFailures = 0)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + n, n, intent, "command", "target", null, "session-1", "digest", wait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", null, ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
            var admission = new CommandAdmission(Command(n), meaning, classification, Time(n * 10), n);
            ObjectiveResult objective = result.HasValue
                ? new ObjectiveResult(result.Value, new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, collection, ImmutableArray<ResultPoll>.Empty, null, Time(n * 10 + 1), false, true, TimeSpan.FromSeconds(1), Time(n * 10 + 2)))
                : null;
            return new CommandFact(admission, result.HasValue ? CommandStage.Completed : CommandStage.Issued, null, objective, UncertaintyKind.None, null, continuation, softFailures, n);
        }

        internal static CommandFact UncertainFact(int n, DiagnosticsCollection? collection)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + n, n, CommandIntent.ActivateTarget, "command", "target", null, "session-1", "digest", WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(Command(n), meaning, EffectiveClassification.Blocking, Time(n * 10), n);
            CommandObservations observations = collection.HasValue
                ? new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, collection.Value, ImmutableArray<ResultPoll>.Empty, null, Time(n * 10 + 1), true, false, TimeSpan.FromSeconds(1), Time(n * 10 + 2))
                : null;
            return new CommandFact(admission, CommandStage.Uncertain, new EffectIssuance("attempt-" + n, EffectReason.First, null, n), null, UncertaintyKind.CompletionUnobserved, observations, ContinuationKind.Continue, 0, n);
        }

        internal static CommandFact Holding(int n, CommandStage stage, DiagnosticsCollection result, DiagnosticsCollection own)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + n, n, CommandIntent.ActivateTarget, "command", "target", null, "session-1", "digest", WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(Command(n), meaning, EffectiveClassification.Blocking, Time(n * 10), n);
            var held = new ObjectiveResult(ObjectiveResultKind.Failed, new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, result, ImmutableArray<ResultPoll>.Empty, null, Time(n * 10 + 1), true, true, TimeSpan.FromSeconds(1), Time(n * 10 + 2)));
            var observations = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, own, ImmutableArray<ResultPoll>.Empty, null, Time(n * 10 + 3), true, false, TimeSpan.FromSeconds(2), Time(n * 10 + 4));
            return new CommandFact(admission, stage, new EffectIssuance("attempt-" + n, EffectReason.First, null, n), held, UncertaintyKind.CompletionUnobserved, observations, ContinuationKind.Continue, 0, n);
        }

        internal static LifecycleFact Event(string identity, LifecycleFactKind kind, BoundaryKind boundary = BoundaryKind.None, BoundaryObservationKind observation = BoundaryObservationKind.None, CommandReference command = null)
        {
            return new LifecycleFact(identity, kind, boundary, observation, ObservedEffect.None, TerminalDeliveryStanding.None, null, null, command, Time(500), null, null, OwnClosureScope.None, null, null, null, 1);
        }

        internal static ProducerRef Producer(EvidenceSourceKind source, string id = "capture", long generation = 1) { return new ProducerRef(Execution, id, source, generation); }
        internal static ProducerSummary Retired(EvidenceSourceKind source) { return new ProducerSummary(Producer(source), ProducerStanding.Retired, GrantPurpose.Live); }
        internal static ItemSummary Item(string id, bool marked = false)
        {
            var reference = new EvidenceReference(Execution, id, 2, id + "-r2", 10, "sha-" + id);
            var occurrence = new SourceOccurrence("occ-" + id, new ObservedSession("session-1", 1), Time(20), false, new ContentBinding(10, "sha-" + id));
            return new ItemSummary(reference, Producer(EvidenceSourceKind.BrowserFrames), occurrence,
                new ItemUseSummary(reference, ItemUseSetStanding.Unknown, null, null, null), marked, false);
        }
        internal static ItemUse Still(CommandReference command, TriggerClass? cls) { return new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Required, command, null, cls); }
        internal static SampleSeriesReference Series(long count) { return new SampleSeriesReference(count, "series-sha", 3); }
        internal static Handoff Bound() { return new Handoff("terminal-1", 0, 4, 7); }
        internal static JobWindow Window(string id, params EvidenceGap[] missing)
        { return new JobWindow(id, Time(100), Time(200), false, ImmutableArray<JobFrame>.Empty, ImmutableArray.Create(missing)); }
        internal static JobSummary Job(string id, string trigger, JobDisposition disposition, EvidenceReference output, params JobWindow[] windows)
        { return new JobSummary(new JobRef(Execution, id, trigger, 3), Producer(EvidenceSourceKind.BrowserFrames), TriggerClass.BlockingFailure,
            disposition, PendingReason.None, output, null, ImmutableArray.Create(windows), null, null); }
        internal static JobSummary Verified(string id, string trigger, params JobWindow[] windows)
        { return Job(id, trigger, JobDisposition.Completed, new EvidenceReference(Execution, "out-" + id, 9, "output-generation", 100, "sha-output"), windows); }
        internal static TriggerSourceView Source(CommandFact command, TerminalSnapshot terminal = null, LifecycleSettings settings = null)
        { return new TriggerSourceView(Inventory, History, terminal, settings ?? Settings(), TriggerSourceKind.Command, command, null, null, null, true); }
        internal static TriggerSourceView Source(LifecycleFact lifecycle, TerminalSnapshot terminal = null)
        { return new TriggerSourceView(Inventory, History, terminal, Settings(), TriggerSourceKind.Lifecycle, null, lifecycle, null, null, true); }
        internal static TriggerSourceView Source(EvidenceGap gap)
        { return new TriggerSourceView(Inventory, History, null, Settings(), TriggerSourceKind.EvidenceGap, null, null, gap, null, true); }
        internal static TriggerSourceView Source(JobSummary job)
        { return new TriggerSourceView(Inventory, History, null, Settings(), TriggerSourceKind.VideoJob, null, null, null, job, true); }
        internal static ImmutableArray<EvidenceGap> Reports(EvidenceGap provider = null, EvidenceGap ingress = null, EvidenceGap cutoff = null, EvidenceGap storage = null)
        { return ImmutableArray.Create(provider, ingress, cutoff, storage); }
        internal static EvidenceGap Missing(string id, long from, long to)
        { return new EvidenceGap(id, Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), EvidenceRequirement.Required, GapKind.CaptureMissing, "Ingress", Time(from), Time(to), null); }
        internal static EvidenceGap Loss(string stage, string group, ObservationTime from, ObservationTime to, long generation = 1)
        { return new EvidenceGap(Digest(Execution, "capture", "BrowserFrames", generation.ToString(System.Globalization.CultureInfo.InvariantCulture), "frame-loss", stage, group),
            Obligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional), EvidenceRequirement.Optional, GapKind.Degraded, stage, from, to, "loss-envelope"); }
        internal static ObservationTime Received(DateTimeOffset utc)
        { return new ObservationTime("boot-1", false, 0, 0, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1)); }
        internal static SealedExecution Sealed(FrozenPolicyResolution policy, LifecycleSettings settings, long? commandCount = 0)
        {
            var activation = new ActivationSnapshot(Binding, "invocation-1", new ExternalReferences("run", "test", "attempt"), settings, policy,
                new DeadlineCoordinates(0, "boot-1", TimeSpan.FromMinutes(20)), Time(0), 1, "meaning", 3);
            var terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 2, 7, Time(700), new TerminalBasis(BasisKind.Command, "adm-1"));
            return new SealedExecution(History, new ExecutionSummary(activation, terminal, new CommandRecordingClosure(8, Time(800)), commandCount, 2, 1, null, true));
        }
    }
}
