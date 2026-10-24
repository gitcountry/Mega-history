// ◆ Box Enforces_SingleExecutionWriter. Owns one execution's single-writer authority: the process-held lock file, the
//   durable epoch and fence, exact grant validation, admission and counting of native storage work, and release that
//   waits for that work. Hides lock-file and conditional-replace mechanics.
using System;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter
{
    // [Constraint] Changes for REQ-034 lease and fence rules or OS exclusion mechanics. Does not own record content,
    //   the closing of command recording, outcomes or when to release. Construction is inert.
    public sealed class SingleExecutionWriterOptions
    {
        public SingleExecutionWriterOptions(StorageRoot root, TimeProvider time) { Root = root; Time = time; }
        public StorageRoot Root { get; }
        public TimeProvider Time { get; }
    }

    public sealed class SingleExecutionWriterOffer
    {
        public SingleExecutionWriterOffer(IExecutionAuthority authority, IAuthorityRead read, IExecutionWriteTail writeTail) { Authority = authority; Read = read; WriteTail = writeTail; }
        public IExecutionAuthority Authority { get; }
        public IAuthorityRead Read { get; }
        public IExecutionWriteTail WriteTail { get; }
    }

    public static class SingleExecutionWriterBox
    {
        public static SingleExecutionWriterOffer Create(SingleExecutionWriterOptions options)
        {
            Leases_ExecutionWriteAuthority.UnitFactory.Create(options.Root, options.Time, out IExecutionAuthority authority, out IAuthorityRead read, out IExecutionWriteTail writeTail);
            return new SingleExecutionWriterOffer(authority, read, writeTail);
        }
    }
}
