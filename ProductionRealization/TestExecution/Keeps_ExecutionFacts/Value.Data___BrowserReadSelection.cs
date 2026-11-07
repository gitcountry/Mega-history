//◆ Select exact browser property or table-row observations without inferring absent input.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum BrowserReadKind { None, TextContent, ControlValue, Visibility, TableRow, Attribute, ChildElementCount }
    public sealed class BrowserReadSelection
    {
        public BrowserReadSelection(BrowserReadKind kind, string keyColumn, string rowKey,
            ImmutableArray<string> columns, string attributeName = null)
        {
            Kind = kind;
            KeyColumn = keyColumn;
            RowKey = rowKey;
            Columns = columns;
            AttributeName = attributeName;
        }

        public BrowserReadKind Kind { get; }
        public string KeyColumn { get; }
        public string RowKey { get; }
        public ImmutableArray<string> Columns { get; }
        //◆ The one DOM attribute an Attribute read names, carried in its own field rather than through the
        //◆  table-row columns. Every other kind leaves it absent, and absence is refused for Attribute.
        public string AttributeName { get; }

        public static readonly BrowserReadSelection None = new BrowserReadSelection(BrowserReadKind.None,
            null, null, ImmutableArray<string>.Empty);
    }
}
