//◆ Derive stable execution and activation identifiers from one exact invocation without creating storage.
//◆ Best-known arts: deterministic domain-separated identity; functional core.
//◇ Minimal sufficiency: two tagged identifiers replace lookup catalogs and mutable identity registries.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;

namespace Mega.SharedPrimitives.Identifies_ExecutionSources
{
    public static class ExecutionIdentity
    {
        //◆ IDs are distinct tagged 64-character digests of the exact invocation; location does not alter either ID.
        public static ExecutionBinding BindInvocation(StorageRoot root, string invocationId)
        {
            string executionId = ValueDigest.Of(ImmutableArray.Create("execution", invocationId));
            string activationId = ValueDigest.Of(ImmutableArray.Create("activation", invocationId));
            return new ExecutionBinding(root, executionId, activationId);
        }
    }
}
