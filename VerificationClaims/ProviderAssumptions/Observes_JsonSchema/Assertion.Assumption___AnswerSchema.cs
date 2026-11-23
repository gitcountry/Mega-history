//◆ Scope: Pin the validator's Draft 2020-12 scalar semantics and stable violation keywords.
using System;
using System.Linq;
using System.Text.Json.Nodes;
using Json.Schema;
using Xunit;

namespace Mega.Tests.ProviderAssumptions.Observes_JsonSchema
{
    public sealed class AnswerSchemaAssumptionTest
    {
        [Fact]
        public void Draft202012_ReportsTheKeywordForEachObservedViolation()
        {
            const string schema = "{\"type\":\"object\",\"required\":[\"id\",\"state\"],"
                + "\"properties\":{\"id\":{\"type\":\"integer\"},\"state\":{\"type\":\"string\",\"enum\":[\"ready\"]}}}";
            Assert.True(Evaluate(schema, "{\"state\":\"ready\",\"id\":7}").IsValid);
            AssertViolation(schema, "{\"id\":7}", "required");
            AssertViolation(schema, "{\"state\":\"ready\",\"id\":\"7\"}", "type");
            AssertViolation(schema, "{\"state\":\"waiting\",\"id\":7}", "enum");
        }

        [Fact]
        public void Draft202012_PreservesDateStrings_AndComparesNumericValues()
        {
            Assert.True(Evaluate("{\"type\":\"string\",\"enum\":[\"2026-11-23T20:41:55Z\"]}",
                "\"2026-11-23T20:41:55Z\"").IsValid);
            Assert.True(Evaluate("{\"type\":\"number\",\"enum\":[1]}", "1.0").IsValid);
            Assert.True(Evaluate("{\"type\":\"integer\"}", "1e1").IsValid);
        }

        [Fact]
        public void Draft202012_NullableTypeAcceptsOnlyNullOrItsDeclaredType()
        {
            const string schema = "{\"type\":[\"string\",\"null\"]}";
            Assert.True(Evaluate(schema, "null").IsValid);
            Assert.True(Evaluate(schema, "\"ready\"").IsValid);
            AssertViolation(schema, "7", "type");
        }

        private static void AssertViolation(string schema, string body, string keyword)
        {
            EvaluationResults result = Evaluate(schema, body);
            Assert.False(result.IsValid);
            Assert.Contains(keyword, result.Details.Where(detail => detail.Errors != null)
                .SelectMany(detail => detail.Errors.Keys));
        }

        private static EvaluationResults Evaluate(string schema, string body)
        {
            var options = new EvaluationOptions { OutputFormat = OutputFormat.List };
            options.SchemaRegistry.Fetch = _ => throw new InvalidOperationException("The contract is self-contained.");
            return JsonSchema.FromText(schema.Insert(1, "\"$schema\":\"https://json-schema.org/draft/2020-12/schema\","))
                .Evaluate(JsonNode.Parse(body), options);
        }
    }
}
