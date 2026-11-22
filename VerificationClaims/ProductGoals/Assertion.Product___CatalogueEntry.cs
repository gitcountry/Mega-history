//◆ Scope: Exercise bounded catalogue output and optional native context through the shipping command and owned exit.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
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
