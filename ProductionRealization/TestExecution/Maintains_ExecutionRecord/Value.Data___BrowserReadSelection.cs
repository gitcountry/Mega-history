// ◆ The requested browser observation, with exact named table selection separate from expected values.
using System.Collections.Immutable;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public enum BrowserReadKind { None, TextContent, ControlValue, Visibility, TableRow }

    // [Constraint] None is explicitly not a browser read. A missing selection is unestablished historical meaning,
    //   never None. New admissions require a valid explicit selection; constructors preserve even invalid inputs.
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
