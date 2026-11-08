//◆ Keep a process alive until every native or running owner it constructed has actually retired.
//◆ Best-known arts: structured resource lifetime; explicit shutdown.
//◇ Minimal sufficiency: the process root joins concrete owners, not a generic retirement service.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IProcessExit
    {
        //◆ No normal return while any owner is Owed; each bounded observation retains the original acting resource.
        void AwaitRetired();

        //◆ True after independent owners finish when worker retirement established a failure.
        bool AwaitWorkerRetirementFailure();
    }
}
