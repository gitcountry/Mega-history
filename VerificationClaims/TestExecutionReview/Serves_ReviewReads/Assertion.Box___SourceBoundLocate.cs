//◆ Declares owed exact execution occurrence lookup and honest traversal coverage.
//◆ Best-known arts: keyset pagination testing; failure partition testing.
//◇ Minimal sufficiency: Ordinary folders and activation facts need no test-name registry.
using System;
using System.Threading;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class SourceBoundLocateTest
    {
        //◆ The real clock's own current timestamp, never a literal zero: this composition runs over
        //◆  TimeProvider.System, whose own GetTimestamp is a real large tick count, so a hardcoded zero entry
        //◆  reads as an already astronomically elapsed cut and every read answers Expired at once.
        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private static ReviewReadLimits Limits(int sourcePageFacts)
        { return new ReviewReadLimits(2, 16, 64, 65536, sourcePageFacts, 65536); }
        private static ActivationSnapshot Activation(StorageRoot root, string executionId, string run, string test, string attempt)
        {
            return new ActivationSnapshot(new ExecutionBinding(root, executionId, "act-1"), "invocation-1",
                new ExternalReferences(run, test, attempt), new LifecycleSettings(TimeSpan.FromMinutes(5), false, 3, false),
                null, null, null, null, null, 1L, "meaning-1");
        }

        //◆ Test-name equality is not execution identity; preserve run/occurrence and quoted or separator-rich names.
        [Fact]
        public void LocateExecutions_ResolvesRepeatedEscapedTestNamesToExactRunOccurrences()
        {
            new LocateWaitRoot("locate-exact-occurrence").Run(root =>
            {
                root.Folder("exec-1");
                root.Folder("exec-2");
                BoxRecordSource record = new BoxRecordSource();
                const string SharedTest = "a \"quoted, separator\" test";
                record.SetDiscovered("exec-1", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-1", "run-1", SharedTest, "attempt-1"), null));
                record.SetDiscovered("exec-2", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-2", "run-1", SharedTest, "attempt-2"), null));

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                ExecutionSelector exact = new ExecutionSelector(null, new ExternalReferences("run-1", SharedTest, "attempt-2"));
                LocateAnswer answer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, exact, 10, 65536, null, Cut()), CancellationToken.None);

                Assert.True(answer.Status == LocateStatus.Page, "locate answered " + answer.Status);
                Assert.Equal(1, answer.Items.Length);
                Assert.Equal("exec-2", answer.Items[0].Binding.ExecutionId);
                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }

        //◆ New folders behind After may be missed; unchanged entries and continuation order remain exact.
        [Fact]
        public void LocateExecutions_ReportsObservedTraversalWithoutPromisingSnapshot()
        {
            new LocateWaitRoot("locate-traversal").Run(root =>
            {
                string[] names = { "exec-a", "exec-b", "exec-c", "exec-d" };
                BoxRecordSource record = new BoxRecordSource();
                foreach (string name in names)
                {
                    root.Folder(name);
                    record.SetDiscovered(name, new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                        Activation(root.Physical, name, "run-1", "test-1", name), null));
                }
                //◆ One native folder name per bounded ask, forcing the Protocol to page across several asks.
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(1), TimeProvider.System);
                ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));

                System.Collections.Generic.List<string> seen = new System.Collections.Generic.List<string>();
                LocateContinuation after = null;
                for (int page = 0; page < 10; page++)
                {
                    LocateAnswer answer = offer.Locate.LocateExecutions(
                        new LocateRequest(root.Physical, anyAttempt, 1, 65536, after, Cut()), CancellationToken.None);
                    Assert.True(answer.Status == LocateStatus.Page, "locate answered " + answer.Status);
                    foreach (LocatedExecution item in answer.Items) seen.Add(item.Binding.ExecutionId);
                    if (answer.After == null) { Assert.True(answer.TraversalComplete); break; }
                    after = answer.After;
                }
                Assert.Equal<string>(names, seen);
                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }

        //◆ A failed directory/activation observation is disclosed and does not silently remove a matching test.
        [Fact]
        public void LocateExecutions_ReportsPartialForUnreadableFoldersWithoutInventedAbsence()
        {
            new LocateWaitRoot("locate-unreadable").Run(root =>
            {
                root.Folder("exec-good");
                root.Folder("exec-damaged");
                BoxRecordSource record = new BoxRecordSource();
                record.SetDiscovered("exec-good", new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    Activation(root.Physical, "exec-good", "run-1", "test-1", "attempt-1"), null));
                record.SetDiscovered("exec-damaged",
                    new ActivationRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null));

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);
                ExecutionSelector anyAttempt = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));
                LocateAnswer answer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, anyAttempt, 10, 65536, null, Cut()), CancellationToken.None);

                Assert.Equal(LocateStatus.Partial, answer.Status);
                Assert.Equal(1, answer.Items.Length);
                Assert.Equal("exec-good", answer.Items[0].Binding.ExecutionId);
                Assert.Equal(1, answer.UnreadableFolders.Length);
                Assert.Equal("exec-damaged", answer.UnreadableFolders[0]);
                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }

        //◆ A valid never-activated execution does not poison a clean traversal or impersonate a test-name match.
        [Fact]
        public void LocateExecutions_MatchesValidNoActivationHeaderOnlyByExactExecution()
        {
            new LocateWaitRoot("locate-no-activation").Run(root =>
            {
                root.Folder("exec-never");
                BoxRecordSource record = new BoxRecordSource();
                record.SetDiscovered("exec-never", new ActivationRead(RecordReadStatus.NoActivation, RecordFault.None, null, null));

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(16), TimeProvider.System);

                //◆ By test name: never matches, since there is no activation to read a name from; the clean
                //◆ traversal flag is preserved (an empty, non-null continuation is unnecessary -- the listing
                //◆ reached its real end).
                ExecutionSelector byName = new ExecutionSelector(null, new ExternalReferences("run-1", "test-1", null));
                LocateAnswer byNameAnswer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, byName, 10, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, byNameAnswer.Status);
                Assert.Equal(0, byNameAnswer.Items.Length);
                Assert.True(byNameAnswer.TraversalComplete);
                Assert.True(byNameAnswer.UnreadableFolders.IsDefaultOrEmpty);

                //◆ By exact execution id: matches, even with no activation at all.
                ExecutionSelector byId = new ExecutionSelector("exec-never", null);
                LocateAnswer byIdAnswer = offer.Locate.LocateExecutions(
                    new LocateRequest(root.Physical, byId, 10, 65536, null, Cut()), CancellationToken.None);
                Assert.Equal(LocateStatus.Page, byIdAnswer.Status);
                Assert.Equal(1, byIdAnswer.Items.Length);
                Assert.Equal("exec-never", byIdAnswer.Items[0].Binding.ExecutionId);
                Assert.Null(byIdAnswer.Items[0].Activation);
                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }
    }
}
