// ◆ Closed history, policy and inventory values for the obligation rule cases, with the derived identities computed
//   from the declared conventions.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] identities follow the ObligationRules conventions (ValueDigest.Of over the listed strings); commands
    //   are numbered by sequence, with AdmissionId "adm-<n>".
    internal static class ObligationValues
    {
        internal const string Execution = "exec-1";

        internal static ObservationTime Time(long tick)
        {
            var at = new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, at, at, TimeShape.Interval, TimeSpan.FromTicks(1));
        }

        internal static string Digest(params string[] values) { return ValueDigest.Of(ImmutableArray.Create(values)); }
        internal static string TriggerId(string kind, string sourceId) { return Digest(Execution, "trigger", kind, sourceId); }
        internal static string FootageId(string triggerId) { return Digest(triggerId, "footage"); }

        internal static CommandReference Command(int n) { return new CommandReference(Execution, "adm-" + n, n); }

        internal static EvidenceObligation Obligation(EvidenceSourceKind source, EvidenceRequirement requirement, TriggerClass? cls = null) { return new EvidenceObligation(source, requirement, cls); }

        internal static FrozenPolicyResolution Resolved(params EvidenceObligation[] obligations)
        {
            var terms = new PolicyTerms("1", ImmutableArray.Create(obligations), null, null, null);
            return new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest", terms, InvalidSettingsReason.None);
        }

        internal static FrozenPolicyResolution Unresolved(FrozenPolicyKind kind) { return new FrozenPolicyResolution(kind, null, null, InvalidSettingsReason.None); }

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

        // [Constraint] an Uncertain command with no result: its own retained observations carry `collection`, or it
        //   retained none when `collection` is null.
        internal static CommandFact UncertainFact(int n, DiagnosticsCollection? collection)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + n, n, CommandIntent.ActivateTarget, "command", "target", null, "session-1", "digest", WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(Command(n), meaning, EffectiveClassification.Blocking, Time(n * 10), n);
            CommandObservations observations = collection.HasValue
                ? new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, collection.Value, ImmutableArray<ResultPoll>.Empty, null, Time(n * 10 + 1), true, false, TimeSpan.FromSeconds(1), Time(n * 10 + 2))
                : null;
            return new CommandFact(admission, CommandStage.Uncertain, new EffectIssuance("attempt-" + n, EffectReason.First, null, n), null, UncertaintyKind.CompletionUnobserved, observations, ContinuationKind.Continue, 0, n);
        }

        // [Constraint] a command value at `stage` holding both a result (its observations carrying `result`) and its
        //   own observations (carrying `own`): a shape no canonical record writes, for the stage-selection case.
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

        internal static ObligationHistoryView History(ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events, TerminalSnapshot terminal = null, LifecycleSettings settings = null)
        {
            return new ObligationHistoryView(Execution, terminal, commands, events, settings ?? Settings());
        }

        // [Constraint] frozen lifecycle settings with the given soft-failure maximum (4 is the product default, stated
        //   here as data, never assumed by the rules).
        internal static LifecycleSettings Settings(int softFailureMaximum = 4) { return new LifecycleSettings(TimeSpan.FromMinutes(20), false, softFailureMaximum, false); }

        internal static ObligationHistoryView History(params CommandFact[] commands) { return History(ImmutableArray.Create(commands), ImmutableArray<LifecycleFact>.Empty); }

        internal static ProducerRef Producer(EvidenceSourceKind source, string id = "capture") { return new ProducerRef(Execution, id, source, 1); }

        internal static ProducerSummary Retired(EvidenceSourceKind source) { return new ProducerSummary(Producer(source), ProducerStanding.Retired, Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose.Live); }

        internal static ItemSummary Item(string itemId, bool marked, params ItemUse[] uses)
        {
            var occurrence = new SourceOccurrence("occ-" + itemId, new ObservedSession("session-1", 1), Time(20), false, new ContentBinding(10, "sha-" + itemId));
            return new ItemSummary(new EvidenceReference(Execution, itemId, 2, itemId + "-r2", 10, "sha-" + itemId), Producer(EvidenceSourceKind.BrowserFrames), occurrence, ImmutableArray.Create(uses), marked, false);
        }

        internal static ItemUse Still(CommandReference command, TriggerClass? cls) { return new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Required, command, null, cls); }
        internal static ItemUse Input(EvidenceRequirement requirement) { return new ItemUse(ItemRole.VideoInput, requirement, Command(1), "w-1", TriggerClass.BlockingFailure); }

        internal static SampleSeriesReference Series(long count) { return new SampleSeriesReference(count, "series-sha", 3); }

        internal static Handoff Bound() { return new Handoff("terminal-1", 0, ImmutableArray<OwedWork>.Empty, 4, 7); }

        // [Constraint] the view's producers are all retired, so only the case's own change makes it unready.
        internal static ObligationView View(ImmutableArray<ItemSummary> items = default(ImmutableArray<ItemSummary>), ImmutableArray<EvidenceGap> gaps = default(ImmutableArray<EvidenceGap>),
            ImmutableArray<JobSummary> jobs = default(ImmutableArray<JobSummary>), Handoff handoff = null, SampleSeriesReference series = null, ImmutableArray<ProducerSummary> producers = default(ImmutableArray<ProducerSummary>))
        {
            return new ObligationView(Execution, 5,
                producers.IsDefault ? ImmutableArray.Create(Retired(EvidenceSourceKind.BrowserFrames), Retired(EvidenceSourceKind.ResourceSeries)) : producers,
                items.IsDefault ? ImmutableArray<ItemSummary>.Empty : items, gaps.IsDefault ? ImmutableArray<EvidenceGap>.Empty : gaps,
                jobs.IsDefault ? ImmutableArray<JobSummary>.Empty : jobs, handoff, series);
        }

        internal static JobSummary Job(string jobId, string triggerId, JobDisposition disposition, EvidenceReference output, params EvidenceReference[] frames)
        {
            JobFrame[] jobFrames = new JobFrame[frames.Length];
            for (int i = 0; i < frames.Length; i++) jobFrames[i] = new JobFrame(frames[i], null);
            var window = new JobWindow("w-1", Time(1), Time(2), false, ImmutableArray.Create(jobFrames), ImmutableArray<EvidenceGap>.Empty);
            return new JobSummary(new JobRef(Execution, jobId, triggerId, 3), Producer(EvidenceSourceKind.FailureVideo, "encoder"), TriggerClass.BlockingFailure, disposition, PendingReason.None, output, null,
                ImmutableArray.Create(window), null, null);
        }

        internal static SealedExecution Sealed(ObligationHistoryView history)
        {
            return new SealedExecution(9, new ExternalReferences("run-1", "test-1", "attempt-1"), history.Terminal, history.Commands, history.Events);
        }
    }
}
