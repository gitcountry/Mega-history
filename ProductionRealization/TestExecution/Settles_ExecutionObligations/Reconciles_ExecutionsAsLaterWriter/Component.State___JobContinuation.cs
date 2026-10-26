// ◆ Where each execution binding's last job pass stopped: the job whose call was current when it ended, until a pass
//   visits every job.
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    // [Constraint] Owns: only one job reference per binding (RecoveryIdentities.BindingKey), the position the next job
    //   pass starts from. It decides nothing about a job, holds no answer, count or retry policy, and is process memory
    //   only: a new process starts every pass from the first listed job. One caller at a time: the shared worker's
    //   dispatch thread.
    internal sealed class JobContinuation
    {
        private readonly Dictionary<string, JobRef> _held = new Dictionary<string, JobRef>();

        internal JobRef Held(string key)
        {
            JobRef job;
            return _held.TryGetValue(key, out job) ? job : null;
        }

        internal void Hold(string key, JobRef job)
        {
            _held[key] = job;
        }

        // [Constraint] a pass that visited every job leaves no position, so the binding's entry is removed.
        internal void Clear(string key)
        {
            _held.Remove(key);
        }
    }
}
