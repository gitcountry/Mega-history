// ◆ Construction surface of unit Calculates_FailureWindows (box Collects_BrowserFramesAndResourceSamples): inert wiring
//   of its own components and Adapters.
using System;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    // [Constraint] used only by Collects_BrowserFramesAndResourceSamples's box composition, its own unit test and the
    //   unit test of Conducts_CaptureLifecycle through Create, whose every offer that unit's factory receives (boundary
    //   guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the failure-window rules.
        public static IWindowRules Create()
        {
            return new FailureWindowBounds();
        }
    }
}
