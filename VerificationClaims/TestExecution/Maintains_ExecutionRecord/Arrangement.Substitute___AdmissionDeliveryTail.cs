// ◆ Controlled delivery at the real admission boundary: forwards every BeginTail to the actual writer's tail and, once
//   armed, runs one action after the next real admission has returned.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] it never answers for the authority: the status and tail are exactly the real writer's. The armed
    //   action only moves logical time (or another case-owned control) between the real admission and the caller's
    //   next step, then disarms.
    internal sealed class AdmissionDeliveryTail : IExecutionWriteTail
    {
        private readonly IExecutionWriteTail _real;
        private Action _afterNextAdmission;

        internal AdmissionDeliveryTail(IExecutionWriteTail real) { _real = real; }

        internal void ArmAfterNextAdmission(Action action) { _afterNextAdmission = action; }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            BeginTailStatus status = _real.BeginTail(request, out tail);
            Action action = _afterNextAdmission;
            _afterNextAdmission = null;
            if (action != null) action();
            return status;
        }
    }
}
