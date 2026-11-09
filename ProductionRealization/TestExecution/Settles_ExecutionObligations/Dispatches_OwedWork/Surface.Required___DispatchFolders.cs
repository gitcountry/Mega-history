//◆ Scope:        Read ordinary execution folders.
//◆ Best-known arts: bounded enumeration; partial observation disclosure.
//◇ Minimal sufficiency: no catalog or mutable membership snapshot is introduced.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal interface IDispatchFolders
    {
        //◆ Meaning:
        //◆   From:       one bounded ordinal page of the root's own execution folders, strictly after the cursor
        //◆   Warrants:   the page states its own completeness and discloses any read it could not trust, and
        //◆               never invents an empty listing.
        //◆   Excludes:   a child whose name begins with a dot, which is in the reserved private namespace that
        //◆               no execution identity may occupy, so it is omitted here rather than observed and then
        //◆               refused downstream. Nothing else is filtered, so a malformed folder stays visible as
        //◆               the disclosed read it is.
        ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation);
    }
}
