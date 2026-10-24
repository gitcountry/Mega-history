// ◆ The bounded retirement answer shared by this unit's two Workers.
namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Retired: terminal retirement is published and no work of the Worker is running (or the caller is
    //   that work itself). Owed: retirement is published, but work already running was not joined within the caller's
    //   cut; ask again.
    internal enum WorkerRetireAnswer { Retired, Owed }
}
