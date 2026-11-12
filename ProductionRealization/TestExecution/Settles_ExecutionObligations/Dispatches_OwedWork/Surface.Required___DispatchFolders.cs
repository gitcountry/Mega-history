//◆ Scope: Read ordinary execution folders.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal interface IDispatchFolders
    {
        //◆ BoundInference:
        //◆   From:       one bounded ordinal page of the root's own execution folders, strictly after the cursor
        //◆   Warrants:   The bounded ordinal page states completeness and discloses untrusted reads without inventing
        //◆               an empty listing. It omits the reserved leading-dot namespace. Other names remain visible for
        //◆               validation, including malformed names.
        ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation);
    }
}
