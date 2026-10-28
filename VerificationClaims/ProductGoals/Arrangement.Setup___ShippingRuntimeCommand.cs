// ◆ Owns one product case's roots and runs the shipping runtime command EXE in an owned Job with an explicit
//   environment; the assertions own every oracle.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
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

        // [Constraint] dataRootLeaf may hold spaces; the data root, its .frames child and the publication root exist,
        //   nothing else is provisioned. The child's TEMP and TMP are this case's own folder. The publication root is
        //   a short folder of the platform temp path, within PublicationRootBudget.MaxLength. Check that precondition
        //   before creating either root, so an unsuitable TEMP cannot masquerade as a startup-path refusal.
        internal ShippingRuntimeCommand(string dataRootLeaf)
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            int publicationLength = parent.Length + 1 + 8;
            if (publicationLength > PublicationRootBudget.MaxLength)
                throw new InvalidOperationException("the platform TEMP leaves no room for the publication-root budget");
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

        // [Constraint] Captures the assertion before cleanup so a cleanup fault cannot replace it. Failed cases keep
        //   complete copies of all owned roots, or retain the originals if copying fails. Run already joined its Job.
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

        // [Constraint] Creates one new, empty publication-root folder directly under the platform temp path whose full
        //   path is exactly length characters, and removes it on Dispose. The precondition is that the temp path leaves
        //   room for a name of at least one character; a longer temp path fails the case rather than shortening it.
        internal string PublicationRootOfLength(int length)
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            int leaf = length - parent.Length - 1;
            if (leaf < 1) throw new InvalidOperationException("the platform temp path " + parent + " leaves no room for a " + length + "-character root");
            string path = NewDirectory(parent, leaf, "");
            _publicationRoots.Add(path);
            return path;
        }

        // [Constraint] A new absolute path of at most the budget that does not exist, under the platform temp path.
        internal string AbsentShortPath()
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            if (parent.Length + 1 + 8 > PublicationRootBudget.MaxLength)
                throw new InvalidOperationException("the platform TEMP exceeds the publication-root budget");
            for (int attempt = 0; attempt < 32; attempt++)
            {
                string path = Path.Combine(parent, Guid.NewGuid().ToString("N").Substring(0, 8));
                try { File.GetAttributes(path); }
                catch (FileNotFoundException) { return path; }
                catch (DirectoryNotFoundException) { return path; }
            }
            throw new IOException("could not select an absent publication path");
        }

        // [Constraint] CreateDirectory's native create-new answer owns the directory; an existing file or directory
        //   is never adopted or later deleted. Retry only name collisions, before any product operation begins.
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

        // [Constraint] The complete process environment the EXE receives: the platform's SystemRoot, this case's TEMP
        //   and TMP, and every RuntimeDeployment setting with an ordinary valid value; a case removes or replaces names
        //   to establish its condition. Nothing of the test host's environment reaches the child.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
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
                { "MEGA_WORKER_WAITER_TIMEOUT_MS", "2000" },
                { "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "2000" },
                { "MEGA_OPERATOR_READ_TIMEOUT_MS", "5000" },
                { "MEGA_REPORT_WRITE_TIMEOUT_MS", "5000" },
            };
        }

        // [Constraint] The EXE this test assembly's declared reference copied beside it.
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
            return new CommandRun(result, File.ReadAllText(stdout), File.ReadAllText(stderr), stdout);
        }

        // [Constraint] The standard Windows argument quoting that CommandLineToArgvW and the CLR invert exactly.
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
        private readonly string _stdout;
        internal CommandRun(JobLaunchResult launch, string output, string error, string stdout = null)
        { Launch = launch; Output = output; Error = error; _stdout = stdout; }
        internal JobLaunchResult Launch { get; }
        internal string Output { get; }
        internal string Error { get; }
        // [Constraint] Retain the completed fixture's exact stdout bytes before its owner cleans the case root.
        //   The caller supplies a fresh outer evidence path; never serialize Output or overwrite existing evidence.
        internal void RetainStdout(string destination)
        {
            if (_stdout == null) throw new InvalidOperationException("this command fixture supplied no stdout locator");
            File.Copy(_stdout, destination, false);
        }
        internal string Describe() { return Launch.Describe() + " stdout=[" + Output + "] stderr=[" + Error + "]"; }
    }
}
