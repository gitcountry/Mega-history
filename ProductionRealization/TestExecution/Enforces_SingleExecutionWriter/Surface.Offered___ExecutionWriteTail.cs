// ◆ Native-work admission for every execution-owned store, this box's consumers and the record's own stores alike.
using System;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter
{
    public interface IExecutionWriteTail
    {
        // [Constraint] BeginWriteTail [REQ-034]: Admit one owned Adapter operation only when the presented grant equals
        //   this process's current grant for that execution in every field (binding, holder, epoch, fence and purpose);
        //   a copied grant with any field changed, including a Live grant relabelled Recovery, is Stale; registered
        //   until the Adapter disposes the tail after joining its native completion; refuse once release has closed
        //   admission. The tail is returned through `tail` only when the status is Admitted.
        // [Constraint] Amended in the naming milestone (D16). The admission no longer checks a writer generation: no
        //   authority operation ever installed one. Content fences belong to the record owners:
        //   Maintains_ExecutionRecord closes command recording, and Maintains_EvidenceInventory refuses a retired
        //   producer. Temporary frames and publication are fenced by this grant, its epoch and closed admission.
        BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail);
    }

    // [Constraint] Held only by an Adapter around one owned Adapter operation; disposal says the operation's native
    //   work has completed.
    public interface IWriteTail : IDisposable
    {
    }
}
