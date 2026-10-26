// ◆ Owns one fixture-entry case's root and runs this test executable's fixture-steps child in an owned Job with a
//   complete explicit environment; the assertions own every oracle.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    internal sealed class FixtureEntryCase : IDisposable
    {
        internal const string Executable = "Mega.Tests.ProductGoals.exe";
        private const int ChildBoundMs = 60000;
        private readonly string _root;
        private int _runs;

        internal FixtureEntryCase()
        {
            _root = Path.Combine(Path.GetTempPath(), "mega-fe-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_root, "temp"));
        }

        // [Constraint] An absolute path in this case's root where no file exists: a start against it fails, so no case
        //   here launches a runtime host.
        internal string AbsentHostImage { get { return Path.Combine(_root, "absent-host", "Mega.Runtime.exe"); } }

        // [Constraint] This test executable, beside the test assembly.
        internal static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Executable); }
        }

        // [Constraint] The complete environment the child receives: the platform's SystemRoot, this case's TEMP and
        //   TMP, and every fixture-entry setting with an ordinary valid value (the host image is AbsentHostImage). A
        //   case removes or replaces names to establish its condition; nothing of the test host's environment reaches
        //   the child.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                { "TEMP", temp },
                { "TMP", temp },
                { "MEGA_RUNTIME_EXECUTABLE", AbsentHostImage },
                { "MEGA_CHANNEL_MAX_FRAME_BYTES", "65536" },
                { "MEGA_FIXTURE_START_TIMEOUT_MS", "20000" },
                { "MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS", "10000" },
                { "MEGA_FIXTURE_RELEASE_TIMEOUT_MS", "10000" },
                { "MEGA_FIXTURE_ROW_TIMEOUT_MS", "10000" },
                { "MEGA_FIXTURE_RETIRE_TIMEOUT_MS", "10000" },
            };
        }

        // [Constraint] One step: an action and its arguments, each argument any text (null included).
        internal static string Step(string action, params string[] arguments)
        {
            var line = new StringBuilder(action);
            foreach (string argument in arguments) line.Append(' ').Append(ChildText.Encode(argument));
            return line.ToString();
        }

        internal FixtureRun Run(IDictionary<string, string> environment, params string[] steps)
        {
            int run = ++_runs;
            string stepsPath = Path.Combine(_root, "steps-" + run + ".txt");
            string report = Path.Combine(_root, "report-" + run + ".txt");
            File.WriteAllLines(stepsPath, steps);
            string stdout = Path.Combine(_root, "child-" + run + ".out");
            string stderr = Path.Combine(_root, "child-" + run + ".err");
            string line = Quote(ExecutablePath) + " fixture " + Quote(stepsPath) + " " + Quote(report);
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, _root, environment, stdout, stderr, ChildBoundMs);
            string[] reported = File.Exists(report) ? File.ReadAllLines(report) : new string[0];
            return new FixtureRun(launch, reported, File.Exists(stderr) ? File.ReadAllText(stderr) : "");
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

    // [Constraint] One child run as observed: the owned Job's facts and each step's outcome in order.
    internal sealed class FixtureRun
    {
        internal FixtureRun(JobLaunchResult launch, string[] report, string error)
        {
            Launch = launch;
            Error = error;
            Steps = report.Select(StepOutcome.Parse).ToArray();
        }

        internal JobLaunchResult Launch { get; }
        internal string Error { get; }
        internal StepOutcome[] Steps { get; }

        internal string Describe()
        {
            return Launch.Describe() + " steps=[" + string.Join("; ", Steps.Select(s => s.ToString())) + "] stderr=" + Error;
        }
    }

    internal sealed class StepOutcome
    {
        private StepOutcome(bool returned, string value, string exceptionType, string parameter, string message) { Returned = returned; Value = value; ExceptionType = exceptionType; Parameter = parameter; Message = message; }
        internal bool Returned { get; }
        internal string Value { get; }
        internal string ExceptionType { get; }
        internal string Parameter { get; }
        internal string Message { get; }

        internal static StepOutcome Parse(string line)
        {
            string[] parts = line.Split(' ');
            if (parts[0] == "ok") return new StepOutcome(true, ChildText.Decode(parts[1]), null, null, null);
            return new StepOutcome(false, null, parts[1], ChildText.Decode(parts[2]), ChildText.Decode(parts[3]));
        }

        public override string ToString()
        {
            return Returned ? "ok " + (Value ?? "null") : "threw " + ExceptionType + " param=" + (Parameter ?? "null") + " " + Message;
        }
    }
}
