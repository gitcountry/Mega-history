//◆ Scope: Carry promised capture, resources, merged jobs and qualified output facts.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum EvidenceCompleteness { Complete, Owed, Degraded }

    //◆ BoundInference:
    //◆   From:       CaptureClosureCause.
    //◆   Warrants:   It states why capture closed. An interrupted execution can still close capture as Ended. Deadline,
    //◆               LostOwner and Withdrawn require their own established capture cause.
    //◆               It is no automation outcome, and no cause is inferred from a cleanup cut, token or
    //◆               lateness.
    public enum CaptureClosureReason { Ended, Deadline, LostOwner, Withdrawn }

    public enum FrameRepresentation { Observed, Held }

    public enum JobStanding { Pending, Processing, Completed, Irrecoverable }

    public enum GapKind { Missing, Unknown, Withdrawn, Truncated, Unavailable }

    public enum EvidenceFactKind { CaptureClosed,
            Window,
            Still,
            ResourceSample,
            Gap,
            Job,
            JobProgress,
            QualifiedArtifact,
            InputAbsence,
            //◆ Invariant:    The reserved format slot remains empty so later kinds keep their wire codes.
            TailRepair,
            //◆ Invariant:    New Evidence kinds are appended so existing stored codes retain their meaning.
            SessionDiagnostics }

    public sealed class FrameReference
    {
        public FrameReference(
            string identity,
            string relativePath,
            ContentBinding content,
            ObservedSession session,
            ObservationTime source,
            ObservationTime represented,
            FrameRepresentation representation,
            long sequence)
        {
            Identity = identity;
            RelativePath = relativePath;
            Content = content;
            Session = session;
            Source = source;
            Represented = represented;
            Representation = representation;
            Sequence = sequence;
        }
        public string Identity { get; }
        public string RelativePath { get; }
        public ContentBinding Content { get; }
        public ObservedSession Session { get; }
        public ObservationTime Source { get; }
        public ObservationTime Represented { get; }
        public FrameRepresentation Representation { get; }
        public long Sequence { get; }

        public static string VerificationImageIdentity(CommandReference command) =>
            "frame-still-" + command.AdmissionId;

        public static string VerificationImageRelativePath(string identity) => "frames/" + identity + ".jpg";

        public bool IsVerificationImageOf(CommandReference command) =>
            command != null && Sequence < 0 && Sequence == ~command.Sequence
            && Identity == VerificationImageIdentity(command) && RelativePath == VerificationImageRelativePath(Identity);
    }

    public sealed class MissingExtent
    {
        public MissingExtent(
            ObservationTime from,
            ObservationTime to,
            string reason)
        {
            From = from;
            To = to;
            Reason = reason;
        }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public string Reason { get; }
    }

    public sealed class WindowFact
    {
        public WindowFact(
            string windowId,
            CommandReference command,
            TriggerClass triggerClass,
            EvidenceObligation obligation,
            string profileDigest,
            ObservationTime from,
            ObservationTime to,
            bool clamped,
            ObservationTime mark,
            ImmutableArray<FrameReference> frames,
            ImmutableArray<MissingExtent> missing,
            string lifecycleFactIdentity = null)
        {
            WindowId = windowId;
            Command = command;
            TriggerClass = triggerClass;
            Obligation = obligation;
            ProfileDigest = profileDigest;
            From = from;
            To = to;
            Clamped = clamped;
            Mark = mark;
            Frames = frames;
            Missing = missing;
            LifecycleFactIdentity = lifecycleFactIdentity;
        }
        public string WindowId { get; }
        public CommandReference Command { get; }
        public TriggerClass TriggerClass { get; }
        public EvidenceObligation Obligation { get; }
        public string ProfileDigest { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public bool Clamped { get; }
        //◆ BoundInference:
        //◆   From:       TriggerBoundary.
        //◆   Warrants:   This is the raw observed boundary. From and To are the rule's derived bounds.
        public ObservationTime Mark { get; }
        public ImmutableArray<FrameReference> Frames { get; }
        public ImmutableArray<MissingExtent> Missing { get; }
        //◆ BoundInference:
        //◆   From:       LifecycleFactIdentity.
        //◆   Warrants:   It refers to the existing lifecycle cause for a boundary window without a command. Null leaves
        //◆               the cause unestablished. A command window keeps its own Command.
        public string LifecycleFactIdentity { get; }
    }

    public sealed class StillFact
    {
        public StillFact(
            string stillId,
            CommandReference command,
            EvidenceObligation obligation,
            FrameReference frame)
        {
            StillId = stillId;
            Command = command;
            Obligation = obligation;
            Frame = frame;
        }
        public string StillId { get; }
        public CommandReference Command { get; }
        public EvidenceObligation Obligation { get; }
        public FrameReference Frame { get; }
    }

    public sealed class CaptureClosure
    {
        public CaptureClosure(
            string identity,
            long? admissionMark,
            ObservationTime sourceCutoff,
            CaptureClosureReason reason,
            ImmutableArray<string> windowIds,
            ImmutableArray<string> stillIds,
            ImmutableArray<string> gapIds)
        {
            Identity = identity;
            AdmissionMark = admissionMark;
            SourceCutoff = sourceCutoff;
            Reason = reason;
            WindowIds = windowIds;
            StillIds = stillIds;
            GapIds = gapIds;
        }
        public string Identity { get; }
        public long? AdmissionMark { get; }
        public ObservationTime SourceCutoff { get; }
        public CaptureClosureReason Reason { get; }
        public ImmutableArray<string> WindowIds { get; }
        public ImmutableArray<string> StillIds { get; }
        public ImmutableArray<string> GapIds { get; }
    }

    public sealed class ProcessResources
    {
        public ProcessResources(
            ParticipantIdentity process,
            Measured<double> cpuPercentOfMachine,
            Measured<TimeSpan> processorTime,
            Measured<long> privateBytes,
            Measured<long> ioReadBytes,
            Measured<long> ioWriteBytes)
        {
            Process = process;
            CpuPercentOfMachine = cpuPercentOfMachine;
            ProcessorTime = processorTime;
            PrivateBytes = privateBytes;
            IoReadBytes = ioReadBytes;
            IoWriteBytes = ioWriteBytes;
        }
        public ParticipantIdentity Process { get; }
        public Measured<double> CpuPercentOfMachine { get; }
        public Measured<TimeSpan> ProcessorTime { get; }
        public Measured<long> PrivateBytes { get; }
        public Measured<long> IoReadBytes { get; }
        public Measured<long> IoWriteBytes { get; }
    }

    public sealed class ResourceSample
    {
        public ResourceSample(
            string tickId,
            Measured<double> cpuPercent,
            Measured<TimeSpan> cpuBusyTime,
            Measured<TimeSpan> cpuCapacityTime,
            Measured<long> memoryInUseBytes,
            Measured<long> memoryAvailableBytes,
            Measured<long> freeDiskBytes,
            ImmutableArray<ProcessResources> own,
            ObservationTime observed)
        {
            TickId = tickId;
            CpuPercent = cpuPercent;
            CpuBusyTime = cpuBusyTime;
            CpuCapacityTime = cpuCapacityTime;
            MemoryInUseBytes = memoryInUseBytes;
            MemoryAvailableBytes = memoryAvailableBytes;
            FreeDiskBytes = freeDiskBytes;
            Own = own;
            Observed = observed;
        }
        public string TickId { get; }
        public Measured<double> CpuPercent { get; }
        public Measured<TimeSpan> CpuBusyTime { get; }
        public Measured<TimeSpan> CpuCapacityTime { get; }
        public Measured<long> MemoryInUseBytes { get; }
        public Measured<long> MemoryAvailableBytes { get; }
        public Measured<long> FreeDiskBytes { get; }
        public ImmutableArray<ProcessResources> Own { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class GapFact
    {
        public GapFact(
            string identity,
            string source,
            EvidenceSourceKind? origin,
            GapKind kind,
            string reason,
            CommandReference command,
            string windowId,
            MissingExtent extent,
            EvidenceObligation obligation,
            ObservationTime observed)
        {
            Identity = identity;
            Source = source;
            Origin = origin;
            Kind = kind;
            Reason = reason;
            Command = command;
            WindowId = windowId;
            Extent = extent;
            Obligation = obligation;
            Observed = observed;
        }
        public string Identity { get; }
        public string Source { get; }
        //◆ BoundInference:
        //◆   From:       Origin.
        //◆   Warrants:   It names the producer's actual observed source, including BrowserFrames. It is distinct from
        //◆               the declared obligation. Null leaves origin unestablished, whether from older bytes or an
        //◆               explicit unknown.
        //◆               No origin is inferred from Source, Identity or Reason.
        //◆ Duty:
        //◆   Actor:      The producer.
        //◆   Do:         Supply the observed origin when established.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Classify unknown origin conservatively.
        //◇   Because:    Some retained unassigned rows can yield Unknown. Their opaque text cannot safely supply a
        //◇               particular source.
        public EvidenceSourceKind? Origin { get; }
        public GapKind Kind { get; }
        public string Reason { get; }
        public CommandReference Command { get; }
        public string WindowId { get; }
        public MissingExtent Extent { get; }
        public EvidenceObligation Obligation { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class VideoJob
    {
        public VideoJob(
            string jobId,
            string profileDigest,
            string clockDomain,
            long firstTick,
            long lastTick,
            ImmutableArray<string> windowIds)
        {
            JobId = jobId;
            ProfileDigest = profileDigest;
            ClockDomain = clockDomain;
            FirstTick = firstTick;
            LastTick = lastTick;
            WindowIds = windowIds;
        }
        public string JobId { get; }
        public string ProfileDigest { get; }
        public string ClockDomain { get; }
        public long FirstTick { get; }
        public long LastTick { get; }
        public ImmutableArray<string> WindowIds { get; }
    }

    public sealed class JobProgress
    {
        public JobProgress(
            string jobId,
            string attemptId,
            JobStanding standing,
            ParticipantIdentity worker,
            ParticipantIdentity encoder,
            string reason,
            QualifiedArtifact output,
            ObservationTime observed)
        {
            JobId = jobId;
            AttemptId = attemptId;
            Standing = standing;
            Worker = worker;
            Encoder = encoder;
            Reason = reason;
            Output = output;
            Observed = observed;
        }
        public string JobId { get; }
        public string AttemptId { get; }
        public JobStanding Standing { get; }
        public ParticipantIdentity Worker { get; }
        public ParticipantIdentity Encoder { get; }
        public string Reason { get; }
        public QualifiedArtifact Output { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class QualifiedArtifact
    {
        public QualifiedArtifact(
            string artifactId,
            string jobId,
            CommandReference command,
            string representation,
            string qualificationRule,
            string relativePath,
            ContentBinding content,
            string sourceDigest,
            ObservationTime observed)
        {
            ArtifactId = artifactId;
            JobId = jobId;
            Command = command;
            Representation = representation;
            QualificationRule = qualificationRule;
            RelativePath = relativePath;
            Content = content;
            SourceDigest = sourceDigest;
            Observed = observed;
        }
        public string ArtifactId { get; }
        public string JobId { get; }
        public CommandReference Command { get; }
        public string Representation { get; }
        public string QualificationRule { get; }
        public string RelativePath { get; }
        public ContentBinding Content { get; }
        public string SourceDigest { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class InputAbsence
    {
        public InputAbsence(
            string frameId,
            string relativePath,
            string completedJobId,
            Disposition absence,
            string reason,
            ObservationTime observed)
        {
            FrameId = frameId;
            RelativePath = relativePath;
            CompletedJobId = completedJobId;
            Absence = absence;
            Reason = reason;
            Observed = observed;
        }
        public string FrameId { get; }
        public string RelativePath { get; }
        public string CompletedJobId { get; }
        public Disposition Absence { get; }
        public string Reason { get; }
        public ObservationTime Observed { get; }
    }
}
