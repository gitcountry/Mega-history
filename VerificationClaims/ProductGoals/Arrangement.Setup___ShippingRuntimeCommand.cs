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
        private int _runs;

        // [Constraint] dataRootLeaf may hold spaces; the data root, its .frames child and the publication root exist,
        //   nothing else is provisioned. The child's TEMP and TMP are this case's own folder.
        internal ShippingRuntimeCommand(string dataRootLeaf)
        {
            _root = Path.Combine(Path.GetTempPath(), "mega-rc-" + Guid.NewGuid().ToString("N"));
            DataRoot = Path.Combine(_root, dataRootLeaf);
            PublicationRoot = Path.Combine(_root, "publication");
            Directory.CreateDirectory(Path.Combine(DataRoot, ".frames"));
            Directory.CreateDirectory(PublicationRoot);
            Directory.CreateDirectory(Path.Combine(_root, "temp"));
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
