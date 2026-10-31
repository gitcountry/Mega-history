//◆ Compose four actual capture responsibilities and offer pure union plus selective recovery cleanup.
//◆ Best-known arts: composition root; least authority; independent resource lifetimes.
//◇ Minimal sufficiency: four demonstrated responsibilities; no producer or batch platform.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public sealed class CaptureOptions
    {
        public CaptureOptions(StorageRoot root, TimeProvider time) { Root = root; Time = time; }
        public StorageRoot Root { get; }
        public TimeProvider Time { get; }
    }
    public sealed class CaptureOffer
    {
        public CaptureOffer(ICaptureControl control, IWindowRules bounds, IWindowUnion union)
        { Control = control; Bounds = bounds; Union = union; }
        public ICaptureControl Control { get; }
        public IWindowRules Bounds { get; }
        public IWindowUnion Union { get; }
    }
    public static class CaptureBox
    {
        public static CaptureOffer Create(CaptureOptions options, IRecordCapture record, IFrameStreamControl stream,
            IHostObservation observation, IOwnedProcessRead own, IJpegFramingRules jpeg)
        { throw new System.NotImplementedException(); }
        public static ITemporaryFrameCleanup CreateCleanup(CaptureOptions options)
        { throw new System.NotImplementedException(); }
    }
}
