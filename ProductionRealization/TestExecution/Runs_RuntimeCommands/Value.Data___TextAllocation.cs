// ◆ Allocation-free measurement of one closed formatter carrier; no tokens, storage or authority.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal readonly struct TextAllocation
    {
        internal TextAllocation(int count, long bytes) { Count = count; Bytes = bytes; }
        internal int Count { get; }
        internal long Bytes { get; }
    }
}
