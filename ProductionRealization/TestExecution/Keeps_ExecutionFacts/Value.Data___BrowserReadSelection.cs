//◆ Scope:        Select exact browser property, text-probe or table-row observations without inferring absent input.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    //◆ Meaning:
    //◆   From:       TextProbeFull and TextProbePartial.
    //◆   Warrants:   Return a boolean for equality or containment of normalized ProbeValue in a descendant-or-self
    //◆               node's value, or ProbeText in its text.
    //◆   Excludes:   A selected value, candidate, pattern or query.
    //◆ Meaning:
    //◆   From:       SelectorMatchCount.
    //◆   Warrants:   Return invariant nonnegative decimal text for all target matches before single-element rules.
    //◆               Zero, multiple and hidden matches are counts.
    //◆   Excludes:   Visibility, control state or child relation.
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
        //◆ Precondition: Attribute needs its own AttributeName. Other kinds leave it absent.
        public string AttributeName { get; }
        //◆ Precondition: Only the two text-probe kinds require both ProbeValue and ProbeText. A row naming one text
        //◆               supplies it to both sides of the predicate.
        public string ProbeValue { get; }
        public string ProbeText { get; }

        public static readonly BrowserReadSelection None = new BrowserReadSelection(BrowserReadKind.None,
            null, null, ImmutableArray<string>.Empty);
    }
}
