// ◆ Unit cases for ActivationCatalog.Activate over its own scripted catalog store and a scripted history protocol;
//   the mapping of real committer answers stays a box claim (M1).
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    public sealed class ActivationCatalogUnitTest
    {
        private static readonly StorageRoot Root = new StorageRoot("C:\\catalog-root");
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly List<string> _calls = new List<string>();
        private readonly ScriptedCatalogStore _catalog;
        private readonly ScriptedHistory _history;
        private readonly ActivationCatalog _subject;

        [Fact]
        public void Activate_ReaderCapacityCannotIndexOrFreeze_AndHealthyAbsenceCanProceedLater()
        {
            WriterGrant grant = Grant("capacity", 3);
            _history.Reads.Enqueue(new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None));
            Assert.Equal(ActivateStatus.Unavailable, _subject.Activate(ActivationSpecimen.Request(grant, "capacity", Cut()), CancellationToken.None).Status);
            Assert.Equal(new[] { "history.read" }, _calls);
            _calls.Clear();
            FreezeReached reached = Assert.Throws<FreezeReached>(() => _subject.Activate(ActivationSpecimen.Request(grant, "capacity", Cut()), CancellationToken.None));
            Assert.Same(grant, reached.Freeze.Grant);
            Assert.Equal(new[] { "history.read", "catalog.append", "history.freeze" }, _calls);
        }

        public ActivationCatalogUnitTest()
        {
            _catalog = new ScriptedCatalogStore(_calls);
            _history = new ScriptedHistory(_calls);
            _subject = new ActivationCatalog(Root, _history, _history, _catalog, new ScriptedPause(), _clock,
                new ExecutionReadPageBudget(1, 64 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64), ActivationSpecimen.CatalogReadLimits(1));
        }

        private MonotonicCut Cut() { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private WriterGrant Grant(string invocationId, long epoch) { return ActivationSpecimen.Grant(_subject.BindInvocation(invocationId), epoch); }

        // [Constraint] U04 fresh invocation: the required catalog entry cannot be written, so there is no Accepted or
        //   Existing acknowledgement and no freeze is attempted; each entry-write failure answers its own status.
        [Fact]
        public void Activate_NeverAcknowledgesNewActivation_WhenRequiredCatalogEntryWriteFails()
        {
            var failures = new[]
            {
                Tuple.Create(CatalogWriteStatus.Unavailable, ActivateStatus.Unavailable, RefusalExplanation.None),
                Tuple.Create(CatalogWriteStatus.EndedUnestablished, ActivateStatus.Uncertain, RefusalExplanation.None),
                Tuple.Create(CatalogWriteStatus.Closed, ActivateStatus.StaleAuthority, RefusalExplanation.None),
                Tuple.Create(CatalogWriteStatus.Conflict, ActivateStatus.Refused, RefusalExplanation.Conflict),
                Tuple.Create(CatalogWriteStatus.Expired, ActivateStatus.Expired, RefusalExplanation.None),
            };
            foreach (var failure in failures)
            {
                _calls.Clear();
                _catalog.AppendAnswer = failure.Item1;
                ActivateResult result = _subject.Activate(ActivationSpecimen.Request(Grant("inv-1", 3), "inv-1", Cut()), CancellationToken.None);
                Assert.Equal(failure.Item2, result.Status);
                Assert.Equal(failure.Item3, result.Refusal);
                Assert.Null(result.Activation);
                Assert.Equal(new[] { "history.read", "catalog.append" }, _calls);
            }
        }

        // [Constraint] recovery never activates a new execution: a Recovery grant of the right binding is
        //   Refused(Invalid) before anything is read or written.
        [Fact]
        public void Activate_RefusesInvalid_AndTouchesNothing_WhenGrantIsRecovery()
        {
            ExecutionBinding binding = _subject.BindInvocation("inv-1");
            var recovery = new WriterGrant(binding, "holder-1", 3, "fence-3", GrantPurpose.Recovery);
            ActivateResult result = _subject.Activate(ActivationSpecimen.Request(recovery, "inv-1", Cut()), CancellationToken.None);
            Assert.Equal(ActivateStatus.Refused, result.Status);
            Assert.Equal(RefusalExplanation.Invalid, result.Refusal);
            Assert.Empty(_calls);
        }

        // [Constraint] the entry is written under the request's own grant before the freeze, and the freeze carries the
        //   original live tenure (the grant's epoch), the invocation's binding and an unstamped revision.
        [Fact]
        public void Activate_IndexesUnderTheGrant_BeforeFreezingWithItsEpoch()
        {
            WriterGrant grant = Grant("inv-1", 9);
            ActivateRequest request = ActivationSpecimen.Request(grant, "inv-1", Cut());
            FreezeReached reached = Assert.Throws<FreezeReached>(() => _subject.Activate(request, CancellationToken.None));
            Assert.Equal(new[] { "history.read", "catalog.append", "history.freeze" }, _calls);
            Assert.Same(grant, _catalog.AppendGrant);
            Assert.Equal(grant.Binding.ExecutionId, _catalog.Appended[0].Binding.ExecutionId);
            Assert.Same(request.ExternalReferences, _catalog.Appended[0].ExternalReferences);
            Assert.Same(grant, reached.Freeze.Grant);
            Assert.Equal(9, reached.Freeze.Activation.LiveEpoch);
            Assert.Equal(0, reached.Freeze.Activation.Revision);
            Assert.Equal(grant.Binding.ActivationId, reached.Freeze.Activation.Binding.ActivationId);
            Assert.Same(request.Settings, reached.Freeze.Activation.Settings);
            Assert.Same(request.Deadline, reached.Freeze.Activation.Deadline);
            Assert.False(string.IsNullOrEmpty(reached.Freeze.Activation.MeaningDigest));
        }

        [Fact]
        public void Activate_RefusesInvalid_AndTouchesNothing_WhenGrantIsNotThisInvocationsBinding()
        {
            ActivateResult other = _subject.Activate(ActivationSpecimen.Request(Grant("inv-2", 3), "inv-1", Cut()), CancellationToken.None);
            Assert.Equal(ActivateStatus.Refused, other.Status);
            Assert.Equal(RefusalExplanation.Invalid, other.Refusal);
            ActivateResult empty = _subject.Activate(ActivationSpecimen.Request(Grant("", 3), "", Cut()), CancellationToken.None);
            Assert.Equal(RefusalExplanation.Invalid, empty.Refusal);
            Assert.Empty(_calls);
        }

        // [Constraint] a frozen activation is answered from the history alone: an exact retry, even with a fresh cut,
        //   observation and deadline, is Existing under its live epoch and Refused(OriginalTenureEnded) under another;
        //   any change of meaning is Refused(Conflict). None of them writes.
        [Fact]
        public void Activate_AnswersFromFrozenActivation_WithoutWriting()
        {
            WriterGrant grant = Grant("inv-1", 4);
            ActivateRequest original = ActivationSpecimen.Request(grant, "inv-1", Cut());
            FreezeReached reached = Assert.Throws<FreezeReached>(() => _subject.Activate(original, CancellationToken.None));
            ActivationSnapshot frozen = ActivationSpecimen.Frozen(original, grant.Binding, reached.Freeze.Activation.MeaningDigest, 4);
            _calls.Clear();

            _clock.Advance(TimeSpan.FromMinutes(5));
            ActivateRequest retry = ActivationSpecimen.Request(grant, "inv-1", Cut(), deadline: new DeadlineCoordinates(9999, "boot-b", TimeSpan.FromMinutes(1)), observed: ActivationSpecimen.Time(9999));
            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            ActivateResult existing = _subject.Activate(retry, CancellationToken.None);
            Assert.Equal(ActivateStatus.Existing, existing.Status);
            Assert.Same(frozen, existing.Activation);

            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            ActivateResult later = _subject.Activate(ActivationSpecimen.Request(Grant("inv-1", 5), "inv-1", Cut()), CancellationToken.None);
            Assert.Equal(ActivateStatus.Refused, later.Status);
            Assert.Equal(RefusalExplanation.OriginalTenureEnded, later.Refusal);

            var changed = new[]
            {
                ActivationSpecimen.Request(grant, "inv-1", Cut(), settings: new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, true)),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), policy: ActivationSpecimen.Policy("settings-digest-2")),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), references: new ExternalReferences("run-1", "test-1", "attempt-2")),
            };
            foreach (ActivateRequest request in changed)
            {
                _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
                ActivateResult conflict = _subject.Activate(request, CancellationToken.None);
                Assert.Equal(ActivateStatus.Refused, conflict.Status);
                Assert.Equal(RefusalExplanation.Conflict, conflict.Refusal);
                Assert.Same(frozen, conflict.Activation);
            }
            Assert.DoesNotContain("catalog.append", _calls);
            Assert.DoesNotContain("history.freeze", _calls);
        }

        [Fact]
        public void Activate_PassesTypedHistoryRefusal_AndWritesNothing_WhenHistoryIsUnreadable()
        {
            _history.Reads.Enqueue(ScriptedHistory.Status(ReadExecutionStatus.Refused, RefusalExplanation.Corrupt));
            ActivateResult result = _subject.Activate(ActivationSpecimen.Request(Grant("inv-1", 3), "inv-1", Cut()), CancellationToken.None);
            Assert.Equal(ActivateStatus.Refused, result.Status);
            Assert.Equal(RefusalExplanation.Corrupt, result.Refusal);
            _history.Reads.Enqueue(ScriptedHistory.Status(ReadExecutionStatus.Unavailable, RefusalExplanation.None));
            Assert.Equal(ActivateStatus.Unavailable, _subject.Activate(ActivationSpecimen.Request(Grant("inv-1", 3), "inv-1", Cut()), CancellationToken.None).Status);
            Assert.Equal(new[] { "history.read", "history.read" }, _calls);
        }

        [Fact]
        public void Activate_AnswersExpired_BeforeAnyRead_WhenCutAlreadyLapsed()
        {
            MonotonicCut cut = Cut();
            _clock.Advance(TimeSpan.FromSeconds(31));
            Assert.Equal(ActivateStatus.Expired, _subject.Activate(ActivationSpecimen.Request(Grant("inv-1", 3), "inv-1", cut), CancellationToken.None).Status);
            Assert.Empty(_calls);
        }

        // [Constraint] a grant naming the invocation's execution under an alias spelling is that execution's grant; the
        //   activation id and the invocation stay exact.
        [Fact]
        public void Activate_AcceptsAGrantNamingTheExecutionUnderAnAliasSpelling_ButNotAnotherActivationId()
        {
            ExecutionBinding bound = _subject.BindInvocation("inv-1");
            var alias = new ExecutionBinding(Root, bound.ExecutionId.ToUpperInvariant(), bound.ActivationId);
            var otherActivation = new ExecutionBinding(Root, bound.ExecutionId, bound.ActivationId.ToUpperInvariant());

            Assert.Throws<FreezeReached>(() => _subject.Activate(ActivationSpecimen.Request(ActivationSpecimen.Grant(alias, 4), "inv-1", Cut()), CancellationToken.None));
            Assert.Equal(new[] { "history.read", "catalog.append", "history.freeze" }, _calls);
            _calls.Clear();
            ActivateResult refused = _subject.Activate(ActivationSpecimen.Request(ActivationSpecimen.Grant(otherActivation, 4), "inv-1", Cut()), CancellationToken.None);
            Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
            Assert.Empty(_calls);
        }
    }
}
