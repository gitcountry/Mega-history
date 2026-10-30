// ◆ Closed job, handoff and sealed-manifest values for the codec cases: one fully populated and one sparse variant of
//   every nested value, so a lossless fold is checked field by field.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the populated variant carries the last member of every enum, a non-zero UTC offset, an unpaired
    //   surrogate and present optional values; the sparse variant carries null references, null text, empty text,
    //   default arrays and empty arrays, except where the fold rule needs a value (every job and its JobRef are
    //   present). Building twice yields equal values, so cases compare against a fresh build.
    internal static class SealSpecimen
    {
        private static ObservationTime Time(long tick) { return InventorySpecimen.Time(tick); }

        // [Constraint] a nontrivial bounded summary whose every field differs: distinct counts, a latest Open attempt
        //   with no finding, and a different last found-unclosed one whose FoundAt is present, so a codec that drops,
        //   reorders or shares a field cannot round-trip it.
        internal static AttemptSummary Attempts()
        {
            return new AttemptSummary(3, 2, 1,
                new AttemptFact(3, "attempt-3", 4242, new DateTimeOffset(2026, 10, 27, 22, 12, 35, 396, TimeSpan.Zero), Time(71), AttemptState.Open, null),
                new AttemptFact(2, "attempt-2", 1717, new DateTimeOffset(2026, 10, 27, 21, 1, 2, 3, TimeSpan.FromHours(2)), Time(72), AttemptState.FoundUnclosed, Time(73)));
        }

        private static readonly DateTimeOffset Moment = new DateTimeOffset(2026, 10, 25, 1, 2, 3, TimeSpan.FromMinutes(330)).AddTicks(17);

        internal static JobRef JobRef(string jobId = "job-1") { return new JobRef("exec-1", jobId, "trig-\uDBFF", 6); }

        internal static ImmutableArray<JobSummary> Jobs()
        {
            var full = new JobSummary(JobRef(), InventorySpecimen.Producer(3), TriggerClass.EvidenceDegradation, JobDisposition.Irrecoverable, PendingReason.Paused,
                InventorySpecimen.Item("out-1", 4, ImmutableArray<ItemUse>.Empty).Item, new JobFailure("encoder \uD800 stopped", 12, Time(40)), Windows(),
                new VideoSpecification(1280, 720, 5, 400000, 1L << 33, 90, 1L << 34, 3),
                new AttemptSummary(3, 1, 2, Attempt(AttemptState.FoundUnclosed), Attempt(AttemptState.Open)));
            var sparse = new JobSummary(new JobRef(null, "", null, 0), null, TriggerClass.ContinuedFailure, JobDisposition.Pending, PendingReason.None, null, new JobFailure(null, 0, null),
                default(ImmutableArray<JobWindow>), null, new AttemptSummary(0, 0, 0, null, null));
            return ImmutableArray.Create(full, sparse);
        }

        private static AttemptFact Attempt(AttemptState state) { return new AttemptFact(2, "attempt-" + state, 4321, Moment, Time(50), state, Time(51)); }

        private static ImmutableArray<JobWindow> Windows()
        {
            var frame = new JobFrame(InventorySpecimen.Item("item-7", 2, ImmutableArray<ItemUse>.Empty).Item, InventorySpecimen.Item("item-7", 2, ImmutableArray<ItemUse>.Empty).Occurrence);
            var full = new JobWindow("w-1", Time(60), Time(61), true, ImmutableArray.Create(frame, new JobFrame(null, null), null), ImmutableArray.Create(InventorySpecimen.Gap("gap-w")));
            var sparse = new JobWindow(null, null, null, false, default(ImmutableArray<JobFrame>), ImmutableArray<EvidenceGap>.Empty);
            return ImmutableArray.Create(full, sparse, null);
        }

        internal static Handoff Handoff()
        {
            ImmutableArray<EvidenceReference> pins = ImmutableArray.Create(InventorySpecimen.Item("item-7", 2, ImmutableArray<ItemUse>.Empty).Item, null);
            return new Handoff("terminal-\uDC01", 2, ImmutableArray.Create(
                new OwedWork(OwedWorkKind.Job, JobRef(), pins),
                new OwedWork(OwedWorkKind.Cleanup, null, default(ImmutableArray<EvidenceReference>)),
                new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty),
                null), 9, 77);
        }

        // [Constraint] the canonical manifest this writer seals: its commands are a Completed one keeping the rich
        //   result, an Uncertain one keeping its own observations and no result (none when factObservations is
        //   false), a sparse Admitted one and a null entry.
        internal static SourceManifest Manifest(string digest = "digest-1", long inventoryRevision = 11, long historyRevision = 21, bool reviewCopy = true, long lifecycleRevision = 31,
            string executionId = "exec-1", ObservedSession session = null, bool factObservations = true)
        {
            var completed = new CommandFact(RichAdmission(), CommandStage.Completed, RichIssuance(), RichResult(), UncertaintyKind.DeliveryUnconfirmed, null, ContinuationKind.Stop, 2, 45);
            var meaning = new ProtectedCommandMeaning("authored-2", 15, CommandIntent.EnterText, "type", "#field", "group-2", "session-2", "input-digest-2", WaitIntent.NotAWait,
                null, default(ImmutableArray<string>), null, TimeSpan.FromSeconds(31), "", BrowserReadSelection.None);
            var admission = new CommandAdmission(new CommandReference("exec-1", "adm-2", 8), meaning, EffectiveClassification.Blocking, Time(111), 46);
            var uncertain = new CommandFact(admission, CommandStage.Uncertain, new EffectIssuance("attempt-2", EffectReason.First, null, 47), null, UncertaintyKind.ProviderLost,
                factObservations ? FactObservations() : null, ContinuationKind.Continue, 3, 48);
            return Build(digest, inventoryRevision, historyRevision, reviewCopy, lifecycleRevision, executionId, session, ImmutableArray.Create(completed, uncertain, Sparse(), null));
        }

        // [Constraint] the manifest the Version 1 and Version 2 writers were given (OldSealFrame, Version2SealFrame),
        //   the value those frames decode to. Its first command is an Uncertain one with a result, a tuple its stage
        //   does not carry: kept only to compare those frames' decoding and digests, never valid Version 3 input.
        internal static SourceManifest PreVersion3Manifest(string digest = "digest-1", long inventoryRevision = 11, ObservedSession session = null)
        {
            var tuple = new CommandFact(RichAdmission(true), CommandStage.Uncertain, RichIssuance(), RichResult(), UncertaintyKind.ProviderLost, null, ContinuationKind.Stop, 2, 45);
            return Build(digest, inventoryRevision, 21, true, 31, "exec-1", session, ImmutableArray.Create(tuple, Sparse(), null));
        }

        private static SourceManifest Build(string digest, long inventoryRevision, long historyRevision, bool reviewCopy, long lifecycleRevision, string executionId, ObservedSession session,
            ImmutableArray<CommandFact> commands)
        {
            ItemSummary item = InventorySpecimen.Item("item-1", 1, ImmutableArray.Create(InventorySpecimen.Window(), InventorySpecimen.Still()));
            var entries = ImmutableArray.Create(
                new ManifestEntry(item.Item, item.Producer, item.Occurrence, item.Uses, SealedPayload.Unavailable, reviewCopy),
                new ManifestEntry(null, null, null, default(ImmutableArray<ItemUse>), SealedPayload.Present, false),
                null);
            var jobs = ImmutableArray.Create(
                new SealedJob(JobRef(), InventorySpecimen.Producer(2), TriggerClass.EvidenceDegradation, JobDisposition.Irrecoverable, item.Item, new JobFailure("cut", 3, Time(70)), Windows(), Attempts()),
                new SealedJob(null, null, TriggerClass.ContinuedFailure, JobDisposition.Pending, null, null, default(ImmutableArray<JobWindow>), null),
                null);
            var triggers = ImmutableArray.Create(
                new TriggerFact("trig-1", TriggerClass.EvidenceDegradation, new TriggerSource(TriggerSourceKind.VideoJob, "job-1"), new CommandReference("exec-1", "adm-1", 7), Time(80),
                    ContinuationKind.Stop, true, EvidenceRequirement.Optional, ImmutableArray.Create(JobRef(), null), "footage-1", "coverage-1"),
                new TriggerFact(null, TriggerClass.ContinuedFailure, null, null, null, null, false, null, default(ImmutableArray<JobRef>), null, ""),
                null);
            return new SourceManifest(executionId, digest, inventoryRevision, entries, jobs, triggers, Policy(), new SampleSeriesReference(1L << 40, "series-sha", 12),
                Completeness.Unknown, ImmutableArray.Create(InventorySpecimen.Gap("gap-s"), null), Execution(historyRevision, lifecycleRevision, session, commands));
        }

        internal static SourceManifest SparseManifest()
        {
            return new SourceManifest(null, null, 0, default(ImmutableArray<ManifestEntry>), ImmutableArray<SealedJob>.Empty, default(ImmutableArray<TriggerFact>),
                new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null, InvalidSettingsReason.None), null, Completeness.Complete,
                default(ImmutableArray<EvidenceGap>), new SealedExecution(0, null, null, default(ImmutableArray<CommandFact>), ImmutableArray<LifecycleFact>.Empty));
        }

        private static FrozenPolicyResolution Policy()
        {
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation),
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                null);
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(200), 1280, 720, 75, 1L << 31, TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(5), 1500, 4, 6000, 1L << 35, 1L << 30, TimeSpan.FromSeconds(1), 64);
            var terms = new PolicyTerms("schema-\uD801", obligations, capture, new VideoSpecification(640, 480, 2, 1000, 5, 6, 7, 8), new AdmissionTerms(60, 85, "", TimeSpan.FromSeconds(9)));
            return new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, "policy-digest", terms, InvalidSettingsReason.OldFormat);
        }

        // [Constraint] the first lifecycle fact names `session` (the loss session it concerns); the second none.
        private static SealedExecution Execution(long historyRevision, long lifecycleRevision, ObservedSession session, ImmutableArray<CommandFact> commands)
        {
            var terminal = new TerminalSnapshot("terminal-\uDC01", TerminalOutcome.Interrupted, 41, 42, Time(90), new TerminalBasis(BasisKind.Lifecycle, "fact-1"));
            var events = ImmutableArray.Create(
                new LifecycleFact("fact-1", LifecycleFactKind.Participant, BoundaryKind.Encoder, BoundaryObservationKind.LiveAuthorityEnded, ObservedEffect.Unknown,
                    TerminalDeliveryStanding.Undeliverable, "participant-1", new ParticipantIdentity(5555, Moment, "encoder"), new CommandReference("exec-1", "adm-1", 7),
                    Time(100), Time(101), Time(102), OwnClosureScope.Execution, new ObservedSession("session-1", 3), session, new LiveAuthorityEnd(4, 5), lifecycleRevision),
                new LifecycleFact(null, LifecycleFactKind.NormalEnd, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None,
                    null, null, null, null, null, null, OwnClosureScope.None, null, null, null, 0),
                null);
            return new SealedExecution(historyRevision, new ExternalReferences("run-1", null, ""), terminal, commands, events);
        }

        private static CommandAdmission RichAdmission(bool historical = false)
        {
            var meaning = new ProtectedCommandMeaning("authored-1", 14, CommandIntent.WaitCondition, "waitFor", "#target", "group-1", "session-1", "input-digest", WaitIntent.Verification,
                "page-1", ImmutableArray.Create("field-1", null, ""), "row-key", TimeSpan.FromSeconds(30), "settings", historical ? null : new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty));
            return new CommandAdmission(new CommandReference("exec-1", "adm-1", 7), meaning, EffectiveClassification.Neutral, Time(110), 43);
        }

        private static EffectIssuance RichIssuance() { return new EffectIssuance("attempt-1", EffectReason.ProvenIdempotent, "justified", 44); }

        // [Constraint] a result whose observations fill their arrays with a null element beside real ones.
        private static ObjectiveResult RichResult()
        {
            var cells = ImmutableArray.Create(new ComparisonCell(2, "col-1", "expected", Disposition.Unavailable, "observed", "equals", true), null);
            var details = ImmutableArray.Create(
                new CommandDetail("detail-1", "parent-1", "stage-1", Disposition.Unavailable, Time(120), cells),
                new CommandDetail(null, null, null, Disposition.Observed, null, default(ImmutableArray<ComparisonCell>)),
                null);
            var diagnostics = ImmutableArray.Create(new ResultDiagnostic("console", "message \uDBFF", 99, Time(130)), null);
            var polls = ImmutableArray.Create(new ResultPoll(1, true, Time(140)), null);
            return new ObjectiveResult(ObjectiveResultKind.Unobservable, new CommandObservations("provider-1", details, diagnostics, DiagnosticsCollection.NotCollected, polls,
                new ObservedSession("session-1", 3), Time(150), true, true, TimeSpan.FromTicks(123456789), Time(151)));
        }

        private static CommandFact Sparse() { return new CommandFact(null, CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, 0); }

        // [Constraint] values distinct from the rich result's: a missing diagnostics array beside observed-empty
        //   details, a null poll element, an absent Elapsed, null text and an unpaired surrogate.
        private static CommandObservations FactObservations()
        {
            return new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, default(ImmutableArray<ResultDiagnostic>), DiagnosticsCollection.Interrupted,
                ImmutableArray.Create<ResultPoll>(null, new ResultPoll(2, false, Time(160))), new ObservedSession("\uD802", 5), null, false, true, null, Time(161));
        }
    }
}
