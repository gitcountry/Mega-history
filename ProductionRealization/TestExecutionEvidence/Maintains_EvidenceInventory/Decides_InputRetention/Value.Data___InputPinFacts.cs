// ◆ One requested input's qualified current nonterminal-pin fact.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    public sealed class InputPinFacts
    {
        public InputPinFacts(EvidenceReference input, bool? anyNonterminalPin)
        { Input = input; AnyNonterminalPin = anyNonterminalPin; }
        public EvidenceReference Input { get; }
        public bool? AnyNonterminalPin { get; }
    }
}
