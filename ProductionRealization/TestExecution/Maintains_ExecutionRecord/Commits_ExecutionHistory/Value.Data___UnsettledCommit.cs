// ◆ A replacement this process submitted whose outcome its store could not establish: revision and frame digest.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class UnsettledCommit
    {
        internal UnsettledCommit(long revision, string digest) { Revision = revision; Digest = digest; }
        internal long Revision { get; }
        internal string Digest { get; }
    }
}
