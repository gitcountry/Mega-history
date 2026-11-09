//◆ Scope:        Keeps the process alive until its constructed native and running owners retire.
//◆ Best-known arts: structured resource lifetime; explicit shutdown.
//◇ Minimal sufficiency: the process root joins concrete owners, not a generic retirement service.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IProcessExit
    {
        //◆ Invariant:    Each bounded observation retains the original acting resource. There is no normal return while
        //◆               any owner remains Owed.
        void AwaitRetired();

        //◇ Meaning:
        //◇   From:       True after independent owners finish.
        //◇   Warrants:   Worker retirement established a failure.
        bool AwaitWorkerRetirementFailure();
    }
}
