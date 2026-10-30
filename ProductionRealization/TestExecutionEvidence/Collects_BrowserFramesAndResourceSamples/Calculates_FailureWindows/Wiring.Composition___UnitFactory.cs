//◆ Builds the pure failure-window rules; construction is inert.
using System;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    //◆ used only by Collects_BrowserFramesAndResourceSamples's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IWindowRules Create()
        {
            return new FailureWindowBounds();
        }
    }
}
