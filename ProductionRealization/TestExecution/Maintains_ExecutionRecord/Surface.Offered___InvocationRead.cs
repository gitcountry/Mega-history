//◆ Reads of accepted invocations: one activation, or bounded catalog pages.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IInvocationRead
    {
        //◆ ReadActivation [REQ-001, REQ-033]: Answer the frozen activation and its meaning digest from the
        //◆  history record (IExecutionRead), authenticating an asserted digest against it; never resolve current
        //◆  policy, write or repair. A Changing read is repeated within the request's cut, because the frozen
        //◆  activation section never changes; still Changing at the cut answers Expired.
        ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation);

        //◆ EnumerateExecutions [REQ-013, REQ-001]: Page accepted invocations in ordinal binding-key order
        //◆  with a continuation bound to root, selector and limits; Partial discloses each damaged key and never
        //◆  completes a traversal. TraversalComplete states only that this observed traversal ran from the first key to
        //◆  the end of its listings without a fault; an invocation activated meanwhile may be absent, and no count is
        //◆  evidence. Every committed activation is indexed before its freeze; an entry with no frozen activation is
        //◆  listed too, its absent history unresolved.
        //◆  A catalog definitely observed absent (IndexAbsent: the root observed to be a directory, the catalog folder
        //◆  reported missing) pages as an empty Page with no continuation; a first page so answered is a complete empty
        //◆  traversal of that catalog. It does not prove that no history or artifact exists, that evidence is complete
        //◆  or that no work is owed. A permission fault, an unreachable root or a damaged listing is never this case.
        //◆  Manual removal is external (REQ-PERSIST-005): this answer infers neither a fresh root nor a deletion event.
        //◇ Identified defect, its body repair owed: a root that is a dangling directory link reads as this case,
        //◇  because the store reads the link's own attributes and only producing modes refuse a reparse root; a catalog
        //◇  folder that is one does too, because the store reads no attribute of it, only the listing's missing report.
        EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation);
    }
}
