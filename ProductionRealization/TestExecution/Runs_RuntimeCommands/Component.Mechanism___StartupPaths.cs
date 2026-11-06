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

        //◆ Admitted requires an absolute, local (non-UNC) canonical path on a supported local drive type
        //◆  (Fixed, Removable or Ram - the same accepted set ChromeProvider's own profile-parent admission
        //◆  already uses for a physical-local target), with no reparse point anywhere in its directory
        //◆  chain up to and including the target itself, that already exists as the requested kind; this
        //◆  never creates, repairs or installs the configured root or file.
        //◆ A relative, malformed, NUL-bearing or UNC-spelled path is refused by its own text, with no native
        //◆  probe at all. A drive-letter path onto a mapped network drive, or any other drive whose KIND is
        //◆  not Fixed, Removable or Ram, passes that text check but is still refused by the one bounded
        //◆  native drive-type query below, before any existence probe reaches that volume. That query reads
        //◆  only the drive's KIND, never its readiness: a drive of an accepted kind that is disconnected or
        //◆  otherwise unready is instead refused by the first native call below that actually touches it.
        //◆ Every ancestor is checked for a reparse point OUTSIDE-IN, root first, one level deeper only once
        //◆  every shallower level is confirmed plain: resolving a path that ENDS at a reparse point reports
        //◆  that entry's own attributes without following it, but resolving any LONGER path through it would
        //◆  silently follow the redirection first. Checking root-to-leaf, refusing the moment any level is a
        //◆  reparse point, is what keeps a deeper probe from ever running through an unrejected ancestor
        //◆  (including one redirected onto network storage). The same walk's leaf-level attributes also
        //◆  establish existence and the Directory bit, so no separate Exists probe duplicates it.
        //◇ This is a configuration-time admission, not a race-free guarantee: nothing here defends against
        //◇  the volume or the reparse chain changing between this read and a later open, and no process or
        //◇  native sandbox is added to make one.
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

                //◆ Pure string work: collect leaf-to-root first (no native call here), then visit root-to-leaf
                //◆  by popping that stack, so the native probes below run shallowest first.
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
                    //◆ Refused here, before the next (deeper) pop, so a redirecting ancestor is never followed
                    //◆  to resolve anything beneath it.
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

        //◆ Asks the platform for the machine-wide CommonApplicationData folder and admits that answer through
        //◆  this owner's one ordinary admission course, so a missing, unusable or non-local answer is refused
        //◆  exactly like a configured path. Nothing is created, repaired or installed, and no per-user folder
        //◆  is substituted when the machine one is unavailable (ROOT-PRODUCING-ROOTS-RULING31.md).
        public StartupPathAnswer AdmitCommonApplicationData(MonotonicCut cut, CancellationToken cancellation)
        {
            string resolved;
            try { resolved = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); }
            catch (ArgumentException) { return Malformed(); }
            if (string.IsNullOrEmpty(resolved))
                return new StartupPathAnswer(false, null, "this host reports no machine CommonApplicationData folder");
            return Admit(resolved, true, cut, cancellation);
        }

        //◆ The directory this program was deployed into, as the platform reports it for this running program,
        //◆ then admitted like any other location. A host that reports none is that answer, never a guess.
        public StartupPathAnswer AdmitOwnDeployment(MonotonicCut cut, CancellationToken cancellation)
        {
            string resolved = AppContext.BaseDirectory;
            if (string.IsNullOrEmpty(resolved))
                return new StartupPathAnswer(false, null, "this host reports no deployment directory for this program");
            return Admit(resolved, true, cut, cancellation);
        }

        //◆ The stage holding this program's package is that package's own parent in the deployment layout the
        //◆ platform reports for this running program; its one active policy file is that stage path plus the
        //◆ fixed suffix, so the file sits beside the immutable stage and is named after it. Both steps run
        //◆ here because this owner is the one that may ask where this program is and resolve its layout.
        //◆ A package the host reports at a drive root has no stage, which is refused rather than guessed, and
        //◆ the file itself is admitted as an ordinary existing local file: absent is a refusal, never created.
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

        //◆ This answer's own text, with nothing of the refused value and nothing of the platform's own exception
        //◆ message in it. The three native path failures this covers (illegal text, an unsupported format and an
        //◆ over-long path) all mean the one thing stated here, and the reason now reaches an operator's screen
        //◆ through the Entry's refusal line, where a message this program did not compose cannot be audited.
        private static StartupPathAnswer Malformed()
        {
            return new StartupPathAnswer(false, null, "the configured path is not a supported local path");
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        //◆ A drive-letter-rooted path (`X:\`); a UNC or relative spelling is refused before Path.GetFullPath ever
        //◆  resolves a working directory or a network share for it.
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
