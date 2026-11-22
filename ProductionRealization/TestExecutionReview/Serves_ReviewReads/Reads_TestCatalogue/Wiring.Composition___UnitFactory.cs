//◆ Scope: Construct catalogue input reads and their native retirement owner.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    public static class UnitFactory
    {
        public static void Create(StorageRoot root, ILocateExecutions locate, IReviewRead review, TimeProvider time,
            out ITestCatalogueRead catalogue, out IReviewRetirement retirement)
        {
            var retrieval = new CatalogueRetrieval(new CatalogueFiles(time), time, root, locate, review);
            catalogue = retrieval;
            retirement = retrieval;
        }
    }
}
