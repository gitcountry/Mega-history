//◆ Scope: Construct the shared pure bounds and union capability.

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    public static class UnitFactory
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hand both offered ports one instance.
        //◇   Because:    The rule type holds no state, so Capture's bounds and Recovery's union behave identically
        //◇               from the type alone and a second construction would buy nothing.
        public static void Create(out IWindowRules bounds, out IWindowUnion union)
        {
            var rules = new FailureWindows();
            bounds = rules;
            union = rules;
        }
    }
}
