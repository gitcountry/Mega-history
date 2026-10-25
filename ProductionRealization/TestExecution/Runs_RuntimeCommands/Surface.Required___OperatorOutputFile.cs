// ◆ One create-new operator output and the exit of its physical write/close activity.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IOperatorOutputFile
    {
        // [Constraint] One admitted write per instance. Reserve pending creation and cleanup before native work;
        //   CreateNew consumes content for that attempt and retains it while acting. Create directory\fileName with
        //   exactly those bytes, never replacing/deleting/editing an existing output. Written only after durable
        //   write and physical close completed within the original cut and before retirement; AlreadyExists is no
        //   overwrite. Expired/Unavailable or an exception is no claim of no file or no resource: failed/partial setup,
        //   a late creation and every outstanding write/close/callback stay this mechanism's through Retire.
        OperatorOutputWrite CreateNew(string directory, string fileName, byte[] content, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Close further admission at once, even for an ended cut/withdrawn caller. A creation losing to
        //   closure never publishes Written or a reusable writer. Retired only after actual creation/write/close,
        //   callback and cleanup activity joined, or never started; otherwise Owed under this call's original cut,
        //   elapsed first. Repeated observations cannot discard or cancel the only remaining owner.
        OperatorOutputRetire Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum OperatorOutputWrite { Written, AlreadyExists, Unavailable, Expired }
    internal enum OperatorOutputRetire { Retired, Owed }
}
