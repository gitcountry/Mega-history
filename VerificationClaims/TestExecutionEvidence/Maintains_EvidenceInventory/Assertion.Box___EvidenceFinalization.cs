// ◆ Box cases for EvidenceFinalization and OpenSource through the public box factory: the handoff binding and its
//   durability, the zero-video seal, readiness, unavailable payloads, the leftover sweep, lost replies, lapses and
//   cleanup.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Expectations come from the IEvidenceFinalization and IEvidenceRead Constraints, the committer's
    //   SealEvidenceSource and BindHandoff protocol Constraints and IObligationRules. The execution read is the
    //   scripted pinned source (controlled evidence, not the M2 Pair); the store, rules and committer are real. The
    //   box's terms request Required footage for BlockingFailure and Required per-run stills; these cases arrange no
    //   resource samples, so every seal here names the baseline never started.
    public sealed class EvidenceFinalizationBoxTest : IDisposable
    {
        private const string Terminal = "terminal-1";
        private static readonly byte[] Frame = { 0xFF, 0xD8, 1, 2, 3, 4, 5, 0xFF, 0xD9 };
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly MaintainsEvidenceInventorySetup _box = new MaintainsEvidenceInventorySetup();

        public void Dispose() { _box.Dispose(); }

        private void Terminated(TerminalOutcome outcome = TerminalOutcome.Succeeded, string identity = Terminal)
        {
            _box.History.Terminal = new TerminalSnapshot(identity, outcome, 3, 7, MaintainsEvidenceInventorySetup.Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            _box.History.Closure = new CommandRecordingClosure(8, MaintainsEvidenceInventorySetup.Time(80));
            _box.History.Revision = 8;
        }

        // [Constraint] a producer that accepted one frame and retired, so the record is ready for the handoff.
        private EvidenceInventoryOffer Captured()
        {
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(_box.Candidate(Frame), CancellationToken.None).Status);
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            return offer;
        }

        private HandoffAnswer Bind(EvidenceInventoryOffer offer, bool removed = false, string terminal = Terminal, MonotonicCut? cut = null)
        {
            return offer.Finalization.BindHandoff(new HandoffRequest(_box.Grant, terminal, removed, cut ?? _box.Cut()), CancellationToken.None);
        }

        private SealAnswer Seal(EvidenceInventoryOffer offer, MonotonicCut? cut = null, WriterGrant grant = null)
        {
            return offer.Finalization.SealEvidenceSource(new SealRequest(grant ?? _box.Grant, cut ?? _box.Cut()), CancellationToken.None);
        }

        private EvidenceReadPage Point(EvidenceInventoryOffer offer)
        { return EvidenceSelections.Point(offer.Read, _box.Binding, _box.Cut()); }

        private ImmutableArray<ItemSummary> Items(EvidenceInventoryOffer offer)
        { return EvidenceSelections.Items(offer.Read, _box.Binding, _box.Cut()); }

        private ImmutableArray<CleanupDuty> Cleanup(EvidenceInventoryOffer offer, InventoryReadPin pin = null)
        { return EvidenceSelections.Cleanup(offer.Read, _box.Binding, _box.Cut(), pin); }

        private SourceAnswer Open(EvidenceInventoryOffer offer, string digest)
        { return MaintainsEvidenceInventorySetup.Open(offer.Read, _box.Binding, digest, _box.Cut()); }

        private ImmutableArray<ManifestEntry> Entries(EvidenceInventoryOffer offer, SourceManifest source)
        { return EvidenceSelections.SourceRows(offer.Read, source, SealedSourceList.Entries, page => page.Entries, _box.Cut()); }

        private ImmutableArray<EvidenceGap> Gaps(EvidenceInventoryOffer offer, SourceManifest source)
        { return EvidenceSelections.SourceRows(offer.Read, source, SealedSourceList.Gaps, page => page.Gaps, _box.Cut()); }

        private ImmutableArray<TriggerFact> Triggers(EvidenceInventoryOffer offer, SourceManifest source)
        { return EvidenceSelections.SourceRows(offer.Read, source, SealedSourceList.Triggers, page => page.Triggers, _box.Cut()); }

        private static string Digest(params string[] values) { return Mega.SharedPrimitives.Computes_ValueDigests.ValueDigest.Of(ImmutableArray.Create(values)); }

        [Fact]
        public void BindHandoff_IsOwedWhileAProducerIsRegistered_ThenBindsSealPublishAndCleanup_AndARetryReadsTheBoundValue()
        {
            Terminated();
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None).Status);
            long log = _box.LogLength;

            HandoffAnswer owed = Bind(offer);
            long logAfterOwed = _box.LogLength;
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            HandoffAnswer bound = Bind(offer);
            HandoffAnswer retry = _box.Compose().Finalization.BindHandoff(new HandoffRequest(_box.Grant, Terminal, true, _box.Cut()), CancellationToken.None);
            HandoffAnswer other = Bind(offer, terminal: "terminal-2");
            EvidenceReadPage point = Point(offer);

            Assert.Equal(HandoffStatus.Owed, owed.Status);
            Assert.Equal(HandoffOwedReason.ProducersNotRetired, owed.Owed);
            Assert.Equal(log, logAfterOwed);
            Assert.Equal(HandoffStatus.Bound, bound.Status);
            Assert.Equal(Terminal, bound.Handoff.TerminalIdentity);
            Assert.Equal(0, bound.Handoff.FrozenJobCount);
            Assert.Equal(point.Pin.Revision, bound.Handoff.Revision);
            Assert.Equal(_box.Grant.Epoch, bound.Handoff.BoundEpoch);
            Assert.Equal(HandoffStatus.Existing, retry.Status);
            Assert.Equal(bound.Handoff.Revision, retry.Handoff.Revision);
            Assert.Equal(bound.Handoff.TerminalIdentity, retry.Handoff.TerminalIdentity);
            Assert.Equal(bound.Handoff.FrozenJobCount, retry.Handoff.FrozenJobCount);
            Assert.Equal(bound.Handoff.BoundEpoch, retry.Handoff.BoundEpoch);
            Assert.Equal(HandoffStatus.Refused, other.Status);
            Assert.Equal(EvidenceRefusal.Conflict, other.Refusal);
            Assert.Equal(EvidenceStage.HandoffBound, point.Summary.Stage);
            Assert.Null(point.Summary.SealedManifestDigest);
            Assert.Equal(0, point.Summary.Counts.Jobs);
            Assert.Equal(0, point.Summary.Counts.PendingJobs);
            Assert.Equal(1, point.Summary.Counts.OpenCleanup);
            CleanupDuty duty = Assert.Single(Cleanup(offer, point.Pin));
            Assert.Equal(Digest(MaintainsEvidenceInventorySetup.ExecutionId, "cleanup", "TemporaryFrames"), duty.DutyId);
            Assert.Equal(CleanupKind.TemporaryFrames, duty.Kind);
            Assert.Null(duty.Job);
            Assert.Null(duty.Locator);
            Assert.False(duty.Done);
        }

        [Fact]
        public void BindHandoff_WithTheTemporaryFramesRemoved_OwesNoCleanup()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();

            HandoffAnswer bound = Bind(offer, removed: true);
            EvidenceReadPage point = Point(offer);

            Assert.Equal(HandoffStatus.Bound, bound.Status);
            Assert.Equal(Terminal, bound.Handoff.TerminalIdentity);
            Assert.Equal(0, bound.Handoff.FrozenJobCount);
            Assert.Equal(bound.Handoff.Revision, point.Pin.Revision);
            Assert.Equal(EvidenceStage.HandoffBound, point.Summary.Stage);
            Assert.Null(point.Summary.SealedManifestDigest);
            Assert.Equal(0, point.Summary.Counts.OpenCleanup);
            Assert.Empty(Cleanup(offer, point.Pin));
        }

        [Fact]
        public void BindHandoff_BindsNothing_WhileTheTerminalsDurabilityIsUnestablished_OrTheReadNamesAnotherTerminalOrActivation()
        {
            EvidenceInventoryOffer offer = Captured();
            long log = _box.LogLength;

            HandoffAnswer noTerminal = Bind(offer);
            _box.History.Status = ReadExecutionStatus.Changing;
            HandoffAnswer changing = Bind(offer);
            _box.History.Status = ReadExecutionStatus.ExecutionAbsent;
            HandoffAnswer absent = Bind(offer);
            _box.History.Status = ReadExecutionStatus.Unavailable;
            HandoffAnswer unavailable = Bind(offer);
            _box.History.Status = ReadExecutionStatus.Ready;
            Terminated(identity: "terminal-2");
            HandoffAnswer otherTerminal = Bind(offer);
            Terminated();
            _box.History.ActivationBinding = new ExecutionBinding(_box.Root, MaintainsEvidenceInventorySetup.ExecutionId, "act-2");
            HandoffAnswer otherActivation = Bind(offer);
            long logBeforeBinding = _box.LogLength;
            _box.History.ActivationBinding = null;
            HandoffAnswer bound = Bind(offer);

            Assert.Equal(HandoffOwedReason.TerminalNotDurable, noTerminal.Owed);
            Assert.Equal(HandoffStatus.Owed, changing.Status);
            Assert.Equal(HandoffOwedReason.TerminalNotDurable, changing.Owed);
            Assert.Equal(HandoffOwedReason.TerminalNotDurable, absent.Owed);
            Assert.Equal(HandoffStatus.Unavailable, unavailable.Status);
            Assert.Equal(EvidenceRefusal.Conflict, otherTerminal.Refusal);
            Assert.Equal(EvidenceRefusal.Conflict, otherActivation.Refusal);
            Assert.Equal(log, logBeforeBinding);
            Assert.Equal(HandoffStatus.Bound, bound.Status);
        }

        [Fact]
        public void BindHandoff_AnswersExpiredAndBindsNothing_WhenTheCutLapsesRightAfterTheHistoryRead()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            long log = _box.LogLength;
            _box.History.AfterRead = () => _box.Clock.Advance(TimeSpan.FromSeconds(31));

            HandoffAnswer lapsed = Bind(offer);
            _box.History.AfterRead = null;
            long logAfter = _box.LogLength;
            HandoffAnswer bound = Bind(offer);

            Assert.Equal(HandoffStatus.Expired, lapsed.Status);
            Assert.Equal(log, logAfter);
            Assert.Equal(HandoffStatus.Bound, bound.Status);
        }

        [Fact]
        public void SealEvidenceSource_SealsTheZeroVideoSource_WithItsNamedGaps_AndOpenSourceAndARetryAnswerTheSameManifest()
        {
            Terminated(TerminalOutcome.Failed);
            _box.History.Commands = ImmutableArray.Create(BlockingFailure());
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);

            SealAnswer sealedAnswer = Seal(offer);
            EvidenceInventoryOffer fresh = _box.Compose();
            SealAnswer retry = Seal(fresh);
            SourceAnswer opened = Open(fresh, sealedAnswer.Manifest.Reference.ManifestDigest);
            SourceAnswer otherDigest = Open(fresh, new string('0', 64));
            EvidenceReadPage point = Point(fresh);

            SourceManifest m = sealedAnswer.Manifest;
            string trigger = Digest(MaintainsEvidenceInventorySetup.ExecutionId, "trigger", "Command", "adm-1");
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Matches("^[0-9a-f]{64}$", m.Reference.ManifestDigest);
            Assert.Equal(point.Pin.Revision, m.Reference.InventoryRevision);
            Assert.Equal(SealedExecutionStorage.PinnedHistory, m.Execution.Storage);
            Assert.Equal(8, m.Execution.Pin.Revision);
            Assert.Equal(Terminal, m.Execution.Summary.Terminal.Identity);
            Assert.Equal("run-1", m.Execution.Summary.Activation.ExternalReferences.Run);
            Assert.Same(_box.History.Policy, m.Policy);
            ManifestEntry entry = Entries(fresh, m).Single();
            Assert.Equal(SealedPayload.Present, entry.Payload);
            Assert.True(entry.ReviewCopy);
            Assert.Empty(EvidenceSelections.SourceRows(fresh.Read, m, SealedSourceList.Jobs, page => page.Jobs, _box.Cut()));
            TriggerFact triggerFact = Triggers(fresh, m).Single();
            Assert.Equal(trigger, triggerFact.TriggerId);
            Assert.Equal(Digest(trigger, "footage"), triggerFact.FootageGapId);
            ImmutableArray<EvidenceGap> gaps = Gaps(fresh, m);
            Assert.Contains(gaps, g => g.GapId == Digest(trigger, "footage") && g.Requirement == EvidenceRequirement.Required);
            Assert.Contains(gaps, g => g.GapId == Digest(MaintainsEvidenceInventorySetup.ExecutionId, "source-never-started", "ResourceSeries"));
            Assert.Equal(Completeness.Incomplete, m.Completeness);
            Assert.Equal(SealStatus.Existing, retry.Status);
            Assert.Equal(m.Reference.ManifestDigest, retry.Manifest.Reference.ManifestDigest);
            Assert.Equal(SourceStatus.Opened, opened.Status);
            Assert.Equal(m.Reference.ManifestDigest, opened.Manifest.Reference.ManifestDigest);
            Assert.Equal(SourceStatus.Refused, otherDigest.Status);
            Assert.Equal(EvidenceStage.Sealed, point.Summary.Stage);
            Assert.Equal(m.Reference.ManifestDigest, point.Summary.SealedManifestDigest);
            Assert.Equal(Completeness.Incomplete, point.Summary.Completeness);
        }

        private static CommandFact BlockingFailure()
        {
            var meaning = new ProtectedCommandMeaning("authored-1", 1, CommandIntent.ActivateTarget, "click", "#go", null, "s-1", "digest", WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(new CommandReference(MaintainsEvidenceInventorySetup.ExecutionId, "adm-1", 1), meaning, EffectiveClassification.Blocking, MaintainsEvidenceInventorySetup.Time(20), 2);
            var result = new ObjectiveResult(ObjectiveResultKind.Failed, new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray<ResultPoll>.Empty, null, MaintainsEvidenceInventorySetup.Time(21), false, true, TimeSpan.FromSeconds(1), MaintainsEvidenceInventorySetup.Time(22)));
            return new CommandFact(admission, CommandStage.Completed, null, result, UncertaintyKind.None, null, ContinuationKind.Stop, 0, 3);
        }

        [Fact]
        public void SealEvidenceSource_SealsNothing_UntilTheHandoffIsBoundAndTheSourceIsFinal()
        {
            EvidenceInventoryOffer offer = Captured();
            Terminated();
            long log = _box.LogLength;

            SealAnswer unbound = Seal(offer);
            long logAfterUnbound = _box.LogLength;
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            long logBound = _box.LogLength;
            _box.History.Closure = null;
            SealAnswer open = Seal(offer);
            Terminated();
            _box.History.Status = ReadExecutionStatus.Changing;
            SealAnswer changing = Seal(offer);
            _box.History.Status = ReadExecutionStatus.Ready;
            long logBeforeSeal = _box.LogLength;
            SealAnswer sealedAnswer = Seal(offer);

            Assert.Equal(SealStatus.NotReady, unbound.Status);
            Assert.Equal(new[] { SealNotReadyReason.HandoffNotBound }, unbound.NotReady);
            Assert.Equal(log, logAfterUnbound);
            Assert.Equal(new[] { SealNotReadyReason.SourceUnread }, open.NotReady);
            Assert.Equal(new[] { SealNotReadyReason.SourceUnread }, changing.NotReady);
            Assert.Equal(logBound, logBeforeSeal);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
        }

        [Fact]
        public void SealEvidenceSource_IsRefusedConflict_ForASourceNamingAnotherTerminalOrActivation()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            long log = _box.LogLength;

            Terminated(identity: "terminal-2");
            SealAnswer otherTerminal = Seal(offer);
            Terminated();
            _box.History.ActivationBinding = new ExecutionBinding(_box.Root, MaintainsEvidenceInventorySetup.ExecutionId, "act-2");
            SealAnswer otherActivation = Seal(offer);
            long logAfter = _box.LogLength;

            Assert.Equal(SealStatus.Refused, otherTerminal.Status);
            Assert.Equal(EvidenceRefusal.Conflict, otherTerminal.Refusal);
            Assert.Equal(EvidenceRefusal.Conflict, otherActivation.Refusal);
            Assert.Equal(log, logAfter);
        }

        [Fact]
        public void SealEvidenceSource_SealsAConfirmedAbsentPayloadUnavailable_ButWaitsOnAnUnreadableOne()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            string generation = Items(offer).Single().Item.Generation;
            long log = _box.LogLength;

            SealAnswer unreadable;
            using (new FileStream(_box.PayloadPath(generation), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                unreadable = Seal(offer);
            }
            long logAfterUnreadable = _box.LogLength;
            File.Delete(_box.PayloadPath(generation));
            SealAnswer absent = Seal(offer);

            Assert.Equal(new[] { SealNotReadyReason.PayloadUnverified }, unreadable.NotReady);
            Assert.Equal(log, logAfterUnreadable);
            Assert.Equal(SealStatus.Sealed, absent.Status);
            ManifestEntry entry = Entries(offer, absent.Manifest).Single();
            Assert.Equal(SealedPayload.Unavailable, entry.Payload);
            EvidenceGap gap = Gaps(offer, absent.Manifest).Single(g => g.GapId == Digest(MaintainsEvidenceInventorySetup.ExecutionId, "expected-record-missing", entry.Item.ItemId));
            Assert.Equal(GapKind.ExpectedRecordMissing, gap.Kind);
            Assert.Equal(EvidenceRequirement.Required, gap.Requirement);
            Assert.Equal(Completeness.Incomplete, absent.Manifest.Completeness);
        }

        // [Constraint] InventoryCommitter Lifetime and SealEvidenceSource step 4: a proposed seal removes the payload
        //   files no committed item names (a crashed write's payload or temporary) and keeps every named one; a seal
        //   that is not proposed removes nothing.
        [Fact]
        public void SealEvidenceSource_RemovesTheLeftoversNoCommittedItemNames_OnlyWhenItSeals_AndKeepsEveryNamedPayload()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            string generation = Items(offer).Single().Item.Generation;
            File.WriteAllBytes(_box.PayloadPath("item-9-r9"), new byte[] { 9 });
            File.WriteAllBytes(_box.PayloadPath("item-9-r9.tmp"), new byte[] { 9, 9 });
            File.WriteAllBytes(_box.PayloadPath(generation + ".tmp"), new byte[] { 7 });

            SealAnswer notReady;
            using (new FileStream(_box.PayloadPath(generation), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                notReady = Seal(offer);
            }
            int keptWhileNotReady = _box.PayloadCount;
            SealAnswer sealedAnswer = Seal(offer);

            Assert.Equal(new[] { SealNotReadyReason.PayloadUnverified }, notReady.NotReady);
            Assert.Equal(4, keptWhileNotReady);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.False(File.Exists(_box.PayloadPath("item-9-r9")));
            Assert.False(File.Exists(_box.PayloadPath("item-9-r9.tmp")));
            Assert.False(File.Exists(_box.PayloadPath(generation + ".tmp")));
            Assert.True(File.Exists(_box.PayloadPath(generation)), "the named payload was removed");
            Assert.Equal(Frame, File.ReadAllBytes(_box.PayloadPath(generation)));
            Assert.Equal(1, _box.PayloadCount);
            Assert.Equal(SealedPayload.Present, Entries(offer, sealedAnswer.Manifest).Single().Payload);
        }

        // [Constraint] the sweep never blocks the seal: a leftover that cannot be removed stays, named by no item, and
        //   the leftovers after it are still removed.
        [Fact]
        public void SealEvidenceSource_StillSeals_WhenALeftoverCannotBeRemoved_AndRemovesTheOthers()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            string generation = Items(offer).Single().Item.Generation;
            File.WriteAllBytes(_box.PayloadPath("item-10-r10"), new byte[] { 10 });
            File.WriteAllBytes(_box.PayloadPath("item-8-r8"), new byte[] { 8 });

            SealAnswer sealedAnswer;
            using (new FileStream(_box.PayloadPath("item-10-r10"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                sealedAnswer = Seal(offer);
            }

            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.True(File.Exists(_box.PayloadPath("item-10-r10")));
            Assert.False(File.Exists(_box.PayloadPath("item-8-r8")));
            Assert.DoesNotContain(Entries(offer, sealedAnswer.Manifest), e => e.Item.Generation == "item-10-r10");
            Assert.True(File.Exists(_box.PayloadPath(generation)), "the named payload was removed");
            Assert.Equal(Frame, File.ReadAllBytes(_box.PayloadPath(generation)));
        }

        [Fact]
        public void SealEvidenceSource_AnswersUncertain_WhenItsCommitPublishesAfterTheCut_AndTheRetryAndALaterCleanupKeepTheSameManifest()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer).Status);
            int givenBack = 0;
            _box.Tail.AfterGiveBack = n => { if (++givenBack == 1) _box.Clock.Advance(TimeSpan.FromSeconds(31)); };

            SealAnswer late = Seal(offer);
            _box.Tail.AfterGiveBack = null;
            SealAnswer retry = Seal(offer);
            string duty = Cleanup(offer).Single().DutyId;
            CleanupAnswer remaining = offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.Remaining, _box.Cut()), CancellationToken.None);
            CleanupAnswer removed = offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.Removed, _box.Cut()), CancellationToken.None);
            CleanupAnswer again = offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.AlreadyAbsent, _box.Cut()), CancellationToken.None);
            CleanupAnswer unknown = offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, "no-such-duty", CleanupOutcome.Removed, _box.Cut()), CancellationToken.None);
            SourceAnswer opened = Open(offer, retry.Manifest.Reference.ManifestDigest);
            EvidenceReadPage point = Point(offer);

            Assert.Equal(SealStatus.Uncertain, late.Status);
            Assert.Equal(SealStatus.Existing, retry.Status);
            Assert.Equal(CleanupStatus.Owed, remaining.Status);
            Assert.Equal(CleanupStatus.Done, removed.Status);
            Assert.Equal(CleanupStatus.Existing, again.Status);
            Assert.Equal(CleanupStatus.Refused, unknown.Status);
            Assert.Equal(SourceStatus.Opened, opened.Status);
            Assert.Equal(retry.Manifest.Reference.ManifestDigest, opened.Manifest.Reference.ManifestDigest);
            Assert.True(point.Pin.Revision > opened.Manifest.Reference.InventoryRevision);
            Assert.Empty(Cleanup(offer, point.Pin));
            Assert.Equal(retry.Manifest.Reference.ManifestDigest, point.Summary.SealedManifestDigest);
        }

        [Fact]
        public void SealEvidenceSource_AnswersExpiredAndSealsNothing_WhenTheCutLapsesRightAfterTheHistoryRead()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            long log = _box.LogLength;
            _box.History.AfterRead = () => _box.Clock.Advance(TimeSpan.FromSeconds(31));

            SealAnswer lapsed = Seal(offer);
            _box.History.AfterRead = null;
            long logAfter = _box.LogLength;
            SealAnswer sealedAnswer = Seal(offer);

            Assert.Equal(SealStatus.Expired, lapsed.Status);
            Assert.Equal(log, logAfter);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
        }

        [Fact]
        public void SealEvidenceSource_AnswersStaleAuthorityAndSealsNothing_ForAGrantThatIsNotCurrent()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            long log = _box.LogLength;
            var relabelled = new WriterGrant(_box.Binding, "live-holder", 3, "fence-3", GrantPurpose.Recovery);
            File.WriteAllBytes(_box.PayloadPath("item-9-r9"), new byte[] { 9 });

            SealAnswer stale = Seal(offer, grant: relabelled);
            long logAfter = _box.LogLength;
            bool leftoverKeptByTheStaleGrant = File.Exists(_box.PayloadPath("item-9-r9"));
            SealAnswer current = Seal(offer);

            Assert.Equal(SealStatus.StaleAuthority, stale.Status);
            Assert.Equal(log, logAfter);
            Assert.True(leftoverKeptByTheStaleGrant, "a superseded grant removed a payload file");
            Assert.Equal(SealStatus.Sealed, current.Status);
            Assert.False(File.Exists(_box.PayloadPath("item-9-r9")));
        }

        [Fact]
        public void OpenSource_AnswersNotSealed_BeforeTheSeal()
        {
            EvidenceInventoryOffer offer = Captured();

            SourceAnswer answer = Open(offer, new string('a', 64));

            Assert.Equal(SourceStatus.NotSealed, answer.Status);
            Assert.Null(answer.Manifest);
        }

        [Fact]
        public void SealEvidenceSource_AnswersExisting_WhenAnotherCompositionSealedWhileItsOwnReadFoundTheSourceChanging()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            EvidenceInventoryOffer rival = _box.Compose();
            SealAnswer rivalSeal = null;
            _box.History.Status = ReadExecutionStatus.Changing;
            _box.History.AfterRead = () =>
            {
                _box.History.AfterRead = null;
                _box.History.Status = ReadExecutionStatus.Ready;
                rivalSeal = Seal(rival);
            };

            SealAnswer meanwhile = Seal(offer);

            Assert.Equal(SealStatus.Sealed, rivalSeal.Status);
            Assert.Equal(SealStatus.Existing, meanwhile.Status);
            Assert.Equal(rivalSeal.Manifest.Reference.ManifestDigest, meanwhile.Manifest.Reference.ManifestDigest);
        }

        private static CommandFact SoftFailure(int n, ContinuationKind continuation, int count)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + n, n, CommandIntent.ActivateTarget, "click", "#go", null, "s-1", "digest", WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(new CommandReference(MaintainsEvidenceInventorySetup.ExecutionId, "adm-" + n, n), meaning, EffectiveClassification.ContinuationPermitted, MaintainsEvidenceInventorySetup.Time(20 + n), n);
            var result = new ObjectiveResult(ObjectiveResultKind.Failed, new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray<ResultPoll>.Empty, null, MaintainsEvidenceInventorySetup.Time(30 + n), false, true, TimeSpan.FromSeconds(1), MaintainsEvidenceInventorySetup.Time(40 + n)));
            return new CommandFact(admission, CommandStage.Completed, null, result, UncertaintyKind.None, null, continuation, count, n);
        }

        [Fact]
        public void SealEvidenceSource_ClassesCountedSoftFailuresByTheSnapshotsOwnFrozenMaximum()
        {
            Terminated(TerminalOutcome.Failed);
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuationThreshold));
            PolicyTerms terms = MaintainsEvidenceInventorySetup.Terms();
            _box.History.Policy = MaintainsEvidenceInventorySetup.Resolved(new PolicyTerms(terms.SchemaVersion, obligations, terms.Capture, terms.Video, terms.Admission));
            _box.History.Settings = new LifecycleSettings(TimeSpan.FromMinutes(20), true, 1, true);
            _box.History.Commands = ImmutableArray.Create(SoftFailure(1, ContinuationKind.Continue, 1), SoftFailure(2, ContinuationKind.Stop, 2));
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);

            SealAnswer sealedAnswer = Seal(offer);

            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            ImmutableArray<TriggerFact> triggers = Triggers(offer, sealedAnswer.Manifest);
            Assert.Equal(new[] { TriggerClass.ContinuedFailure, TriggerClass.ContinuationThreshold }, triggers.Select(t => t.TriggerClass));
            Assert.Equal(new ContinuationKind?[] { ContinuationKind.Continue, ContinuationKind.Stop }, triggers.Select(t => t.Continuation));
        }

        [Fact]
        public void SealEvidenceSource_SealsNothing_WhileTheSnapshotCarriesNoFrozenLifecycleSettings()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            long log = _box.LogLength;
            _box.History.Settings = null;

            SealAnswer missing = Seal(offer);

            Assert.Equal(SealStatus.NotReady, missing.Status);
            Assert.Equal(new[] { SealNotReadyReason.SourceUnread }, missing.NotReady);
            Assert.Equal(log, _box.LogLength);
        }

        // [Constraint] true when the seal opened `path` while an oplock was held on it.
        private bool SealOpened(EvidenceInventoryOffer offer, string path, out SealAnswer answer)
        {
            FileOpenOplock oplock = FileOpenOplock.Open(path);
            Task<SealAnswer> task = null;
            Exception primary = null;
            bool opened = false;
            try
            {
                task = Task.Factory.StartNew(() => Seal(offer), TaskCreationOptions.LongRunning);
                opened = oplock.WaitBreak(TimeSpan.FromSeconds(3));
            }
            catch (Exception e) { primary = e; throw; }
            finally { HeldRelease.End(oplock, Watchdog, primary, task); }
            answer = task.Result;
            return opened;
        }

        [Fact]
        public void SealEvidenceSource_ReadsNoPayload_WhileTheSnapshotCarriesNoFrozenSettings_AndReadsItOnceItDoes()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            string payload = _box.PayloadPath(Items(offer).Single().Item.Generation);
            SealAnswer missing;
            SealAnswer present;

            _box.History.Settings = null;
            bool readWithout = SealOpened(offer, payload, out missing);
            _box.History.Settings = new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false);
            bool readWith = SealOpened(offer, payload, out present);

            Assert.Equal(SealStatus.NotReady, missing.Status);
            Assert.False(readWithout, "the seal read a payload without frozen settings");
            Assert.Equal(SealStatus.Sealed, present.Status);
            Assert.True(readWith, "the seal never read the payload");
        }

        [Fact]
        public void TheSeal_KeepsALifecycleFactsSession_ThroughOpenSource_FromAFreshComposition()
        {
            Terminated();
            var session = new ObservedSession("browser-session-7", 2);
            _box.History.Events = ImmutableArray.Create(new LifecycleFact("loss-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null, null, MaintainsEvidenceInventorySetup.Time(60), null, null, OwnClosureScope.None, null, session, null, 6));
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);

            SealAnswer sealedAnswer = Seal(offer);
            EvidenceInventoryOffer fresh = _box.Compose();
            SourceAnswer opened = Open(fresh, sealedAnswer.Manifest.Reference.ManifestDigest);

            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Equal(SourceStatus.Opened, opened.Status);
            ObservedSession kept = EvidenceSelections.SourceRows(fresh.Read, opened.Manifest,
                SealedSourceList.Lifecycle, page => page.Lifecycle, _box.Cut()).Single().Session;
            Assert.Equal("browser-session-7", kept.SessionId);
            Assert.Equal(2, kept.Occurrence);
            Assert.Equal(sealedAnswer.Manifest.Reference.ManifestDigest, opened.Manifest.Reference.ManifestDigest);
        }

        // [Constraint] CommandFact.Observations through the sealed copy: an Uncertain command's own observations (a
        //   missing array, an observed empty one, a false poll) are sealed with the execution and read back unchanged
        //   by OpenSource from a fresh composition; the record's facts are copied, never recomputed.
        [Fact]
        public void TheSeal_KeepsAnUncertainCommandsObservations_ThroughOpenSource_FromAFreshComposition()
        {
            Terminated();
            var meaning = new ProtectedCommandMeaning("authored-1", 1, CommandIntent.ActivateTarget, "click", "#go", null, "s-1", "digest", WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(new CommandReference(MaintainsEvidenceInventorySetup.ExecutionId, "adm-1", 1), meaning, EffectiveClassification.Blocking, MaintainsEvidenceInventorySetup.Time(20), 2);
            var returned = new CommandObservations("lost-reply", default(ImmutableArray<CommandDetail>), ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Interrupted,
                ImmutableArray.Create(new ResultPoll(0, false, MaintainsEvidenceInventorySetup.Time(23))), null, MaintainsEvidenceInventorySetup.Time(21), true, false, TimeSpan.FromSeconds(2), MaintainsEvidenceInventorySetup.Time(24));
            _box.History.Commands = ImmutableArray.Create(new CommandFact(admission, CommandStage.Uncertain, new EffectIssuance("attempt-1", EffectReason.First, null, 3), null, UncertaintyKind.CompletionUnobserved, returned, ContinuationKind.Continue, 0, 4));
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);

            SealAnswer sealedAnswer = Seal(offer);
            EvidenceInventoryOffer fresh = _box.Compose();
            SourceAnswer opened = Open(fresh, sealedAnswer.Manifest.Reference.ManifestDigest);

            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Equal(SourceStatus.Opened, opened.Status);
            CommandFact command = EvidenceSelections.SourceRows(fresh.Read, opened.Manifest,
                SealedSourceList.Commands, page => page.Commands, _box.Cut()).Single();
            CommandObservations kept = command.Observations;
            Assert.NotNull(kept);
            Assert.Equal("lost-reply", kept.ProviderCode);
            Assert.True(kept.Details.IsDefault);
            Assert.False(kept.Diagnostics.IsDefault);
            Assert.Empty(kept.Diagnostics);
            Assert.Equal(DiagnosticsCollection.Interrupted, kept.DiagnosticsCollection);
            Assert.False(kept.Polls.Single().Satisfied);
            Assert.Equal(MaintainsEvidenceInventorySetup.Time(23).ReceiptTick, kept.Polls.Single().Observed.ReceiptTick);
            Assert.Null(kept.Session);
            Assert.Equal(MaintainsEvidenceInventorySetup.Time(21).ReceiptTick, kept.EffectStarted.ReceiptTick);
            Assert.True(kept.EffectObserved);
            Assert.False(kept.CompletionObserved);
            Assert.Equal(TimeSpan.FromSeconds(2), kept.Elapsed);
            Assert.Equal(MaintainsEvidenceInventorySetup.Time(24).ReceiptTick, kept.Observed.ReceiptTick);
            Assert.Null(command.Result);
            Assert.Equal(sealedAnswer.Manifest.Reference.ManifestDigest, opened.Manifest.Reference.ManifestDigest);
        }

        [Fact]
        public void SealEvidenceSource_IsRefusedConflict_ForASnapshotNamingAnotherTerminal_EvenWithoutFrozenSettings()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            long log = _box.LogLength;
            Terminated(identity: "terminal-2");
            _box.History.Settings = null;

            SealAnswer other = Seal(offer);

            Assert.Equal(SealStatus.Refused, other.Status);
            Assert.Equal(EvidenceRefusal.Conflict, other.Refusal);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void BindHandoffAndSeal_KeepTheHistoryPortsOwnExpiredAndCancelled()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            long log = _box.LogLength;

            _box.History.Status = ReadExecutionStatus.Expired;
            HandoffAnswer bindExpired = Bind(offer);
            _box.History.Status = ReadExecutionStatus.Cancelled;
            HandoffAnswer bindCancelled = Bind(offer);
            long logUnbound = _box.LogLength;
            _box.History.Status = ReadExecutionStatus.Ready;
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            long logBound = _box.LogLength;
            _box.History.Status = ReadExecutionStatus.Expired;
            SealAnswer sealExpired = Seal(offer);
            _box.History.Status = ReadExecutionStatus.Cancelled;
            SealAnswer sealCancelled = Seal(offer);

            Assert.Equal(HandoffStatus.Expired, bindExpired.Status);
            Assert.Equal(HandoffStatus.Cancelled, bindCancelled.Status);
            Assert.Equal(log, logUnbound);
            Assert.Equal(SealStatus.Expired, sealExpired.Status);
            Assert.Equal(SealStatus.Cancelled, sealCancelled.Status);
            Assert.Empty(sealExpired.NotReady);
            Assert.Equal(logBound, _box.LogLength);
        }

        [Fact]
        public void BindHandoffAndSeal_AnswerCancelled_ForAWithdrawalAfterTheHistoryRead_OrBeforeTheCall()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            HandoffAnswer bind;
            SealAnswer seal;
            SealAnswer early;
            HandoffAnswer earlyBind;
            using (var withdraw = new CancellationTokenSource())
            {
                _box.History.AfterRead = () => withdraw.Cancel();
                bind = offer.Finalization.BindHandoff(new HandoffRequest(_box.Grant, Terminal, true, _box.Cut()), withdraw.Token);
            }
            _box.History.AfterRead = null;
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            using (var withdraw = new CancellationTokenSource())
            {
                _box.History.AfterRead = () => withdraw.Cancel();
                seal = offer.Finalization.SealEvidenceSource(new SealRequest(_box.Grant, _box.Cut()), withdraw.Token);
            }
            _box.History.AfterRead = null;
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                early = offer.Finalization.SealEvidenceSource(new SealRequest(_box.Grant, _box.Cut()), withdrawn.Token);
                earlyBind = offer.Finalization.BindHandoff(new HandoffRequest(_box.Grant, Terminal, true, _box.Cut()), withdrawn.Token);
            }

            Assert.Equal(HandoffStatus.Cancelled, bind.Status);
            Assert.Equal(SealStatus.Cancelled, seal.Status);
            Assert.Equal(SealStatus.Cancelled, early.Status);
            Assert.Equal(HandoffStatus.Cancelled, earlyBind.Status);
        }

        [Fact]
        public void BindHandoff_ARetryOfTheBoundHandoff_IsExisting_WhateverTheHistoryNowAnswers()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            HandoffAnswer bound = Bind(offer);
            Assert.Equal(HandoffStatus.Bound, bound.Status);

            foreach (ReadExecutionStatus status in new[] { ReadExecutionStatus.Changing, ReadExecutionStatus.ExecutionAbsent, ReadExecutionStatus.Unavailable, ReadExecutionStatus.Refused })
            {
                _box.History.Status = status;
                HandoffAnswer retry = Bind(_box.Compose());
                Assert.True(retry.Status == HandoffStatus.Existing, status + " => " + retry.Status);
                Assert.Equal(bound.Handoff.Revision, retry.Handoff.Revision);
            }
        }

        [Fact]
        public void SealEvidenceSource_CarriesARecordedGapIntoTheManifest()
        {
            Terminated();
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, _box.Producer(), _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.RecordGap(new GapRequest(_box.Grant, _box.Producer(), MaintainsEvidenceInventorySetup.Gap("gap-1"), _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);

            SealAnswer sealedAnswer = Seal(offer);

            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Equal("lost", Gaps(offer, sealedAnswer.Manifest).Single(g => g.GapId == "gap-1").Diagnostics);
        }

        [Fact]
        public void SealEvidenceSource_SealsAPayloadOfTheRecordedLengthButOtherBytes_OrLonger_UnavailableAsAMismatch()
        {
            foreach (bool longer in new[] { false, true })
            {
                using (var box = new MaintainsEvidenceInventorySetup())
                {
                    box.History.Terminal = new TerminalSnapshot(Terminal, TerminalOutcome.Succeeded, 3, 7, MaintainsEvidenceInventorySetup.Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
                    box.History.Closure = new CommandRecordingClosure(8, MaintainsEvidenceInventorySetup.Time(80));
                    box.History.Revision = 8;
                    EvidenceInventoryOffer offer = box.Compose();
                    Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(box.Grant, box.Producer(), box.Cut()), CancellationToken.None).Status);
                    Assert.Equal(AcceptStatus.Accepted, offer.Intake.AcceptCandidate(box.Candidate(Frame), CancellationToken.None).Status);
                    Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(box.Grant, box.Producer(), ImmutableArray<EvidenceGap>.Empty, box.Cut()), CancellationToken.None).Status);
                    Assert.Equal(HandoffStatus.Bound, offer.Finalization.BindHandoff(new HandoffRequest(box.Grant, Terminal, true, box.Cut()), CancellationToken.None).Status);
                    ItemSummary item = EvidenceSelections.Items(offer.Read, box.Binding, box.Cut()).Single();
                    byte[] changed = longer ? Frame.Concat(new byte[] { 1, 2, 3 }).ToArray() : (byte[])Frame.Clone();
                    if (!longer) changed[4] = 99;
                    File.WriteAllBytes(box.PayloadPath(item.Item.Generation), changed);

                    SealAnswer sealedAnswer = offer.Finalization.SealEvidenceSource(new SealRequest(box.Grant, box.Cut()), CancellationToken.None);

                    Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
                    Assert.Equal(SealedPayload.Unavailable, EvidenceSelections.SourceRows(offer.Read, sealedAnswer.Manifest,
                        SealedSourceList.Entries, page => page.Entries, box.Cut()).Single().Payload);
                    Assert.Contains(EvidenceSelections.SourceRows(offer.Read, sealedAnswer.Manifest,
                        SealedSourceList.Gaps, page => page.Gaps, box.Cut()),
                        g => g.Kind == GapKind.ExpectedRecordMissing && g.Stage == "ConfirmedMismatch");
                }
            }
        }

        [Fact]
        public void OpenSourceAndRecordCleanup_AnswerExpiredForALapsedCut_AndCancelledForAWithdrawnCall()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer).Status);
            SealAnswer sealedAnswer = Seal(offer);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            string duty = Cleanup(offer).Single().DutyId;
            long log = _box.LogLength;
            MonotonicCut cut = _box.Cut(5);
            _box.Clock.Advance(TimeSpan.FromSeconds(10));

            SourceAnswer sourceLapsed = EvidenceSelections.OpenOnce(offer.Read, _box.Binding,
                sealedAnswer.Manifest.Reference.ManifestDigest, cut, CancellationToken.None);
            CleanupAnswer cleanupLapsed = offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.Removed, cut), CancellationToken.None);
            SourceAnswer sourceWithdrawn;
            CleanupAnswer cleanupWithdrawn;
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                sourceWithdrawn = EvidenceSelections.OpenOnce(offer.Read, _box.Binding,
                    sealedAnswer.Manifest.Reference.ManifestDigest, _box.Cut(), withdrawn.Token);
                cleanupWithdrawn = offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.Removed, _box.Cut()), withdrawn.Token);
            }

            Assert.Equal(SourceStatus.Expired, sourceLapsed.Status);
            Assert.Equal(CleanupStatus.Expired, cleanupLapsed.Status);
            Assert.Equal(SourceStatus.Cancelled, sourceWithdrawn.Status);
            Assert.Equal(CleanupStatus.Cancelled, cleanupWithdrawn.Status);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void SealEvidenceSource_AnswersExisting_ForARivalSealCommittedAfterItsOwnFoundRead()
        {
            Terminated();
            EvidenceInventoryOffer offer = Captured();
            Assert.Equal(HandoffStatus.Bound, Bind(offer, removed: true).Status);
            EvidenceInventoryOffer rival = _box.Compose();
            SealAnswer rivalSeal = null;
            _box.History.AfterRead = () => { _box.History.AfterRead = null; rivalSeal = Seal(rival); };

            SealAnswer meanwhile = Seal(offer);

            Assert.Equal(SealStatus.Sealed, rivalSeal.Status);
            Assert.Equal(SealStatus.Existing, meanwhile.Status);
            Assert.Equal(rivalSeal.Manifest.Reference.ManifestDigest, meanwhile.Manifest.Reference.ManifestDigest);
        }

        // [Constraint] RecordCleanup's EncoderScratch Constraint: a duty whose job may still create scratch stays open.
        [Fact]
        public void RecordCleanup_KeepsAnEncoderScratchDutyOpen_WhileItsJobIsNonTerminal_AndClosesItOnceTerminal()
        {
            var work = new VideoWorkSetup(_box);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), work.Frame(Frame, "frame-1", "w-1"))));
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Processing(job), CancellationToken.None).Status);
            string duty = Cleanup(work.Offer).Single().DutyId;
            long log = _box.LogLength;

            CleanupAnswer whileProcessing = work.Offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.Removed, _box.Cut()), CancellationToken.None);
            CleanupAnswer absentWhileProcessing = work.Offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.AlreadyAbsent, _box.Cut()), CancellationToken.None);
            long logWhileProcessing = _box.LogLength;
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Failed(job, "frames unreadable"), CancellationToken.None).Status);
            CleanupAnswer onceTerminal = work.Offer.Finalization.RecordCleanup(new CleanupRequest(_box.Grant, duty, CleanupOutcome.Removed, _box.Cut()), CancellationToken.None);

            Assert.Equal(CleanupStatus.Refused, whileProcessing.Status);
            Assert.Equal(EvidenceRefusal.Conflict, whileProcessing.Refusal);
            Assert.Equal(CleanupStatus.Refused, absentWhileProcessing.Status);
            Assert.Equal(log, logWhileProcessing);
            Assert.Equal(CleanupStatus.Done, onceTerminal.Status);
            Assert.Empty(Cleanup(work.Offer));
        }
    }
}
