//◆ Scope: Read real native activation and accepted terminal facts through the catalogue without mutating their bytes.
using System;
using System.IO;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class CatalogueRecordResultsCooperationTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.NativeCatalogueSelection@1
        //◇   Fact: Accepted terminal, actual labels and exact binding survive real Record discovery and overview.
        [Fact]
        public void Catalogue_ProjectsTheAcceptedTerminal_EvenWhileEvidenceIsOwed_WithoutChangingTheRecord()
        {
            new ReadSelectionRecordCourse("catalogue-record-results").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                Assert.Equal(RecordOpenStatus.Opened, course.Open(facts).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    facts.Commands.Activate(course.Activation(), course.Cut(), CancellationToken.None).Status);
                FactWriteAnswer terminal = facts.Commands.RecordLifecycle(course.BoundaryCause("catalogue-end"),
                    course.Ending("catalogue-end"), course.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, terminal.Status);
                Assert.Equal(TerminalOutcome.Succeeded, terminal.Terminal.Outcome);
                RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                string home = Path.Combine(course.OwnedRoot, "catalogue");
                Directory.CreateDirectory(home);
                File.WriteAllText(Path.Combine(home, "definitions.xml"), "<testsuite name='selected'><testcase "
                    + "classname='SuiteCoop' name='ReadSelection' file='source.txt' line='2' endLine='3'/></testsuite>");
                File.WriteAllText(Path.Combine(home, "source.txt"), "// Scope: real read\n// Source: native@1\nopaque body");
                string homes = Path.Combine(home, "homes.json");
                File.WriteAllText(homes, "{\"version\":1,\"homes\":[{\"name\":\"native\",\"root\":\".\",\"kind\":\"junit\","
                    + "\"prefix\":[],\"parts\":[0,1,1],\"definitions\":[\"definitions.xml\"],"
                    + "\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                    + "\"levels\":[{\"prefix\":\"\",\"name\":\"contract\",\"cost\":0}],"
                    + "\"result\":{\"kind\":\"record\",\"run\":\"run-coop-1\",\"attempt\":\"attempt-1\"}}]}");
                var before = course.Bytes();
                TestCatalogueAnswer answer = course.Catalogue(facts.Read).Read(
                    new TestCatalogueRequest(homes, null, 10, 20, 1024 * 1024, course.Cut()), CancellationToken.None);
                Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                CatalogueTest test = Assert.Single(answer.Document.Tests);
                Assert.Equal("SuiteCoop/ReadSelection/ReadSelection", test.Metadata.Rule);
                Assert.Equal("real read", test.Metadata.Scope.Value);
                Assert.Equal("native@1", test.Metadata.Source.Value);
                Assert.Equal(CatalogueResultStanding.Established, test.Standing);
                Assert.Equal("Succeeded", test.Result.RawOutcome);
                Assert.Equal(terminal.Terminal.Identity, test.Result.NativeTerminal.Identity);
                Assert.Equal(terminal.Terminal.Basis.FactId, test.Result.NativeTerminal.Basis.FactId);
                Assert.Equal(CatalogueOutcome.Pass, test.Result.Outcome);
                Assert.Equal("run-coop-1", test.Result.Run);
                Assert.Equal("attempt-1", test.Result.AttemptLabel);
                Assert.Empty(test.Result.Attempts);
                Assert.Equal(course.Binding.ExecutionId, test.Result.Evidence.NativeBinding.ExecutionId);
                Assert.Equal(course.Binding.ActivationId, test.Result.Evidence.NativeBinding.ActivationId);
                Assert.Null(test.Result.ObservedAt);
                Assert.Contains(answer.Document.Inputs, input => input.Role == CatalogueInputRole.Results
                    && input.Length == null && input.Sha256 == null);
                Assert.Equal<string>(before, course.Bytes());
            });
        }
    }
}
