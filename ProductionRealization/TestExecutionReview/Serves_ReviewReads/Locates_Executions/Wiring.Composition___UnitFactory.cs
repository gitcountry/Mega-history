//◆ Construct bounded discovery with Record's own header reader.
//◆ Best-known arts: dependency inversion; explicit composition.
//◇ Minimal sufficiency: no independent copy of activation decoding or cross-run lookup cache.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    public static class UnitFactory
    {
        //◆ One folder owner per unit: the discovery and its retirement are the same instance, so closing admission
        //◆ and joining that owner's native enumeration cannot drift apart.
        public static void Create(StorageRoot readRoot, IRecordRead record, IReviewRead review, ReviewReadLimits limits, TimeProvider time,
            out ILocateExecutions locate, out IReviewRetirement retirement)
        {
            ExecutionDiscovery discovery = new ExecutionDiscovery(readRoot, new ExecutionFolders(time), record, review, limits);
            locate = discovery;
            retirement = discovery;
        }
    }
}
