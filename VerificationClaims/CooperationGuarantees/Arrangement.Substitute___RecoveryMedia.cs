//◆ Write known bytes where the real WorkFiles named the scratch, and answer this host's own identity and clock.
//◆ Best-known arts: controlled producer at one seam; real artefact under test; explicit substitution boundary.
//◇ Minimal sufficiency: one produced file and two read-only facts; no frame is decoded and no encoder runs.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ What is real here: the scratch locator the production WorkFiles named, the file this producer actually
    //◆  writes at it, and the content binding of exactly those bytes. The real no-replace publication then moves
    //◆  that real file, so what recovery records names bytes that genuinely stand on disk.
    //◆ What is NOT real: the encode. No frame is read and no media timeline is produced. The eight bytes it
    //◆  writes are NOT an MP4 and are no claim to be one: nothing here decodes, frames or qualifies them, and
    //◆  a Verified answer certifies only that these known bytes were written where the encoder's output would
    //◆  go. Encoder capacity, per-attempt native exclusion and native tails are all outside this substitute.
    internal sealed class ControlledEncoder : IVideoProcessing
    {
        private readonly byte[] _bytes;

        internal ControlledEncoder(byte[] bytes) { _bytes = bytes; }

        //◆ The exact scratch locators this producer was asked to write, in order.
        internal System.Collections.Generic.IList<string> Wrote { get; } =
            new System.Collections.Generic.List<string>();

        internal int Verifications { get; private set; }

        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            if (request == null || string.IsNullOrEmpty(request.ScratchLocator))
                return new VideoProcessingAnswer(VideoProcessingStatus.Refused, null, VideoPendingReason.None,
                    null, null);
            File.WriteAllBytes(request.ScratchLocator, _bytes);
            this.Wrote.Add(request.ScratchLocator);
            return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                new VerifiedVideoCandidate(request.ScratchLocator, Binding(_bytes)), VideoPendingReason.None,
                null, null);
        }

        //◆ Not reached by a job this producer completes in its own pass; it exists so an unexpected resume is
        //◆  visible as a count rather than silently answered.
        public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
            CancellationToken cancellation)
        {
            this.Verifications++;
            return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null, VideoPendingReason.Unknown,
                null, null);
        }

        internal static ContentBinding Binding(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var text = new char[hash.Length * 2];
                const string digits = "0123456789abcdef";
                for (int i = 0; i < hash.Length; i++)
                {
                    text[2 * i] = digits[hash[i] >> 4];
                    text[2 * i + 1] = digits[hash[i] & 0xF];
                }
                return new ContentBinding(bytes.Length, new string(text));
            }
        }
    }

    //◆ This host process's own identity for one scope, as the process reader would answer it. It launches,
    //◆  adopts and retires nothing.
    internal sealed class ControlledProcessRead : IOwnedProcessRead
    {
        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return new OwnedMembers(new ProcessRef(
                System.Diagnostics.Process.GetCurrentProcess().Id,
                new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero), scope),
                ImmutableArray<ProcessRef>.Empty);
        }
    }

    //◆ One clock reading in this test's own named domain, so a fact this worker authors carries a persisted
    //◆  observation of its own rather than an absent one.
    internal sealed class ControlledHostClock : IHostObservation
    {
        public ClockReading ReadClock()
        {
            DateTimeOffset now = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
            return new ClockReading(1000L, new ObservationTime("mega-clock-coop-recovery", false, 0, 9000000L,
                Disposition.Observed, now, now, TimeShape.Point, TimeSpan.FromTicks(1)));
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            throw new InvalidOperationException("recovery observes no foreign process in this claim");
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("recovery samples no machine in this claim");
        }
    }
}
