// ◆ Filesystem checks for the configured startup paths; no startup policy, discovery or root creation.
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Which paths each mode admits, in this order: DataRoot (a physical existing directory for the
    //   producing modes Live, SharedWorker and Recovery; its canonical text only for Review and FinalWait), its
    //   DataRootLayout.FramesChild (existing directory, Live and SharedWorker: the capture owner never creates it),
    //   PublicationRoot (existing directory, every mode; in the producing modes also at most the publication box's
    //   declared root budget, else Invalid and the refusal text says the root exceeds the publication path budget;
    //   the read-only modes apply no staging budget and keep their ordinary admission), RuntimeExecutable
    //   (existing file, Live and Recovery), BrowserExecutable (existing file, Live) and EvidenceSettings (canonical
    //   text only, Live). A physical path is canonical (LocalPathText), on a fixed, removable or RAM drive that no
    //   substitution redirects, and neither it nor an ancestor is a reparse point. Absence observed beneath a
    //   reachable parent, a wrong kind or a bad shape is Invalid; a query that failed is Unavailable.
    internal sealed class StartupPaths : IStartupPaths
    {
        private readonly TimeProvider _time;

        internal StartupPaths(TimeProvider time) { _time = time; }

        public StartupPathAnswer Validate(RuntimeMode mode, RuntimeDeployment requested, MonotonicCut cut, CancellationToken cancellation)
        {
            bool producing = mode == RuntimeMode.Live || mode == RuntimeMode.SharedWorker || mode == RuntimeMode.Recovery;
            StartupPathStatus status = StartupPathStatus.Valid;
            string setting = null;
            if (requested == null) { status = StartupPathStatus.Invalid; setting = RuntimeDeployment.DataRootSetting; }
            if (status == StartupPathStatus.Valid)
            {
                status = producing ? Physical(requested.DataRoot, true, cut, cancellation) : Shape(requested.DataRoot);
                setting = RuntimeDeployment.DataRootSetting;
            }
            if (status == StartupPathStatus.Valid && (mode == RuntimeMode.Live || mode == RuntimeMode.SharedWorker))
            {
                status = Physical(DataRootLayout.Child(requested.DataRoot, DataRootLayout.FramesChild), true, cut, cancellation);
                setting = RuntimeDeployment.DataRootSetting + "\\" + DataRootLayout.FramesChild;
            }
            if (status == StartupPathStatus.Valid)
            {
                bool overBudget = producing && LocalPathText.Canonical(requested.PublicationRoot) && requested.PublicationRoot.Length > PublicationBudget.RootCharacters;
                status = overBudget ? StartupPathStatus.Invalid : Physical(requested.PublicationRoot, true, cut, cancellation);
                setting = overBudget
                    ? RuntimeDeployment.PublicationRootSetting + ": the root exceeds the publication path budget of " +
                        PublicationBudget.RootCharacters.ToString(CultureInfo.InvariantCulture) + " characters"
                    : RuntimeDeployment.PublicationRootSetting;
            }
            if (status == StartupPathStatus.Valid && (mode == RuntimeMode.Live || mode == RuntimeMode.Recovery))
            {
                status = Physical(requested.RuntimeExecutable, false, cut, cancellation);
                setting = RuntimeDeployment.RuntimeExecutableSetting;
            }
            if (status == StartupPathStatus.Valid && mode == RuntimeMode.Live)
            {
                status = Physical(requested.BrowserExecutable, false, cut, cancellation);
                setting = RuntimeDeployment.BrowserExecutableSetting;
            }
            if (status == StartupPathStatus.Valid && mode == RuntimeMode.Live)
            {
                status = Shape(requested.EvidenceSettings);
                setting = RuntimeDeployment.EvidenceSettingsSetting;
            }
            StartupPathStatus ended = Ended(cut, cancellation);
            if (ended != StartupPathStatus.Valid) return new StartupPathAnswer(ended, null, setting);
            if (status != StartupPathStatus.Valid) return new StartupPathAnswer(status, null, setting);
            return new StartupPathAnswer(StartupPathStatus.Valid, requested, null);
        }

        private static StartupPathStatus Shape(string path)
        {
            return LocalPathText.Canonical(path) ? StartupPathStatus.Valid : StartupPathStatus.Invalid;
        }

        // [Constraint] Each native query is preceded by the elapsed-first check of the original cut; once it has ended
        //   nothing further is queried.
        private StartupPathStatus Physical(string path, bool directory, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!LocalPathText.Canonical(path)) return StartupPathStatus.Invalid;
            StartupPathStatus ended = Ended(cut, cancellation);
            if (ended != StartupPathStatus.Valid) return ended;
            try
            {
                string drive = path.Substring(0, 2);
                DriveType type = new DriveInfo(drive).DriveType;
                if (type != DriveType.Fixed && type != DriveType.Removable && type != DriveType.Ram) return StartupPathStatus.Invalid;
                ended = Ended(cut, cancellation);
                if (ended != StartupPathStatus.Valid) return ended;
                var target = new StringBuilder(1024);
                if (QueryDosDevice(drive, target, target.Capacity) == 0) return StartupPathStatus.Unavailable;
                if (target.ToString().StartsWith("\\??\\", StringComparison.Ordinal)) return StartupPathStatus.Invalid;
                for (int end = 3; end <= path.Length; end++)
                {
                    if (end < path.Length && path[end] != '\\') continue;
                    if (end == 3) continue;
                    ended = Ended(cut, cancellation);
                    if (ended != StartupPathStatus.Valid) return ended;
                    FileAttributes attributes = File.GetAttributes(path.Substring(0, end));
                    if ((attributes & FileAttributes.ReparsePoint) != 0) return StartupPathStatus.Invalid;
                    bool isDirectory = (attributes & FileAttributes.Directory) != 0;
                    if (end < path.Length && !isDirectory) return StartupPathStatus.Invalid;
                    if (end == path.Length && isDirectory != directory) return StartupPathStatus.Invalid;
                }
                if (path.Length == 3 && !directory) return StartupPathStatus.Invalid;
                return StartupPathStatus.Valid;
            }
            catch (FileNotFoundException) { return StartupPathStatus.Invalid; }
            catch (DirectoryNotFoundException) { return StartupPathStatus.Invalid; }
            catch (ArgumentException) { return StartupPathStatus.Invalid; }
            catch (NotSupportedException) { return StartupPathStatus.Invalid; }
            catch (PathTooLongException) { return StartupPathStatus.Invalid; }
            catch (UnauthorizedAccessException) { return StartupPathStatus.Unavailable; }
            catch (SecurityException) { return StartupPathStatus.Unavailable; }
            catch (IOException) { return StartupPathStatus.Unavailable; }
        }

        private StartupPathStatus Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return StartupPathStatus.Expired;
            return end == CutEnd.Withdrawn ? StartupPathStatus.Cancelled : StartupPathStatus.Valid;
        }

        [DllImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int QueryDosDevice(string deviceName, StringBuilder targetPath, int maximum);
    }
}
