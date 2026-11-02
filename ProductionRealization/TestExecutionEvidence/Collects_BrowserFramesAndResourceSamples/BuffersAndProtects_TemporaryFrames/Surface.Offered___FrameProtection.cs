//◆ Protect and promise exact retained frames under the pool invariants, independently from record I/O.
//◆ Best-known arts: linear resource custody; short critical sections; immutable membership.
//◇ Minimal sufficiency: one retained/charged frame replaces per-window copies and candidate registries.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public interface IFrameProtection
    {
        ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut);
        ProtectionAnswer Protect(CommandReference command, ProtectionSpec protection);
        ProtectionAnswer MarkPromised(string windowId, ImmutableArray<FrameReference> selected);
        ProtectionAnswer EndProtection(CommandReference command, ProtectionStanding standing);
    }
    public interface IWindowFrames
    {
        WindowFrames Select(WindowDecision window, long admissionMark, MonotonicCut cut,
            CancellationToken cancellation);
    }
    public interface IFramePoolRetirement
    {
        CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation);
    }
}
