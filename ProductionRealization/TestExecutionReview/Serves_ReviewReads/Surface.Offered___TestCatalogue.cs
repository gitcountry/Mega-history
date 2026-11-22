//◆ Scope: Read declared test inventories and reported outcomes without acting on tests or importing foreign evidence.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface ITestCatalogueRead
    {
        //◆ BoundInference:
        //◆   From:       Established.
        //◆   Warrants:   The bounded document was assembled with each input's stated availability and provenance.
        //◆   LeavesOpen: Execution, completeness outside its declared scope and coverage of product behavior.
        //◆ Invariant: A capacity refusal supplies no partial matrix. Findings do not change a reported test outcome.
        //◆ Invariant: Native bindings come only from the existing locate capability; foreign links remain unverified.
        TestCatalogueAnswer Read(TestCatalogueRequest request, CancellationToken cancellation);
    }
}
