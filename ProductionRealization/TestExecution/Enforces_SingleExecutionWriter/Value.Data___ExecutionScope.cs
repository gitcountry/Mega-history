// ◆ The execution scope key and the writer grant: who may write for which execution, before and after its activation.
using System;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter
{
    // [Constraint] a scope key naming one execution's storage; it is not ownership of the accepted activation.
    public sealed class StorageRoot
    {
        public StorageRoot(string identity) { Identity = identity; }
        public string Identity { get; }
    }

    // [Constraint] ExecutionId names one directory segment under the storage root: 1 to 96 ASCII letters, digits, '-',
    //   '_' or '.', neither starting nor ending with '.', and not a reserved Windows device name (CON, PRN, AUX, NUL,
    //   COM0-9, LPT0-9) before its first '.'. Ids differing only in ASCII letter case are one execution. The authority
    //   refuses any other id as Invalid.
    public sealed class ExecutionBinding
    {
        public ExecutionBinding(StorageRoot root, string executionId, string activationId) { Root = root; ExecutionId = executionId; ActivationId = activationId; }
        public StorageRoot Root { get; }
        public string ExecutionId { get; }
        public string ActivationId { get; }
    }

    public enum GrantPurpose { Live, Recovery }

    public sealed class WriterGrant
    {
        public WriterGrant(ExecutionBinding binding, string holder, long epoch, string fence, GrantPurpose purpose) { Binding = binding; Holder = holder; Epoch = epoch; Fence = fence; Purpose = purpose; }
        public ExecutionBinding Binding { get; }
        public string Holder { get; }
        public long Epoch { get; }
        public string Fence { get; }
        public GrantPurpose Purpose { get; }
    }
}
