// ◆ A replacement this process submitted whose outcome its store could not establish: revision, frame digest and the
//   grant it was submitted under.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class UnsettledCommit
    {
        internal UnsettledCommit(long revision, string digest, WriterGrant grant) { Revision = revision; Digest = digest; Grant = grant; }
        internal long Revision { get; }
        internal string Digest { get; }
        internal WriterGrant Grant { get; }
    }
}
