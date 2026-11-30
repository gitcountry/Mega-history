//◆ Scope: Select exact browser property, selected-option, text-probe or table-row observations.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    //◆ BoundInference:
    //◆   From:       TextProbeFull and TextProbePartial.
    //◆   Warrants:   Return a boolean for equality or containment of normalized ProbeValue in a descendant-or-self
    //◆               node's value, or ProbeText in its text.
    //◆               It is never a selected value, candidate, pattern or query.
    //◆ BoundInference:
    //◆   From:       SelectorMatchCount.
    //◆   Warrants:   Return invariant nonnegative decimal text for all target matches before single-element rules.
    //◆               Zero, multiple and hidden matches are counts.
    //◆               It states nothing about visibility, control state or child relation.
    //◆ BoundInference:
    //◆   From:       DisabledState.
    //◆   Warrants:   Return true when the one target matches :disabled. Otherwise the nearest aria-disabled stated as
    //◆               true or false, ASCII case ignored, on the target or an ancestor through shadow hosts decides, and
    //◆               none reads false.
    //◆               It applies no role check, so it is not Playwright's disabled state: an element that cannot be
    //◆               disabled still reads true when its nearest stated aria-disabled is true. It states nothing about
    //◆               visibility.
    //◆ BoundInference:
    //◆   From:       FocusedState.
    //◆   Warrants:   Read whether the one target itself matches :focus in its document or shadow tree.
    //◆ BoundInference:
    //◆   From:       CheckedState.
    //◆   Warrants:   Read the one target's live native checkbox/radio checked state, or canonical aria-checked for
    //◆               one explicit checked ARIA role. Missing, duplicate, mixed, indeterminate and unsupported
    //◆               targets establish no boolean.
    //◆ BoundInference:
    //◆   From:       SelectedOptionMatchCount.
    //◆   Warrants:   Count the selected options matching the exact scoped selector under one established target.
    //◆               Zero matching options is a count. A missing or duplicate target establishes no count.
    public enum BrowserReadKind
    {
        None, TextContent, ControlValue, Visibility, TableRow, Attribute, ChildElementCount,
        TextProbeFull, TextProbePartial, SelectorMatchCount, DisabledState, FocusedState, CheckedState,
        SelectedOptionMatchCount
    }
    public sealed class BrowserReadSelection
    {
        public BrowserReadSelection(BrowserReadKind kind, string keyColumn, string rowKey,
            ImmutableArray<string> columns, string attributeName = null,
            string probeValue = null, string probeText = null, string keyElement = null)
        {
            Kind = kind;
            KeyColumn = keyColumn;
            RowKey = rowKey;
            Columns = columns;
            AttributeName = attributeName;
            ProbeValue = probeValue;
            ProbeText = probeText;
            KeyElement = keyElement;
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
        //◆ Precondition: Only a table row or selected-option count names a key element. A table uses it instead of
        //◆               RowKey for the key cell. A selected-option count resolves it inside the target combobox.
        public string KeyElement { get; }

        public static readonly BrowserReadSelection None = new BrowserReadSelection(BrowserReadKind.None,
            null, null, ImmutableArray<string>.Empty);
    }
}
