//◆ Write known bytes where the real WorkFiles named the scratch; answer host identity, clock and departed producer.
//◆ Best-known arts: controlled producer at one seam; real artefact under test; explicit substitution boundary.
//◇ Minimal sufficiency: one produced file and three read-only facts; no frame is decoded and no encoder runs.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;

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
        internal VideoProcessingAnswer Failure { get; set; }

        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            if (request == null || string.IsNullOrEmpty(request.ScratchLocator))
                return new VideoProcessingAnswer(VideoProcessingStatus.Refused, null, VideoPendingReason.None,
                    null, null);
            if (Failure != null) return Failure;
            File.WriteAllBytes(request.ScratchLocator, _bytes);
            this.Wrote.Add(request.ScratchLocator);
            return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                new VerifiedVideoCandidate(request.ScratchLocator, Binding(_bytes)), VideoPendingReason.None,
                null, null);
        }

        //◆ Reached by a pass that has a raw input actually eligible for reclamation against a completed job,
        //◆  and by an unexpected resume. Unavailable is an UNESTABLISHED answer, so it disproves nothing: it
        //◆  neither grants nor withdraws the accepted completion's own authority, and no deletion follows from
        //◆  it. The count is the only claim here — that this confirmation was asked, and how often.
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

    //◇ Lapse at the first monotonic read after the real input disappears, independent of call order.
    internal sealed class LapseAfterInputDeletion : TimeProvider
    {
        private string _input;

        internal bool Lapsed { get; private set; }
        internal void Arm(string input) { _input = input; }

        public override long GetTimestamp()
        {
            if (!Lapsed && _input != null && !File.Exists(_input)) Lapsed = true;
            long now = TimeProvider.System.GetTimestamp();
            return Lapsed ? now + 180L * TimestampFrequency : now;
        }
    }

    //◆ The two global native retirements this unit's own Retire ALWAYS asks, whatever a case's bodies reached:
    //◆  with no encoder session and no decode ever started here, Retired is the truthful standing of both, and
    //◆  the counts are the only claim. Neither ends anything, because neither owns anything in this claim.
    internal sealed class ControlledVideoRetirement : IVideoRetirement
    {
        internal int Retirements { get; private set; }

        public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            this.Retirements++;
            return new VideoRetirement(VideoRetirementStatus.Retired, null, null, null);
        }
    }

    internal sealed class ControlledQualificationRetirement : IQualificationRetirement
    {
        internal int Retirements { get; private set; }

        public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            this.Retirements++;
            return QualificationRetirement.Retired;
        }
    }

    //◆ The media surfaces a case composes without starting any of their native work. Construction requires
    //◆  them because the shipping composition always supplies them, and these cases still claim that the pass
    //◆  folds truthfully and then answers Pending naming the arm it could not finish.
    //◆ So each answers its own UNESTABLISHED standing: never Verified, never Qualified, nothing written,
    //◆  nothing published and no native session started. An unestablished answer cannot make any arm succeed,
    //◆  so it can carry no false green — and it is the same standing a real surface gives when it cannot act.
    //◇ Deliberately NOT a loud refusal: these surfaces ARE reached here. The course's own activation freezes
    //◇ resolved policy terms, so a rebuilt job really does reach the encode request, and a port that threw
    //◇ would fail a claim this composition legitimately makes rather than disclosing anything.
    internal sealed class UnstartedEncoder : IVideoProcessing
    {
        internal int Requests { get; private set; }

        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            this.Requests++;
            return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null, VideoPendingReason.Unknown,
                null, null);
        }

        public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
            CancellationToken cancellation)
        {
            this.Requests++;
            return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null, VideoPendingReason.Unknown,
                null, null);
        }
    }

    internal sealed class UnstartedQualification : IRepresentationQualification
    {
        internal int Requests { get; private set; }

        public QualificationResult QualifyRepresentation(QualificationRequest request,
            CancellationToken cancellation)
        {
            this.Requests++;
            return new QualificationResult(QualificationStatus.Unavailable, null, QualificationRefusal.None);
        }
    }

    //◆ A FIXED controlled worker identity for one scope, not an actual host observation: this named pid and
    //◆  birth, distinct from the scenario's departed host (pid 4120). No OS process is launched or probed.
    internal sealed class ControlledProcessRead : IOwnedProcessRead
    {
        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return new OwnedMembers(new ProcessRef(9211,
                new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero), scope),
                ImmutableArray<ProcessRef>.Empty);
        }
    }

    //◆ One clock reading in this test's own named domain, so a fact this worker authors carries a persisted
    //◆  observation of its own rather than an absent one.
    //◆ And the host's standing of the one producer the course departed: the activation's runtime host, whose
    //◆  exact pid and birth no process on this host holds, so it reads NotPresent, as the real exact-identity
    //◆  reader would answer it. Any other identity is not this claim's and is refused loudly.
    internal sealed class ControlledHostClock : IHostObservation
    {
        private readonly ParticipantIdentity _departed;

        internal ControlledHostClock(ParticipantIdentity departed) { _departed = departed; }

        public ClockReading ReadClock()
        {
            DateTimeOffset now = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
            return new ClockReading(1000L, new ObservationTime("mega-clock-coop-recovery", false, 0, 9000000L,
                Disposition.Observed, now, now, TimeShape.Point, TimeSpan.FromTicks(1)));
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            if (request == null || request.Processes.IsDefault || request.Processes.Length == 0)
                throw new InvalidOperationException("recovery asked an empty process observation in this claim");
            var standings = new ProcessStanding[request.Processes.Length];
            for (int i = 0; i < standings.Length; i++)
            {
                ProcessRef asked = request.Processes[i];
                if (asked == null || asked.Pid != _departed.Pid
                    || asked.StartTime.UtcTicks != _departed.StartTime.UtcTicks)
                    throw new InvalidOperationException("recovery observes only the departed producer in this claim");
                //◆ Nonpresence carries no exit code and no occurrence; only this reading's own finding.
                ObservationTime found = this.ReadClock().Observed;
                standings[i] = new ProcessStanding(asked, ProcessState.NotPresent,
                    new Measured<int>(Disposition.Unavailable, 0),
                    new ObservationTime(null, false, 0L, found.ReceiptTick, Disposition.Unavailable,
                        default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, found.Precision),
                    found);
            }
            return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(standings));
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("recovery samples no machine in this claim");
        }
    }
}
