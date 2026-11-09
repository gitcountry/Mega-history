//◆ Calibrates explicit child environment isolation against a real child, and the launcher's quote/split inverse.
//◆ Best-known arts: positive and negative calibration; process isolation.
//◇ Minimal sufficiency: Two environment modes separate explicit child values from inherited ones.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace Mega.Tests.TestFacilities.Controls_TestProcesses
{
    public sealed class OwnedJobToolTest
    {
        [Fact]
        public void RunWithEnvironment_ChildSeesExactlyTheGivenVariables_AndTheHostEnvironmentIsUnchanged()
        {
            string root = OwnedFolder();
            try
            {
                IDictionary<string, string> before = HostEnvironment();
                //◇ cmd.exe supplies its own COMSPEC, PATHEXT and PROMPT only when they are absent, so the
                //◇  block names them; any other listed variable came from the launch.
                var given = new Dictionary<string, string>
                {
                    { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                    { "COMSPEC", Path.Combine(Environment.SystemDirectory, "cmd.exe") },
                    { "PATHEXT", ".COM;.EXE" },
                    { "PROMPT", "$G" },
                    { "MEGA_TOOL_PROBE", "value with spaces;and=equals" },
                    { "Mega_Tool_Mixed_Case", "x" },
                };
                JobLaunchResult explicitRun = JobLaunch.RunWithEnvironment(SetCommand(), root, given, Path.Combine(root, "explicit.out"), Path.Combine(root, "explicit.err"), 30000);
                Assert.True(explicitRun.NormalCompletion && explicitRun.SingleProcess && explicitRun.ExitCode == 0, explicitRun.Describe());
                //◆ Listings may hold the host's real values when the launcher leaks them; each comparison
                //◆  that reads one fails with a fixed message and never prints, hashes or logs a value.
                Assert.True(Same(Sorted(given), Sorted(Listed(Path.Combine(root, "explicit.out")))), "the explicit child's environment differs from the given block (values withheld)");

                //◇ The probe can see an inherited variable: the same child under Run lists the host's own
                //◇  variables, so the explicit run's missing host names are an observed absence.
                JobLaunchResult inherited = JobLaunch.Run(SetCommand(), root, Path.Combine(root, "inherited.out"), Path.Combine(root, "inherited.err"), 30000, IntPtr.Zero);
                Assert.True(inherited.NormalCompletion && inherited.ExitCode == 0, inherited.Describe());
                IDictionary<string, string> inheritedListing = Listed(Path.Combine(root, "inherited.out"));
                string hostOnly = null;
                foreach (string name in before.Keys) if (!given.ContainsKey(name) && !name.StartsWith("=", StringComparison.Ordinal)) { hostOnly = name; break; }
                Assert.NotNull(hostOnly);
                Assert.True(inheritedListing.ContainsKey(hostOnly), "inherited child did not list host variable " + hostOnly);
                Assert.False(Listed(Path.Combine(root, "explicit.out")).ContainsKey(hostOnly));

                Assert.True(Same(Sorted(before), Sorted(HostEnvironment())), "the launcher changed the test host's environment (values withheld)");
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void RunWithEnvironment_RefusesAnIncompleteOrMalformedBlock_BeforeAnyChildExists()
        {
            string root = OwnedFolder();
            try
            {
                string output = Path.Combine(root, "never.out");
                Assert.Throws<ArgumentNullException>(() => JobLaunch.RunWithEnvironment(SetCommand(), root, null, output, output + ".err", 30000));
                Assert.Throws<ArgumentException>(() => JobLaunch.RunWithEnvironment(SetCommand(), root, new Dictionary<string, string> { { "A=B", "x" } }, output, output + ".err", 30000));
                Assert.Throws<ArgumentException>(() => JobLaunch.RunWithEnvironment(SetCommand(), root, new Dictionary<string, string> { { "A", "x\0y" } }, output, output + ".err", 30000));
                Assert.Throws<ArgumentException>(() => JobLaunch.RunWithEnvironment(SetCommand(), root, new Dictionary<string, string> { { "A", null } }, output, output + ".err", 30000));
                Assert.Throws<ArgumentException>(() => JobLaunch.RunWithEnvironment(SetCommand(), root, new Dictionary<string, string> { { "Name", "1" }, { "NAME", "2" } }, output, output + ".err", 30000));
                Assert.False(File.Exists(output));
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void Arguments_SplitsAQuotedCommandLineByExactPosition_AndIsNullWithNoCommandLine()
        {
            string[] parts = JobLaunch.Arguments("\"C:\\Program Files\\App.exe\" --mode worker \"an arg with spaces\"");
            Assert.Equal(new[] { "C:\\Program Files\\App.exe", "--mode", "worker", "an arg with spaces" }, parts);
            Assert.Null(JobLaunch.Arguments(null));
        }

        [Fact]
        public void Quote_RoundTripsOneArgumentThroughTheNativeParser()
        {
            const string Argv0 = "mega-dummy-argv0.exe";
            string[] originals =
            {
                "",
                "plain",
                " ",
                "say \"hi\"",
                "C:\\Program Files\\",
                "a\\\"b",
                "a\tb",
            };
            //◇ CommandLineToArgvW parses argv[0] by its own rules, so the inverse is claimed only for the
            //◇  positions after a fixed dummy image name.
            string line = JobLaunch.Quote(Argv0);
            foreach (string original in originals) line = line + " " + JobLaunch.Quote(original);
            string[] parts = JobLaunch.Arguments(line);
            Assert.Equal(originals.Length + 1, parts.Length);
            Assert.Equal(Argv0, parts[0]);
            for (int at = 0; at < originals.Length; at++) Assert.Equal(originals[at], parts[at + 1]);
        }

        private static string SetCommand()
        {
            return "\"" + Path.Combine(Environment.SystemDirectory, "cmd.exe") + "\" /d /c set";
        }

        private static string OwnedFolder()
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-ownedjob-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        private static IDictionary<string, string> HostEnvironment()
        {
            var host = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables()) host[(string)entry.Key] = (string)entry.Value;
            return host;
        }

        private static IDictionary<string, string> Listed(string path)
        {
            var listed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.Length == 0) continue;
                int split = line.IndexOf('=');
                Assert.True(split > 0, "a listing line is not NAME=VALUE (line withheld)");
                listed.Add(line.Substring(0, split), line.Substring(split + 1));
            }
            return listed;
        }

        private static bool Same(List<string> expected, List<string> actual)
        {
            if (expected.Count != actual.Count) return false;
            for (int i = 0; i < expected.Count; i++) if (!string.Equals(expected[i], actual[i], StringComparison.Ordinal)) return false;
            return true;
        }

        private static List<string> Sorted(IDictionary<string, string> variables)
        {
            var lines = new List<string>();
            foreach (KeyValuePair<string, string> pair in variables) lines.Add(pair.Key.ToUpperInvariant() + "=" + pair.Value);
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }
    }
}
