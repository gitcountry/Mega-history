//◆ Scope: Exercise bounded catalogue output and optional native context through the shipping command and owned exit.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class CatalogueEntryProductTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueEntry@1
        //◇   Fact: Foreign reads need no native deployment; a supplied Record root is strictly admitted and used.
        [Fact]
        public void Catalogue_ExportsForeignMetadataWithoutNativeContext_AndStrictlyAdmitsAConfiguredRoot()
        {
            ShippingRuntimeCommand.WithRoots("catalogue", command =>
            {
                string homes = Inputs(command);
                var environment = command.CompleteEnvironment();
                environment.Remove("MEGA_DATA_ROOT");
                environment.Remove("MEGA_PUBLICATION_ROOT");
                environment.Remove("MEGA_BROWSER_EXECUTABLE");
                CommandRun run = command.Run(environment, 30000, "--mega-review", "catalogue", "--homes", homes, "--format", "json");
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                Assert.Equal("", run.Error);
                using (JsonDocument json = JsonDocument.Parse(run.Output))
                {
                    JsonElement root = json.RootElement;
                    Assert.Equal("catalogue", root.GetProperty("view").GetString());
                    JsonElement document = root.GetProperty("answer").GetProperty("document");
                    Assert.Equal(2, document.GetProperty("homes").GetArrayLength());
                    JsonElement[] tests = document.GetProperty("tests").EnumerateArray().ToArray();
                    Assert.Equal(2, tests.Length);
                    JsonElement foreign = tests.Single(test => test.GetProperty("identity").GetProperty("home").GetString() == "xml");
                    Assert.Equal("Orders/Save/Persists", foreign.GetProperty("metadata").GetProperty("rule").GetString());
                    Assert.Equal("save@1", foreign.GetProperty("metadata").GetProperty("source").GetProperty("value").GetString());
                    Assert.Equal("Fail", foreign.GetProperty("result").GetProperty("outcome").GetString());
                    Assert.Equal("failure", foreign.GetProperty("result").GetProperty("rawOutcome").GetString());
                    Assert.Equal("expected <script> & actual", foreign.GetProperty("result").GetProperty("message").GetString());
                    Assert.Equal(JsonValueKind.Null, foreign.GetProperty("result").GetProperty("evidence").ValueKind);
                    JsonElement native = tests.Single(test => test.GetProperty("identity").GetProperty("home").GetString() == "native");
                    Assert.Equal("NoResult", native.GetProperty("standing").GetString());
                    Assert.Equal(JsonValueKind.Null, native.GetProperty("result").ValueKind);
                    Assert.Contains(document.GetProperty("homes").EnumerateArray(), home =>
                        home.GetProperty("name").GetString() == "native"
                        && home.GetProperty("reason").GetString().Contains("native results unavailable"));
                    Assert.Contains(document.GetProperty("inputs").EnumerateArray(), input =>
                        input.GetProperty("role").GetString() == "Source" && input.GetProperty("sha256").GetString().Length == 64);
                }
                CommandRun text = command.Run(environment, 30000, "--mega-review", "catalogue", "--homes", homes, "--home", "xml");
                Assert.Equal(0, text.Launch.ExitCode);
                Assert.Contains("view: catalogue", text.Output);
                Assert.Contains("raw: failure", text.Output);
                Assert.DoesNotContain("home: native", text.Output);
                Assert.True(text.Launch.NormalCompletion && text.Launch.SingleProcess, text.Describe());
                environment["MEGA_DATA_ROOT"] = Path.Combine(command.Root, "missing-catalogue-root");
                CommandRun invalidRoot = command.Run(environment, 30000, "--mega-review", "catalogue", "--homes", homes,
                    "--format", "json");
                Assert.True(invalidRoot.Launch.NormalCompletion && invalidRoot.Launch.SingleProcess, invalidRoot.Describe());
                Assert.Equal(2, invalidRoot.Launch.ExitCode);
                Assert.Equal("", invalidRoot.Output);
                Assert.StartsWith("deployment refused: MEGA_DATA_ROOT is not an existing local physical path:",
                    invalidRoot.Error.Trim());
                environment["MEGA_DATA_ROOT"] = command.DataRoot;
                CommandRun configuredRoot = command.Run(environment, 30000, "--mega-review", "catalogue", "--homes", homes,
                    "--format", "json");
                Assert.True(configuredRoot.Launch.NormalCompletion && configuredRoot.Launch.SingleProcess,
                    configuredRoot.Describe());
                Assert.Equal(0, configuredRoot.Launch.ExitCode);
                using (JsonDocument json = JsonDocument.Parse(configuredRoot.Output))
                {
                    Assert.Equal(2, json.RootElement.GetProperty("answer").GetProperty("document")
                        .GetProperty("tests").GetArrayLength());
                    JsonElement native = Assert.Single(json.RootElement.GetProperty("answer").GetProperty("document")
                        .GetProperty("homes").EnumerateArray(), item => item.GetProperty("name").GetString() == "native");
                    Assert.DoesNotContain("no data root", native.GetProperty("reason").GetString() ?? "");
                }
                Assert.Empty(Directory.GetFiles(Path.Combine(command.Root, "temp"), "review-*.stage"));
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.CatalogueEntry@1
        //◇   Fact: A request bound returns no partial matrix; malformed catalogue options refuse before deployment.
        [Fact]
        public void Catalogue_RefusesOverBoundWithoutPartialData_AndRejectsForeignViewOptionsBeforeDeployment()
        {
            ShippingRuntimeCommand.WithRoots("catalogue", command =>
            {
                string homes = Inputs(command);
                var environment = command.CompleteEnvironment();
                environment.Remove("MEGA_DATA_ROOT");
                CommandRun bound = command.Run(environment, 30000, "--mega-review", "catalogue", "--homes", homes,
                    "--max-tests", "1", "--format", "json");
                Assert.True(bound.Launch.NormalCompletion && bound.Launch.SingleProcess, bound.Describe());
                Assert.Equal(2, bound.Launch.ExitCode);
                using (JsonDocument json = JsonDocument.Parse(bound.Output))
                {
                    JsonElement answer = json.RootElement.GetProperty("answer");
                    Assert.Equal("Refused", answer.GetProperty("status").GetString());
                    Assert.Equal(JsonValueKind.Null, answer.GetProperty("document").ValueKind);
                }
                CommandRun malformed = command.Run(environment, 30000, "--mega-review", "catalogue", "--homes", homes,
                    "--execution", "not-a-catalogue-selector");
                Assert.True(malformed.Launch.NormalCompletion && malformed.Launch.SingleProcess, malformed.Describe());
                Assert.Equal(2, malformed.Launch.ExitCode);
                Assert.Equal("", malformed.Output);
                Assert.Equal("invalid invocation: unknown catalogue option", malformed.Error.Trim());
            });
        }

        [Fact]
        public void DimensionSlice_PreparePreservesSourceAndJoinsItsOwnReceipt_OrRefusesBeforeLaunch()
        {
            ShippingRuntimeCommand.WithRoots("catalogue", command =>
            {
                string wiki = Path.Combine(command.Root, "wiki");
                string folder = Path.Combine(wiki, "Slice", "Orders", "Save");
                Directory.CreateDirectory(folder);
                string page = Path.Combine(folder, "Chosen.wiki");
                const string excluded = "|middle|Drop|\r\n";
                const string source = "---\r\nTest\r\n---\r\n!|case|\r\n|input|#@report|\r\n"
                    + "|first|Keep|\r\n" + excluded + "|last|Keep|";
                File.WriteAllText(page, source);
                byte[] original = File.ReadAllBytes(page);
                string homes = Path.Combine(command.Root, "suite homes.json");
                const string home = "{\"version\":1,\"homes\":[{\"name\":\"fit\",\"root\":\"wiki\",\"kind\":\"fitnesse\","
                    + "\"prefix\":[\"Slice\"],\"parts\":[0,1,-1],\"markers\":{\"prefix\":\"!comment\",\"scope\":\"Scope:\","
                    + "\"source\":\"Source:\",\"costReason\":\"Because:\"},\"levels\":[{\"prefix\":\"\",\"name\":\"unit\",\"cost\":0}]";
                File.WriteAllText(homes, home + "}]}");
                string prepared = Path.Combine(command.Root, "prepared");
                CommandRun success = PrepareSlice(command, homes, wiki, "report=Keep", prepared);
                Assert.True(success.Launch.ExitCode == 0, success.Describe());
                using (JsonDocument selected = JsonDocument.Parse(success.Output))
                {
                    Assert.Equal("Prepared", selected.RootElement.GetProperty("standing").GetString());
                    Assert.Equal("Slice.Orders.Save.Chosen", Assert.Single(selected.RootElement.GetProperty("pages").EnumerateArray()).GetString());
                }
                Assert.Equal(original, File.ReadAllBytes(page));
                Assert.Equal(Encoding.UTF8.GetBytes(source.Replace(excluded, "")), File.ReadAllBytes(Path.Combine(prepared,
                    "FitNesseRoot", "Slice", "Orders", "Save", "Chosen.wiki")));

                string empty = Path.Combine(command.Root, "empty");
                CommandRun noMatch = PrepareSlice(command, homes, wiki, "report=Absent", empty);
                Assert.Equal(3, noMatch.Launch.ExitCode);
                Assert.Contains("NoTestsRun", noMatch.Output);
                Assert.False(Directory.Exists(Path.Combine(empty, "FitNesseRoot")));
                string unknown = Path.Combine(command.Root, "unknown");
                Assert.Contains("dimension is not declared", PrepareSlice(command, homes, wiki, "unknown=Keep", unknown).Error);
                Assert.False(Directory.Exists(unknown));
                string nested = Path.Combine(wiki, "nested");
                Assert.Contains("fresh destination outside", PrepareSlice(command, homes, wiki, "report=Keep", nested).Error);
                Assert.False(Directory.Exists(nested));

                File.WriteAllText(Path.Combine(command.Root, "result.xml"), "<testsuite name='Slice'>"
                    + "<testcase name='Slice.Orders.Save.Chosen' assertions='1'/></testsuite>");
                File.WriteAllText(homes, home + ",\"result\":{\"path\":\"../result.xml\",\"kind\":\"fitnesse\","
                    + "\"run\":\"slice-run\",\"selection\":\"../prepared/selection.json\"}}]}");
                Assert.Equal(new[] { "Selected", "NotRun", "Selected" }, ReadSliceSelection(command, homes));

                File.WriteAllText(Path.Combine(command.Root, "result.xml"),
                    "<testResults><FitNesseVersion>v20260313</FitNesseVersion><rootPath>Slice.Orders.Save.Chosen</rootPath>"
                    + "<result><relativePageName>Chosen</relativePageName><date>2026-11-24T11:25:21-05:00</date>"
                    + "<runTimeInMillis>2653</runTimeInMillis><counts><right>2</right><wrong>0</wrong><ignores>0</ignores>"
                    + "<exceptions>0</exceptions></counts></result><totalRunTimeInMillis>4512</totalRunTimeInMillis></testResults>");
                CommandRun timed = command.Run(command.CompleteEnvironment(), 30000, "--mega-review", "catalogue",
                    "--homes", homes, "--format", "json");
                Assert.True(timed.Launch.NormalCompletion && timed.Launch.ExitCode == 0, timed.Describe());
                using (JsonDocument json = JsonDocument.Parse(timed.Output))
                {
                    JsonElement test = Assert.Single(json.RootElement.GetProperty("answer").GetProperty("document")
                        .GetProperty("tests").EnumerateArray());
                    Assert.Equal("Pass", test.GetProperty("result").GetProperty("outcome").GetString());
                    Assert.Equal(2653, test.GetProperty("result").GetProperty("reportedPageElapsedMilliseconds").GetInt32());
                }

                File.WriteAllText(page, source + "\r\n");
                Assert.Equal(new string[] { null, null, null }, ReadSliceSelection(command, homes));

                File.WriteAllText(homes, home + "}]}");
                File.WriteAllText(page, source + "\r\n!include .Other\r\n");
                string unsupported = Path.Combine(command.Root, "unsupported");
                Assert.Contains("unsupported case page", PrepareSlice(command, homes, wiki, "report=Keep", unsupported).Error);
                Assert.False(Directory.Exists(unsupported));
            });
        }

        private static string[] ReadSliceSelection(ShippingRuntimeCommand command, string homes)
        {
            CommandRun run = command.Run(command.CompleteEnvironment(), 30000, "--mega-review", "catalogue", "--homes", homes, "--format", "json");
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == 0, run.Describe());
            using (JsonDocument output = JsonDocument.Parse(run.Output))
            {
                JsonElement authoring = output.RootElement.GetProperty("answer").GetProperty("document").GetProperty("authoring");
                JsonElement page = Assert.Single(authoring.GetProperty("dimensionPages").EnumerateArray());
                return page.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("selection").GetString()).ToArray();
            }
        }

        private static CommandRun PrepareSlice(ShippingRuntimeCommand command, string homes, string wiki, string filter, string destination)
        {
            string system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0");
            string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "New-FitNesseSlice.ps1");
            string line = string.Join(" ", new[] { Path.Combine(system, "powershell.exe"), "-NoProfile", "-NonInteractive",
                "-ExecutionPolicy", "Bypass", "-File", script, "-RuntimeEntry", ShippingRuntimeCommand.ExecutablePath,
                "-HomesFile", homes, "-Home", "fit", "-WikiRoot", wiki, "-Run", "slice-run", "-Where", filter,
                "-Destination", destination }.Select(JobLaunch.Quote));
            Dictionary<string, string> environment = command.CompleteEnvironment();
            environment["PSModulePath"] = Path.Combine(system, "Modules");
            string output = Path.Combine(command.Root, "slice.out");
            string error = Path.Combine(command.Root, "slice.err");
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, command.Root, environment, output, error, 30000);
            var result = new CommandRun(launch, File.ReadAllText(output), File.ReadAllText(error));
            Assert.True(launch.NormalCompletion, result.Describe());
            return result;
        }

        private static string Inputs(ShippingRuntimeCommand command)
        {
            File.WriteAllText(Path.Combine(command.DataRoot, "definitions.xml"), "<testsuite name='checks'>"
                + "<testcase classname='Checks.Orders.Save' name='Persists' file='source.txt' line='2' endLine='3'/></testsuite>");
            File.WriteAllText(Path.Combine(command.DataRoot, "source.txt"), "// Scope: save\n// Source: save@1\nopaque body");
            File.WriteAllText(Path.Combine(command.DataRoot, "results.xml"), "<testsuite name='checks'>"
                + "<testcase classname='Checks.Orders.Save' name='Persists'><failure message='expected &lt;script&gt; &amp; actual'/></testcase></testsuite>");
            const string common = "\"root\":\".\",\"kind\":\"junit\",\"prefix\":[\"Checks\"],\"parts\":[0,1,-1],"
                + "\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                + "\"levels\":[{\"prefix\":\"\",\"name\":\"unit\",\"cost\":0}],\"definitions\":[\"definitions.xml\"],";
            string homes = Path.Combine(command.DataRoot, "homes.json");
            File.WriteAllText(homes, "{\"version\":1,\"homes\":[{\"name\":\"xml\"," + common
                + "\"result\":{\"path\":\"results.xml\",\"kind\":\"junit\",\"run\":\"selected\"}},{\"name\":\"native\","
                + common + "\"result\":{\"kind\":\"record\",\"run\":\"selected\"}}]}");
            return homes;
        }
    }
}
