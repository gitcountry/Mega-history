// ◆ The process root's owned exit: returns only once its actual retirements and wake resources have joined.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IProcessExit
    {
        // [Constraint] Apply RuntimeHostComposition's process-exit order; each owner invocation is its own attempt.
        //   Server receives the configured duration unchanged and stamps its own cut. Cut-taking ports receive one
        //   cut stamped at admission; never translate another owner's remaining budget into a new cut.
        //   Owed or exceptional/partial exit retains ownership, reports nonsecret standing and paces another attempt;
        //   no busy spin, finite native-completion claim, healthy-host kill, Dispose hook or later call is required.
        //   Normal return requires every held retirement plus this activity's wake/callback/disposal resources joined.
        //   Operator output is its own tail even when the read root holds no native box retirement.
        void AwaitRetired();
    }
}
