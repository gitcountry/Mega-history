//◆ Scope:        The storage location and exact execution activation addressed by durable facts.
namespace Mega.SharedPrimitives.Identifies_ExecutionSources
{
    public sealed class StorageRoot
    {
        public StorageRoot(string identity) { Identity = identity; }
        public string Identity { get; }
    }

    public sealed class ExecutionBinding
    {
        public ExecutionBinding(StorageRoot root, string executionId, string activationId)
        { Root = root; ExecutionId = executionId; ActivationId = activationId; }
        public StorageRoot Root { get; }
        public string ExecutionId { get; }
        public string ActivationId { get; }
    }
}
