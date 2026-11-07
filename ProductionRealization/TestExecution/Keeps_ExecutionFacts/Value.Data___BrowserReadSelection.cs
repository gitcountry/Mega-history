//◆ Select exact browser property, text-probe or table-row observations without inferring absent input.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    //◆ TextProbeFull and TextProbePartial name one fixed DOM predicate over the target's own subtree: does any
    //◆  node of descendant-or-self carry ProbeValue as its normalized @value, OR ProbeText as its normalized
    //◆  text. Partial asks the same of containment instead of equality. The answer is one boolean, so neither
    //◆  kind selects a value to compare and neither admits a candidate, a pattern or a query.
    //◆ SelectorMatchCount names how many elements the authored target itself matches, as invariant nonnegative
    //◆  decimal text. It is the one read that is about the selector rather than about one element, so it is
    //◆  answered before any single-element rule: zero is an observed count, not a missing target, and a target
    //◆  matching several is a counted several, not an ambiguity. Hidden matches count; no visibility, control
    //◆  state or child relation enters it.
    public enum BrowserReadKind
    {
        None, TextContent, ControlValue, Visibility, TableRow, Attribute, ChildElementCount,
        TextProbeFull, TextProbePartial, SelectorMatchCount
    }
    public sealed class BrowserReadSelection
    {
        public BrowserReadSelection(BrowserReadKind kind, string keyColumn, string rowKey,
            ImmutableArray<string> columns, string attributeName = null,
            string probeValue = null, string probeText = null)
        {
            Kind = kind;
            KeyColumn = keyColumn;
            RowKey = rowKey;
            Columns = columns;
            AttributeName = attributeName;
            ProbeValue = probeValue;
            ProbeText = probeText;
        }

        public BrowserReadKind Kind { get; }
        public string KeyColumn { get; }
        public string RowKey { get; }
        public ImmutableArray<string> Columns { get; }
        //◆ The one DOM attribute an Attribute read names, carried in its own field rather than through the
        //◆  table-row columns. Every other kind leaves it absent, and absence is refused for Attribute.
        public string AttributeName { get; }
        //◆ The two sides of a text probe, each required for the two probe kinds and refused for every other, as
        //◆  AttributeName is for its own kind. ProbeValue is asked of @value and ProbeText of the node's text;
        //◆  a source row naming one text supplies it as both, and they are separate fields because the predicate
        //◆  compares them against different places, never because either is an alternative to the other.
        public string ProbeValue { get; }
        public string ProbeText { get; }

        public static readonly BrowserReadSelection None = new BrowserReadSelection(BrowserReadKind.None,
            null, null, ImmutableArray<string>.Empty);
    }
}
