//◆ Construct the shared pure bounds and union capability.
//◆ Best-known arts: composition root; functional core.
//◇ Minimal sufficiency: two narrow interfaces expose one rule owner without another service.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    public static class UnitFactory
    {
        //◆ One rule instance offered through both ports: Capture and Recovery share the same bounds/union
        //◆  behavior, so this never constructs or wires two implementations.
        public static void Create(out IWindowRules bounds, out IWindowUnion union)
        {
            var rules = new FailureWindows();
            bounds = rules;
            union = rules;
        }
    }
}
