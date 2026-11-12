//◆ Scope: Derive stable invocation identities and distinguish nonempty ASCII execution IDs.
//◆ Best-known arts: deterministic domain-separated identity; functional core.
//◇ Minimal sufficiency: two tagged identifiers replace lookup catalogs and mutable identity registries.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;

namespace Mega.SharedPrimitives.Identifies_ExecutionSources
{
    public static class ExecutionIdentity
    {
        public static bool IsAsciiExecutionId(string executionId)
        {
            if (string.IsNullOrEmpty(executionId)) return false;
            for (int index = 0; index < executionId.Length; index++)
                if (executionId[index] > '\u007f') return false;
            return true;
        }


        //◆ Invariant:    The two distinct identity tags bind the exact invocation independently of location.
        public static ExecutionBinding BindInvocation(StorageRoot root, string invocationId)
        {
            string executionId = ValueDigest.Of(ImmutableArray.Create("execution", invocationId));
            string activationId = ValueDigest.Of(ImmutableArray.Create("activation", invocationId));
            return new ExecutionBinding(root, executionId, activationId);
        }
    }
}
