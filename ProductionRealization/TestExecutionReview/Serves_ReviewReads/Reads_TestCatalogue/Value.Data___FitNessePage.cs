//◆ Scope: Carry the supported native page-property observation and body position without claiming an executed skip.
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed class CataloguePage
    {
        internal CataloguePage(string name, bool test, bool suite, bool pruned, bool skeleton,
            int bodyFirstLine, string reason, int bodyLastLine = 0)
        {
            Name = name; Test = test; Suite = suite; Pruned = pruned; Skeleton = skeleton;
            BodyFirstLine = bodyFirstLine; Reason = reason; BodyLastLine = bodyLastLine;
        }
        internal string Name { get; }
        internal bool Test { get; }
        internal bool Suite { get; }
        internal bool Pruned { get; }
        internal bool Skeleton { get; }
        internal int BodyFirstLine { get; }
        internal int BodyLastLine { get; }
        internal string Reason { get; }
    }
}
