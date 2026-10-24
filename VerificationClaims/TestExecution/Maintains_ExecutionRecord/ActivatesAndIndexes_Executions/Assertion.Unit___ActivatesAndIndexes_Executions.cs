// ◆ Unit cases for ActivatesAndIndexes_Executions as a whole: the invocation binding and frozen-meaning identity, and
//   an entry indexed on real files before any freeze, discoverable by a fresh catalog instance.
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
    public sealed class ActivatesAndIndexes_ExecutionsUnitTest : IDisposable
    {
        private readonly OwnedCatalogRoot _root = new OwnedCatalogRoot();
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();

        public void Dispose() { _root.Dispose(); }

        private MonotonicCut Cut() { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        // [Constraint] BindInvocation [REQ-001, REQ-034]: the same invocation always yields the same binding,
        //   different invocations different ones, the execution and activation ids differ, and both are plain path
        //   segments under the configured root.
        [Fact]
        public void Bind_IsStablePerInvocation_DistinctAcrossInvocations_AndPathSafe()
        {
            var root = new StorageRoot("C:\\catalog-root");
            ExecutionBinding first = ActivationIdentity.Bind(root, "inv-1");
            ExecutionBinding again = ActivationIdentity.Bind(new StorageRoot("C:\\catalog-root"), "inv-1");
            Assert.Equal(first.ExecutionId, again.ExecutionId);
            Assert.Equal(first.ActivationId, again.ActivationId);
            Assert.Same(root, first.Root);
            Assert.NotEqual(first.ExecutionId, first.ActivationId);
            var seen = new HashSet<string>();
            foreach (string id in new[] { "inv-1", "inv-2", "INV-1", "inv-1 ", "", "\uD800" })
                Assert.True(seen.Add(ActivationIdentity.Bind(root, id).ExecutionId), "collision for '" + id + "'");
            Assert.Matches("^[0-9a-f]{64}$", first.ExecutionId);
            Assert.Matches("^[0-9a-f]{64}$", first.ActivationId);
        }

        // [Constraint] meaning covers identity, references, settings and policy resolution; the grant, cut, observation
        //   time and deadline coordinates are not meaning.
        [Fact]
        public void MeaningDigest_ChangesWithEachFrozenField_AndIgnoresCutObservationDeadlineAndGrant()
        {
            var binding = ActivationIdentity.Bind(new StorageRoot("C:\\catalog-root"), "inv-1");
            WriterGrant grant = ActivationSpecimen.Grant(binding, 3);
            string baseline = ActivationIdentity.MeaningDigest(ActivationSpecimen.Request(grant, "inv-1", Cut()));
            _clock.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(baseline, ActivationIdentity.MeaningDigest(ActivationSpecimen.Request(ActivationSpecimen.Grant(binding, 8), "inv-1", Cut(),
                deadline: new DeadlineCoordinates(77, "", TimeSpan.FromSeconds(20)), observed: ActivationSpecimen.Time(77))));
            var variants = new[]
            {
                ActivationSpecimen.Request(grant, "inv-2", Cut()),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), references: new ExternalReferences("run-1", "test-1", null)),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), references: new ExternalReferences("run-1", "test-1", "")),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), settings: new LifecycleSettings(TimeSpan.FromMinutes(19), true, 4, false)),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), settings: new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, true)),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), policy: ActivationSpecimen.Policy("settings-digest-2")),
                ActivationSpecimen.Request(grant, "inv-1", Cut(), policy: new FrozenPolicyResolution(FrozenPolicyKind.Invalid, "settings-digest-1", null, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.InvalidSettingsReason.Malformed)),
            };
            var digests = new HashSet<string> { baseline };
            foreach (ActivateRequest variant in variants) Assert.True(digests.Add(ActivationIdentity.MeaningDigest(variant)));
        }

        [Fact]
        public void IsOriginalTenure_HoldsOnlyForTheFrozenLiveEpoch()
        {
            var binding = ActivationIdentity.Bind(new StorageRoot("C:\\catalog-root"), "inv-1");
            ActivateRequest request = ActivationSpecimen.Request(ActivationSpecimen.Grant(binding, 4), "inv-1", Cut());
            ActivationSnapshot frozen = ActivationSpecimen.Frozen(request, binding, "digest", 4);
            Assert.True(ActivationIdentity.IsOriginalTenure(frozen, ActivationSpecimen.Grant(binding, 4)));
            Assert.False(ActivationIdentity.IsOriginalTenure(frozen, ActivationSpecimen.Grant(binding, 5)));
            Assert.False(ActivationIdentity.IsOriginalTenure(frozen, ActivationSpecimen.Grant(binding, 3)));
        }

        // [Constraint] every committed activation is indexed before its freeze: once the entry write returned, a fresh
        //   catalog over the same real files lists the invocation though no freeze answered, its history unresolved.
        [Fact]
        public void Activate_IndexesOnRealFilesBeforeFreeze_SoFreshCatalogListsTheInvocation()
        {
            var calls = new List<string>();
            var history = new ScriptedHistory(calls);
            var tail = new ScriptedWriteTail();
            var catalog = new ActivationCatalog(_root.Root, history, history, new CatalogStore(_root.Root, tail, _clock), _clock);
            ExecutionBinding binding = catalog.BindInvocation("inv-1");
            ActivateRequest request = ActivationSpecimen.Request(ActivationSpecimen.Grant(binding, 2), "inv-1", Cut());
            Assert.Throws<FreezeReached>(() => catalog.Activate(request, CancellationToken.None));
            Assert.Equal(0, tail.Held);

            var fresh = new ActivationCatalog(_root.Root, history, history, new CatalogStore(_root.Root, new ScriptedWriteTail(), _clock), _clock);
            EnumerateResult page = fresh.EnumerateExecutions(new EnumerateRequest(_root.Root, null, 10, 1 << 20, null, Cut()), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, page.Status);
            Assert.True(page.TraversalComplete);
            Assert.Single(page.Items);
            Assert.Equal(binding.ExecutionId, page.Items[0].Binding.ExecutionId);
            Assert.Equal(binding.ActivationId, page.Items[0].Binding.ActivationId);
            Assert.Equal("attempt-1", page.Items[0].ExternalReferences.Attempt);
        }
    }
}
