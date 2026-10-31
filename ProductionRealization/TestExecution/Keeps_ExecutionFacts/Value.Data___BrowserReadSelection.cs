//◆ Select exact browser property or table-row observations without inferring absent input.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum BrowserReadKind { None, TextContent, ControlValue, Visibility, TableRow }
    public sealed class BrowserReadSelection
    {
        public BrowserReadSelection(BrowserReadKind kind, string keyColumn, string rowKey,
            ImmutableArray<string> columns)
        {
            Kind = kind;
            KeyColumn = keyColumn;
            RowKey = rowKey;
            Columns = columns;
        }

        public BrowserReadKind Kind { get; }
        public string KeyColumn { get; }
        public string RowKey { get; }
        public ImmutableArray<string> Columns { get; }

        public static readonly BrowserReadSelection None = new BrowserReadSelection(BrowserReadKind.None,
            null, null, ImmutableArray<string>.Empty);
    }
}
