// ◆ Checks the SharedLocation/LocatedTraversal helper's own text parsing and multi-page match aggregation directly,
//   against the real producer's printed grammar held as closed literal values. Protocol/helper-tool scope only.
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Every CommandRun/JobLaunchResult here is a controlled value constructed honestly (JobLaunchResult's
    //   own public fields set so NormalCompletion computes true, never bypassed by reflection); nothing here launches
    //   a process, so it establishes no actual pid, console or cleanup evidence and grants nothing; actual native/Unit
    //   acceptance receipts for the Product Facts remain separate from this file. The Locate() method's own
    //   CLI-calling loop and its MaxLocatePages bound need a live Read() and are not exercised here.
    public sealed class ConcurrentRunnerLocateToolTest
    {
        private const string ExecutionA = "exec-A";
        private const string ActivationA = "activation-A";
        private const string ActivationB = "activation-B";
        private const string ExecutionOther = "exec-OTHER";
        private const string References1 = "run r1, test t1, attempt a1";

        // [Constraint] The exact captured producer text from the real cm27c-shared-healthy-2 failure: Page, not
        //   complete, zero items, naming the real returned continuation -- not an invented shape.
        private const string CapturedEmptyIncompletePage =
            "locate: Page\r\ntraversal complete: false\r\nitems: 0\r\n" +
            "continuation: --after-key 1e08f96f362fc4144e4ac155547216fd9dbc10affd8f490c9aa16b1cd769aad5 --from-start true --clean-so-far true\r\n";

        private static string MatchedCompletePage(string executionId, string activationId)
        {
            return MatchedPage(executionId, activationId, "true", "none");
        }

        private static string MatchedIncompletePage(string executionId, string activationId, string continuation)
        {
            return MatchedPage(executionId, activationId, "false", continuation);
        }

        private static string MatchedPage(string executionId, string activationId, string complete, string continuation)
        {
            return "locate: Page\r\ntraversal complete: " + complete + "\r\nitems: 1\r\n" +
                "execution " + executionId + " " + activationId + "\r\n  references: " + References1 + "\r\n  readiness: none\r\n" +
                "continuation: " + continuation + "\r\n";
        }

        private static string EmptyCompletePage()
        {
            return "locate: Page\r\ntraversal complete: true\r\nitems: 0\r\ncontinuation: none\r\n";
        }

        private static SharedLocation Page(string text)
        {
            var launch = new JobLaunchResult
            {
                RootExitEstablished = true, TimedOut = false, ForcedCleanup = false, CleanupConfirmed = true,
                Unestablished = null, LiveMembers = 0, TotalProcesses = 1, AccountedActive = 0, ExitCode = 0,
                LauncherConsoleAttached = true
            };
            return new SharedLocation(new CommandRun(launch, text, ""));
        }

        // [Constraint] A match seen on an earlier page must survive a later, empty page that only completes the
        //   traversal -- the defect LocatedTraversal.Add exists to close (page fields are never reassigned over it).
        [Fact]
        public void Traversal_KeepsAnEarlyMatch_ThroughAnEmptyCompletedTail()
        {
            var traversal = new LocatedTraversal();
            traversal.Add(Page(MatchedIncompletePage(ExecutionA, ActivationA, "--after-key k1 --from-start true --clean-so-far true")), ExecutionA);
            traversal.Add(Page(EmptyCompletePage()), ExecutionA);
            Assert.True(traversal.CompletedTraversal(ExecutionA), traversal.Describe());
            Assert.Equal(ActivationA, traversal.ActivationId);
            Assert.Equal(References1, traversal.References);
        }

        // [Constraint] The actual fixed defect: an empty, incomplete first page (the real captured shape) followed
        //   by the page that carries the match must still complete with that match, not be read as not-found.
        [Fact]
        public void Traversal_FindsTheMatch_AfterAnEmptyIncompleteFirstPage()
        {
            var traversal = new LocatedTraversal();
            traversal.Add(Page(CapturedEmptyIncompletePage), ExecutionA);
            traversal.Add(Page(MatchedCompletePage(ExecutionA, ActivationA)), ExecutionA);
            Assert.True(traversal.CompletedTraversal(ExecutionA), traversal.Describe());
            Assert.Equal(ActivationA, traversal.ActivationId);
        }

        // [Constraint] A second page also naming a match is a duplicate, refused and diagnosable by name in
        //   Describe(), never silently accepted.
        [Fact]
        public void Traversal_RejectsADuplicateMatch_AcrossPages()
        {
            var duplicate = new LocatedTraversal();
            duplicate.Add(Page(MatchedIncompletePage(ExecutionA, ActivationA, "--after-key k2 --from-start true --clean-so-far true")), ExecutionA);
            duplicate.Add(Page(MatchedCompletePage(ExecutionA, ActivationB)), ExecutionA);
            Assert.False(duplicate.CompletedTraversal(ExecutionA));
            Assert.Contains("duplicate match", duplicate.Describe());
        }

        // [Constraint] A page naming a different execution id than requested is a wrong-owner answer, refused and
        //   diagnosable by name in Describe(), never silently accepted.
        [Fact]
        public void Traversal_RejectsAWrongOwnerMatch_AcrossPages()
        {
            var wrongOwner = new LocatedTraversal();
            wrongOwner.Add(Page(MatchedCompletePage(ExecutionOther, ActivationA)), ExecutionA);
            Assert.False(wrongOwner.CompletedTraversal(ExecutionA));
            Assert.Contains("wrong-owner", wrongOwner.Describe());
        }

        // [Constraint] A traversal whose last fetched page is still incomplete never counts as complete, match or
        //   not.
        [Fact]
        public void Traversal_NeverCompletes_WithAnIncompleteLastPage()
        {
            var incomplete = new LocatedTraversal();
            incomplete.Add(Page(CapturedEmptyIncompletePage), ExecutionA);
            Assert.False(incomplete.CompletedTraversal(ExecutionA));
        }

        // [Constraint] A traversal whose last fetched page names no parseable traversal-complete flag at all never
        //   counts as complete either.
        [Fact]
        public void Traversal_NeverCompletes_WithAnUnparsedLastPage()
        {
            var unparsed = new LocatedTraversal();
            unparsed.Add(Page("locate: Page\r\nitems: 0\r\ncontinuation: none\r\n"), ExecutionA);
            Assert.False(unparsed.CompletedTraversal(ExecutionA));
        }
    }
}
