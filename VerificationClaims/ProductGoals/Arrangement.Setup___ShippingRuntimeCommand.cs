//◆ Owns real shipping-command calls, isolated roots and preserved primary/cleanup failures.
//◆ Best-known arts: exclusive resource acquisition; exception-safe cleanup.
//◇ Minimal sufficiency: One owned invocation needs no product-private composition.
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
        //◆ Set only when a denied leaf's original DACL could not be confirmably restored. Unlike the evidence
        //◆  flag above, a successful failure-evidence copy never clears it: Dispose still refuses to delete.
        private string _unrestoredLeaf;

        //◆ Root names may contain spaces; own data/.frames/publication/TEMP exist before child launch.
        //◆ Native path admission, not a deleted store-specific length quota, decides supported product targets.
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

        //◆ Captures the assertion before cleanup so a cleanup fault cannot replace it. Failed cases keep
        //◆  complete copies of all owned roots, or retain the originals if copying fails. Run already joined its Job.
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

        //◆ Creates one new, empty publication-root folder directly under the platform temp path whose full
        //◆  path is exactly length characters, and removes it on Dispose. The precondition is that the temp path leaves
        //◆  room for a name of at least one character; a longer temp path fails the case rather than shortening it.
        internal string PublicationRootOfLength(int length)
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            int leaf = length - parent.Length - 1;
            if (leaf < 1) throw new InvalidOperationException("the platform temp path " + parent + " leaves no room for a " + length + "-character root");
            string path = NewDirectory(parent, leaf, "");
            _publicationRoots.Add(path);
            return path;
        }

        //◆ Runs body with file creation denied for this test's own principal on ONE fresh leaf of this case's
        //◆  owned root, then always restores that leaf's exact original DACL before any root cleanup. An
        //◆  uncontained or reparse leaf, a denial that never took effect, or a restoration this owner cannot
        //◆  confirm refuses instead of proceeding; nothing is removed under a state it never established.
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
            //◆ Exactly this one leaf, this one principal and the create-file right alone: no inheritance to
            //◆  children, no parent or sibling, no machine or user policy.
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
                //◆ Dispose must not delete under a permission state this owner could not confirm.
                _unrestoredLeaf = leaf;
                if (primary != null)
                    throw new AggregateException("the denied case failed and its leaf's original permissions "
                        + "were not restored; owned roots retained at " + _root, primary, restoration);
                throw new InvalidOperationException("the denied leaf's original permissions were not restored; "
                    + "owned roots retained at " + _root, restoration);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◆ One probe create-new in this leaf, removed again when it succeeds: the actual observed answer to
        //◆  whether this principal may create a file there, never a guess read off the DACL text. Any other
        //◆  failure propagates rather than counting as the denial this case wanted.
        private static bool CreatesFile(string leaf)
        {
            string probe = Path.Combine(leaf, "probe-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
            try { using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { } }
            catch (UnauthorizedAccessException) { return false; }
            File.Delete(probe);
            return true;
        }

        //◆ An absent absolute path under owned platform TEMP; actual native admission determines supported use.
        internal string AbsentShortPath()
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            for (int attempt = 0; attempt < 32; attempt++)
            {
                string path = Path.Combine(parent, Guid.NewGuid().ToString("N").Substring(0, 8));
                try { File.GetAttributes(path); }
                catch (FileNotFoundException) { return path; }
                catch (DirectoryNotFoundException) { return path; }
            }
            throw new IOException("could not select an absent publication path");
        }

        //◆ CreateDirectory's native create-new answer owns the directory; an existing file or directory
        //◆  is never adopted or later deleted. Retry only name collisions, before any product operation begins.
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

        //◆ The complete process environment the EXE receives: the platform's SystemRoot, this case's TEMP
        //◆  and TMP, and every RuntimeDeployment setting with an ordinary valid value; a case removes or replaces names
        //◆  to establish its condition. Nothing of the test host's environment reaches the child.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                //◆ The platform's own actual SystemDrive, and still only the named platform values: a child
                //◆ without it resolves CommonApplicationData to empty text, so a producing mode refuses before
                //◆ it constructs anything. ProgramData and ALLUSERSPROFILE do not stand in for it.
                { "SystemDrive", Environment.GetEnvironmentVariable("SystemDrive") },
                { "TEMP", temp },
                { "TMP", temp },
                { "MEGA_DATA_ROOT", DataRoot },
                { "MEGA_PUBLICATION_ROOT", PublicationRoot },
                { "MEGA_RUNTIME_EXECUTABLE", ExecutablePath },
                { "MEGA_BROWSER_EXECUTABLE", ExecutablePath },
                { "MEGA_BROWSER_VIEWPORT_WIDTH", "1280" },
                { "MEGA_BROWSER_VIEWPORT_HEIGHT", "720" },
                { "MEGA_EVIDENCE_SETTINGS", Path.Combine(_root, "settings", "evidence.json") },
                { "MEGA_CHANNEL_MAX_FRAME_BYTES", "65536" },
                { "MEGA_EXCHANGE_TIMEOUT_MS", "1500" },
                { "MEGA_WORKER_LAUNCH_TIMEOUT_MS", "5000" },
                { "MEGA_RECONCILIATION_TIMEOUT_MS", "5000" },
                //◆ One bounded forward folder page per shared-worker pass; SharedWorker requires it, so a
                //◆ complete environment must carry it or that mode refuses before its root is built.
                { "MEGA_DISPATCH_WINDOW_ITEMS", "64" },
                { "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "2000" },
                { "MEGA_OPERATOR_READ_TIMEOUT_MS", "5000" },
                { "MEGA_REPORT_WRITE_TIMEOUT_MS", "5000" },
                { "MEGA_RECORD_MAX_ROW_BYTES", "1048576" },
                { "MEGA_REVIEW_MAX_CONCURRENT_READS", "4" },
                { "MEGA_REVIEW_PAGE_ITEMS", "100" },
                { "MEGA_REVIEW_PAGE_BYTES", "1048576" },
                //◆ ChargeBudget reserves a whole SOURCE page per ask against the operation's own total
                //◆ MaximumPageBytes above, not the actual small bytes an ask returns. The source page must
                //◆ stay well below that total (64KiB here, ample for this fixture's longest seeded row) so
                //◆ the sweep can afford more than one ask and still reach Evidence before the budget ends.
                { "MEGA_REVIEW_SOURCE_PAGE_FACTS", "2048" },
                { "MEGA_REVIEW_SOURCE_PAGE_BYTES", "65536" },
                { "MEGA_REVIEW_OUTPUT_BUFFER_BYTES", "8192" },
                { "MEGA_REVIEW_MAX_OUTPUT_BYTES", "16777216" },
            };
        }

        //◆ The EXE this test assembly's declared reference copied beside it.
        internal static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Executable); }
        }

        internal CommandRun Run(IDictionary<string, string> environment, int timeoutMs, params string[] arguments)
        {
            int run = ++_runs;
            string stdout = Path.Combine(_root, "run-" + run + ".out");
            string stderr = Path.Combine(_root, "run-" + run + ".err");
            var line = new StringBuilder(Quote(ExecutablePath));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            JobLaunchResult result = JobLaunch.RunWithEnvironment(line.ToString(), _root, environment, stdout, stderr, timeoutMs);
            return new CommandRun(result, File.ReadAllText(stdout), File.ReadAllText(stderr));
        }

        //◆ The standard Windows argument quoting that CommandLineToArgvW and the CLR invert exactly.
        private static string Quote(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return argument;
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\') { slashes++; continue; }
                text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                text.Append(c);
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }

        private void PreserveFailureEvidence()
        {
            _retainOriginalEvidence = true;
            string evidence = NewDirectory(Path.GetTempPath().TrimEnd('\\'), 47, "mega-rc-failed-");
            FailureEvidenceRoot = evidence;
            Console.Error.WriteLine("shipping command failed evidence: " + evidence + "; original case: " + _root);
            File.WriteAllText(Path.Combine(evidence, "roots.txt"), _root + Environment.NewLine +
                string.Join(Environment.NewLine, _publicationRoots));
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
            if (failures.Count != 0) throw new AggregateException("owned shipping-command cleanup failed", failures);
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateDirectory(string path, IntPtr securityAttributes);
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
