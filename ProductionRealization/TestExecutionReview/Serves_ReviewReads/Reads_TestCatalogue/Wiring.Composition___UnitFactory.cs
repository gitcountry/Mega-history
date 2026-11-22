//◆ Scope: Declare catalogue construction and its existing read dependencies.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    public static class UnitFactory
    {
        public static void Create(StorageRoot root, ILocateExecutions locate, IReviewRead review, TimeProvider time,
            out ITestCatalogueRead catalogue, out IReviewRetirement retirement)
        {
            var retrieval = new CatalogueRetrieval(new CatalogueFiles(time), time);
            catalogue = retrieval;
            retirement = retrieval;
        }
    }
}
