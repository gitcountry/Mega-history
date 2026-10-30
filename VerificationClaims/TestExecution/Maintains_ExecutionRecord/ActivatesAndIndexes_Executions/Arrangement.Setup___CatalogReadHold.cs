// ◆ Owns two controlled catalog-call tasks and their bounded rendezvous; releases and joins before disposing gates.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class CatalogReadHold : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly CountdownEvent _entered = new CountdownEvent(2);
        private readonly ManualResetEventSlim _released;
        private readonly Task<EnumerateResult>[] _tasks = new Task<EnumerateResult>[2];
        private int _started;
        private int _visits;

        internal CatalogReadHold()
        {
            try { _released = new ManualResetEventSlim(false); }
            catch { _entered.Dispose(); throw; }
        }

        // [Constraint] Only the first two calls are held. An erroneously admitted contender returns normally so its
        //   product answer, not a setup timeout or thrown Signal, distinguishes the missing count gate.
        internal void Enter()
        {
            if (Interlocked.Increment(ref _visits) > 2) return;
            _entered.Signal();
            if (!_released.Wait(Watchdog)) throw new TimeoutException("held catalog call was not released");
        }

        internal Task<EnumerateResult> Start(Func<EnumerateResult> call)
        {
            if (_started == _tasks.Length) throw new InvalidOperationException("only two held calls belong here");
            Task<EnumerateResult> task = Task.Run(call);
            _tasks[_started++] = task;
            return task;
        }

        internal void AwaitBoth()
        {
            if (!_entered.Wait(Watchdog)) throw new TimeoutException("both catalog calls did not enter the store");
        }

        public void Dispose()
        {
            var failures = new List<Exception>();
            _released.Set();
            bool joined = true;
            for (int i = 0; i < _started; i++)
            {
                try
                {
                    if (!_tasks[i].Wait(Watchdog))
                    {
                        joined = false;
                        failures.Add(new TimeoutException("owned catalog call did not join"));
                    }
                }
                catch (Exception failure) { failures.Add(failure); joined &= _tasks[i].IsCompleted; }
            }
            if (joined)
            {
                try { _entered.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
                try { _released.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count != 0) throw new AggregateException("catalog-call cleanup failed", failures);
        }
    }
}
