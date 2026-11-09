//◆ Scope:        Construct the shared pure bounds and union capability.
//◆ Best-known arts: composition root; functional core.
//◇ Minimal sufficiency: two narrow interfaces expose one rule owner without another service.

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    public static class UnitFactory
    {
        //◆ Invariant:    Both offered ports share one rule instance, so Capture and Recovery use the same bounds and
        //◆               union behavior.
        public static void Create(out IWindowRules bounds, out IWindowUnion union)
        {
            var rules = new FailureWindows();
            bounds = rules;
            union = rules;
        }
    }
}
