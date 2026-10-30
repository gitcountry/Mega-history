// ◆ Nonwaiting count admission for this catalog's complete read-and-page calls.
namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class CatalogReadAdmission
    {
        private readonly object _gate = new object();
        private readonly int _maximum;
        private int _active;

        internal CatalogReadAdmission(int maximum)
        {
            _maximum = maximum;
        }

        internal bool TryEnter()
        {
            lock (_gate)
            {
                if (_active >= _maximum) return false;
                _active++;
                return true;
            }
        }

        internal void Exit()
        {
            lock (_gate) _active--;
        }
    }
}
