//◆ Scope: Carry a canonical rule or its distinct prefix and form standing.
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal enum RuleResolutionStatus { Resolved, OutsidePrefix, Invalid }

    internal sealed class RuleResolution
    {
        internal RuleResolution(RuleResolutionStatus status, string rule, string reason)
        { Status = status; Rule = rule; Reason = reason; }
        internal RuleResolutionStatus Status { get; }
        internal string Rule { get; }
        internal string Reason { get; }
    }
}
