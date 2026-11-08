//◆ Promised capture, resource, merged job and qualified-output facts without catalog or copied frame registries.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum EvidenceCompleteness { Complete, Owed, Degraded }

    //◆ Why CAPTURE closed, never a restatement of the execution's outcome: a terminal that interrupted the
    //◆  execution still closes capture as Ended, with that outcome and its cause owned by the terminal fact.
    //◆ Deadline, LostOwner and Withdrawn say a capture closure's own specific cause was actually established,
    //◆  never inferred from a cleanup cut, a token or lateness.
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
            //◆ A reserved format slot: no fact carries it, and removing it would shift every later kind's code.
            TailRepair,
            //◆ Added last so every existing kind keeps its own code; an Evidence frame already on disk still
            //◆  decodes to the same family it always did.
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
        //◆ the raw observed trigger boundary, distinct from From/To: those are the rule's derived bounds.
        public ObservationTime Mark { get; }
        public ImmutableArray<FrameReference> Frames { get; }
        public ImmutableArray<MissingExtent> Missing { get; }
        //◆ the already-owned LifecycleFact.Identity this window's cause was observed as, for a boundary window
        //◆  that belongs to no command. Null is honestly unestablished and never means a match; a command window
        //◆  keeps its own Command. This references an existing fact and mints no event, catalogue or registry.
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
        //◆ Which evidence source this degradation was actually observed at, as the producer's own closed value,
        //◆  so a consumer never has to classify on Source, Identity or Reason text. BrowserFrames is an observed
        //◆  origin and never an obligation, so it stays distinct from Obligation's declared source.
        //◆ The argument is required, because an existing producer may not omit what it knows; the type is nullable
        //◆  because the uncertainty is real. Null means the origin is UNESTABLISHED: a v3 row cannot supply one,
        //◆  and a genuinely unassigned disclosure may state it explicitly. Null never means v3, never means
        //◆  unrecorded, and is never a substitute for an origin the producer actually observed.
        //◇ A consumer must treat an unestablished origin conservatively rather than as a particular source: the
        //◇ known cost is a false unknown for some old unassigned rows, which is preferred to a false certainty.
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
