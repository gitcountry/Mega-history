// ◆ One create-new operator output and the exit of its physical write/close activity.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IOperatorOutputFile
    {
        // [Constraint] Own admission of the actual directory/fileName received here under this call's original cut;
        //   require a canonical absolute local physical existing directory, never relative/device/UNC or redirected
        //   ancestors. Require one nonempty safe leaf: no separator, traversal, reserved device name, invalid Windows
        //   filename character or trailing dot/space. Invalid refuses before any write. Never repair/create a
        //   directory or demand the portable read's original source directory exists; Entry does no filesystem check.
        //   Every answer is elapsed first, then withdrawal; an ended cut or withdrawn caller yields Expired, with no
        //   restarted query/write budget. One admitted write per instance; reserve pending admission/query/creation
        //   and cleanup before native work. Consume content for that attempt and retain it while acting. Create only
        //   that file with exactly those bytes, never replacing/deleting/editing an existing output. Written only
        //   after durable write and physical close completed within the original cut and before retirement;
        //   AlreadyExists is no overwrite. A non-success or exception is no joined-resource claim: failed/partial
        //   setup, late creation, validation queries, writes, close and callbacks stay this owner's through Retire.
        OperatorOutputWrite CreateNew(string directory, string fileName, byte[] content, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Close further admission at once, even for an ended cut/withdrawn caller. A creation losing to
        //   closure never publishes Written or a reusable writer. Retired only after actual destination queries,
        //   creation/write/close, callback and cleanup activity joined, or never started; otherwise Owed under this
        //   call's original cut, elapsed first. Repeated observations cannot discard or cancel the remaining owner.
        OperatorOutputRetire Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum OperatorOutputWrite { Written, AlreadyExists, Unavailable, Expired, Invalid }
    internal enum OperatorOutputRetire { Retired, Owed }
}
