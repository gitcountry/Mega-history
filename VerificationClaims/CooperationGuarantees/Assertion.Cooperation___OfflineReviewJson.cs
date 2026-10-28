// ◆ Actual public producers/stores and the shipping read entry preserve fixed JSON facts without a private seam.
using System.Text.Json;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class OfflineReviewJsonCooperationTest
    {
        [Fact]
        public void ReviewJson_UsesVersion1AndPreservesEmptyLocateAndItsOriginalBoundedSelection()
        {
            OfflineReviewJsonCase.WithCase(owner =>
            {
                owner.Seed("json-baseline", new ExternalReferences("json-run", "present-test", "attempt-1"));
                ReviewCommand plain = owner.Read("locate", "--test", "missing-test", "--max-items", "1", "--max-bytes", "1048576");
                Assert.True(plain.Launch.NormalCompletion && plain.Launch.ExitCode == 0, plain.Describe());
                Assert.Contains("items: 0", plain.Output);
                ReviewCommand json = owner.Read("locate", "--test", "missing-test", "--max-items", "1", "--max-bytes", "1048576", "--format", "json");
                Assert.True(json.Launch.NormalCompletion && json.Launch.ExitCode == 0, json.Describe());
                using (JsonDocument document = JsonDocument.Parse(json.Output))
                {
                    JsonElement root = document.RootElement;
                    Assert.Equal("mega.offline-review", root.GetProperty("schema").GetString());
                    Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
                    Assert.Equal("locate", root.GetProperty("view").GetString());
                    Assert.Equal("missing-test", root.GetProperty("request").GetProperty("selector").GetProperty("externalReferences").GetProperty("test").GetString());
                    Assert.Equal(1, root.GetProperty("request").GetProperty("maxItems").GetInt32());
                    Assert.Equal("1048576", root.GetProperty("request").GetProperty("maxBytes").GetString());
                    Assert.Equal("Page", root.GetProperty("answer").GetProperty("status").GetString());
                    Assert.Equal(0, root.GetProperty("answer").GetProperty("items").GetArrayLength());
                    Assert.Equal(JsonValueKind.Null, root.GetProperty("answer").GetProperty("continuation").ValueKind);
                    Assert.True(root.GetProperty("answer").GetProperty("traversalComplete").GetBoolean());
                }
            });
        }
    }
}
