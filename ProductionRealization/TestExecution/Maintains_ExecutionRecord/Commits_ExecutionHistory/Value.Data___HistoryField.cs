// ◆ Allocation-budget transport for the one history codec; structs carry no per-field heap allocation or authority.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal struct HistoryDecodeBudget
    {
        internal HistoryDecodeBudget(long limit, long allocated, long retained, bool exceeded)
        { Limit = limit; Allocated = allocated; Retained = retained; Exceeded = exceeded; }
        internal long Limit { get; }
        internal long Allocated { get; }
        internal long Retained { get; }
        internal bool Exceeded { get; }
        internal HistoryDecodeBudget Charge(long bytes, long retained = -1)
        {
            bool failed = Exceeded || bytes < 0 || bytes > Limit - Allocated;
            return new HistoryDecodeBudget(Limit, failed ? Allocated : Allocated + bytes,
                failed ? Retained : Retained + (retained < 0 ? bytes : retained), failed);
        }
    }

    internal struct HistoryField<T>
    {
        internal HistoryField(T value, HistoryDecodeBudget budget) { Value = value; Budget = budget; }
        internal T Value { get; }
        internal HistoryDecodeBudget Budget { get; }
        internal static HistoryField<T> Stop(HistoryDecodeBudget budget) { return new HistoryField<T>(default(T), budget); }
    }
}
