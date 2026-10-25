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
    //   owed. The seal is owed and not claimed here, and this is the intake path of M2, not full M2.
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

        private EvidenceSnapshot Read(EvidenceInventoryOffer inventory, ExecutionBinding binding)
        {
            EvidenceAnswer read = inventory.Read.ReadEvidence(new ReadEvidenceRequest(binding, null, _setup.Cut()), CancellationToken.None);
            Assert.Equal(EvidenceReadStatus.Found, read.Status);
            return read.Snapshot;
        }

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
            EvidenceSnapshot snapshot = Read(restarted, binding);
            PayloadAnswer payload = restarted.Read.ReadPayload(new PayloadRequest(binding, accepted.Item, 0, jpeg.Length, _setup.Cut()), CancellationToken.None);
            Assert.Single(snapshot.Items);
            Assert.Equal(accepted.Item.ItemId, snapshot.Items[0].Item.ItemId);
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
            EvidenceSnapshot refusedState = Read(inventory, binding);
            AcceptAnswer intact = inventory.Intake.AcceptCandidate(Candidate(live, jpeg, "frame-3"), CancellationToken.None);

            Assert.Equal(AcceptStatus.Refused, cut.Status);
            Assert.Equal(EvidenceRefusal.QualificationRefused, cut.Refusal);
            Assert.Equal(CandidateRejection.Truncated, cut.Rejection);
            Assert.Equal(AcceptStatus.Refused, foreign.Status);
            Assert.Equal(EvidenceRefusal.QualificationRefused, foreign.Refusal);
            Assert.Equal(CandidateRejection.Malformed, foreign.Rejection);
            Assert.Equal(0, afterRefusals);
            Assert.Empty(refusedState.Items);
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
            Assert.Equal(2, Read(inventory, binding).Items.Length);
            Assert.Equal(2, _setup.PayloadCount(binding));

            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, live));
            AcceptAnswer ended = inventory.Intake.AcceptCandidate(Candidate(live, CapturedImages.Jpeg(320, 200, 200), "frame-3"), CancellationToken.None);
            Assert.Equal(AcceptStatus.StaleAuthority, ended.Status);
            Assert.Equal(2, Read(inventory, binding).Items.Length);
            Assert.Equal(2, _setup.PayloadCount(binding));
        }

        [Fact]
        public void TwoExecutions_ProgressIndependently_WhileOnesInventoryHeadIsStalled()
        {
            ExecutionBinding stalled = _setup.Binding("exec-stalled");
            ExecutionBinding other = _setup.Binding("exec-other");
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            WriterGrant stalledGrant = _setup.Acquire(writer, stalled);
            WriterGrant otherGrant = _setup.Acquire(writer, other);
            EvidenceInventoryOffer stalledInventory = _setup.ComposeInventory(stalled, writer.WriteTail);
            EvidenceInventoryOffer otherInventory = _setup.ComposeInventory(other, writer.WriteTail);
            Register(stalledInventory, stalledGrant);
            Register(otherInventory, otherGrant);
            MonotonicCut stalledCut = _setup.Cut(60);

            Task<AcceptAnswer> held = null;
            Exception primary = null;
            FileOpenOplock oplock = FileOpenOplock.Open(Path.Combine(_setup.Folder(stalled), "head"));
            try
            {
                held = Task.Factory.StartNew(() => stalledInventory.Intake.AcceptCandidate(Candidate(stalledGrant, CapturedImages.Jpeg(320, 200, 10), "frame-1", stalledCut), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the stalled execution's write never reached its head");
                AcceptAnswer progressed = otherInventory.Intake.AcceptCandidate(Candidate(otherGrant, CapturedImages.Jpeg(320, 200, 150), "frame-1"), CancellationToken.None);
                Assert.Equal(AcceptStatus.Accepted, progressed.Status);
                Assert.False(held.IsCompleted);
            }
            catch (Exception e) { primary = e; throw; }
            finally { HeldRelease.End(oplock, Watchdog, primary, held); }
            Assert.Equal(AcceptStatus.Accepted, held.Result.Status);
            Assert.Single(Read(stalledInventory, stalled).Items);
            Assert.Single(Read(otherInventory, other).Items);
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
    }
}
