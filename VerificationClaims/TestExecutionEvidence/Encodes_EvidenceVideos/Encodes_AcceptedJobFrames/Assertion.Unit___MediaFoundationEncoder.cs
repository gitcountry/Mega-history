// ◆ The actual MediaFoundationEncoder on real Media Foundation, GDI+ and files: encode, decode back, container
//   timing, input refusals, the owner-thread call protocol and retirement.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Real provider evidence: every encode and decode runs on this host's Media Foundation (software H.264
    //   encoder, MPEG-4 sink, source reader) and GDI+ through the actual encoder; only the payload read is scripted.
    //   Held reads are the deterministic stand-in for a native call that outlives its caller's cut; the call itself is
    //   the encoder's real owner-thread call. Expected timing values are the literal observation, never recomputed.
    public sealed class MediaFoundationEncoderUnitTest : IDisposable
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);
        private readonly EncoderScratchSetup _setup = new EncoderScratchSetup();

        public void Dispose()
        {
            _setup.Dispose();
        }

        // [Constraint] The provider observation EncodeTimeline.Compare relies on: at 4 fps the sink's media timescale
        //   is 4000 and each sample presents at the floored cumulative start (1/4000 s), lasting to the next floored
        //   start.
        [Fact]
        public void Sink_QuantizesCumulativeStartsDownToTheContainerTimescale()
        {
            long[] durations = { 2500000, 3333333, 3333334, 1666667, 10000000, 12345678, 4999999, 250000 };
            var windows = new JobWindow[durations.Length];
            long at = 1000000;
            for (int i = 0; i < durations.Length; i++)
            {
                windows[i] = EncoderScratchSetup.Window("w" + i, at, at + durations[i]);
                at += durations[i] + 777;
            }
            EncodeJob job = _setup.Job("timing", windows);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, durations.Length, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(8, decoded.DecodedFrames);
            Assert.Equal(4000, decoded.TimescaleHz);
            long[] presentation = { 0, 1000, 2333, 3666, 4333, 8333, 13271, 15271 };
            long[] duration = { 1000, 1333, 1333, 667, 4000, 4938, 2000, 100 };
            Assert.Equal(presentation, decoded.Samples.Select(s => s.Presentation).ToArray());
            Assert.Equal(duration, decoded.Samples.Select(s => s.Duration).ToArray());
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), decoded));
            AssertBinding(job.ScratchLocator, decoded.Binding);
        }

        [Fact]
        public void Encode_RealJpegFramesHeldAndGap_FinalizesAndDecodesBack_EveryReadUsesTheJobsBindingAndItems()
        {
            EvidenceReference red = _setup.Image("red", 320, 200, Color.Red);
            EvidenceReference wide = _setup.Image("wide", 640, 300, Color.Green);
            EvidenceReference small = _setup.Image("small", 160, 120, Color.Blue);
            _setup.Evidence.ChunkBytes = 700;
            JobWindow first = EncoderScratchSetup.Window("w1", 1000000, 9000000, EncoderScratchSetup.Frame(red, 2000000, false), EncoderScratchSetup.Frame(wide, 4500000, false), EncoderScratchSetup.Frame(red, 6000000, true));
            JobWindow second = EncoderScratchSetup.Window("w2", 20000000, 26000000, EncoderScratchSetup.Frame(small, 20000000, false));
            EncodeJob job = _setup.Job("frames", first, second);
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(job.Windows);
            Assert.Equal(5, represented.Length);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, represented.Length, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
            Assert.Equal(5, decoded.DecodedFrames);
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(represented, decoded));
            AssertBinding(job.ScratchLocator, decoded.Binding);

            PayloadRequest[] requests = _setup.Evidence.Requests();
            Assert.NotEmpty(requests);
            Assert.All(requests, r => Assert.Same(job.Binding, r.Binding));
            Assert.All(requests, r => Assert.Contains(r.Item.ItemId, new[] { "red", "wide", "small" }));
            Assert.True(requests.Count(r => r.Item.ItemId == "wide") >= 2, "the wide frame was read in more than one chunk");
            foreach (string item in new[] { "red", "wide", "small" })
            {
                long expected = 0;
                foreach (PayloadRequest r in requests.Where(r => r.Item.ItemId == item))
                {
                    if (r.Offset == 0) expected = 0;
                    Assert.Equal(expected, r.Offset);
                    expected = Math.Min(r.Item.Length, expected + 700);
                }
            }
        }

        [Fact]
        public void DecodeBack_TooFewExpected_IsExcessSamples_GarbageIsUndecodable_AbsentOrForeignIsUnavailable()
        {
            EncodeJob job = _setup.Job("excess", EncoderScratchSetup.Window("a", 0, 5000000), EncoderScratchSetup.Window("b", 0, 5000000), EncoderScratchSetup.Window("c", 0, 5000000));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(job).Status);
            DecodeBackOutcome excess = _setup.Encoder.DecodeBack(job.ScratchLocator, 2, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(DecodeBackStatus.ExcessSamples, excess.Status);
            Assert.Equal(TimelineVerdict.ExcessSamples, EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), excess));

            string garbage = _setup.Locator("garbage");
            Directory.CreateDirectory(Path.GetDirectoryName(garbage));
            File.WriteAllBytes(garbage, new byte[] { 0, 0, 0, 16, (byte)'f', (byte)'t', (byte)'y', (byte)'p', 1, 2, 3, 4, 5, 6, 7, 8 });
            Assert.Equal(DecodeBackStatus.Undecodable, _setup.Encoder.DecodeBack(garbage, 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(DecodeBackStatus.Unavailable, _setup.Encoder.DecodeBack(_setup.Locator("absent"), 1, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            string outside = Path.Combine(_setup.Root, "outside.mp4");
            File.Copy(job.ScratchLocator, outside);
            Assert.Equal(DecodeBackStatus.Unavailable, _setup.Encoder.DecodeBack(outside, 3, EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        [Fact]
        public void Begin_ForeignBindingFrameOrLocatorOrUnencodableSize_FailsBeforeAnyReadOrFile()
        {
            EvidenceReference red = _setup.Image("red", 320, 200, Color.Red);
            JobWindow window = EncoderScratchSetup.Window("w1", 0, 5000000, EncoderScratchSetup.Frame(red, 0, false));
            EncodeJob healthy = _setup.Job("healthy", window);
            var foreignBinding = new ExecutionBinding(_setup.Binding.Root, "exec-other", _setup.Binding.ActivationId);
            var foreignItem = new EvidenceReference("exec-other", "red", 1, "g1", red.Length, red.Sha256);
            JobWindow foreignFrame = EncoderScratchSetup.Window("w1", 0, 5000000, EncoderScratchSetup.Frame(foreignItem, 0, false));
            EncodeJob[] refused =
            {
                new EncodeJob(foreignBinding, healthy.Job, healthy.Windows, healthy.Specification, healthy.ScratchLocator),
                new EncodeJob(null, healthy.Job, healthy.Windows, healthy.Specification, healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, ImmutableArray.Create(foreignFrame), healthy.Specification, healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, healthy.Specification, Path.Combine(_setup.Root, "outside.mp4")),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, healthy.Specification, Path.Combine(_setup.Root, "scratch")),
                new EncodeJob(healthy.Binding, healthy.Job, healthy.Windows, new Mega.TestExecutionEvidence.Resolves_EvidenceSettings.VideoSpecification(321, 200, 4, 300000, 50000000, 64, 64000000, 4), healthy.ScratchLocator),
                new EncodeJob(healthy.Binding, healthy.Job, ImmutableArray.Create(EncoderScratchSetup.Window("bad", 500, 100)), healthy.Specification, healthy.ScratchLocator),
            };
            foreach (EncodeJob job in refused)
            {
                IEncodeSession session;
                Assert.Equal(EncodeStatus.Failed, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session));
                Assert.Null(session);
            }
            Assert.Empty(_setup.Evidence.Requests());
            Assert.False(File.Exists(healthy.ScratchLocator));
            Assert.False(File.Exists(Path.Combine(_setup.Root, "outside.mp4")));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(healthy).Status);
        }

        [Fact]
        public void EncodeFor_DefinitiveInputFaults_FailTheSession_StorageUnavailable_OnlyStopsTheSlice()
        {
            EvidenceReference good = _setup.Image("good", 320, 200, Color.White);
            byte[] notJpeg = System.Text.Encoding.ASCII.GetBytes("this is not a jpeg at all");
            _setup.Evidence.Store("text", notJpeg);
            byte[] huge = { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x23, 0x28, 0x23, 0x28, 0x03, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1, 0xFF, 0xD9 };
            _setup.Evidence.Store("huge", huge);
            var cases = new[]
            {
                Tuple.Create("retired", Fault(good, "retired", new PayloadAnswer(PayloadStatus.Retired, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None)), "Retired"),
                Tuple.Create("missing", Fault(good, "missing", new PayloadAnswer(PayloadStatus.Missing, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None)), "Missing"),
                Tuple.Create("expected", Fault(good, "expected", new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.ExpectedDataMissing)), "ExpectedDataMissing"),
                Tuple.Create("mismatch", Fault(good, "mismatch", new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.DigestMismatch)), "DigestMismatch"),
                Tuple.Create("digest", new EvidenceReference(EncoderScratchSetup.Execution, "good", 1, "g1", good.Length, new string('0', 64)), "digest"),
                Tuple.Create("length", new EvidenceReference(EncoderScratchSetup.Execution, "good", 1, "g1", good.Length + 1, good.Sha256), "length"),
                Tuple.Create("text", EncoderScratchSetup.Reference("text", notJpeg), "not a JPEG"),
                Tuple.Create("huge", EncoderScratchSetup.Reference("huge", huge), "dimensions"),
            };
            foreach (Tuple<string, EvidenceReference, string> fault in cases)
            {
                EncodeJob job = _setup.Job("fault-" + fault.Item1, EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(fault.Item2, 0, false)));
                IEncodeSession session;
                Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session));
                EncodeSlice slice = session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
                Assert.True(slice.Status == EncodeStatus.Failed, fault.Item1 + " answered " + slice.Status);
                Assert.Equal(0, slice.FramesWritten);
                EncodeOutcome ended = session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None);
                Assert.Equal(EncodeStatus.Failed, ended.Status);
                Assert.Contains(fault.Item3, ended.Failure);
                Assert.True(ended.Failure.Length <= 256);
            }

            _setup.Evidence.Fault("good", new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.Storage));
            EncodeJob transient = _setup.Job("transient", EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(good, 0, false)));
            IEncodeSession open;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(transient, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out open));
            EncodeSlice stalled = open.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Started, stalled.Status);
            Assert.Equal(0, stalled.FramesWritten);
            Assert.False(stalled.AllFramesWritten);
            _setup.Evidence.Clear("good");
            EncodeSlice healthy = open.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Started, healthy.Status);
            Assert.True(healthy.AllFramesWritten);
            Assert.Equal(EncodeStatus.Finalized, open.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
        }

        [Fact]
        public void HeldNativeCall_CallerCutLapses_IsUnfinished_OthersAreBusy_ThenTheSameJobResumesItsLateCompletion()
        {
            EvidenceReference held = _setup.Image("held", 320, 200, Color.Orange);
            EvidenceReference other = _setup.Image("other", 320, 200, Color.Purple);
            EncodeJob job = _setup.Job("acting", EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(held, 0, false), EncoderScratchSetup.Frame(other, 2500000, false)));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session));
            _setup.Evidence.Hold("held");
            EncodeSlice unfinished = session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Short), CancellationToken.None);
            Assert.Equal(EncodeStatus.Unfinished, unfinished.Status);
            Assert.True(_setup.Evidence.WaitHolding(TimeSpan.FromSeconds(10)));

            IEncodeSession none;
            EncodeJob otherJob = _setup.Job("waiting", EncoderScratchSetup.Window("w", 0, 5000000));
            Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(otherJob, EncoderScratchSetup.Cut(Short), CancellationToken.None, out none));
            var otherAttempt = new ExecutionBinding(_setup.Binding.Root, _setup.Binding.ExecutionId, "activation-2");
            Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(new EncodeJob(otherAttempt, job.Job, job.Windows, job.Specification, job.ScratchLocator), EncoderScratchSetup.Cut(Short), CancellationToken.None, out none));
            Assert.Null(none);
            Assert.Equal(DecodeBackStatus.Busy, _setup.Encoder.DecodeBack(_setup.Locator("waiting"), 1, EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            Assert.False(_setup.Encoder.RemoveScratch(job.ScratchLocator, EncoderScratchSetup.Cut(Short), CancellationToken.None));
            Assert.Equal(EncodeStatus.Unfinished, session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);

            _setup.Evidence.Release();
            EncodeSlice resumed = session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(EncodeStatus.Started, resumed.Status);
            Assert.True(resumed.FramesWritten >= 1);
            IEncodeSession again;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out again));
            Assert.Same(session, again);
            while (!session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Generous), CancellationToken.None).AllFramesWritten) { }
            Assert.Equal(EncodeStatus.Finalized, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Finalized, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            DecodeBackOutcome decoded = _setup.Encoder.DecodeBack(job.ScratchLocator, 2, EncoderScratchSetup.Cut(Generous), CancellationToken.None);
            Assert.Equal(TimelineVerdict.Matches, EncodeTimeline.Compare(EncodeTimeline.Represented(job.Windows), decoded));
            Assert.Equal(EncodeStatus.Finalized, _setup.EncodeWhole(otherJob).Status);
        }

        [Fact]
        public void Retire_WhileACallActs_IsOwedWithTheActingJob_RetiredOnlyAfterItReturned_ThenRefusesWork()
        {
            EvidenceReference held = _setup.Image("held", 320, 200, Color.Orange);
            EncodeJob job = _setup.Job("retiring", EncoderScratchSetup.Window("w", 0, 5000000, EncoderScratchSetup.Frame(held, 0, false)));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session));
            _setup.Evidence.Hold("held");
            Assert.Equal(EncodeStatus.Unfinished, session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            Assert.True(_setup.Evidence.WaitHolding(TimeSpan.FromSeconds(10)));
            EncoderRetirement owed = _setup.Encoder.Retire(EncoderScratchSetup.Cut(Short), CancellationToken.None);
            Assert.Equal(EncoderRetirementStatus.Owed, owed.Status);
            Assert.Same(job.Job, owed.Acting);
            IEncodeSession none;
            Assert.Equal(EncodeStatus.Busy, _setup.Encoder.Begin(_setup.Job("late", EncoderScratchSetup.Window("w", 0, 5000000)), EncoderScratchSetup.Cut(Short), CancellationToken.None, out none));

            _setup.Evidence.Release();
            Assert.Equal(EncoderRetirementStatus.Retired, _setup.Encoder.Retire(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Busy, session.EncodeFor(TimeSpan.FromSeconds(5), EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            Assert.Equal(EncoderRetirementStatus.Retired, _setup.Encoder.Retire(EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
        }

        [Fact]
        public void Retire_Unused_RetiresAtOnce_WithoutANativeContext_AndRefusesLaterWork()
        {
            var unused = new MediaFoundationEncoder(Path.Combine(_setup.Root, "scratch"), _setup.Evidence, TimeProvider.System);
            Assert.Equal(EncoderRetirementStatus.Retired, unused.Retire(EncoderScratchSetup.Cut(Short), CancellationToken.None).Status);
            IEncodeSession none;
            Assert.Equal(EncodeStatus.Busy, unused.Begin(_setup.Job("after", EncoderScratchSetup.Window("w", 0, 5000000)), EncoderScratchSetup.Cut(Short), CancellationToken.None, out none));
            Assert.False(File.Exists(_setup.Locator("after")));
        }

        [Fact]
        public void Abandon_LeavesItsPartialScratch_RemoveScratchRemovesOnlyThatLocator()
        {
            EncodeJob job = _setup.Job("abandoned", EncoderScratchSetup.Window("a", 0, 5000000), EncoderScratchSetup.Window("b", 0, 5000000));
            IEncodeSession session;
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(job, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session));
            Assert.False(_setup.Encoder.RemoveScratch(job.ScratchLocator, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.Equal(EncodeStatus.Failed, session.Finalize(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.Equal(EncodeStatus.Failed, session.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);

            EncodeJob second = _setup.Job("abandoned-2", EncoderScratchSetup.Window("a", 0, 5000000), EncoderScratchSetup.Window("b", 0, 5000000));
            Assert.Equal(EncodeStatus.Started, _setup.Encoder.Begin(second, EncoderScratchSetup.Cut(Generous), CancellationToken.None, out session));
            Assert.Equal(EncodeStatus.Abandoned, session.Abandon(EncoderScratchSetup.Cut(Generous), CancellationToken.None).Status);
            Assert.True(File.Exists(second.ScratchLocator));
            string sibling = _setup.Locator("sibling");
            File.WriteAllText(sibling, "another job's scratch");
            string outside = Path.Combine(_setup.Root, "outside.mp4");
            File.WriteAllText(outside, "not scratch");

            Assert.True(_setup.Encoder.RemoveScratch(second.ScratchLocator, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.False(File.Exists(second.ScratchLocator));
            Assert.True(_setup.Encoder.RemoveScratch(second.ScratchLocator, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.False(_setup.Encoder.RemoveScratch(outside, EncoderScratchSetup.Cut(Generous), CancellationToken.None));
            Assert.True(File.Exists(sibling));
            Assert.True(File.Exists(outside));
        }

        private EvidenceReference Fault(EvidenceReference like, string itemId, PayloadAnswer answer)
        {
            _setup.Evidence.Fault(itemId, answer);
            return new EvidenceReference(like.ExecutionId, itemId, like.InventoryRevision, like.Generation, like.Length, like.Sha256);
        }

        private static void AssertBinding(string locator, ContentBinding binding)
        {
            byte[] file = File.ReadAllBytes(locator);
            Assert.NotNull(binding);
            Assert.Equal(file.LongLength, binding.Length);
            using (var sha = new SHA256Managed())
                Assert.Equal(EncoderScratchSetup.Hex(sha.ComputeHash(file)), binding.Sha256);
        }
    }
}
