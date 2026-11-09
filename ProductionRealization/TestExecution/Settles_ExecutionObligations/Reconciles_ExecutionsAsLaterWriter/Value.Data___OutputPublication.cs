//◆ Scope:        The no-replace publication observation, distinct from native verification and durable Completed.
using Mega.SharedPrimitives.Binds_ContentBytes;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal enum OutputPublicationStanding { Published, AlreadyPresent, Unknown, Refused, Expired, Cancelled }

    internal sealed class OutputPublicationAnswer
    {
        internal OutputPublicationAnswer(OutputPublicationStanding standing,
            string relativePath,
            ContentBinding content,
            string reason)
        { Standing = standing; RelativePath = relativePath; Content = content; Reason = reason; }
        internal OutputPublicationStanding Standing { get; }
        internal string RelativePath { get; }
        internal ContentBinding Content { get; }
        internal string Reason { get; }
    }
}
