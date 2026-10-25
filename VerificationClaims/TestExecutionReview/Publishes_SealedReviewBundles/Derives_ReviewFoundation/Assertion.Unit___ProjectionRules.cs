// ◆ Unit cases for ProjectionRules: the review foundation derived from an already sealed manifest, from the record's
//   terminal to the merged timeline, the index, the coverage limits and the refusals of a source that is not sealed.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;
using Xunit;
using static Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation.SealedSourceValues;

// [Constraint] Expectations come from the IProjectionRules and ReviewFoundation Constraints and the sealed-source
//   Constraints, never from the derivation itself: every expected order, state and string below is written out from
//   the declared facts. Not claimed here: the future publisher's canonical serialization and foundation digest, and
//   the verdict of the external framework (the spine has no member for it).
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    public sealed class ProjectionRulesUnitTest
    {
        private readonly IProjectionRules rules = new ProjectionRules();

        private static string Name(TimelineEntry entry)
        {
            Assert.True((entry.Command == null) != (entry.Lifecycle == null), "exactly one of Command or Lifecycle is set");
            if (entry.Kind == TimelineEntryKind.Command) return "C:" + entry.Command.Admission.Reference.AdmissionId;
            return "L:" + entry.Lifecycle.Identity;
        }

        private static string[] Names(ReviewFoundation foundation)
        {
            var names = new string[foundation.Timeline.Length];
            for (int i = 0; i < names.Length; i++) names[i] = Name(foundation.Timeline[i]);
            return names;
        }

        private static ImmutableArray<string> Limits(IProjectionRules rules, FrozenPolicyResolution policy, params EvidenceGap[] gaps)
        {
            SourceManifest source = Source(Execution(Terminal(TerminalOutcome.Failed, BasisKind.Lifecycle, "normal-end", 40), ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty),
                ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, policy, Completeness.Incomplete, ImmutableArray.Create(gaps));
            return rules.Derive(source).Spine.CoverageLimits;
        }

        // Commands admitted at revisions 2, 4, 7, 9 whose results landed at 11, 6, 12, 9; lifecycle facts at 3, 5, 6, 8, 10.
        private static SourceManifest Interleaved(TerminalOutcome outcome)
        {
            ImmutableArray<CommandFact> commands = ImmutableArray.Create(
                Command(1, 2, 11),
                Command(2, 4, 6, ObjectiveResultKind.Failed),
                Command(3, 7, 12, ObjectiveResultKind.Unobservable, CommandStage.Uncertain, UncertaintyKind.CompletionUnobserved),
                Command(4, 9, 9, stage: CommandStage.Admitted));
            ImmutableArray<LifecycleFact> events = ImmutableArray.Create(
                Lifecycle("life-3", LifecycleFactKind.Participant, 3, At(310, 313)),
                Lifecycle("life-5", LifecycleFactKind.BoundaryObservation, 5, At(520, 523), BoundaryKind.Chrome, BoundaryObservationKind.Disconnected),
                Lifecycle("life-6", LifecycleFactKind.Intervention, 6, At(540, 543)),
                Lifecycle("life-8", LifecycleFactKind.Cleanup, 8, At(800, 803)),
                Lifecycle("life-10", LifecycleFactKind.NormalEnd, 10, At(1000, 1003)));
            return Sealed(outcome, commands, events);
        }

        [Fact]
        public void Derive_SelectsSuccessContent_ForASucceededTerminal()
        {
            ReviewFoundation foundation = rules.Derive(Interleaved(TerminalOutcome.Succeeded));

            Assert.Equal(ContentKind.Success, foundation.Content);
        }

        // [Constraint] The content follows the record's terminal and never the command results: a Failed terminal over
        //   commands that all succeeded (an unestablished command, or soft failures at normal end) stays a failure.
        [Fact]
        public void Derive_SelectsFailureOrInterruptionContent_ForFailedAndInterruptedTerminals()
        {
            SourceManifest failedOverSucceededCommands = Sealed(TerminalOutcome.Failed,
                ImmutableArray.Create(Command(1, 2, 3), Command(2, 4, 5)),
                ImmutableArray.Create(Lifecycle("life-6", LifecycleFactKind.NormalEnd, 6, At(600, 603))));
            SourceManifest interrupted = Interleaved(TerminalOutcome.Interrupted);

            Assert.Equal(ContentKind.FailureOrInterruption, rules.Derive(failedOverSucceededCommands).Content);
            Assert.Equal(ContentKind.FailureOrInterruption, rules.Derive(interrupted).Content);
        }

        [Fact]
        public void Derive_CarriesTheRecordTerminalAndFrozenExecutionContextUnchanged()
        {
            var references = new ExternalReferences("run-12", "test-page-3", null);
            TerminalSnapshot lifecycleBased = Terminal(TerminalOutcome.Interrupted, BasisKind.Lifecycle, "life-5", 31);
            TerminalSnapshot commandBased = Terminal(TerminalOutcome.Failed, BasisKind.Command, "adm-2", 32);
            FrozenPolicyResolution policy = ResolvedPolicy();
            Completeness[] all = { Completeness.Complete, Completeness.Incomplete, Completeness.Unknown };
            TerminalSnapshot[] terminals = { lifecycleBased, commandBased, lifecycleBased };

            for (int i = 0; i < all.Length; i++)
            {
                SourceManifest source = Source(Execution(terminals[i], ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, references),
                    ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, policy, all[i], ImmutableArray<EvidenceGap>.Empty);

                ExecutionSpine spine = rules.Derive(source).Spine;

                Assert.Equal("exec-7", spine.ExecutionId);
                Assert.Same(references, spine.ExternalReferences);
                Assert.Null(spine.ExternalReferences.Attempt);
                Assert.Same(terminals[i], spine.Terminal);
                Assert.Same(source.Series, spine.Series);
                Assert.Same(policy, spine.Policy);
                Assert.Equal(all[i], spine.Completeness);
            }
            Assert.Equal(BasisKind.Command, rules.Derive(Source(Execution(commandBased, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty),
                ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, policy, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty)).Spine.Terminal.Basis.Kind);
        }

        // [Constraint] Commands merge at Admission.Revision and lifecycle facts at their own Revision. A command whose
        //   result was recorded late (CommandFact.Revision 11, 6, 12, 9) still sits where it was admitted.
        [Fact]
        public void Derive_MergesTimelineByAdmissionAndLifecycleRevision_WhenCommandResultsWereRecordedLater()
        {
            ReviewFoundation foundation = rules.Derive(Interleaved(TerminalOutcome.Failed));

            Assert.Equal(
                new[] { "C:adm-1", "L:life-3", "C:adm-2", "L:life-5", "L:life-6", "C:adm-3", "L:life-8", "C:adm-4", "L:life-10" },
                Names(foundation));
        }

        [Fact]
        public void Derive_MergesTimelineByRevision_WhenSourceListsAreNotInRevisionOrder()
        {
            SourceManifest source = Sealed(TerminalOutcome.Failed,
                ImmutableArray.Create(Command(2, 7, 8), Command(1, 2, 3)),
                ImmutableArray.Create(
                    Lifecycle("life-10", LifecycleFactKind.NormalEnd, 10, At(1000, 1003)),
                    Lifecycle("life-3", LifecycleFactKind.Participant, 3, At(300, 303)),
                    Lifecycle("life-5", LifecycleFactKind.Cleanup, 5, At(500, 503))));

            ReviewFoundation foundation = rules.Derive(source);

            Assert.Equal(new[] { "C:adm-1", "L:life-3", "L:life-5", "C:adm-2", "L:life-10" }, Names(foundation));
        }

        // [Constraint] The timeline orders by commit revision, not by observation time: this fact was observed before
        //   the command that precedes it, and keeps its own observation, closure context and session unchanged.
        [Fact]
        public void Derive_KeepsEachTimelineFactWholeWithItsOwnObservationAndClosureContext()
        {
            CommandFact command = Command(1, 2, 3);
            LifecycleFact loss = Lifecycle("life-4", LifecycleFactKind.BoundaryObservation, 4, At(50, 453), BoundaryKind.Chrome, BoundaryObservationKind.StopObserved,
                command: Reference(1), session: Session("session-a", 2), closureScope: OwnClosureScope.Session, closureTarget: Session("session-a", 1),
                ownClosureBegan: At(48, 449), source: At(45, 448));
            SourceManifest source = Sealed(TerminalOutcome.Interrupted, ImmutableArray.Create(command), ImmutableArray.Create(loss));

            ReviewFoundation foundation = rules.Derive(source);

            Assert.Equal(2, foundation.Timeline.Length);
            Assert.Equal(TimelineEntryKind.Command, foundation.Timeline[0].Kind);
            Assert.Same(command, foundation.Timeline[0].Command);
            Assert.Equal(TimelineEntryKind.Lifecycle, foundation.Timeline[1].Kind);
            LifecycleFact shown = foundation.Timeline[1].Lifecycle;
            Assert.Same(loss, shown);
            Assert.Equal(50, shown.Observed.SourceTick);
            Assert.Equal(453, shown.Observed.ReceiptTick);
            Assert.Equal(OwnClosureScope.Session, shown.ClosureScope);
            Assert.Equal("session-a", shown.ClosureTarget.SessionId);
            Assert.Equal(1, shown.ClosureTarget.Occurrence);
            Assert.Equal(2, shown.Session.Occurrence);
            Assert.Equal(48, shown.OwnClosureBegan.SourceTick);
            Assert.Equal(45, shown.Source.SourceTick);
            Assert.Equal("adm-1", shown.Command.AdmissionId);
        }

        [Fact]
        public void Derive_ProjectsOnlyLifecycleEntries_WhenNoCommandWasAdmitted()
        {
            SourceManifest source = Sealed(TerminalOutcome.Interrupted, ImmutableArray<CommandFact>.Empty,
                ImmutableArray.Create(
                    Lifecycle("life-2", LifecycleFactKind.BoundaryObservation, 2, At(200, 203), BoundaryKind.Runner, BoundaryObservationKind.Disconnected),
                    Lifecycle("life-3", LifecycleFactKind.NormalEnd, 3, At(300, 303))));

            Assert.Equal(new[] { "L:life-2", "L:life-3" }, Names(rules.Derive(source)));
        }

        [Fact]
        public void Derive_ProjectsOnlyCommandEntries_WhenNoLifecycleFactWasRecorded()
        {
            SourceManifest source = Sealed(TerminalOutcome.Failed, ImmutableArray.Create(Command(1, 2, 9), Command(2, 3, 4)), ImmutableArray<LifecycleFact>.Empty);

            Assert.Equal(new[] { "C:adm-1", "C:adm-2" }, Names(rules.Derive(source)));
        }

        [Fact]
        public void Derive_ProjectsAnEmptyTimelineAndIndex_WhenTheSealedHistoryIsEmpty()
        {
            ReviewFoundation foundation = rules.Derive(Sealed(TerminalOutcome.Failed, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty));

            Assert.False(foundation.Timeline.IsDefault);
            Assert.Empty(foundation.Timeline);
            Assert.False(foundation.Index.IsDefault);
            Assert.Empty(foundation.Index);
        }

        // Commands at odd revisions and lifecycle facts at even ones interleave perfectly, given in order and reversed.
        [Fact]
        public void Derive_MergesALargeInterleavedHistoryInRevisionOrder_WhetherOrderedOrReversed()
        {
            const int each = 2000;
            var commands = new CommandFact[each];
            var events = new LifecycleFact[each];
            for (int i = 0; i < each; i++)
            {
                commands[i] = Command(i + 1, 2 * i + 1, 99999);
                events[i] = Lifecycle("life-" + (2 * i + 2), LifecycleFactKind.Participant, 2 * i + 2, At(i, i));
            }
            var reversedCommands = (CommandFact[])commands.Clone();
            Array.Reverse(reversedCommands);
            var reversedEvents = (LifecycleFact[])events.Clone();
            Array.Reverse(reversedEvents);

            ReviewFoundation ordered = rules.Derive(Sealed(TerminalOutcome.Failed, ImmutableArray.Create(commands), ImmutableArray.Create(events)));
            ReviewFoundation reversed = rules.Derive(Sealed(TerminalOutcome.Failed, ImmutableArray.Create(reversedCommands), ImmutableArray.Create(reversedEvents)));

            foreach (ReviewFoundation foundation in new[] { ordered, reversed })
            {
                Assert.Equal(2 * each, foundation.Timeline.Length);
                for (int k = 0; k < foundation.Timeline.Length; k++)
                {
                    string expected = k % 2 == 0 ? "C:adm-" + (k / 2 + 1) : "L:life-" + (k + 1);
                    Assert.Equal(expected, Name(foundation.Timeline[k]));
                }
            }
        }

        // [Constraint] One index entry per sealed entry, in source order, with its payload state and ReviewCopy exactly as
        //   sealed: a retired video input stays Retired and not a review copy, a payload a definitive read found lost
        //   stays Unavailable (never upgraded to Present, never dropped), a held, session-bound occurrence and an item
        //   with several uses keep all of them.
        [Fact]
        public void Derive_IndexesEverySealedEntryInSourceOrderWithItsPayloadStateAndReviewCopy()
        {
            ManifestEntry still = Entry("still-1", EvidenceSourceKind.VerificationStills, SealedPayload.Present, true, At(100, 107),
                Use(ItemRole.AdmittedStill, 1), Use(ItemRole.VideoInput, 1, "window-a", EvidenceRequirement.Optional, TriggerClass.BlockingFailure));
            ManifestEntry frame = new ManifestEntry(Item("frame-2", 4000), Producer(EvidenceSourceKind.BrowserFrames, 3),
                Occurrence("occ-frame-2", At(90, 95), held: true, session: Session("session-a", 2)),
                ImmutableArray.Create(Use(ItemRole.VideoInput, 2, "window-a", EvidenceRequirement.Optional, TriggerClass.BlockingFailure)), SealedPayload.Retired, false);
            ManifestEntry diagnostic = Entry("diag-3", EvidenceSourceKind.BrowserDiagnostics, SealedPayload.Unavailable, true, At(300, 301), Use(ItemRole.Diagnostic, 3));
            ManifestEntry video = Entry("video-4", EvidenceSourceKind.FailureVideo, SealedPayload.Present, true, At(400, 401), Use(ItemRole.VideoOutput, 2, "window-a"));
            ManifestEntry[] entries = { still, frame, diagnostic, video };
            SourceManifest source = Source(Execution(Terminal(TerminalOutcome.Failed, BasisKind.Command, "adm-2", 40), ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty),
                ImmutableArray.Create(entries), ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, ResolvedPolicy(), Completeness.Incomplete, ImmutableArray<EvidenceGap>.Empty);

            ImmutableArray<IndexEntry> index = rules.Derive(source).Index;

            Assert.Equal(new[] { "still-1", "frame-2", "diag-3", "video-4" }, new[] { index[0].Item.ItemId, index[1].Item.ItemId, index[2].Item.ItemId, index[3].Item.ItemId });
            Assert.Equal(4, index.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                Assert.Same(entries[i].Item, index[i].Item);
                Assert.Same(entries[i].Producer, index[i].Producer);
                Assert.Same(entries[i].Occurrence, index[i].Occurrence);
                Assert.Equal(entries[i].Uses.Length, index[i].Uses.Length);
                for (int u = 0; u < entries[i].Uses.Length; u++) Assert.Same(entries[i].Uses[u], index[i].Uses[u]);
            }
            Assert.Equal(new[] { SealedPayload.Present, SealedPayload.Retired, SealedPayload.Unavailable, SealedPayload.Present },
                new[] { index[0].Payload, index[1].Payload, index[2].Payload, index[3].Payload });
            Assert.Equal(new[] { true, false, true, true }, new[] { index[0].ReviewCopy, index[1].ReviewCopy, index[2].ReviewCopy, index[3].ReviewCopy });
            Assert.Equal(2, index[0].Uses.Length);
            Assert.True(index[1].Occurrence.Held);
            Assert.Equal(2, index[1].Occurrence.Session.Occurrence);
            Assert.Equal(4000, index[1].Item.Length);
            Assert.Equal(3, index[1].Producer.Generation);
            Assert.Equal(95, index[1].Occurrence.Captured.ReceiptTick);
        }

        // [Constraint] The job-to-trigger-to-window-to-frame links, the whole trigger ledger (a trigger no footage was
        //   accepted for included) and the gaps are the sealed ones, and the digest is the seal's, never recomputed.
        [Fact]
        public void Derive_PreservesJobsTriggersGapsAndTheSourceManifestDigestAsSealed()
        {
            EvidenceReference output = Item("video-4");
            EvidenceGap missingFrame = Gap("gap-frame-lost", GapKind.Degraded, EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, At(120, 121), At(140, 141));
            JobWindow window = Window("window-a", At(100, 101), At(200, 201), true,
                ImmutableArray.Create(new JobFrame(Item("frame-2"), Occurrence("occ-frame-2", At(110, 111))), new JobFrame(Item("frame-1"), Occurrence("occ-frame-1", At(105, 106)))),
                ImmutableArray.Create(missingFrame));
            SealedJob completed = Job("job-1", "trigger-1", JobDisposition.Completed, output, null, window);
            SealedJob lost = Job("job-2", "trigger-2", JobDisposition.Irrecoverable, null, new JobFailure("encoder exited", 0, At(300, 301)));
            TriggerFact withFootage = Trigger("trigger-1", TriggerSourceKind.Command, "adm-2", 2, true, ImmutableArray.Create(completed.Job), null);
            TriggerFact withoutFootage = Trigger("trigger-3", TriggerSourceKind.Lifecycle, "life-5", 2, false, ImmutableArray<JobRef>.Empty, "footage-gap-trigger-3");
            EvidenceGap footageGap = Gap("footage-gap-trigger-3", GapKind.CaptureMissing, EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, At(500, 503), null);
            EvidenceGap producerLost = Gap("gap-producer-lost", GapKind.ProducerLost, EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null, null);
            SourceManifest source = Source(Execution(Terminal(TerminalOutcome.Failed, BasisKind.Command, "adm-2", 40), ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty),
                ImmutableArray<ManifestEntry>.Empty, ImmutableArray.Create(completed, lost), ImmutableArray.Create(withFootage, withoutFootage), ResolvedPolicy(), Completeness.Incomplete,
                ImmutableArray.Create(footageGap, producerLost));

            ReviewFoundation foundation = rules.Derive(source);

            Assert.Equal(2, foundation.Jobs.Length);
            Assert.Same(completed, foundation.Jobs[0]);
            Assert.Same(lost, foundation.Jobs[1]);
            Assert.Equal("video-4", foundation.Jobs[0].VerifiedOutput.ItemId);
            Assert.Equal(new[] { "frame-2", "frame-1" }, new[] { foundation.Jobs[0].Windows[0].Frames[0].Item.ItemId, foundation.Jobs[0].Windows[0].Frames[1].Item.ItemId });
            Assert.True(foundation.Jobs[0].Windows[0].Clamped);
            Assert.Same(missingFrame, foundation.Jobs[0].Windows[0].Missing[0]);
            Assert.Equal(JobDisposition.Irrecoverable, foundation.Jobs[1].Disposition);
            Assert.Equal(2, foundation.Triggers.Length);
            Assert.Same(withFootage, foundation.Triggers[0]);
            Assert.Same(withoutFootage, foundation.Triggers[1]);
            Assert.Empty(foundation.Triggers[1].Jobs);
            Assert.Equal(2, foundation.Gaps.Length);
            Assert.Same(footageGap, foundation.Gaps[0]);
            Assert.Same(producerLost, foundation.Gaps[1]);
            Assert.Equal("digest-as-sealed-0007", foundation.SourceManifestDigest);
        }

        [Fact]
        public void Derive_ListsNoCoverageLimit_ForAResolvedPolicyWithoutGaps()
        {
            ImmutableArray<string> limits = Limits(rules, ResolvedPolicy());

            Assert.False(limits.IsDefault);
            Assert.Empty(limits);
        }

        // [Constraint] Each gap contributes its kind, source, requirement and interval, in source order and not sorted
        //   by kind or time. The requirement is the gap's own: this footage gap names a Required trigger whose shared
        //   clip came from an Optional obligation. An end or an obligation the source does not hold stays "unavailable".
        [Fact]
        public void Derive_ListsEachGapInSourceOrderWithItsKindSourceRequirementAndInterval()
        {
            var before = new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.Zero);
            var after = new DateTimeOffset(2026, 10, 25, 2, 0, 1, TimeSpan.Zero);
            EvidenceGap sharedClip = Gap("gap-a", GapKind.CaptureMissing, EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, ReceivedOnly(555, before, after), null, EvidenceRequirement.Optional);
            EvidenceGap degraded = Gap("gap-b", GapKind.Degraded, EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, At(1000, 1007), At(2000, 2005, "boot-4"));
            EvidenceGap lost = Gap("gap-c", GapKind.ProducerLost, EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null, null);
            var unattributed = new EvidenceGap("gap-d", null, EvidenceRequirement.Optional, GapKind.Omitted, null, null, null, null);

            ImmutableArray<string> limits = Limits(rules, ResolvedPolicy(), sharedClip, degraded, lost, unattributed);

            Assert.Equal(new[]
            {
                "Gap CaptureMissing source=FailureVideo requirement=Required from=boot-3/source=unknown/receipt=555/utc=" + before.UtcTicks + ".." + after.UtcTicks + " to=unavailable",
                "Gap Degraded source=BrowserFrames requirement=Optional from=boot-3/source=1000/receipt=1007/utc=Unavailable to=boot-4/source=2000/receipt=2005/utc=Unavailable",
                "Gap ProducerLost source=ResourceSeries requirement=Required from=unavailable to=unavailable",
                "Gap Omitted source=unavailable requirement=Optional from=unavailable to=unavailable"
            }, limits.ToArray());
        }

        // [Constraint] A deliberately unconfigured policy, an Invalid file (with the reason), an Incompatible one and an
        //   Unavailable one each stay distinct, and come before the gaps.
        [Fact]
        public void Derive_ListsTheFailedResolutionBeforeTheGaps_AndKeepsNoConfiguredCoverageDistinct()
        {
            EvidenceGap gap = Gap("gap-a", GapKind.SourceNeverStarted, EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null, null);
            const string gapText = "Gap SourceNeverStarted source=ResourceSeries requirement=Required from=unavailable to=unavailable";

            Assert.Equal(new[] { "Policy Invalid reason=Malformed", gapText }, Limits(rules, FailedPolicy(FrozenPolicyKind.Invalid, InvalidSettingsReason.Malformed), gap).ToArray());
            Assert.Equal(new[] { "Policy Invalid reason=OldFormat" }, Limits(rules, FailedPolicy(FrozenPolicyKind.Invalid, InvalidSettingsReason.OldFormat)).ToArray());
            Assert.Equal(new[] { "Policy NoConfiguredCoverage", gapText }, Limits(rules, FailedPolicy(FrozenPolicyKind.NoConfiguredCoverage), gap).ToArray());
            Assert.Equal(new[] { "Policy Incompatible" }, Limits(rules, FailedPolicy(FrozenPolicyKind.Incompatible)).ToArray());
            Assert.Equal(new[] { "Policy Unavailable", gapText }, Limits(rules, FailedPolicy(FrozenPolicyKind.Unavailable), gap).ToArray());
        }

        [Fact]
        public void Derive_RepeatsIdentically_AndLeavesTheSourceUnchanged()
        {
            CommandFact later = Command(2, 7, 8);
            CommandFact earlier = Command(1, 2, 3);
            LifecycleFact end = Lifecycle("life-10", LifecycleFactKind.NormalEnd, 10, At(1000, 1003));
            LifecycleFact start = Lifecycle("life-3", LifecycleFactKind.Participant, 3, At(300, 303));
            SourceManifest source = Sealed(TerminalOutcome.Failed, ImmutableArray.Create(later, earlier), ImmutableArray.Create(end, start));

            ReviewFoundation first = rules.Derive(source);
            ReviewFoundation second = new ProjectionRules().Derive(source);

            Assert.Equal(Names(first), Names(second));
            Assert.Equal(new[] { "C:adm-1", "L:life-3", "C:adm-2", "L:life-10" }, Names(first));
            Assert.Equal(first.Content, second.Content);
            Assert.Equal(first.SourceManifestDigest, second.SourceManifestDigest);
            Assert.Equal(first.Spine.CoverageLimits.ToArray(), second.Spine.CoverageLimits.ToArray());
            Assert.Equal(2, source.Execution.Commands.Length);
            Assert.Same(later, source.Execution.Commands[0]);
            Assert.Same(earlier, source.Execution.Commands[1]);
            Assert.Equal(2, source.Execution.Events.Length);
            Assert.Same(end, source.Execution.Events[0]);
            Assert.Same(start, source.Execution.Events[1]);
            Assert.Equal("digest-as-sealed-0007", source.ManifestDigest);
        }

        [Fact]
        public void Derive_RefusesAMissingSource()
        {
            Assert.Throws<ArgumentNullException>(() => rules.Derive(null));
        }

        [Fact]
        public void Derive_RefusesAProposalWithoutItsSealedDigest()
        {
            SourceManifest sealedOnce = Sealed(TerminalOutcome.Failed, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty);
            SourceManifest nullDigest = Source(sealedOnce.Execution, sealedOnce.Entries, sealedOnce.Jobs, sealedOnce.Triggers, sealedOnce.Policy, sealedOnce.Completeness, sealedOnce.Gaps, null);
            SourceManifest emptyDigest = Source(sealedOnce.Execution, sealedOnce.Entries, sealedOnce.Jobs, sealedOnce.Triggers, sealedOnce.Policy, sealedOnce.Completeness, sealedOnce.Gaps, "");

            Assert.Equal("source", Assert.Throws<ArgumentException>(() => rules.Derive(nullDigest)).ParamName);
            Assert.Equal("source", Assert.Throws<ArgumentException>(() => rules.Derive(emptyDigest)).ParamName);
        }

        // [Constraint] A ledger the source does not hold is not an empty ledger: it would present "no triggers" or "no
        //   gaps" that the seal never established.
        [Fact]
        public void Derive_RefusesASourceMissingALedger_InsteadOfTreatingItAsEmpty()
        {
            SourceManifest whole = Sealed(TerminalOutcome.Failed, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty);
            SealedExecution execution = whole.Execution;
            ImmutableArray<ManifestEntry> noEntries = default(ImmutableArray<ManifestEntry>);
            ImmutableArray<SealedJob> noJobs = default(ImmutableArray<SealedJob>);
            ImmutableArray<TriggerFact> noTriggers = default(ImmutableArray<TriggerFact>);
            ImmutableArray<EvidenceGap> noGaps = default(ImmutableArray<EvidenceGap>);
            SourceManifest[] missing =
            {
                Source(execution, noEntries, whole.Jobs, whole.Triggers, whole.Policy, whole.Completeness, whole.Gaps),
                Source(execution, whole.Entries, noJobs, whole.Triggers, whole.Policy, whole.Completeness, whole.Gaps),
                Source(execution, whole.Entries, whole.Jobs, noTriggers, whole.Policy, whole.Completeness, whole.Gaps),
                Source(execution, whole.Entries, whole.Jobs, whole.Triggers, whole.Policy, whole.Completeness, noGaps),
                Source(Execution(execution.Terminal, default(ImmutableArray<CommandFact>), ImmutableArray<LifecycleFact>.Empty), whole.Entries, whole.Jobs, whole.Triggers, whole.Policy, whole.Completeness, whole.Gaps),
                Source(Execution(execution.Terminal, ImmutableArray<CommandFact>.Empty, default(ImmutableArray<LifecycleFact>)), whole.Entries, whole.Jobs, whole.Triggers, whole.Policy, whole.Completeness, whole.Gaps)
            };

            foreach (SourceManifest source in missing)
                Assert.Equal("source", Assert.Throws<ArgumentException>(() => rules.Derive(source)).ParamName);
        }

        [Fact]
        public void Derive_RefusesASourceWithoutItsExecutionTerminalOrFrozenPolicy()
        {
            SourceManifest whole = Sealed(TerminalOutcome.Failed, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty);
            SourceManifest noExecution = Source(null, whole.Entries, whole.Jobs, whole.Triggers, whole.Policy, whole.Completeness, whole.Gaps);
            SourceManifest noTerminal = Source(Execution(null, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty), whole.Entries, whole.Jobs, whole.Triggers, whole.Policy, whole.Completeness, whole.Gaps);
            SourceManifest noPolicy = Source(whole.Execution, whole.Entries, whole.Jobs, whole.Triggers, null, whole.Completeness, whole.Gaps);

            Assert.Equal("source", Assert.Throws<ArgumentException>(() => rules.Derive(noExecution)).ParamName);
            Assert.Equal("source", Assert.Throws<ArgumentException>(() => rules.Derive(noTerminal)).ParamName);
            Assert.Equal("source", Assert.Throws<ArgumentException>(() => rules.Derive(noPolicy)).ParamName);
        }
    }
}
