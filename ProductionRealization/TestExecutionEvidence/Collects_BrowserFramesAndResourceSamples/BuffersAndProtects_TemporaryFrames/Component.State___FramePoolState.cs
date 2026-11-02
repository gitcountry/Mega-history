//◆ Keep unique frame charge, active protections and promised retention under one short pool monitor.
//◆ Best-known arts: explicit state invariants; bounded memory; unique ownership.
//◇ Minimal sufficiency: no record call, copied per-window graph or external registry enters pool state.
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
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class FramePoolState
    {
        internal bool TryReserve(FrameOffer frame)
        { throw new System.NotImplementedException(); }
        internal void Retain(FrameReference frame)
        { throw new System.NotImplementedException(); }
        internal bool Promise(ImmutableArray<FrameReference> frames)
        { throw new System.NotImplementedException(); }
    }
}
