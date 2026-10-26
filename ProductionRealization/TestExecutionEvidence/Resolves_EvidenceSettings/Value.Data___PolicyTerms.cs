// ◆ The validated finite terms one execution freezes; values come from the reviewed file, not from code.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public enum EvidenceRequirement { Required, Optional }
    public enum EvidenceSourceKind { BrowserFrames, BrowserDiagnostics, LifecycleObservations, ResourceSeries, VerificationStills, FailureVideo }

    // [Constraint] REQ-040's qualifying trigger categories, one per qualifying source fact: a counted
    //   continuation-permitted supported failure within the frozen soft-failure allowance (ContinuedFailure; the
    //   actual continuation or terminal effect is separate), one that blocks (BlockingFailure), the soft failure that
    //   exceeds the continuation maximum (ContinuationThreshold), the execution deadline (ExecutionTimeout), an
    //   objectively observed execution, runtime, browser-control or Chrome interruption or boundary loss
    //   (InterruptionOrBoundaryLoss), and an original evidence capture or processing degradation (EvidenceDegradation).
    //   Categories, never diagnoses.
    public enum TriggerClass { ContinuedFailure, BlockingFailure, ContinuationThreshold, ExecutionTimeout, InterruptionOrBoundaryLoss, EvidenceDegradation }

    public sealed class EvidenceObligation
    {
        public EvidenceObligation(EvidenceSourceKind source, EvidenceRequirement requirement, TriggerClass? triggerClass) { Source = source; Requirement = requirement; TriggerClass = triggerClass; }
        public EvidenceSourceKind Source { get; }
        public EvidenceRequirement Requirement { get; }
        // [Constraint] the trigger class this obligation applies to; null for a per-run obligation, which no trigger
        //   class scopes. Per run is supported for VerificationStills, BrowserDiagnostics, LifecycleObservations and
        //   the resource series; FailureVideo is class-scoped only (a FailureVideo obligation for a class is what
        //   requests footage for its triggers, and v1 settings refuse a per-run one), and BrowserFrames is supported
        //   in no scope. A class with only diagnostic or lifecycle obligations requests no footage, and no class's
        //   requirement upgrades another's. The resource series is not optional media: O75 makes it a Required
        //   per-run obligation of every run (Expected adds it whatever the file or resolution says).
        public TriggerClass? TriggerClass { get; }
    }

    public sealed class CaptureTerms
    {
        public CaptureTerms(TimeSpan frameCadence, int frameWidth, int frameHeight, int jpegQuality, long maxJpegBytes, TimeSpan leadIn, TimeSpan activeProtectionMaximum, int maxFramesPerWindow, int maxWindows, int maxExecutionFrames, long evidenceByteBound, long requiredReserveBytes, TimeSpan sampleCadence, int maxOwedRecords)
        { FrameCadence = frameCadence; FrameWidth = frameWidth; FrameHeight = frameHeight; JpegQuality = jpegQuality; MaxJpegBytes = maxJpegBytes; LeadIn = leadIn; ActiveProtectionMaximum = activeProtectionMaximum; MaxFramesPerWindow = maxFramesPerWindow; MaxWindows = maxWindows; MaxExecutionFrames = maxExecutionFrames; EvidenceByteBound = evidenceByteBound; RequiredReserveBytes = requiredReserveBytes; SampleCadence = sampleCadence; MaxOwedRecords = maxOwedRecords; }
        public TimeSpan FrameCadence { get; }
        public int FrameWidth { get; }
        public int FrameHeight { get; }
        public int JpegQuality { get; }
        public long MaxJpegBytes { get; }
        // [Constraint] the video lead-in before an operation starts (REQ-027, REQ-045): exactly ten seconds in v1.
        public TimeSpan LeadIn { get; }
        // [Constraint] the active-operation part of protection, excluding LeadIn: at least the 90-second maximum
        //   authored polling budget. A protected span is LeadIn plus an active part of at most this, so a 10-second
        //   lead-in and a 90-second active part protect 100 seconds.
        public TimeSpan ActiveProtectionMaximum { get; }
        public int MaxFramesPerWindow { get; }
        public int MaxWindows { get; }
        public int MaxExecutionFrames { get; }
        public long EvidenceByteBound { get; }
        // [Constraint] zero is a deliberate choice of no additional reserve, not an omitted setting.
        public long RequiredReserveBytes { get; }
        public TimeSpan SampleCadence { get; }
        // [Constraint] the most records capture may hold owed at once (REQ-007, REQ-045), in one shared budget: each
        //   owed still and each owed gap record counts once, and each retained sample counts once whether pending or
        //   frozen in its formed batch (a batch never hides its samples). Beyond it the oldest eligible record of the
        //   lowest class present is dropped and counted (the newcomer only when it alone is of that class), never a
        //   required one while an optional one could be dropped instead; a record that may already be stored (a formed
        //   batch, a gap whose attempt began) is never dropped.
        public int MaxOwedRecords { get; }
    }

    public sealed class VideoSpecification
    {
        public VideoSpecification(int width, int height, int framesPerSecond, int targetBitsPerSecond, long maxVideoBytes, int queueFrames, long queueBytes, int maxVideoJobs)
        { Width = width; Height = height; FramesPerSecond = framesPerSecond; TargetBitsPerSecond = targetBitsPerSecond; MaxVideoBytes = maxVideoBytes; QueueFrames = queueFrames; QueueBytes = queueBytes; MaxVideoJobs = maxVideoJobs; }
        public int Width { get; }
        public int Height { get; }
        public int FramesPerSecond { get; }
        public int TargetBitsPerSecond { get; }
        public long MaxVideoBytes { get; }
        public int QueueFrames { get; }
        public long QueueBytes { get; }
        public int MaxVideoJobs { get; }
    }

    public sealed class AdmissionTerms
    {
        public AdmissionTerms(int startBelowCpuPercent, int pauseAtCpuPercent, string exclusionScope, TimeSpan workerIdleBound)
        { StartBelowCpuPercent = startBelowCpuPercent; PauseAtCpuPercent = pauseAtCpuPercent; ExclusionScope = exclusionScope; WorkerIdleBound = workerIdleBound; }
        public int StartBelowCpuPercent { get; }
        public int PauseAtCpuPercent { get; }
        public string ExclusionScope { get; }
        // [Constraint] how long the shared worker lingers after a clean census with nothing owed before it censuses
        //   once more and exits; zero means no linger (that second census at once), never an unbounded service.
        public TimeSpan WorkerIdleBound { get; }
    }

    public sealed class PolicyTerms
    {
        public PolicyTerms(string schemaVersion, ImmutableArray<EvidenceObligation> obligations, CaptureTerms capture, VideoSpecification video, AdmissionTerms admission)
        { SchemaVersion = schemaVersion; Obligations = obligations; Capture = capture; Video = video; Admission = admission; }
        public string SchemaVersion { get; }
        public ImmutableArray<EvidenceObligation> Obligations { get; }
        public CaptureTerms Capture { get; }
        public VideoSpecification Video { get; }
        public AdmissionTerms Admission { get; }
    }
}
