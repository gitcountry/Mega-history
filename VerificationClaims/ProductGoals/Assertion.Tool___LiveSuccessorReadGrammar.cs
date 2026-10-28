// ◆ Checks this scenario's SuccessorCommandRow parser against the command row the renderer actually emits, held as
//   closed literal text. Helper-tool scope: nothing launches a process or reads a product root, so it establishes no
//   native, pid, cleanup or settlement evidence and grants the Product Fact nothing.
using System.Collections.Generic;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class LiveSuccessorReadGrammarToolTest
    {
        // [Constraint] The head of a real command row, written exactly as the two producer methods emit it:
        //   ReviewText.Slice writes "timeline " + Timeline(entry); Timeline writes "command " + Sequence + " " +
        //   AdmissionId + " stage " + Stage + " continuation " + Continuation + " revision " + Revision; then
        //   CommandFactText.Format appends " execution " + FactValueText.Quote(ExecutionId) + " admission " +
        //   Quote(AdmissionId) + " meaning ...". The admission id is CommandStages.Admit's own "adm-" + sequence.
        private const string Head =
            "timeline command 3 adm-3 stage Admitted continuation Continue revision 42 execution \"mega-exec-a\" admission \"adm-3\"";

        // [Constraint] The rest of that same fact line, abbreviated but kept in the producer's own key/value shape;
        //   the parser reads nothing beyond the quoted admission, and this control asserts that tail tolerance
        //   explicitly rather than assuming it.
        private const string Tail =
            " meaning ( intent WaitCondition ) classification ContinuationPermitted started \"host-1\" false 0 17 Observed" +
            " 2026-10-28T03:00:00.0000000+00:00 2026-10-28T03:00:00.0000000+00:00 Point 1 admission-revision 41" +
            " issuance none result none uncertainty None fact-observations none soft-failures 0";

        // [Constraint] One lifecycle row of the same timeline, so the control shows the shared "timeline " prefix is
        //   not enough on its own: ReviewText.Timeline writes "lifecycle " + Identity + " " + Kind + " revision ...".
        private const string LifecycleRow =
            "timeline lifecycle \"life-1\" NormalEnd revision 43 observed \"host-1\" false 0 18 Observed" +
            " 2026-10-28T03:00:01.0000000+00:00 2026-10-28T03:00:01.0000000+00:00 Point 1";

        [Fact]
        public void SuccessorCommandRow_ParsesTheEmittedTimelineCommandRow_AndRejectsTheSummaryPrefixAndForeignShapes()
        {
            List<SuccessorCommandRow> parsed = SuccessorCommandRow.Parse(Row(Head + Tail));
            Assert.Single(parsed);
            Assert.Equal(3, parsed[0].Sequence);
            Assert.Equal("adm-3", parsed[0].AdmissionId);
            Assert.Equal("Admitted", parsed[0].Stage);
            Assert.Equal(42, parsed[0].Revision);
            Assert.Equal("mega-exec-a", parsed[0].ExecutionId);
            Assert.True(parsed[0].SelfConsistent, parsed[0].Describe());

            List<SuccessorCommandRow> completed = SuccessorCommandRow.Parse(Row(
                "timeline command 3 adm-3 stage Completed continuation Continue revision 57 execution \"mega-exec-a\" admission \"adm-3\"" + Tail));
            Assert.Single(completed);
            Assert.Equal("Completed", completed[0].Stage);
            Assert.Equal(57, completed[0].Revision);

            Assert.Empty(SuccessorCommandRow.Parse(Row("command 3 adm-3 stage Admitted continuation Continue revision 42")));

            Assert.Empty(SuccessorCommandRow.Parse(Row(LifecycleRow)));

            Assert.Empty(SuccessorCommandRow.Parse(Row(
                "timeline command none stage Admitted continuation Continue revision 42 execution \"mega-exec-a\" admission \"none\"" + Tail)));

            Assert.Empty(SuccessorCommandRow.Parse(Row("timeline command 3 adm-3 stage Admitted continuation Continue revision 42")));

            Assert.Empty(SuccessorCommandRow.Parse(Row(Head.Replace("command 3 ", "command three ") + Tail)));
            Assert.Empty(SuccessorCommandRow.Parse(Row(Head.Replace("revision 42", "revision later") + Tail)));

            List<SuccessorCommandRow> foreign = SuccessorCommandRow.Parse(Row(
                "timeline command 3 adm-3 stage Admitted continuation Continue revision 42 execution \"mega-exec-a\" admission \"adm-9\"" + Tail));
            Assert.Single(foreign);
            Assert.False(foreign[0].SelfConsistent, foreign[0].Describe());

            List<SuccessorCommandRow> page = SuccessorCommandRow.Parse(
                "rows: Found\r\nfinal: false\r\napplied: --from-sequence 0 --to-sequence 9223372036854775807\r\nunknown excluded: 0\r\n" +
                Head + Tail + "\r\n" + LifecycleRow + "\r\n" +
                "job mega-exec-a/job-1 trigger trg-1 ContinuedFailure Processing output none\r\n" +
                "continuation: none\r\n");
            Assert.Single(page);
            Assert.Equal("adm-3", page[0].AdmissionId);
        }

        // [Constraint] One rows page's own line ending, as ReviewText writes it.
        private static string Row(string line)
        {
            return line + "\r\n";
        }
    }
}
