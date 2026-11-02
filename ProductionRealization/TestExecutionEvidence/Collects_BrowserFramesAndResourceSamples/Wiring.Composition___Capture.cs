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
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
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
        //◆ The four actual responsibilities come from their own units' factories; this box adds no behaviour
        //◆  of its own and opens no second native owner. The pool, the series and the pure rules are each
        //◆  constructed exactly once here, so Capture is the only lifecycle ever wired to them.
        //◆ Received ports (record, stream, observation, own, jpeg) are used as given: this box never calls
        //◆  another box's own Create to manufacture an inert construction-time stand-in for one of its own
        //◆  received ports, which would silently adopt that other box's semantic ownership of the port.
        public static CaptureOffer Create(CaptureOptions options, IRecordCapture record, IFrameStreamControl stream,
            IHostObservation observation, IOwnedProcessRead own, IJpegFramingRules jpeg)
        {
            TimeProvider time = options.Time;
            IWindowRules bounds;
            IWindowUnion union;
            Calculates_FailureWindows.UnitFactory.Create(out bounds, out union);
            IFrameSink sink;
            IFrameProtection protection;
            IWindowFrames frames;
            IFramePoolRetirement retirement;
            BuffersAndProtects_TemporaryFrames.UnitFactory.Create(options.Root, time, jpeg, out sink,
                out protection, out frames, out retirement);
            ISeriesControl samples = Samples_MachineAndOwnProcessResources.UnitFactory.Create(observation, own,
                time);
            ICaptureControl control = Conducts_CaptureLifecycle.UnitFactory.Create(record, stream, sink, protection,
                frames, retirement, samples, bounds, union, time);
            return new CaptureOffer(control, bounds, union);
        }

        //◆ The shared pure window union alone, from the same rule unit Capture itself receives, so a later
        //◆  writer folds closed windows under exactly one union policy. The pure bounds port of that same rule
        //◆  instance is not offered here because no such caller needs it.
        //◇ Nothing native, no frame stream, no pool and no lifecycle is constructed, so a caller that needs only
        //◇ the pure union does not acquire capture capabilities to obtain it.
        public static IWindowUnion CreateWindowUnion()
        {
            IWindowRules bounds;
            IWindowUnion union;
            Calculates_FailureWindows.UnitFactory.Create(out bounds, out union);
            return union;
        }

        //◆ A later writer's selective cleanup alone, composed directly from the pool unit's own cleanup factory:
        //◆  no sink, no protection, no window read, no retirement and no series or lifecycle is constructed, so
        //◆  nothing reachable from this offer can start, resume or observe a capture.
        public static ITemporaryFrameCleanup CreateCleanup(CaptureOptions options)
        {
            return BuffersAndProtects_TemporaryFrames.UnitFactory.CreateCleanup(options.Root, options.Time);
        }
    }
}
