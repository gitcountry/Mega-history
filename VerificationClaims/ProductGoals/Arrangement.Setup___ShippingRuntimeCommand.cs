// ◆ Owns one product case's roots and runs the shipping runtime command EXE in an owned Job with an explicit
//   environment; the assertions own every oracle.
using System;
using System.Collections.Generic;
using System.IO;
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

        // [Constraint] dataRootLeaf may hold spaces; the data root, its .frames child and the publication root exist,
        //   nothing else is provisioned. The child's TEMP and TMP are this case's own folder. The publication root is
        //   a short folder of the platform temp path, never under the case folder: a sealed-source staging path adds
        //   213 characters to the root and a Windows file path holds 259, so a long root can never publish.
        internal ShippingRuntimeCommand(string dataRootLeaf)
        {
            _root = Path.Combine(Path.GetTempPath(), "mega-rc-" + Guid.NewGuid().ToString("N"));
            DataRoot = Path.Combine(_root, dataRootLeaf);
            Directory.CreateDirectory(Path.Combine(DataRoot, ".frames"));
            PublicationRoot = PublicationRootOfLength(Path.GetTempPath().TrimEnd('\\').Length + 1 + 8);
            Directory.CreateDirectory(Path.Combine(_root, "temp"));
        }

        // [Constraint] Creates one new, empty publication-root folder directly under the platform temp path whose full
        //   path is exactly length characters, and removes it on Dispose. The precondition is that the temp path leaves
        //   room for a name of at least one character; a longer temp path fails the case rather than shortening it.
        internal string PublicationRootOfLength(int length)
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            int leaf = length - parent.Length - 1;
            if (leaf < 1) throw new InvalidOperationException("the platform temp path " + parent + " leaves no room for a " + length + "-character root");
            string name = (Guid.NewGuid().ToString("N") + new string('p', leaf)).Substring(0, leaf);
            string path = Path.Combine(parent, name);
            Directory.CreateDirectory(path);
            _publicationRoots.Add(path);
            return path;
        }

        // [Constraint] A new absolute path of at most the budget that does not exist, under the platform temp path.
        internal string AbsentShortPath()
        {
            return Path.Combine(Path.GetTempPath().TrimEnd('\\'), Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        internal string DataRoot { get; }
        internal string PublicationRoot { get; }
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
            return new CommandRun(result, File.ReadAllText(stdout), File.ReadAllText(stderr));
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

        public void Dispose()
        {
            foreach (string path in _publicationRoots) if (Directory.Exists(path)) Directory.Delete(path, true);
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }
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
