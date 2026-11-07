//◆ Own canonical physical-path validation and any native validation that returns late.
//◆ Best-known arts: native boundary validation; owned cleanup.
//◇ Minimal sufficiency: one path course rejects unsafe or missing deployment paths without repairing them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class StartupPaths : IStartupPaths
    {
        private readonly TimeProvider _time;
        //◆ Nonzero while a native existence probe has been submitted and has not returned, so Retire never
        //◆  claims settled over a check that may still be acting.
        private int _active;

        public StartupPaths(TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException("time");
            _time = time;
        }

        //◆ Admit only an existing path of the requested kind on a fixed, removable or RAM drive.
        //◆ Classify the drive before probing existence. Refuse any reparse point, including the target.
        //◇ Check from the root down because probing below an unchecked ancestor could follow a redirect.
        //◇ This check cannot prevent a redirect introduced before a later open.
        public StartupPathAnswer Admit(string path, bool directory, MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(path)) return new StartupPathAnswer(false, null, "the configured path is missing");
            if (HasNul(path)) return new StartupPathAnswer(false, null, "the configured path contains a NUL character");
            string canonical;
            try { canonical = Path.GetFullPath(path); }
            catch (ArgumentException) { return Malformed(); }
            catch (NotSupportedException) { return Malformed(); }
            catch (PathTooLongException) { return Malformed(); }
            if (!IsLocalRooted(path) || !IsLocalRooted(canonical))
                return new StartupPathAnswer(false, canonical, "the configured path is not a local, drive-rooted path");
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return new StartupPathAnswer(false, canonical, "nothing was submitted: the cut ended first");
            Interlocked.Increment(ref _active);
            try
            {
                DriveType kind;
                try { kind = new DriveInfo(Path.GetPathRoot(canonical)).DriveType; }
                catch (ArgumentException) { return Malformed(); }
                catch (IOException) { return new StartupPathAnswer(false, canonical, "the configured path could not be observed"); }
                catch (UnauthorizedAccessException) { return new StartupPathAnswer(false, canonical, "the configured path could not be observed"); }
                if (kind != DriveType.Fixed && kind != DriveType.Removable && kind != DriveType.Ram)
                    return new StartupPathAnswer(false, canonical, "the configured path is not on a supported local drive");

                var chain = new Stack<string>();
                for (string at = canonical; !string.IsNullOrEmpty(at); at = Path.GetDirectoryName(at)) chain.Push(at);

                FileAttributes leaf = default(FileAttributes);
                while (chain.Count != 0)
                {
                    string at = chain.Pop();
                    bool isLeaf = chain.Count == 0;
                    FileAttributes attributes;
                    try { attributes = File.GetAttributes(at); }
                    catch (FileNotFoundException) { return NotExisting(canonical, directory); }
                    catch (DirectoryNotFoundException) { return NotExisting(canonical, directory); }
                    catch (IOException) { return new StartupPathAnswer(false, canonical, "the configured path could not be observed"); }
                    catch (UnauthorizedAccessException) { return new StartupPathAnswer(false, canonical, "the configured path could not be observed"); }
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        return new StartupPathAnswer(false, canonical, "the configured path has a reparse point in its directory chain");
                    if (isLeaf) leaf = attributes;
                }

                bool matchesKind = directory ? (leaf & FileAttributes.Directory) != 0 : (leaf & FileAttributes.Directory) == 0;
                if (!matchesKind) return NotExisting(canonical, directory);

                return new StartupPathAnswer(true, canonical, null);
            }
            finally { Interlocked.Decrement(ref _active); }
        }

        private static StartupPathAnswer NotExisting(string canonical, bool directory)
        {
            return new StartupPathAnswer(false, canonical, directory
                ? "the configured path is not an existing local physical directory"
                : "the configured path is not an existing local physical file");
        }

        //◆ Use only the admitted machine-wide CommonApplicationData path.
        public StartupPathAnswer AdmitCommonApplicationData(MonotonicCut cut, CancellationToken cancellation)
        {
            string resolved;
            try { resolved = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); }
            catch (ArgumentException) { return Malformed(); }
            if (string.IsNullOrEmpty(resolved))
                return new StartupPathAnswer(false, null, "this host reports no machine CommonApplicationData folder");
            return Admit(resolved, true, cut, cancellation);
        }

        //◆ Admit the deployment directory the platform reports for this process.
        public StartupPathAnswer AdmitOwnDeployment(MonotonicCut cut, CancellationToken cancellation)
        {
            string resolved = AppContext.BaseDirectory;
            if (string.IsNullOrEmpty(resolved))
                return new StartupPathAnswer(false, null, "this host reports no deployment directory for this program");
            return Admit(resolved, true, cut, cancellation);
        }

        //◆ The active policy file is a sibling of the stage directory. A missing stage or file is refused.
        public StartupPathAnswer AdmitOwnStageSettings(MonotonicCut cut, CancellationToken cancellation)
        {
            StartupPathAnswer package = AdmitOwnDeployment(cut, cancellation);
            if (!package.Admitted) return package;
            string stage;
            try { stage = Path.GetDirectoryName(package.CanonicalPath.TrimEnd('\\')); }
            catch (ArgumentException) { return Malformed(); }
            catch (PathTooLongException) { return Malformed(); }
            if (string.IsNullOrEmpty(stage))
                return new StartupPathAnswer(false, package.CanonicalPath,
                    "this program's package has no stage directory above it");
            return Admit(stage.TrimEnd('\\') + RuntimeDeployment.EvidenceSettingsSuffix, false, cut, cancellation);
        }

        //◆ Retired only once every admission this instance submitted has actually returned.
        public OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return Interlocked.CompareExchange(ref _active, 0, 0) == 0 ? OutputRetirement.Retired : OutputRetirement.Owed;
        }

        //◆ Operator diagnostics omit configured path values and native exception text.
        private static StartupPathAnswer Malformed()
        {
            return new StartupPathAnswer(false, null, "the configured path is not a supported local path");
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        //◆ Check drive-rooted spelling on both the supplied and canonical paths before probing the filesystem.
        private static bool IsLocalRooted(string path)
        {
            return path.Length >= 3 && IsDriveLetter(path[0]) && path[1] == ':'
                && (path[2] == '\\' || path[2] == '/');
        }

        private static bool IsDriveLetter(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        }

        private static bool HasNul(string text)
        {
            for (int at = 0; at < text.Length; at++) if (text[at] == '\0') return true;
            return false;
        }
    }
}
