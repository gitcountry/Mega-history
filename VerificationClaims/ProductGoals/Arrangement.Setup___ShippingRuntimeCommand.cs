//◆ Scope: Owns real shipping-command calls, isolated roots and preserved primary/cleanup failures.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    internal sealed class ShippingRuntimeCommand : IDisposable
    {
        internal const string Executable = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";
        private readonly string _root;
        private readonly List<string> _publicationRoots = new List<string>();
        private int _runs;
        private bool _retainOriginalEvidence;
        //◆ Invariant:    An unconfirmed original DACL restoration keeps deletion forbidden, even after evidence is
        //◆               copied.
        private string _unrestoredLeaf;

        //◆ Precondition: Own data, frame, publication and TEMP roots before launch. Spaces in names are permitted and
        //◆               native path admission owns its own limits.
        internal ShippingRuntimeCommand(string dataRootLeaf)
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            int publicationLength = parent.Length + 1 + 8;
            _root = NewDirectory(parent, 40, "mega-rc-");
            try
            {
                DataRoot = Path.Combine(_root, dataRootLeaf);
                Directory.CreateDirectory(Path.Combine(DataRoot, ".frames"));
                PublicationRoot = PublicationRootOfLength(publicationLength);
                Directory.CreateDirectory(Path.Combine(_root, "temp"));
            }
            catch (Exception setup)
            {
                try { PreserveFailureEvidence(); }
                catch (Exception evidence) { throw new AggregateException("setup failed; original roots retained", setup, evidence); }
                setup.Data["ShippingRuntimeCommandFailureEvidence"] = FailureEvidenceRoot;
                try { Dispose(); }
                catch (Exception cleanup) { throw new AggregateException("setup and cleanup failed", setup, cleanup); }
                throw;
            }
        }

        //◆ Duty:
        //◆   Actor:      Shipping command case.
        //◆   Do:         Preserve the primary assertion before cleanup. On failure copy all owned roots, or keep the
        //◆               originals if the copy fails. Run has already joined the Job.
        internal static void WithRoots(string dataRootLeaf, Action<ShippingRuntimeCommand> body)
        {
            ShippingRuntimeCommand command = null;
            Exception failure = null;
            try { command = new ShippingRuntimeCommand(dataRootLeaf); body(command); }
            catch (Exception primary) { failure = primary; }
            finally
            {
                if (command != null)
                {
                    if (failure != null)
                    {
                        try { command.PreserveFailureEvidence(); }
                        catch (Exception evidence) { failure = new AggregateException("case and evidence preservation failed", failure, evidence); }
                        failure.Data["ShippingRuntimeCommandFailureEvidence"] = command.FailureEvidenceRoot;
                    }
                    try { command.Dispose(); }
                    catch (Exception cleanup)
                    {
                        failure = failure == null ? cleanup : new AggregateException("case and cleanup failed", failure, cleanup);
                    }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ Precondition:
        //◆   Requires:   The platform TEMP path leaves at least one character for the owned leaf at the requested full
        //◆               length.
        //◆   By:         Fail the arrangement instead of shortening the path.
        internal string PublicationRootOfLength(int length)
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            int leaf = length - parent.Length - 1;
            if (leaf < 1) throw new InvalidOperationException("the platform temp path " + parent + " leaves no room for a " + length + "-character root");
            string path = NewDirectory(parent, leaf, "");
            _publicationRoots.Add(path);
            return path;
        }

        //◆ Precondition:
        //◆   Requires:   This case's own root leaves at least one character for a fresh leaf at the requested full
        //◆               length.
        //◆   By:         Fail the arrangement instead of shortening the path.
        internal string DataRootOfLength(int length)
        {
            string parent = Path.GetFullPath(_root).TrimEnd('\\');
            int leaf = length - parent.Length - 1;
            if (leaf < 1) throw new InvalidOperationException("the case root " + parent + " leaves no room for a " + length + "-character root");
            return NewDirectory(parent, leaf, "");
        }

        //◆ Precondition:
        //◆   Requires:   The volume gives this existing directory an 8.3 alias shorter than its full path.
        //◆   By:         Fail the arrangement. Without an alias there is no shorter spelling of the same directory.
        internal static string ShortAliasOf(string path)
        {
            var alias = new StringBuilder(260);
            uint written = GetShortPathName(path, alias, (uint)alias.Capacity);
            if (written == 0 || written >= alias.Capacity)
                throw new IOException("no short path for " + path + ": " + Marshal.GetLastWin32Error());
            string shorter = alias.ToString();
            if (shorter.Length >= Path.GetFullPath(path).TrimEnd('\\').Length)
                throw new InvalidOperationException("this volume gives " + path + " no shorter 8.3 alias");
            return shorter;
        }

        //◆ Duty:
        //◆   Actor:      Shipping command case.
        //◆   Do:         Deny only file creation for the test principal on one new, contained non-reparse leaf.
        //◆               Positively observe denial. Restore its exact original DACL before root cleanup and retain
        //◆               custody if restoration is unconfirmed.
        internal void WithCreateDeniedLeaf(Action<string> body)
        {
            string leaf = Path.GetFullPath(NewDirectory(_root, 16, "denied-"));
            string enclosing = Path.GetFullPath(_root).TrimEnd('\\') + "\\";
            if (leaf.Length <= enclosing.Length || !leaf.StartsWith(enclosing, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("the denial leaf is not inside this case's owned root: " + leaf);
            if ((File.GetAttributes(leaf) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("the denial leaf is a reparse point: " + leaf);
            string original = Directory.GetAccessControl(leaf)
                .GetSecurityDescriptorSddlForm(AccessControlSections.Access);
            var denial = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.CreateFiles,
                InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny);
            DirectorySecurity denied = Directory.GetAccessControl(leaf);
            denied.AddAccessRule(denial);
            Directory.SetAccessControl(leaf, denied);

            Exception primary = null;
            try
            {
                if (CreatesFile(leaf))
                    throw new InvalidOperationException("the denial never took effect: this principal can "
                        + "still create files in " + leaf);
                body(leaf);
            }
            catch (Exception failure) { primary = failure; }

            Exception restoration = null;
            try
            {
                DirectorySecurity restore = Directory.GetAccessControl(leaf);
                restore.RemoveAccessRuleSpecific(denial);
                Directory.SetAccessControl(leaf, restore);
                string current = Directory.GetAccessControl(leaf)
                    .GetSecurityDescriptorSddlForm(AccessControlSections.Access);
                if (!string.Equals(current, original, StringComparison.Ordinal))
                    throw new InvalidOperationException("the restored DACL differs from the original: " + current);
                if (!CreatesFile(leaf))
                    throw new InvalidOperationException("creation was still refused after restoring the DACL");
            }
            catch (Exception failure) { restoration = failure; }

            if (restoration != null)
            {
                _unrestoredLeaf = leaf;
                if (primary != null)
                    throw new AggregateException("the denied case failed and its leaf's original permissions "
                        + "were not restored; owned roots retained at " + _root, primary, restoration);
                throw new InvalidOperationException("the denied leaf's original permissions were not restored; "
                    + "owned roots retained at " + _root, restoration);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Probe actual file creation on the selected leaf and remove a successfully created file.
        //◇   Because:    The DACL text cannot establish this principal's access. Other errors do not count as the
        //◇               intended denial.
        private static bool CreatesFile(string leaf)
        {
            string probe = Path.Combine(leaf, "probe-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
            try { using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { } }
            catch (UnauthorizedAccessException) { return false; }
            File.Delete(probe);
            return true;
        }

        //◆ Invariant:    Only a native create-new directory result grants ownership. Retry a name collision before
        //◆               product use without adopting or deleting the existing path.
        internal static string NewDirectory(string parent, int leafLength, string prefix)
        {
            if (leafLength < prefix.Length + 1 || leafLength > 255)
                throw new InvalidOperationException("the requested root leaves no supported directory name");
            for (int attempt = 0; attempt < 32; attempt++)
            {
                string random = Guid.NewGuid().ToString("N") + new string('p', leafLength);
                string path = Path.Combine(parent, prefix + random.Substring(0, leafLength - prefix.Length));
                if (CreateDirectory(path, IntPtr.Zero)) return path;
                int error = Marshal.GetLastWin32Error();
                if (error != 80 && error != 183) throw new IOException("could not create owned root " + path + ": " + error);
            }
            throw new IOException("could not create a fresh owned root after name collisions");
        }

        internal string DataRoot { get; }
        internal string PublicationRoot { get; }
        internal string FailureEvidenceRoot { get; private set; }
        internal string Root { get { return _root; } }

        //◆ Scope:
        //◆   Covers:     Supply this child's selected SystemRoot, TEMP, TMP and valid deployment inputs, with
        //◆               case-specific removals or substitutions.
        //◆   Excludes:   Inherited test-host environment or a proof of portability to other profiles.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                //◇ CiteReliedOnFact:
                //◇   Source:     This Windows child profile.
                //◇   Fact:       Its actual SystemDrive is needed to resolve CommonApplicationData. ProgramData and
                //◇               ALLUSERSPROFILE do not stand in for it.
                { "SystemDrive", Environment.GetEnvironmentVariable("SystemDrive") },
                { "TEMP", temp },
                { "TMP", temp },
                //◆ Scope:
                //◆   Covers:     Three deployment inputs. The runtime profile owns budgets, capacity, viewport and the
                //◆               stage-derived policy.
                //◆   Excludes:   Environment knobs for review page size, which is requested publicly with --max-items
                //◆               and --max-bytes.
                { "MEGA_DATA_ROOT", DataRoot },
                { "MEGA_PUBLICATION_ROOT", PublicationRoot },
                { "MEGA_BROWSER_EXECUTABLE", ExecutablePath },
            };
        }

        internal static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Executable); }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a private copy of the build's package when a case needs the stage-derived policy.
        //◇   Because:    The policy adjacent to the shared build output would not belong to the case.
        private string _ownStage;

        internal void StagePrivateRuntimePackage()
        {
            _ownStage = StockRunnerCase.StageOwnHostPackage();
        }

        internal string DerivedSettingsFile
        {
            get { return StockRunnerCase.SettingsFileFor(_ownStage ?? Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'))); }
        }

        private string RunImage
        {
            get { return _ownStage == null ? ExecutablePath : Path.Combine(_ownStage, "Runs_RuntimeCommands.Entry", Executable); }
        }

        internal CommandRun Run(IDictionary<string, string> environment, int timeoutMs, params string[] arguments)
        {
            int run = ++_runs;
            string stdout = Path.Combine(_root, "run-" + run + ".out");
            string stderr = Path.Combine(_root, "run-" + run + ".err");
            var line = new StringBuilder(JobLaunch.Quote(RunImage));
            foreach (string argument in arguments) line.Append(' ').Append(JobLaunch.Quote(argument));
            JobLaunchResult result = JobLaunch.RunWithEnvironment(line.ToString(), _root, environment, stdout, stderr, timeoutMs);
            return new CommandRun(result, File.ReadAllText(stdout), File.ReadAllText(stderr));
        }

        private void PreserveFailureEvidence()
        {
            _retainOriginalEvidence = true;
            string evidence = NewDirectory(Path.GetTempPath().TrimEnd('\\'), 47, "mega-rc-failed-");
            FailureEvidenceRoot = evidence;
            Console.Error.WriteLine("shipping command failed evidence: " + evidence + "; original case: " + _root);
            File.WriteAllText(Path.Combine(evidence, "roots.txt"), _root + Environment.NewLine +
                string.Join(Environment.NewLine, _publicationRoots)
                + (_ownStage == null ? "" : Environment.NewLine + _ownStage
                    + Environment.NewLine + DerivedSettingsFile));
            CopyRoot(_root, Path.Combine(evidence, "case"));
            for (int index = 0; index < _publicationRoots.Count; index++)
                CopyRoot(_publicationRoots[index], Path.Combine(evidence, "publication-" + index));
            _retainOriginalEvidence = false;
        }

        private static void CopyRoot(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            foreach (string directory in Directory.GetDirectories(source))
                CopyRoot(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }

        public void Dispose()
        {
            if (_unrestoredLeaf != null)
                throw new InvalidOperationException("the owned denial leaf's original permissions were not "
                    + "confirmably restored; every owned root is retained at " + _root + ", leaf "
                    + _unrestoredLeaf);
            if (_retainOriginalEvidence) return;
            var failures = new List<Exception>();
            try
            {
                foreach (string path in _publicationRoots)
                {
                    try { Directory.Delete(path, true); }
                    catch (DirectoryNotFoundException) { }
                    catch (Exception failure) { failures.Add(new IOException("publication cleanup failed: " + path, failure)); }
                }
            }
            finally
            {
                try { Directory.Delete(_root, true); }
                catch (DirectoryNotFoundException) { }
                catch (Exception failure) { failures.Add(new IOException("case cleanup failed: " + _root, failure)); }
            }
            if (_ownStage != null && FailureEvidenceRoot == null && failures.Count == 0)
            {
                string stage = _ownStage;
                _ownStage = null;
                try { StockRunnerCase.RemoveOwnHostPackage(stage); }
                catch (Exception failure) { failures.Add(new IOException("private stage cleanup failed: " + stage, failure)); }
            }
            if (failures.Count != 0) throw new AggregateException("owned shipping-command cleanup failed", failures);
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateDirectory(string path, IntPtr securityAttributes);

        [DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetShortPathName(string longPath, StringBuilder shortPath, uint bufferLength);
    }

    internal sealed class CommandRun
    {
        internal CommandRun(JobLaunchResult launch, string output, string error) { Launch = launch; Output = output; Error = error; }
        internal JobLaunchResult Launch { get; }
        internal string Output { get; }
        internal string Error { get; }
        internal string Describe() { return Launch.Describe() + " stdout=[" + Output + "] stderr=[" + Error + "]"; }
    }
}
