//◆ Scope: The frozen validated evidence policy and its finite capture, codec and admission terms.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public enum EvidenceRequirement { Required, Optional }
    public enum EvidenceSourceKind { BrowserFrames, BrowserDiagnostics, LifecycleObservations, ResourceSeries, VerificationStills, FailureVideo }

    //◆ BoundInference:
    //◆   From:       Evidence trigger class.
    //◆   Warrants:   One category for each qualifying source fact under REQ-040, and never a diagnosis.
    //◆   LeavesOpen: Whether continuation actually occurred.
    //◆ Invariant:    Count a permitted supported failure as ContinuedFailure within its allowance, and
    //◆               ContinuationThreshold when it exceeds it.
    //◆ Invariant:    InterruptionOrBoundaryLoss requires an observed execution, runtime, browser-control or Chrome
    //◆               interruption or boundary loss.
    //◆ Invariant:    EvidenceDegradation names an original capture or processing degradation.
    public enum TriggerClass { ContinuedFailure, BlockingFailure, ContinuationThreshold, ExecutionTimeout, InterruptionOrBoundaryLoss, EvidenceDegradation }

    public sealed class EvidenceObligation
    {
        public EvidenceObligation(EvidenceSourceKind source, EvidenceRequirement requirement, TriggerClass? triggerClass) { Source = source; Requirement = requirement; TriggerClass = triggerClass; }
        public EvidenceSourceKind Source { get; }
        public EvidenceRequirement Requirement { get; }
        //◆ BoundInference:
        //◆   From:       Null trigger class.
        //◆   Warrants:   A per-run obligation for stills, diagnostics, lifecycle observations or the resource series.
        //◆ Invariant:    FailureVideo is class-scoped. BrowserFrames has no supported scope. One class never upgrades
        //◆               another.
        //◆ Invariant:    A class with only diagnostic or lifecycle obligations requests no footage.
        //◆ Invariant:    O75 requires a per-run resource series even when evidence policy is absent or unreadable.
        public TriggerClass? TriggerClass { get; }
    }

    public sealed class CaptureTerms
    {
        //◆ Invariant:    The one-second O75 baseline serves omitted cadence and absent configured coverage. A failed
        //◆               resolution gives no configured cadence.
        public const long DefaultSampleCadenceMilliseconds = 1000;
        public const long MaximumFailureTailMilliseconds = 10000;

        public CaptureTerms(TimeSpan frameCadence, int frameWidth, int frameHeight, int jpegQuality, long maxJpegBytes, TimeSpan leadIn, TimeSpan activeProtectionMaximum, int maxFramesPerWindow, int maxWindows, int maxExecutionFrames, long evidenceByteBound, long requiredReserveBytes, TimeSpan sampleCadence, int maxOwedRecords, TimeSpan failureTail = default)
        { FrameCadence = frameCadence; FrameWidth = frameWidth; FrameHeight = frameHeight; JpegQuality = jpegQuality; MaxJpegBytes = maxJpegBytes; LeadIn = leadIn; ActiveProtectionMaximum = activeProtectionMaximum; MaxFramesPerWindow = maxFramesPerWindow; MaxWindows = maxWindows; MaxExecutionFrames = maxExecutionFrames; EvidenceByteBound = evidenceByteBound; RequiredReserveBytes = requiredReserveBytes; SampleCadence = sampleCadence; MaxOwedRecords = maxOwedRecords; FailureTail = failureTail; }
        public TimeSpan FrameCadence { get; }
        public int FrameWidth { get; }
        public int FrameHeight { get; }
        public int JpegQuality { get; }
        public long MaxJpegBytes { get; }
        //◆ Invariant:    V1 lead-in protects exactly ten seconds before operation start.
        public TimeSpan LeadIn { get; }
        public TimeSpan FailureTail { get; }
        //◆ Invariant:    Active protection excludes lead-in and covers at least the 90-second authored polling maximum.
        public TimeSpan ActiveProtectionMaximum { get; }
        public int MaxFramesPerWindow { get; }
        public int MaxWindows { get; }
        public int MaxExecutionFrames { get; }
        public long EvidenceByteBound { get; }
        //◆ BoundInference:
        //◆   From:       Zero reserve.
        //◆   Warrants:   No additional reserve was chosen.
        public long RequiredReserveBytes { get; }
        public TimeSpan SampleCadence { get; }
        //◆ Invariant:    Owed stills and gaps share the bound with one frozen uncertain sample.
        public int MaxOwedRecords { get; }
    }

    public sealed class VideoSpecification
    {
        public VideoSpecification(int width, int height, int framesPerSecond, int targetBitsPerSecond, long maxVideoBytes)
        { Width = width; Height = height; FramesPerSecond = framesPerSecond; TargetBitsPerSecond = targetBitsPerSecond; MaxVideoBytes = maxVideoBytes; }
        public int Width { get; }
        public int Height { get; }
        public int FramesPerSecond { get; }
        public int TargetBitsPerSecond { get; }
        public long MaxVideoBytes { get; }
    }

    public sealed class AdmissionTerms
    {
        public AdmissionTerms(int startBelowCpuPercent, int pauseAtCpuPercent, string exclusionScope, TimeSpan workerIdleBound)
        { StartBelowCpuPercent = startBelowCpuPercent; PauseAtCpuPercent = pauseAtCpuPercent; ExclusionScope = exclusionScope; WorkerIdleBound = workerIdleBound; }
        public int StartBelowCpuPercent { get; }
        public int PauseAtCpuPercent { get; }
        public string ExclusionScope { get; }
        //◆ Invariant:    After a clean census with no owed work, the worker lingers for the configured bound and
        //◆               censuses once more. Zero skips the linger.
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
