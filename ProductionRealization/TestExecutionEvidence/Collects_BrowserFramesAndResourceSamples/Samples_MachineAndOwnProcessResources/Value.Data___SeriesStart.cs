// ◆ The actual admission outcome of this instance's one sampling activity.
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] Started: the exact sampling Thread.Start returned successfully, now or on an earlier call, even
    //   if that activity has since ended; it proves neither a sample nor durable evidence. Closed: no activity was
    //   admitted and Stop or the original execution cut definitively closed admission. Owed: admission is not yet
    //   established, including another Start still in progress; neither success nor definitive closure is known.
    public enum SeriesStartAnswer { Owed = 0, Started = 1, Closed = 2 }
}
