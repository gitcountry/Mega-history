// ◆ Index entry files; holds a tail across one append operation.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class CatalogStore : ICatalogStore
    {
        internal CatalogStore(StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time) { throw new NotImplementedException(); }
        public CatalogRead Read(StorageRoot root, string afterKey, int maxItems, long maxBytes, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public CatalogWrite Append(WriterGrant grant, CatalogItem item, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
