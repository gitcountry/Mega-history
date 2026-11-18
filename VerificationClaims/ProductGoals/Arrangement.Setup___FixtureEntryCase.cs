//◆ Scope: Owns actual fixture-entry child invocation, its isolated environment and failure evidence.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    internal sealed class FixtureEntryCase
    {
        internal const string Executable = "Mega.Tests.ProductGoals.exe";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the child Job outlast the fixture's internal 60-second start budget and child drain.
        //◇   Because:    A legitimate Expired must reach its caller before containment ends the child. This is a
        //◇               harness bound.
        private const int ChildBoundMs = 120000;
        private readonly string _root;
        private int _runs;

        internal FixtureEntryCase()
        {
            _root = Path.Combine(Path.GetTempPath(), "mega-fe-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_root, "temp"));
        }

        //◆ Duty:
        //◆   Actor:      The fixture-entry course.
        //◆   Do:         Retain child inputs and reports after any failed assertion or cleanup, with the original
        //◆               failure attached to the diagnostic path.
        internal static void With(Action<FixtureEntryCase> assertion)
        {
            var entry = new FixtureEntryCase();
            try { assertion(entry); }
            catch (Exception failure)
            {
                throw new AggregateException("fixture-entry failure; retained " + entry._root, failure);
            }
            try { if (Directory.Exists(entry._root)) Directory.Delete(entry._root, true); }
            catch (Exception cleanup)
            {
                throw new AggregateException("fixture-entry cleanup failed; retained " + entry._root, cleanup);
            }
        }

        internal static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Executable); }
        }

        //◆ Scope:
        //◆   Covers:     Give the fixture child only SystemRoot and this case's TEMP and TMP. Its deployment derives
        //◆               the real staged sibling host image. A start can launch a real host that refuses its own
        //◆               startup and never serves.
        //◆   Excludes:   Inherited environment, a portability guarantee or a physically absent host image.
        //◆               WithoutHostPackage owns the latter.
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
            string line = JobLaunch.Quote(ExecutablePath) + " fixture " + JobLaunch.Quote(stepsPath) + " " + JobLaunch.Quote(report);
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, _root, environment, stdout, stderr, ChildBoundMs);
            string[] reported = File.Exists(report) ? File.ReadAllLines(report) : new string[0];
            return new FixtureRun(launch, reported, File.Exists(stderr) ? File.ReadAllText(stderr) : "");
        }

    }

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
