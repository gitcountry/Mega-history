// ◆ Unit cases for RetentionRules over closed values: which pinned inputs a verified job may retire, which stay kept
//   and why, and when a deletion is established.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    // [Constraint] Expectations come from the IRetentionRules and IVideoJobs.RetireInputs Constraints (REQ-028: source
    //   JPEGs remain until verified success permits removal; an admitted still remains) and ManifestEntry.ReviewCopy.
    //   No store, gate or clock.
    public sealed class RetentionRulesUnitTest
    {
        private const string ExecutionId = "exec-1";
        private readonly IRetentionRules rules = new RetentionRules();

        private static ObservationTime Time(long tick)
        {
            var utc = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static ProducerRef Producer(long generation = 1) { return new ProducerRef(ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, generation); }

        private static EvidenceReference Reference(int ordinal)
        {
            string id = "item-" + ordinal.ToString(CultureInfo.InvariantCulture);
            return new EvidenceReference(ExecutionId, id, ordinal, id + "-r" + ordinal.ToString(CultureInfo.InvariantCulture), 100, "aa" + ordinal.ToString(CultureInfo.InvariantCulture));
        }

        private static ItemUse Use(ItemRole role, EvidenceRequirement requirement = EvidenceRequirement.Required)
        {
            return new ItemUse(role, requirement, null, role == ItemRole.VideoInput ? "w-1" : "", TriggerClass.BlockingFailure);
        }

        private static ItemSummary Item(int ordinal, bool marked = false, bool deleted = false, ProducerRef producer = null, params ItemUse[] uses)
        {
            EvidenceReference item = Reference(ordinal);
            ItemUse[] actual = uses.Length == 0 ? new[] { Use(ItemRole.VideoInput) } : uses;
            var summary = new ItemUseSummary(item, ItemUseSetStanding.Present, actual.Length,
                actual.Any(u => u != null && u.Role == ItemRole.AdmittedStill), actual.All(u => u != null && u.Role == ItemRole.VideoInput));
            return new ItemSummary(item, producer ?? Producer(), null, summary, marked, deleted);
        }

        private static ItemSummary WithSummary(ItemSummary item, ItemUseSummary summary)
        {
            return new ItemSummary(item.Item, item.Producer, item.Occurrence, summary, item.RetirementMarked, item.DeletionEstablished);
        }

        private static readonly EvidenceReference Output = new EvidenceReference(ExecutionId, "item-90", 20, "item-90-r20", 4096, "cc33");

        private static JobSummary Job(string jobId, JobDisposition disposition, EvidenceReference output, params ItemSummary[] pins)
        {
            ImmutableArray<JobFrame> frames = ImmutableArray.CreateRange(pins.Select(p => new JobFrame(p.Item, p.Occurrence)));
            var window = new JobWindow("w-1", Time(0), Time(1000), false, frames, ImmutableArray<EvidenceGap>.Empty);
            return new JobSummary(new JobRef(ExecutionId, jobId, "trigger-1", 5), Producer(), TriggerClass.BlockingFailure, disposition, PendingReason.None, output,
                disposition == JobDisposition.Irrecoverable ? new JobFailure("failed", 0, Time(900)) : null, ImmutableArray.Create(window), null, null);
        }

        private static JobRef Ref(string jobId = "job-1") { return new JobRef(ExecutionId, jobId, "trigger-1", 5); }

        private static RetentionView View(ImmutableArray<ItemSummary> items, ImmutableArray<JobSummary> jobs, ImmutableArray<InputPinFacts> pinFacts, ProducerStanding standing = ProducerStanding.Retired, long revision = 30)
        {
            var producer = new ProducerSummary(Producer(), standing, standing == ProducerStanding.Retired ? GrantPurpose.Live : (GrantPurpose?)null);
            return new RetentionView(ExecutionId, revision, items, jobs, ImmutableArray.Create(producer), pinFacts);
        }

        private static ImmutableArray<InputPinFacts> PinFacts(bool? anyNonterminalPin, params ItemSummary[] inputs)
        { return ImmutableArray.CreateRange(inputs.Select(item => new InputPinFacts(item.Item, anyNonterminalPin))); }

        private static ImmutableArray<EvidenceReference> Inputs(params ItemSummary[] items) { return ImmutableArray.CreateRange(items.Select(i => i.Item)); }

        private static void AssertRefused(RetentionDecision decision, EvidenceRefusal why)
        {
            Assert.Null(decision.Proposal);
            Assert.Empty(decision.Kept);
            Assert.Equal(why, decision.Refusal);
        }

        private static KeptInput Only(RetentionDecision decision)
        {
            Assert.Empty(decision.Proposal.Marked);
            Assert.Empty(decision.Proposal.Established);
            return decision.Kept.Single();
        }

        private RetentionDecision DecideForParentExecution(string execution, string parentExecution)
        {
            var reference = new EvidenceReference(execution, "item-1", 1, "item-1-r1", 100, "aa1");
            var parent = new EvidenceReference(parentExecution, reference.ItemId, reference.InventoryRevision,
                reference.Generation, reference.Length, reference.Sha256);
            var producer = new ProducerRef(execution, "capture", EvidenceSourceKind.BrowserFrames, 1);
            var item = new ItemSummary(reference, producer, null,
                new ItemUseSummary(parent, ItemUseSetStanding.Present, 1, false, true), false, false);
            var output = new EvidenceReference(execution, "output", 2, "output-r2", 4096, "cc33");
            var window = new JobWindow("w-1", Time(0), Time(1000), false,
                ImmutableArray.Create(new JobFrame(reference, null)), ImmutableArray<EvidenceGap>.Empty);
            var job = new JobSummary(new JobRef(execution, "job-1", "trigger-1", 3), producer,
                TriggerClass.BlockingFailure, JobDisposition.Completed, PendingReason.None, output, null,
                ImmutableArray.Create(window), null, null);
            var view = new RetentionView(execution, 4, ImmutableArray.Create(item), ImmutableArray.Create(job),
                ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Retired, GrantPurpose.Live)), PinFacts(false, item));
            return rules.Decide(view, job.Job, output, ImmutableArray.Create(reference));
        }

        // [Constraint] pure boundary values: the store does not admit non-ASCII execution directory identities.
        [Fact]
        public void Decide_DistinguishesNonAsciiParentExecutions_AndAnAsciiAliasStillRetiresTheExactInput()
        {
            RetentionDecision distinct = DecideForParentExecution("exec-\u00C4", "exec-\u00E4");
            Assert.Equal(KeepReason.NotEncodingOwned, Only(distinct).Reason);
            RetentionDecision alias = DecideForParentExecution("Exec-A", "exec-a");
            Assert.Equal(EvidenceRefusal.None, alias.Refusal);
            EvidenceReference marked = Assert.Single(alias.Proposal.Marked);
            Assert.Equal("Exec-A", marked.ExecutionId);
            Assert.Equal("item-1", marked.ItemId);
            Assert.Equal(1, marked.InventoryRevision);
            Assert.Equal("item-1-r1", marked.Generation);
            Assert.Equal(100, marked.Length);
            Assert.Equal("aa1", marked.Sha256);
            Assert.Empty(alias.Proposal.Established);
            Assert.Empty(alias.Kept);
        }

        [Fact]
        public void Decide_RequiresTheCompleteUseSummaryOfTheExactParent_AndTheExactParentStillProgresses()
        {
            ItemSummary frame = Item(1);
            EvidenceReference r = frame.Item;
            EvidenceReference[] different = {
                new EvidenceReference("other-exec", r.ItemId, r.InventoryRevision, r.Generation, r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, "other-item", r.InventoryRevision, r.Generation, r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision + 1, r.Generation, r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision, "other-generation", r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision, r.Generation, r.Length + 1, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision, r.Generation, r.Length, "other-digest") };
            foreach (EvidenceReference parent in different)
            {
                ItemSummary crossed = WithSummary(frame, new ItemUseSummary(parent, ItemUseSetStanding.Present, 1, false, true));
                RetentionView view = View(ImmutableArray.Create(crossed), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, crossed)), PinFacts(false, crossed));
                Assert.Equal(KeepReason.NotEncodingOwned, Only(rules.Decide(view, Ref(), Output, Inputs(crossed))).Reason);
            }
            RetentionView healthy = View(ImmutableArray.Create(frame), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, frame)), PinFacts(false, frame));
            Assert.Equal(frame.Item, Assert.Single(rules.Decide(healthy, Ref(), Output, Inputs(frame)).Proposal.Marked));
        }

        [Fact]
        public void Decide_KeepsMissingUnknownEmptyOrUnclassifiedUses_AndAcceptsAKnownUncappedVideoOnlyCount()
        {
            ItemSummary frame = Item(1);
            ItemUseSummary[] unestablished = { null,
                new ItemUseSummary(frame.Item, ItemUseSetStanding.Missing, null, null, null),
                new ItemUseSummary(frame.Item, ItemUseSetStanding.Unknown, null, null, null),
                new ItemUseSummary(frame.Item, ItemUseSetStanding.Present, 0, false, false),
                new ItemUseSummary(frame.Item, ItemUseSetStanding.Present, null, false, true),
                new ItemUseSummary(frame.Item, ItemUseSetStanding.Present, 1, null, true),
                new ItemUseSummary(frame.Item, ItemUseSetStanding.Present, 1, false, null) };
            foreach (ItemUseSummary summary in unestablished)
            {
                ItemSummary item = WithSummary(frame, summary);
                RetentionView view = View(ImmutableArray.Create(item), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, item)), PinFacts(false, item));
                Assert.Equal(KeepReason.NotEncodingOwned, Only(rules.Decide(view, Ref(), Output, Inputs(item))).Reason);
            }
            ItemSummary many = WithSummary(frame, new ItemUseSummary(frame.Item, ItemUseSetStanding.Present, (long)int.MaxValue + 1, false, true));
            RetentionView healthy = View(ImmutableArray.Create(many), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, many)), PinFacts(false, many));
            Assert.Equal(many.Item, Assert.Single(rules.Decide(healthy, Ref(), Output, Inputs(many)).Proposal.Marked));
        }

        [Fact]
        public void Decide_MarksARequiredInputOfTheVerifiedJob_WhenItsProducerIsRetired()
        {
            ItemSummary frame = Item(1);
            ItemSummary second = Item(2, true);
            RetentionView view = View(ImmutableArray.Create(frame, second), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, frame, second)), PinFacts(false, frame, second));

            RetentionDecision decision = rules.Decide(view, Ref(), Output, Inputs(frame, second));

            Assert.Equal(EvidenceRefusal.None, decision.Refusal);
            Assert.Equal(new[] { "item-1", "item-2" }, decision.Proposal.Marked.Select(r => r.ItemId));
            Assert.Same(frame.Item, decision.Proposal.Marked[0]);
            Assert.Empty(decision.Proposal.Established);
            Assert.Empty(decision.Kept);
        }

        [Fact]
        public void Decide_KeepsInput_WhenAnotherAcceptedJobStillNeedsIt()
        {
            ItemSummary shared = Item(1);
            foreach (JobDisposition open in new[] { JobDisposition.Pending, JobDisposition.Processing })
            {
                RetentionView view = View(ImmutableArray.Create(shared), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, shared), Job("job-2", open, null, shared)), PinFacts(true, shared));

                KeptInput kept = Only(rules.Decide(view, Ref(), Output, Inputs(shared)));

                Assert.Same(shared.Item, kept.Input);
                Assert.Equal(KeepReason.PinnedByNonTerminalJob, kept.Reason);
            }
            RetentionView ended = View(ImmutableArray.Create(shared), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, shared), Job("job-2", JobDisposition.Irrecoverable, null, shared)), PinFacts(false, shared));
            Assert.Same(shared.Item, rules.Decide(ended, Ref(), Output, Inputs(shared)).Proposal.Marked.Single());
        }

        [Fact]
        public void Decide_UsesQualifiedPinsFromJobsOmittedFromTheRequestedSubset_AndCompleteFalseStillRetires()
        {
            ItemSummary shared = Item(1);
            ItemSummary adjacent = Item(2);
            JobSummary completed = Job("job-1", JobDisposition.Completed, Output, shared, adjacent);
            var facts = ImmutableArray.Create(new InputPinFacts(shared.Item, true), new InputPinFacts(adjacent.Item, false));
            RetentionView view = View(ImmutableArray.Create(shared, adjacent), ImmutableArray.Create(completed), facts);

            RetentionDecision decision = rules.Decide(view, Ref(), Output, Inputs(shared, adjacent));

            Assert.Equal(EvidenceRefusal.None, decision.Refusal);
            Assert.Same(completed, Assert.Single(view.Jobs));
            KeptInput kept = Assert.Single(decision.Kept);
            Assert.Same(shared.Item, kept.Input);
            Assert.Equal(KeepReason.PinnedByNonTerminalJob, kept.Reason);
            Assert.Same(adjacent.Item, Assert.Single(decision.Proposal.Marked));
            Assert.Empty(decision.Proposal.Established);
        }

        [Fact]
        public void Decide_RequiresUnambiguousExactParentPinFactsBeforeRetiringAnOtherwiseEligibleInput()
        {
            ItemSummary frame = Item(1);
            var items = ImmutableArray.Create(frame);
            var jobs = ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, frame));
            InputPinFacts noPin = new InputPinFacts(frame.Item, false);
            ImmutableArray<InputPinFacts>[] unestablished = {
                default(ImmutableArray<InputPinFacts>), ImmutableArray<InputPinFacts>.Empty,
                ImmutableArray.Create((InputPinFacts)null), ImmutableArray.Create(new InputPinFacts(null, false)),
                PinFacts(null, frame), ImmutableArray.Create(noPin, noPin),
                ImmutableArray.Create(noPin, new InputPinFacts(frame.Item, true)),
                ImmutableArray.Create(new InputPinFacts(frame.Item, true), noPin) };
            foreach (ImmutableArray<InputPinFacts> facts in unestablished)
                AssertRefused(rules.Decide(View(items, jobs, facts), Ref(), Output, Inputs(frame)), EvidenceRefusal.Invalid);
            EvidenceReference r = frame.Item;
            EvidenceReference[] foreign = {
                new EvidenceReference("foreign-execution", r.ItemId, r.InventoryRevision, r.Generation, r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, "foreign-item", r.InventoryRevision, r.Generation, r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision + 1, r.Generation, r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision, "foreign-generation", r.Length, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision, r.Generation, r.Length + 1, r.Sha256),
                new EvidenceReference(r.ExecutionId, r.ItemId, r.InventoryRevision, r.Generation, r.Length, "foreign-digest") };
            foreach (EvidenceReference parent in foreign)
                AssertRefused(rules.Decide(View(items, jobs, ImmutableArray.Create(new InputPinFacts(parent, false))), Ref(), Output, Inputs(frame)), EvidenceRefusal.Invalid);
            var conflictingParent = new InputPinFacts(foreign[3], false);
            AssertRefused(rules.Decide(View(items, jobs, ImmutableArray.Create(noPin, conflictingParent)), Ref(), Output, Inputs(frame)), EvidenceRefusal.Invalid);
            var alias = new EvidenceReference("EXEC-1", r.ItemId, r.InventoryRevision, r.Generation, r.Length, r.Sha256);
            RetentionDecision healthy = rules.Decide(View(items, jobs, ImmutableArray.Create(new InputPinFacts(alias, false))), Ref(), Output, Inputs(frame));
            Assert.Equal(EvidenceRefusal.None, healthy.Refusal);
            Assert.Same(frame.Item, Assert.Single(healthy.Proposal.Marked));
            Assert.Empty(healthy.Kept);
            Assert.Empty(healthy.Proposal.Established);
        }

        [Fact]
        public void Decide_PreservesEarlierKeepAndEstablishedPrecedence_WithoutEstablishedPinFacts()
        {
            ItemSummary still = Item(1, false, false, null, Use(ItemRole.AdmittedStill));
            ItemSummary diagnostic = Item(2, false, false, null, Use(ItemRole.Diagnostic));
            ItemSummary notContained = Item(3);
            ItemSummary gone = Item(4, true, true);
            var items = ImmutableArray.Create(still, diagnostic, notContained, gone);
            var jobs = ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, still, diagnostic, gone));
            ImmutableArray<InputPinFacts>[] laterFacts = { default(ImmutableArray<InputPinFacts>),
                ImmutableArray.Create(new InputPinFacts(still.Item, null)),
                ImmutableArray.Create(new InputPinFacts(still.Item, false), new InputPinFacts(still.Item, true)) };
            foreach (ImmutableArray<InputPinFacts> facts in laterFacts)
            {
                RetentionDecision decision = rules.Decide(View(items, jobs, facts, ProducerStanding.Registered), Ref(), Output, Inputs(still, diagnostic, notContained, gone));
                Assert.Equal(EvidenceRefusal.None, decision.Refusal);
                Assert.Equal(new[] { KeepReason.AdmittedStill, KeepReason.NotEncodingOwned, KeepReason.NoMatchingVerifiedOutput }, decision.Kept.Select(input => input.Reason));
                Assert.Equal(new[] { still.Item, diagnostic.Item, notContained.Item }, decision.Kept.Select(input => input.Input));
                Assert.Empty(decision.Proposal.Marked);
                Assert.Same(gone.Item, Assert.Single(decision.Proposal.Established));
            }
        }

        [Fact]
        public void Decide_KeepsEveryInputWithAUseOtherThanVideoInput()
        {
            ItemSummary still = Item(1, false, false, null, Use(ItemRole.VideoInput), Use(ItemRole.AdmittedStill));
            ItemSummary diagnostic = Item(2, false, false, null, Use(ItemRole.VideoInput), Use(ItemRole.Diagnostic));
            ItemSummary lifecycle = Item(3, false, false, null, Use(ItemRole.Lifecycle), Use(ItemRole.VideoInput));
            ItemSummary output = Item(4, false, false, null, Use(ItemRole.VideoOutput));
            ItemSummary[] all = { still, diagnostic, lifecycle, output };
            RetentionView view = View(ImmutableArray.Create(all), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, all)), PinFacts(false, all));

            RetentionDecision decision = rules.Decide(view, Ref(), Output, Inputs(all));

            Assert.Empty(decision.Proposal.Marked);
            Assert.Equal(new[] { KeepReason.AdmittedStill, KeepReason.NotEncodingOwned, KeepReason.NotEncodingOwned, KeepReason.NotEncodingOwned }, decision.Kept.Select(k => k.Reason));
        }

        [Fact]
        public void Decide_KeepsAnInputOfARegisteredProducer_OrOneTheVerifiedJobDoesNotContain()
        {
            ItemSummary frame = Item(1);
            ItemSummary elsewhere = Item(2);
            ImmutableArray<JobSummary> jobs = ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, frame), Job("job-2", JobDisposition.Completed, Reference(91), elsewhere));

            KeptInput registered = Only(rules.Decide(View(ImmutableArray.Create(frame, elsewhere), jobs, PinFacts(false, frame, elsewhere), ProducerStanding.Registered), Ref(), Output, Inputs(frame)));
            KeptInput notContained = Only(rules.Decide(View(ImmutableArray.Create(frame, elsewhere), jobs, PinFacts(false, frame, elsewhere)), Ref(), Output, Inputs(elsewhere)));
            ItemSummary otherProducer = Item(3, false, false, Producer(2));
            KeptInput unrecordedProducer = Only(rules.Decide(View(ImmutableArray.Create(otherProducer), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, otherProducer)), PinFacts(false, otherProducer)), Ref(), Output, Inputs(otherProducer)));

            Assert.Equal(KeepReason.ProducerNotRetired, registered.Reason);
            Assert.Equal(KeepReason.NoMatchingVerifiedOutput, notContained.Reason);
            Assert.Equal(KeepReason.ProducerNotRetired, unrecordedProducer.Reason);
        }

        [Fact]
        public void Decide_RefusesOutputMismatch_UnlessTheJobIsCompletedWithExactlyThatOutput()
        {
            ItemSummary frame = Item(1);
            ImmutableArray<ItemSummary> items = ImmutableArray.Create(frame);
            var otherDigest = new EvidenceReference(ExecutionId, "item-90", 20, "item-90-r20", 4096, "dd44");

            AssertRefused(rules.Decide(View(items, ImmutableArray.Create(Job("job-1", JobDisposition.Irrecoverable, null, frame)), default(ImmutableArray<InputPinFacts>)), Ref(), Output, Inputs(frame)), EvidenceRefusal.OutputMismatch);
            AssertRefused(rules.Decide(View(items, ImmutableArray.Create(Job("job-1", JobDisposition.Processing, null, frame)), default(ImmutableArray<InputPinFacts>)), Ref(), Output, Inputs(frame)), EvidenceRefusal.OutputMismatch);
            AssertRefused(rules.Decide(View(items, ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, frame)), default(ImmutableArray<InputPinFacts>)), Ref(), otherDigest, Inputs(frame)), EvidenceRefusal.OutputMismatch);
            Assert.Equal(EvidenceRefusal.None, rules.Decide(View(items, ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, frame)), PinFacts(false, frame)), Ref(), Output, Inputs(frame)).Refusal);
        }

        [Fact]
        public void Decide_AnswersAnEstablishedDeletionAsEstablished_WithoutMarkingAgain()
        {
            ItemSummary gone = Item(1, true, true);
            RetentionView view = View(ImmutableArray.Create(gone), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, gone)), default(ImmutableArray<InputPinFacts>), ProducerStanding.Registered);

            RetentionDecision decision = rules.Decide(view, Ref(), Output, Inputs(gone));

            Assert.Same(gone.Item, decision.Proposal.Established.Single());
            Assert.Empty(decision.Proposal.Marked);
            Assert.Empty(decision.Kept);
        }

        [Fact]
        public void Decide_RefusesAnUnknownJobOrInput_ARespelledReference_OrARepeatedInput()
        {
            ItemSummary frame = Item(1);
            RetentionView view = View(ImmutableArray.Create(frame), ImmutableArray.Create(Job("job-1", JobDisposition.Completed, Output, frame)), PinFacts(false, frame));
            var changed = new EvidenceReference(ExecutionId, "item-1", 1, "item-1-r1", 101, "aa1");

            AssertRefused(rules.Decide(view, Ref("job-9"), Output, Inputs(frame)), EvidenceRefusal.Invalid);
            AssertRefused(rules.Decide(view, new JobRef(ExecutionId, "job-1", "trigger-2", 5), Output, Inputs(frame)), EvidenceRefusal.Conflict);
            AssertRefused(rules.Decide(view, Ref(), Output, ImmutableArray.Create(Reference(7))), EvidenceRefusal.Invalid);
            AssertRefused(rules.Decide(view, Ref(), Output, ImmutableArray.Create(changed)), EvidenceRefusal.Conflict);
            AssertRefused(rules.Decide(view, Ref(), Output, Inputs(frame, frame)), EvidenceRefusal.Invalid);
            AssertRefused(rules.Decide(view, Ref(), Output, ImmutableArray<EvidenceReference>.Empty), EvidenceRefusal.Invalid);
            AssertRefused(rules.Decide(view, Ref(), Output, default(ImmutableArray<EvidenceReference>)), EvidenceRefusal.Invalid);
        }

        [Fact]
        public void ConfirmDeletion_EstablishesOnlyAnObservedAbsenceOfAMarkedInput()
        {
            ItemSummary marked = Item(1, true);
            ItemSummary unmarked = Item(2);
            RetentionView view = View(ImmutableArray.Create(marked, unmarked), ImmutableArray<JobSummary>.Empty, default(ImmutableArray<InputPinFacts>));

            RetentionDecision absent = rules.ConfirmDeletion(view, new RemovalObservation(marked.Item, RemovalStatus.Absent, 30));
            RetentionDecision present = rules.ConfirmDeletion(view, new RemovalObservation(marked.Item, RemovalStatus.StillPresent, 30));
            RetentionDecision unknown = rules.ConfirmDeletion(view, new RemovalObservation(marked.Item, RemovalStatus.Unknown, 30));
            RetentionDecision notMarked = rules.ConfirmDeletion(view, new RemovalObservation(unmarked.Item, RemovalStatus.Absent, 30));
            RetentionDecision later = rules.ConfirmDeletion(view, new RemovalObservation(marked.Item, RemovalStatus.Absent, 31));
            RetentionDecision earlier = rules.ConfirmDeletion(view, new RemovalObservation(marked.Item, RemovalStatus.Absent, 29));

            Assert.Same(marked.Item, absent.Proposal.Established.Single());
            Assert.Empty(absent.Proposal.Marked);
            Assert.Empty(present.Proposal.Established);
            Assert.Same(marked.Item, present.Proposal.Marked.Single());
            Assert.Empty(unknown.Proposal.Established);
            Assert.Same(marked.Item, unknown.Proposal.Marked.Single());
            AssertRefused(notMarked, EvidenceRefusal.Conflict);
            AssertRefused(later, EvidenceRefusal.Invalid);
            AssertRefused(earlier, EvidenceRefusal.Invalid);
        }
    }
}
