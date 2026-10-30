// ◆ Nonwaiting fixed-K slot admission for this catalog's complete read-and-page calls.
using System;
namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class CatalogReadAdmission
    {
        private readonly object _gate = new object();
        private readonly int _maximum;
        private readonly long _poolBytes;
        private int _active;
        private long _heldBytes;

        internal CatalogReadAdmission(ExecutionReadAdmissionLimits limits)
        {
            if (limits == null || limits.MaxScans <= 0 || limits.MaxRetainedBytesPerScan <= 0)
                throw new ArgumentException("catalog count and owned-byte capacities must be positive");
            try { _poolBytes = checked((long)limits.MaxScans * limits.MaxRetainedBytesPerScan); }
            catch (OverflowException) { throw new ArgumentException("catalog owned-byte pool is unrepresentable"); }
            _maximum = limits.MaxScans;
            PerReadBytes = limits.MaxRetainedBytesPerScan;
        }

        // [Constraint] this independent catalog pool reserves all K bytes per admitted call, not history's pool.
        //   A slot remains held through final paging/classification. These charges do not certify process heap.
        internal long PerReadBytes { get; }

        internal bool TryEnter()
        {
            lock (_gate)
            {
                if (_active >= _maximum || _heldBytes > _poolBytes - PerReadBytes) return false;
                _active++;
                _heldBytes += PerReadBytes;
                return true;
            }
        }

        internal void Exit()
        {
            lock (_gate)
            {
                _heldBytes -= PerReadBytes;
                _active--;
            }
        }
    }
}
