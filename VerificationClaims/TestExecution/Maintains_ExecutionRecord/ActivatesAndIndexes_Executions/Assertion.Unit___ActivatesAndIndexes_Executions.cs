// ◆ Unit cases for ActivatesAndIndexes_Executions as a whole: the invocation binding and frozen-meaning identity, and
//   an entry indexed on real files before any freeze, discoverable by a fresh catalog instance.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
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

        // [Constraint] the ids name durable directories across processes and restarts, so they are pinned literals
        //   computed independently of the subject (tagged, int32-length-prefixed UTF-16LE, SHA-256, lowercase hex).
        [Fact]
        public void Bind_MintsThePinnedIds_ForAKnownInvocation()
        {
            ExecutionBinding binding = ActivationIdentity.Bind(new StorageRoot("C:\\catalog-root"), "inv-1");
            Assert.Equal("7992e75c4cc38e90a430be3b68a1a5d27684090bbf401861d08513e45ba7c3d6", binding.ExecutionId);
            Assert.Equal("4cabfe1256c0bc3660e3d9537c742dffc1b36d9e949c4235e4b550c2172eb668", binding.ActivationId);
        }

        // [Constraint] meaning covers the invocation id, each external reference, each lifecycle setting and every
        //   field of the policy resolution and its terms, each changed alone; the grant, cut, observation time and
        //   deadline coordinates are not meaning.
        [Fact]
        public void MeaningDigest_ChangesWithEachFrozenFieldAlone_AndIgnoresCutObservationDeadlineAndGrant()
        {
            var binding = ActivationIdentity.Bind(new StorageRoot("C:\\catalog-root"), "inv-1");
            WriterGrant grant = ActivationSpecimen.Grant(binding, 3);
            Func<FrozenPolicyResolution, LifecycleSettings, ExternalReferences, string, string> digest = (policy, settings, references, invocation) =>
                ActivationIdentity.MeaningDigest(new ActivateRequest(grant, invocation, references, settings, policy, new DeadlineCoordinates(1000, "boot-a", TimeSpan.FromMinutes(20)), ActivationSpecimen.Time(1000), Cut()));
            var baseSettings = new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false);
            var baseReferences = new ExternalReferences("run-1", "test-1", "attempt-1");
            string baseline = digest(Policy(-1), baseSettings, baseReferences, "inv-1");
            _clock.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(baseline, ActivationIdentity.MeaningDigest(new ActivateRequest(ActivationSpecimen.Grant(binding, 8), "inv-1", baseReferences, baseSettings, Policy(-1),
                new DeadlineCoordinates(77, "", TimeSpan.FromSeconds(20)), ActivationSpecimen.Time(77), Cut())));

            var variants = new List<string>
            {
                digest(Policy(-1), baseSettings, baseReferences, "inv-2"),
                digest(Policy(-1), baseSettings, null, "inv-1"),
                digest(Policy(-1), baseSettings, new ExternalReferences("run-2", "test-1", "attempt-1"), "inv-1"),
                digest(Policy(-1), baseSettings, new ExternalReferences("run-1", "test-2", "attempt-1"), "inv-1"),
                digest(Policy(-1), baseSettings, new ExternalReferences("run-1", "test-1", ""), "inv-1"),
                digest(Policy(-1), baseSettings, new ExternalReferences("run-1", "test-1", null), "inv-1"),
                digest(Policy(-1), null, baseReferences, "inv-1"),
                digest(Policy(-1), new LifecycleSettings(TimeSpan.FromMinutes(19), false, 4, false), baseReferences, "inv-1"),
                digest(Policy(-1), new LifecycleSettings(TimeSpan.FromMinutes(20), true, 4, false), baseReferences, "inv-1"),
                digest(Policy(-1), new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false), baseReferences, "inv-1"),
                digest(Policy(-1), new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, true), baseReferences, "inv-1"),
                digest(null, baseSettings, baseReferences, "inv-1"),
            };
            for (int field = 0; field < PolicyFields; field++) variants.Add(digest(Policy(field), baseSettings, baseReferences, "inv-1"));
            var digests = new HashSet<string> { baseline };
            for (int i = 0; i < variants.Count; i++) Assert.True(digests.Add(variants[i]), "variant " + i + " did not change the meaning digest");
        }

        private const int PolicyFields = 39;

        // [Constraint] a fully populated policy resolution; field n (0 to PolicyFields - 1) alone takes another value,
        //   -1 changes nothing.
        private static FrozenPolicyResolution Policy(int n)
        {
            Func<int, int, int> i = (index, value) => n == index ? value + 1 : value;
            Func<int, long, long> l = (index, value) => n == index ? value + 1 : value;
            Func<int, int, TimeSpan> t = (index, ms) => TimeSpan.FromMilliseconds(n == index ? ms + 1 : ms);
            var obligation = new EvidenceObligation(n == 4 ? EvidenceSourceKind.BrowserFrames : EvidenceSourceKind.FailureVideo, n == 5 ? EvidenceRequirement.Optional : EvidenceRequirement.Required, n == 6 ? (TriggerClass?)null : n == 38 ? TriggerClass.ContinuedFailure : TriggerClass.ExecutionTimeout);
            ImmutableArray<EvidenceObligation> obligations = n == 7 ? default(ImmutableArray<EvidenceObligation>) : n == 8 ? ImmutableArray<EvidenceObligation>.Empty : ImmutableArray.Create(obligation);
            CaptureTerms capture = n == 9 ? null : new CaptureTerms(t(10, 250), i(11, 960), i(12, 600), i(13, 80), l(14, 196608), t(15, 10000), t(16, 30000), i(17, 404), i(18, 8), i(19, 4096), l(20, 805306368), l(21, 2097152), t(22, 1000), i(23, 64));
            VideoSpecification video = n == 24 ? null : new VideoSpecification(i(25, 960), i(26, 600), i(27, 4), i(28, 700000), l(29, 100663296), i(30, 60), l(31, 11796480), i(32, 2));
            AdmissionTerms admission = n == 33 ? null : new AdmissionTerms(i(34, 50), i(35, 90), n == 37 ? "scope-2" : "scope", t(36, 60000));
            var terms = n == 3 ? null : new PolicyTerms(n == 0 ? "schema-2" : "schema-1", obligations, capture, video, admission);
            return new FrozenPolicyResolution(n == 1 ? FrozenPolicyKind.Incompatible : FrozenPolicyKind.Resolved, n == 2 ? "settings-digest-2" : "settings-digest-1", terms,
                n == -2 ? InvalidSettingsReason.Malformed : InvalidSettingsReason.None);
        }

        [Fact]
        public void MeaningDigest_ChangesWithInvalidReasonAlone()
        {
            var binding = ActivationIdentity.Bind(new StorageRoot("C:\\catalog-root"), "inv-1");
            WriterGrant grant = ActivationSpecimen.Grant(binding, 3);
            Assert.NotEqual(ActivationIdentity.MeaningDigest(ActivationSpecimen.Request(grant, "inv-1", Cut(), policy: Policy(-1))), ActivationIdentity.MeaningDigest(ActivationSpecimen.Request(grant, "inv-1", Cut(), policy: Policy(-2))));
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
            var catalog = new ActivationCatalog(_root.Root, history, history, new CatalogStore(_root.Root, tail, _clock, 16), new ScriptedPause(), _clock, new ExecutionReadPageBudget(1, 64 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64), ActivationSpecimen.CatalogReadLimits(1));
            ExecutionBinding binding = catalog.BindInvocation("inv-1");
            ActivateRequest request = ActivationSpecimen.Request(ActivationSpecimen.Grant(binding, 2), "inv-1", Cut());
            Assert.Throws<FreezeReached>(() => catalog.Activate(request, CancellationToken.None));
            Assert.Equal(0, tail.Held);

            var fresh = new ActivationCatalog(_root.Root, history, history, new CatalogStore(_root.Root, new ScriptedWriteTail(), _clock, 16), new ScriptedPause(), _clock, new ExecutionReadPageBudget(1, 64 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64), ActivationSpecimen.CatalogReadLimits(1));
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
