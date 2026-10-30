// ◆ M2 Pair: the inventory's use of the qualification it receives, with the actual Qualifies_EvidenceBytes box, the
//   actual SingleExecutionWriter authority and the actual inventory store on one owned root, over real JPEG bytes.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] REQ-011/029/034: a real JPEG produced by the platform encoder is qualified by the real qualifier and
    //   committed under a real grant; refusals come from the real qualifier's reading of real bytes; settlement and
    //   staleness come from the real authority. No stand-in answers on this edge; the execution read that supplies the
    //   frozen terms is the one disclosed neighbour stand-in, so the real execution-record join for the terms stays
    //   owed. The zero-video handoff and seal are bound and sealed through the real authority here (the stand-in
    //   supplies the terminal and closure); full M2 still needs that real join, the resource series and real kills.
    public sealed class Qualifies_EvidenceBytesPairTest : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly EvidenceInventoryPairSetup _setup = new EvidenceInventoryPairSetup();

        public void Dispose() { _setup.Dispose(); }

        private static string Sha(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes); }
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        private static ProducerRef Producer(ExecutionBinding binding) { return new ProducerRef(binding.ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, 1); }

        private CandidateRequest Candidate(WriterGrant grant, byte[] bytes, string occurrenceId, MonotonicCut? cut = null)
        {
            ExecutionBinding binding = grant.Binding;
            var occurrence = new SourceOccurrence(occurrenceId, new ObservedSession("s-1", 1), MaintainsEvidenceInventorySetup.Time(10), false, new ContentBinding(bytes.Length, Sha(bytes)));
            var use = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, new CommandReference(binding.ExecutionId, "adm-3", 3), "w-1", TriggerClass.BlockingFailure);
            return new CandidateRequest(grant, Producer(binding), ImmutableArray.Create(bytes), CandidateKind.Jpeg, occurrence, use, cut ?? _setup.Cut());
        }

        private void Register(EvidenceInventoryOffer inventory, WriterGrant grant)
        {
            Assert.Equal(ProducerStatus.Registered, inventory.Intake.RegisterProducer(new RegisterProducerRequest(grant, Producer(grant.Binding), _setup.Cut()), CancellationToken.None).Status);
        }

        private ImmutableArray<ItemSummary> Items(EvidenceInventoryOffer inventory, ExecutionBinding binding)
        { return EvidenceSelections.Items(inventory.Read, binding, _setup.Cut()); }

        // [Constraint] the inventory persists the qualification's RuleId in its committed log as a framed text: a
        //   presence byte, the UTF-16 length as a little-endian int32 and the code units. The framed match holds only
        //   for that exact text, so a longer or prefixed text does not pass.
        private bool LogHoldsExactly(ExecutionBinding binding, string text)
        {
            byte[] log = File.ReadAllBytes(Path.Combine(_setup.Folder(binding), "log"));
            byte[] units = Encoding.Unicode.GetBytes(text);
            byte[] wanted = new byte[5 + units.Length];
            wanted[0] = 1;
            BitConverter.GetBytes(text.Length).CopyTo(wanted, 1);
            units.CopyTo(wanted, 5);
            for (int i = 0; i + wanted.Length <= log.Length; i++)
            {
                int j = 0;
                while (j < wanted.Length && log[i + j] == wanted[j]) j++;
                if (j == wanted.Length) return true;
            }
            return false;
        }

        [Fact]
        public void AcceptCandidate_CommitsARealJpegQualifiedByTheRealQualifier_AndAFreshCompositionReadsItsExactBytes()
        {
            ExecutionBinding binding = _setup.Binding("exec-m2");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant live = _setup.Acquire(writer, binding);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, writer.WriteTail);
            Register(inventory, live);
            byte[] jpeg = CapturedImages.Jpeg(320, 200);

            AcceptAnswer accepted = inventory.Intake.AcceptCandidate(Candidate(live, jpeg, "frame-1"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, accepted.Status);
            Assert.Equal(jpeg.Length, accepted.Item.Length);
            Assert.Equal(Sha(jpeg), accepted.Item.Sha256);
            Assert.True(LogHoldsExactly(binding, RepresentationRules.JpegV1RuleId), "the committed record does not carry the returned RuleId exactly");
            Assert.False(LogHoldsExactly(binding, RepresentationRules.JpegV1RuleId + "x"));
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, live));

            SingleExecutionWriterOffer restartedWriter = _setup.ComposeWriter();
            EvidenceInventoryOffer restarted = _setup.ComposeInventory(binding, restartedWriter.WriteTail);
            ImmutableArray<ItemSummary> items = Items(restarted, binding);
            PayloadAnswer payload = restarted.Read.ReadPayload(new PayloadRequest(binding, accepted.Item, 0, jpeg.Length, _setup.Cut()), CancellationToken.None);
            Assert.Single(items);
            Assert.Equal(accepted.Item.ItemId, items[0].Item.ItemId);
            Assert.Equal(PayloadStatus.Bytes, payload.Status);
            Assert.Equal(jpeg, payload.Bytes.ToArray());
            long log = new FileInfo(Path.Combine(_setup.Folder(binding), "log")).Length;
            Assert.Equal(AcceptStatus.StaleAuthority, restarted.Intake.AcceptCandidate(Candidate(live, CapturedImages.Jpeg(320, 200, 90), "frame-2"), CancellationToken.None).Status);
            Assert.Equal(AcceptStatus.Existing, restarted.Intake.AcceptCandidate(Candidate(live, jpeg, "frame-1"), CancellationToken.None).Status);
            Assert.Equal(1, _setup.PayloadCount(binding));
            Assert.Equal(log, new FileInfo(Path.Combine(_setup.Folder(binding), "log")).Length);
        }

        [Fact]
        public void AcceptCandidate_RefusesARealJpegOneColumnBeyondTheFrozenWidth_AndAcceptsOneExactlyAtIt()
        {
            ExecutionBinding binding = _setup.Binding("exec-bound");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant live = _setup.Acquire(writer, binding);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, writer.WriteTail);
            Register(inventory, live);

            AcceptAnswer beyond = inventory.Intake.AcceptCandidate(Candidate(live, CapturedImages.Jpeg(961, 600), "frame-1"), CancellationToken.None);
            int afterRefusal = _setup.PayloadCount(binding);
            AcceptAnswer atBound = inventory.Intake.AcceptCandidate(Candidate(live, CapturedImages.Jpeg(960, 600), "frame-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, beyond.Status);
            Assert.Equal(EvidenceRefusal.QualificationRefused, beyond.Refusal);
            Assert.Equal(CandidateRejection.OverBound, beyond.Rejection);
            Assert.Equal(0, afterRefusal);
            Assert.Equal(AcceptStatus.Accepted, atBound.Status);
            Assert.Equal(1, _setup.PayloadCount(binding));
        }

        [Fact]
        public void AcceptCandidate_AcceptsNothing_WhenTheRealQualifierRefusesTruncatedOrForeignBytes_AndAcceptsTheIntactJpeg()
        {
            ExecutionBinding binding = _setup.Binding("exec-refused");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant live = _setup.Acquire(writer, binding);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, writer.WriteTail);
            Register(inventory, live);
            byte[] jpeg = CapturedImages.Jpeg(320, 200);
            byte[] truncated = new byte[jpeg.Length - 2];
            Array.Copy(jpeg, truncated, truncated.Length);
            byte[] png = CapturedImages.Png(320, 200);

            AcceptAnswer cut = inventory.Intake.AcceptCandidate(Candidate(live, truncated, "frame-1"), CancellationToken.None);
            AcceptAnswer foreign = inventory.Intake.AcceptCandidate(Candidate(live, png, "frame-2"), CancellationToken.None);
            int afterRefusals = _setup.PayloadCount(binding);
            ImmutableArray<ItemSummary> refusedItems = Items(inventory, binding);
            AcceptAnswer intact = inventory.Intake.AcceptCandidate(Candidate(live, jpeg, "frame-3"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, cut.Status);
            Assert.Equal(EvidenceRefusal.QualificationRefused, cut.Refusal);
            Assert.Equal(CandidateRejection.Truncated, cut.Rejection);
            Assert.Equal(AcceptStatus.Refused, foreign.Status);
            Assert.Equal(EvidenceRefusal.QualificationRefused, foreign.Refusal);
            Assert.Equal(CandidateRejection.Malformed, foreign.Rejection);
            Assert.Equal(0, afterRefusals);
            Assert.Empty(refusedItems);
            Assert.Equal(AcceptStatus.Accepted, intact.Status);
            Assert.Equal(1, _setup.PayloadCount(binding));
        }

        [Fact]
        public void AnUncertainCommit_IsSettledByReReading_AndAfterTheRealReleaseTheEndedGrantWritesNothing()
        {
            ExecutionBinding binding = _setup.Binding("exec-settle");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant live = _setup.Acquire(writer, binding);
            var forwarding = new ForwardingWriteTail(writer.WriteTail);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, forwarding);
            Register(inventory, live);
            byte[] first = CapturedImages.Jpeg(320, 200, 20);
            byte[] second = CapturedImages.Jpeg(320, 200, 120);

            int published = 0;
            forwarding.AfterGiveBack = n => { if (++published == 2) _setup.Clock.Advance(TimeSpan.FromSeconds(31)); };
            AcceptAnswer late = inventory.Intake.AcceptCandidate(Candidate(live, first, "frame-1"), CancellationToken.None);
            int afterPayload = 0;
            forwarding.AfterGiveBack = n => { if (++afterPayload == 1) _setup.Clock.Advance(TimeSpan.FromSeconds(31)); };
            AcceptAnswer notLanded = inventory.Intake.AcceptCandidate(Candidate(live, second, "frame-2"), CancellationToken.None);
            forwarding.AfterGiveBack = null;
            AcceptAnswer settledLate = inventory.Intake.AcceptCandidate(Candidate(live, first, "frame-1"), CancellationToken.None);
            AcceptAnswer settledNotLanded = inventory.Intake.AcceptCandidate(Candidate(live, second, "frame-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Uncertain, late.Status);
            Assert.Equal(AcceptStatus.Expired, notLanded.Status);
            Assert.Equal(AcceptStatus.Existing, settledLate.Status);
            Assert.Equal(AcceptStatus.Accepted, settledNotLanded.Status);
            Assert.Equal(2, Items(inventory, binding).Length);
            Assert.Equal(2, _setup.PayloadCount(binding));

            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, live));
            AcceptAnswer ended = inventory.Intake.AcceptCandidate(Candidate(live, CapturedImages.Jpeg(320, 200, 200), "frame-3"), CancellationToken.None);
            Assert.Equal(AcceptStatus.StaleAuthority, ended.Status);
            Assert.Equal(2, Items(inventory, binding).Length);
            Assert.Equal(2, _setup.PayloadCount(binding));
        }

        // [Constraint] the stalled execution is held while the shared real authority has admitted its write and before its
        //   head is written; the other execution's write through that same authority is still admitted and accepted.
        [Fact]
        public void TwoExecutions_ProgressIndependently_WhileOnesInventoryHeadIsStalled()
        {
            ExecutionBinding stalled = _setup.Binding("exec-stalled");
            ExecutionBinding other = _setup.Binding("exec-other");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant stalledGrant = _setup.Acquire(writer, stalled);
            WriterGrant otherGrant = _setup.Acquire(writer, other);
            var forwarding = new ForwardingWriteTail(writer.WriteTail);
            EvidenceInventoryOffer stalledInventory = _setup.ComposeInventory(stalled, forwarding);
            EvidenceInventoryOffer otherInventory = _setup.ComposeInventory(other, writer.WriteTail);
            Register(stalledInventory, stalledGrant);
            Register(otherInventory, otherGrant);
            MonotonicCut stalledCut = _setup.Cut(60);

            Task<AcceptAnswer> held = null;
            Exception primary = null;
            using (var admitted = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                forwarding.AfterAdmit = () => { admitted.Set(); release.Wait(Watchdog); };
                try
                {
                    held = Task.Factory.StartNew(() => stalledInventory.Intake.AcceptCandidate(Candidate(stalledGrant, CapturedImages.Jpeg(320, 200, 10), "frame-1", stalledCut), CancellationToken.None), TaskCreationOptions.LongRunning);
                    Assert.True(admitted.Wait(Watchdog), "the stalled execution's write was never admitted by the real authority");
                    AcceptAnswer progressed = otherInventory.Intake.AcceptCandidate(Candidate(otherGrant, CapturedImages.Jpeg(320, 200, 150), "frame-1"), CancellationToken.None);
                    Assert.Equal(AcceptStatus.Accepted, progressed.Status);
                    Assert.False(held.IsCompleted);
                }
                catch (Exception e) { primary = e; throw; }
                finally { forwarding.AfterAdmit = null; HeldRelease.End(release, Watchdog, primary, held); }
            }
            Assert.Equal(AcceptStatus.Accepted, held.Result.Status);
            Assert.Single(Items(stalledInventory, stalled));
            Assert.Single(Items(otherInventory, other));
        }

        [Fact]
        public void AnExactRetry_IsExistingFromTheDurableRecord_WhenTheRealQualifierNoLongerQualifies_WhileNewWorkStillNeedsIt()
        {
            ExecutionBinding binding = _setup.Binding("exec-retry");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant live = _setup.Acquire(writer, binding);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, writer.WriteTail);
            Register(inventory, live);
            byte[] jpeg = CapturedImages.Jpeg(320, 200, 60);
            AcceptAnswer first = inventory.Intake.AcceptCandidate(Candidate(live, jpeg, "frame-1"), CancellationToken.None);
            long log = new FileInfo(Path.Combine(_setup.Folder(binding), "log")).Length;

            Assert.Equal(QualificationRetirement.Retired, _setup.RetireLastQualifier());
            AcceptAnswer retry = inventory.Intake.AcceptCandidate(Candidate(live, jpeg, "frame-1"), CancellationToken.None);
            AcceptAnswer newOccurrence = inventory.Intake.AcceptCandidate(Candidate(live, CapturedImages.Jpeg(320, 200, 61), "frame-2"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(first.Item.ItemId, retry.Item.ItemId);
            Assert.Equal(first.Item.Sha256, retry.Item.Sha256);
            Assert.Equal(AcceptStatus.Unavailable, newOccurrence.Status);
            Assert.Equal(log, new FileInfo(Path.Combine(_setup.Folder(binding), "log")).Length);
            Assert.Equal(1, _setup.PayloadCount(binding));
        }

        private static void Terminated(ScriptedExecutionRead history)
        {
            history.Terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Succeeded, 3, 7, MaintainsEvidenceInventorySetup.Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            history.Closure = new CommandRecordingClosure(8, MaintainsEvidenceInventorySetup.Time(80));
            history.Revision = 8;
        }

        // [Constraint] a real JPEG accepted under `grant`, then its producer retired, so the record is ready to bind.
        private EvidenceReference CapturedAndRetired(EvidenceInventoryOffer inventory, WriterGrant grant, byte[] jpeg)
        {
            Register(inventory, grant);
            AcceptAnswer accepted = inventory.Intake.AcceptCandidate(Candidate(grant, jpeg, "frame-1"), CancellationToken.None);
            Assert.Equal(AcceptStatus.Accepted, accepted.Status);
            Assert.Equal(ProducerStatus.Retired, inventory.Intake.RetireProducer(new RetireProducerRequest(grant, Producer(grant.Binding), ImmutableArray<EvidenceGap>.Empty, _setup.Cut()), CancellationToken.None).Status);
            return accepted.Item;
        }

        private long LogLength(ExecutionBinding binding) { return new FileInfo(Path.Combine(_setup.Folder(binding), "log")).Length; }

        [Fact]
        public void SealEvidenceSource_SealsTheRealJpegUnderARealGrant_AndAFreshCompositionOpensItByDigestWithTheExactBytes()
        {
            ExecutionBinding binding = _setup.Binding("exec-seal");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant live = _setup.Acquire(writer, binding);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, writer.WriteTail, Terminated);
            byte[] jpeg = CapturedImages.Jpeg(320, 200, 70);
            EvidenceReference item = CapturedAndRetired(inventory, live, jpeg);

            HandoffAnswer bound = inventory.Finalization.BindHandoff(new HandoffRequest(live, "terminal-1", true, _setup.Cut()), CancellationToken.None);
            SealAnswer sealedAnswer = inventory.Finalization.SealEvidenceSource(new SealRequest(live, _setup.Cut()), CancellationToken.None);
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, live));

            SingleExecutionWriterOffer restartedWriter = _setup.ComposeWriter();
            EvidenceInventoryOffer restarted = _setup.ComposeInventory(binding, restartedWriter.WriteTail, Terminated);
            SourceAnswer opened = MaintainsEvidenceInventorySetup.Open(restarted.Read, binding,
                sealedAnswer.Manifest.Reference.ManifestDigest, _setup.Cut());
            Assert.Equal(SourceStatus.Opened, opened.Status);
            ManifestEntry entry = EvidenceSelections.SourceRows(restarted.Read, opened.Manifest,
                SealedSourceList.Entries, page => page.Entries, _setup.Cut()).Single();
            PayloadAnswer payload = restarted.Read.ReadPayload(new PayloadRequest(binding, entry.Item, 0, jpeg.Length, _setup.Cut()), CancellationToken.None);
            long log = LogLength(binding);
            SealAnswer endedRetry = restarted.Finalization.SealEvidenceSource(new SealRequest(live, _setup.Cut()), CancellationToken.None);

            Assert.Equal(HandoffStatus.Bound, bound.Status);
            Assert.Equal(live.Epoch, bound.Handoff.BoundEpoch);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Equal(SourceStatus.Opened, opened.Status);
            Assert.Equal(sealedAnswer.Manifest.Reference.ManifestDigest, opened.Manifest.Reference.ManifestDigest);
            Assert.Equal(item.ItemId, entry.Item.ItemId);
            Assert.Equal(Sha(jpeg), entry.Item.Sha256);
            Assert.Equal(SealedPayload.Present, entry.Payload);
            Assert.Equal(jpeg, payload.Bytes.ToArray());
            Assert.Equal(SealStatus.Existing, endedRetry.Status);
            Assert.Equal(sealedAnswer.Manifest.Reference.ManifestDigest, endedRetry.Manifest.Reference.ManifestDigest);
            Assert.Equal(log, LogLength(binding));
        }

        [Fact]
        public void BindHandoffAndSeal_LostAfterTheirRealCommits_AreUncertain_AndAFreshCompositionSettlesThemByReReading()
        {
            ExecutionBinding binding = _setup.Binding("exec-seal-lost");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant live = _setup.Acquire(writer, binding);
            var forwarding = new ForwardingWriteTail(writer.WriteTail);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, forwarding, Terminated);
            CapturedAndRetired(inventory, live, CapturedImages.Jpeg(320, 200, 80));

            forwarding.AfterGiveBack = n => _setup.Clock.Advance(TimeSpan.FromSeconds(31));
            HandoffAnswer lostBinding = inventory.Finalization.BindHandoff(new HandoffRequest(live, "terminal-1", false, _setup.Cut()), CancellationToken.None);
            SealAnswer lostSeal = inventory.Finalization.SealEvidenceSource(new SealRequest(live, _setup.Cut()), CancellationToken.None);
            forwarding.AfterGiveBack = null;
            long log = LogLength(binding);

            SingleExecutionWriterOffer writer2 = _setup.ComposeWriter();
            EvidenceInventoryOffer fresh = _setup.ComposeInventory(binding, writer2.WriteTail, Terminated);
            HandoffAnswer bindingRetry = fresh.Finalization.BindHandoff(new HandoffRequest(live, "terminal-1", false, _setup.Cut()), CancellationToken.None);
            SealAnswer sealRetry = fresh.Finalization.SealEvidenceSource(new SealRequest(live, _setup.Cut()), CancellationToken.None);
            SourceAnswer opened = MaintainsEvidenceInventorySetup.Open(fresh.Read, binding,
                sealRetry.Manifest.Reference.ManifestDigest, _setup.Cut());

            Assert.Equal(HandoffStatus.Uncertain, lostBinding.Status);
            Assert.Equal(SealStatus.Uncertain, lostSeal.Status);
            Assert.Equal(HandoffStatus.Existing, bindingRetry.Status);
            Assert.Equal(SealStatus.Existing, sealRetry.Status);
            Assert.Equal(SourceStatus.Opened, opened.Status);
            Assert.Equal(log, LogLength(binding));
        }

        [Fact]
        public void BindHandoffSealAndCleanup_ByAGrantTheRealAuthorityEnded_WriteNothing_WhileTheSuccessorBindsAndSeals()
        {
            ExecutionBinding binding = _setup.Binding("exec-seal-stale");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant first = _setup.Acquire(writer, binding);
            EvidenceInventoryOffer inventory = _setup.ComposeInventory(binding, writer.WriteTail, Terminated);
            CapturedAndRetired(inventory, first, CapturedImages.Jpeg(320, 200, 90));
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, first));
            WriterGrant successor = _setup.Acquire(writer, binding, "successor-holder");
            long log = LogLength(binding);

            HandoffAnswer staleBinding = inventory.Finalization.BindHandoff(new HandoffRequest(first, "terminal-1", false, _setup.Cut()), CancellationToken.None);
            long logAfterStaleBinding = LogLength(binding);
            HandoffAnswer bound = inventory.Finalization.BindHandoff(new HandoffRequest(successor, "terminal-1", false, _setup.Cut()), CancellationToken.None);
            string duty = EvidenceSelections.Cleanup(inventory.Read, binding, _setup.Cut()).Single().DutyId;
            long logBound = LogLength(binding);
            SealAnswer staleSeal = inventory.Finalization.SealEvidenceSource(new SealRequest(first, _setup.Cut()), CancellationToken.None);
            CleanupAnswer staleCleanup = inventory.Finalization.RecordCleanup(new CleanupRequest(first, duty, CleanupOutcome.Removed, _setup.Cut()), CancellationToken.None);
            long logAfterStale = LogLength(binding);
            SealAnswer sealedAnswer = inventory.Finalization.SealEvidenceSource(new SealRequest(successor, _setup.Cut()), CancellationToken.None);

            Assert.Equal(HandoffStatus.StaleAuthority, staleBinding.Status);
            Assert.Equal(log, logAfterStaleBinding);
            Assert.Equal(HandoffStatus.Bound, bound.Status);
            Assert.Equal(successor.Epoch, bound.Handoff.BoundEpoch);
            Assert.Equal(SealStatus.StaleAuthority, staleSeal.Status);
            Assert.Equal(CleanupStatus.StaleAuthority, staleCleanup.Status);
            Assert.Equal(logBound, logAfterStale);
            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
        }
    }
}
