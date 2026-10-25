// ◆ Box Controls_OwnedProcesses. Owns exact owned processes: launch, adoption, intervention and retirement by pinned
//   identity, each handle retained until exit is observed, plus the one unowned launch of the configured independent
//   image. Hides Windows process and handle semantics and identity pinning.
using System;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    // [Constraint] Changes for OS process mechanics or REQ-014. Does not own host readings, execution identity, grants
    //   or what a process loss means. Construction is inert.
    // [Constraint] IndependentImage is the only image IIndependentLaunch starts (the shared worker); null in roots that
    //   never kick, where every independent launch is Refused.
    public sealed class OwnedProcessesOptions
    {
        public OwnedProcessesOptions(TimeProvider time, string independentImage) { Time = time; IndependentImage = independentImage; }
        public TimeProvider Time { get; }
        public string IndependentImage { get; }
    }

    // [Constraint] one owned-process unit offered four ways: Control to its controllers, Read to samplers that must
    //   not control it, Independent only to the shared-worker kick (Runs_RuntimeCommands passes it nowhere else), and
    //   Retirement only to the process root that composed the box, for its process exit.
    public sealed class OwnedProcessesOffer
    {
        public OwnedProcessesOffer(IOwnedProcessControl control, IOwnedProcessRead read, IIndependentLaunch independent, IOwnedProcessesRetirement retirement) { Control = control; Read = read; Independent = independent; Retirement = retirement; }
        public IOwnedProcessControl Control { get; }
        public IOwnedProcessRead Read { get; }
        public IIndependentLaunch Independent { get; }
        public IOwnedProcessesRetirement Retirement { get; }
    }

    public static class OwnedProcessesBox
    {
        public static OwnedProcessesOffer Create(OwnedProcessesOptions options)
        {
            Holds_OwnedProcessHandles.UnitFactory.Create(options.Time, options.IndependentImage, out IOwnedProcessControl control, out IOwnedProcessRead read, out IIndependentLaunch independent, out IOwnedProcessesRetirement retirement);
            return new OwnedProcessesOffer(control, read, independent, retirement);
        }
    }
}
