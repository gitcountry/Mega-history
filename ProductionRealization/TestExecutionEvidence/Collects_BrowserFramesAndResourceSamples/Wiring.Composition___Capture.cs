//◆ Scope:        Compose four actual capture responsibilities and offer pure union plus selective recovery cleanup.
//◆ Best-known arts: composition root; least authority; independent resource lifetimes.
//◇ Minimal sufficiency: four demonstrated responsibilities; no producer or batch platform.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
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
        public CaptureOffer(ICaptureControl control, IWindowRules bounds)
        { Control = control; Bounds = bounds; }
        public ICaptureControl Control { get; }
        public IWindowRules Bounds { get; }
    }
    public static class CaptureBox
    {
        //◆ Invariant:    Capture composes each pool, series and rule owner once through its own factory. It uses
        //◆               received record, stream, observation, own-process and JPEG ports as given.

        //◆ Scope:
        //◆   Owns:       Composition of the four capture responsibilities.
        //◆   Excludes:   Behavior of received ports and authority to create stand-ins through foreign factories.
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
                frames, retirement, samples, bounds, time);
            return new CaptureOffer(control, bounds);
        }

        //◆ Scope:
        //◆   Owns:       The same pure window union for the later writer.
        //◆   Excludes:   Bounds, native sources, pool and capture lifecycle are not composed for this offer.
        public static IWindowUnion CreateWindowUnion()
        {
            IWindowRules bounds;
            IWindowUnion union;
            Calculates_FailureWindows.UnitFactory.Create(out bounds, out union);
            return union;
        }

        //◆ Scope:
        //◆   Owns:       Selective cleanup composed from the frame-pool cleanup factory.
        //◆   Excludes:   No live sink, protection, selection, retirement, series or lifecycle capability.
        public static ITemporaryFrameCleanup CreateCleanup(CaptureOptions options)
        {
            return BuffersAndProtects_TemporaryFrames.UnitFactory.CreateCleanup(options.Root, options.Time);
        }
    }
}
