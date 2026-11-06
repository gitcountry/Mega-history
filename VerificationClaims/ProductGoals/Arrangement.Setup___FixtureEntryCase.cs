//◆ Owns actual fixture-entry child invocation, its isolated environment and failure evidence.
//◆ Best-known arts: process isolation; exception-safe teardown.
//◇ Minimal sufficiency: One child case needs no browser or shared orchestration fixture.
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
        //◆ Above the fixture's own 60 s start budget plus the child's launch and drain, because that budget is
        //◆  now the fixture's internal profile and no case can shorten it. A case whose start legitimately
        //◆  expires therefore spends the whole 60 s, and this Job bound has to outlast one such start or the
        //◆  harness would kill the child before the fixture could report its honest Expired answer. It is a
        //◆  harness containment bound only: it decides nothing the product promises.
        private const int ChildBoundMs = 120000;
        private readonly string _root;
        private int _runs;

        internal FixtureEntryCase()
        {
            _root = Path.Combine(Path.GetTempPath(), "mega-fe-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_root, "temp"));
        }

        //◆ This test executable, beside the test assembly.
        internal static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Executable); }
        }

        //◆ The complete environment the child receives: the platform's SystemRoot and this case's TEMP and TMP,
        //◆  and nothing else. The fixture reads no setting at all now, so there is no configuration here to be
        //◆  valid or invalid, and no case can establish its condition by removing or replacing a name; nothing
        //◆  of the test host's environment reaches the child either.
        //◆ No name supplies the host image: the fixture derives it from its own package, and this child's package
        //◆  does have the real host package beside it. Nothing here is that host's own configuration, so a start
        //◆  reaches a real child that refuses its own startup and exits at once; these cases stay neutral because
        //◆  no host ever serves, not because no image exists. A genuinely absent image is StockRunnerCase's
        //◆  WithoutHostPackage case.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                { "TEMP", temp },
                { "TMP", temp },
            };
        }

        //◆ One step: an action and its arguments, each argument any text (null included).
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

        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }
    }

    //◆ One child run as observed: the owned Job's facts and each step's outcome in order.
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
