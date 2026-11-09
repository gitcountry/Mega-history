//◆ Scope: Supplies controlled host readings, producer absence and scratch bytes for real recovery.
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

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Writes known bytes at the real WorkFiles scratch locator and supplies controlled host, clock and
    //◆               departure observations.
    //◆   Excludes:   Native encoding and independently measured host identity.
    internal sealed class ControlledEncoder : IVideoProcessing
    {
        private readonly byte[] _bytes;

        internal ControlledEncoder(byte[] bytes) { _bytes = bytes; }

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

        //◆ BoundInference:
        //◆   From:       Scripted verification count.
        //◆   Warrants:   The pass reached the controlled VerifyExisting call.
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

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Lapse on the first timestamp read after observed input disappearance.
    //◇   Because:    Ties the lapse to the real file transition without counting intervening calls.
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

    //◆ Duty:
    //◆   Actor:      The retirement stand-ins
    //◆   Do:         Answer both native owner retirements even when the scenario never starts media work.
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

    //◆ Scope:        Supplies inactive media owners required by public worker composition.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Return an unestablished answer from reachable inactive media.
    //◇   Because:    These cases can reach the surface without making an encode or qualification claim.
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
            return new QualificationResult(QualificationStatus.Unavailable, QualificationRefusal.None);
        }
    }

    //◇ CiteReliedOnFact:
    //◇   Source:     Fixture declaration.
    //◇   Fact:       One fixed worker identity. No host identity was measured.
    internal sealed class ControlledProcessRead : IOwnedProcessRead
    {
        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return new OwnedMembers(new ProcessRef(9211,
                new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero), scope),
                ImmutableArray<ProcessRef>.Empty);
        }
    }

    //◇ CiteReliedOnFact:
    //◇   Source:     Fixture clock.
    //◇   Fact:       Worker facts use a fixed persisted receipt in the declared domain.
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
                //◆ BoundInference:
                //◆   From:       The substitute's NotPresent reading.
                //◆   Warrants:   The observation supplies no exit evidence.
                //◆   LeavesOpen: Whether the process exited and its exit code.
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
