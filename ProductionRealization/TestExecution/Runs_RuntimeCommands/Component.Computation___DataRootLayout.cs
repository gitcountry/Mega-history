// ◆ The fixed children of the configured data root: frames, video scratch, browser profiles and the video and dispatch
//   exclusions, each derived by the root that composes its owner.
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class DataRootLayout
    {
        // [Constraint] Each child is a distinct direct child whose leading '.' can never be an ExecutionId segment,
        //   so it cannot collide with an execution's own folder or with another child.
        internal const string FramesChild = ".frames";
        internal const string VideoScratchChild = ".video-scratch";
        internal const string BrowserProfilesChild = ".browser-profiles";
        internal const string VideoExclusionChild = ".video-exclusion";
        internal const string DispatchExclusionChild = ".dispatch-exclusion";

        // [Constraint] Precondition: dataRoot is LocalPathText.Canonical.
        internal static string Child(string dataRoot, string child)
        {
            return dataRoot[dataRoot.Length - 1] == '\\' ? dataRoot + child : dataRoot + "\\" + child;
        }
    }
}
