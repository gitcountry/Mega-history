// ◆ One recent policy memo, with still-borrowed graphs retained in admission after eviction and returned on every exit.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class FrozenTermsUnitTest
    {
        [Fact]
        public void Construction_RequiresOneFullReadAndTheObservedFixedCharge_BeforeAnyAdmission()
        {
            const long perRead = 8192;
            var roomy = new InventoryReadMemory(new SourceReadAdmissionLimits(2, perRead, 32768, 4096,
                TimeSpan.FromSeconds(30)));
            long fixedCharge = roomy.RetainedBytes;
            Assert.InRange(fixedCharge, 1, perRead - 1);
            Assert.Throws<ArgumentException>(() => new InventoryReadMemory(new SourceReadAdmissionLimits(
                2, perRead, perRead + fixedCharge - 1, 4096, TimeSpan.FromSeconds(30))));
            Assert.Throws<ArgumentException>(() => new InventoryReadMemory(new SourceReadAdmissionLimits(
                2, perRead, perRead, 4096, TimeSpan.FromSeconds(30))));
            var exact = new InventoryReadMemory(new SourceReadAdmissionLimits(2, perRead,
                perRead + fixedCharge, 4096, TimeSpan.FromSeconds(30)));
            var binding = InventorySpecimen.Binding("root");
            InventoryReadAdmission first = exact.BeginOperation(binding);
            Assert.NotNull(first); Assert.Equal(perRead + fixedCharge, exact.RetainedBytes);
            Assert.Null(exact.BeginOperation(binding));
            exact.EndOperation(first);
            Assert.Equal(fixedCharge, exact.RetainedBytes);
            InventoryReadAdmission restored = exact.BeginOperation(binding);
            Assert.NotNull(restored); exact.EndOperation(restored);
            Assert.Equal(fixedCharge, exact.RetainedBytes);
        }

        private static FrozenPolicyRead ColdRead(InventoryReadMemory state, ExecutionBinding binding, FrozenPolicyResolution policy)
        {
            FrozenPolicyReadAdmission admission = state.BeginRead(binding);
            if (admission == null) return null;
            try { return state.CompleteRead(admission, policy); }
            finally { state.AbandonRead(admission); }
        }

        [Fact]
        public void Memo_FoldsOnlyAsciiExecutionLetters_AndKeepsRootAndActivationExact()
        {
            var state = new InventoryReadMemory(new SourceReadAdmissionLimits(2, 8192, 32768, 8192,
                TimeSpan.FromSeconds(30)));
            var binding = InventorySpecimen.Binding("Root-A", "Exec-\u00c4");
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Invalid, new string('a', 64), null,
                InvalidSettingsReason.Malformed);
            FrozenPolicyRead original = ColdRead(state, binding, policy);
            Assert.NotNull(original);
            state.Release(original);
            Assert.Null(state.BorrowResident(InventorySpecimen.Binding("Root-A", "exec-\u00e4")));
            Assert.Null(state.BorrowResident(InventorySpecimen.Binding("root-a", "exec-\u00c4")));
            Assert.Null(state.BorrowResident(new ExecutionBinding(binding.Root, "exec-\u00c4", "OTHER")));
            FrozenPolicyRead alias = state.BorrowResident(new ExecutionBinding(binding.Root, "exec-\u00c4",
                binding.ActivationId));
            Assert.NotNull(alias);
            Assert.Same(policy, alias.Policy);
            state.Release(alias);
        }

        [Fact]
        public void NativeOperationAndPolicyUseTheSameFiniteSlotsAndTotal_UntilTheOperationActuallyEnds()
        {
            var limits = new SourceReadAdmissionLimits(2, 8192, 20000, 8192, TimeSpan.FromSeconds(30));
            var state = new InventoryReadMemory(limits);
            var binding = InventorySpecimen.Binding("root");
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Invalid, new string('a', 64), null,
                InvalidSettingsReason.Malformed);
            FrozenPolicyRead original = ColdRead(state, binding, policy);
            Assert.NotNull(original);
            InventoryReadAdmission acting = state.BeginOperation(binding);
            Assert.NotNull(acting);
            long charged = state.RetainedBytes;
            Assert.True(charged >= 2 * limits.MaxStateBytesPerRead);
            Assert.Null(state.BeginOperation(binding));
            Assert.Null(state.BeginRead(binding));
            Assert.Null(state.BorrowResident(binding));
            state.Release(original);
            Assert.True(state.RetainedBytes >= limits.MaxStateBytesPerRead);
            Assert.True(state.RetainedBytes < charged);
            InventoryReadAdmission overlap = state.BeginOperation(binding);
            Assert.NotNull(overlap);
            Assert.Null(state.BeginRead(binding));
            state.EndOperation(acting);
            state.EndOperation(acting);
            Assert.True(state.RetainedBytes >= limits.MaxStateBytesPerRead);
            state.EndOperation(overlap);
            Assert.True(state.RetainedBytes < limits.MaxStateBytesPerRead);
            FrozenPolicyRead reloaded = ColdRead(state, binding, policy);
            Assert.NotNull(reloaded);
            Assert.Equal(original.Policy.Digest, reloaded.Policy.Digest);
            state.Release(reloaded);
            Assert.True(state.RetainedBytes <= limits.MaxStateBytesTotal);
        }
        [Fact]
        public void AColdReadReservesAFullOperationBeforeFactsExist_AndAbandonRestoresCapacity()
        {
            var limits = new SourceReadAdmissionLimits(1, 8192, 32768, 8192, TimeSpan.FromSeconds(30));
            var state = new InventoryReadMemory(limits);
            var a = InventorySpecimen.Binding("root", "a");
            var b = InventorySpecimen.Binding("root", "b");
            FrozenPolicyReadAdmission first = state.BeginRead(a);
            Assert.NotNull(first);
            Assert.True(state.RetainedBytes >= limits.MaxStateBytesPerRead);
            Assert.Null(state.BeginRead(b));
            state.AbandonRead(first);
            state.AbandonRead(first);
            FrozenPolicyReadAdmission second = state.BeginRead(b);
            Assert.NotNull(second);
            var original = new FrozenPolicyResolution(FrozenPolicyKind.Invalid, new string('d', 64), null, InvalidSettingsReason.Malformed);
            FrozenPolicyRead read = state.CompleteRead(second, original);
            Assert.NotNull(read);
            state.AbandonRead(second);
            Assert.Null(state.BeginRead(a));
            Assert.Equal(original.Digest, read.Policy.Digest);
            state.Release(read);
            FrozenPolicyReadAdmission healthy = state.BeginRead(a);
            Assert.NotNull(healthy);
            state.AbandonRead(healthy);
        }

        [Fact]
        public void MemoEviction_KeepsOutstandingPolicyGraphsCharged_RejectsKnownContradiction_AndReleaseRestoresProgress()
        {
            var limits = new SourceReadAdmissionLimits(3, 8192, 32768, 8192, TimeSpan.FromSeconds(30));
            var state = new InventoryReadMemory(limits);
            var a = InventorySpecimen.Binding("root", "Exec-A");
            var b = InventorySpecimen.Binding("root", "exec-b");
            var policyA = new FrozenPolicyResolution(FrozenPolicyKind.Invalid, new string('a', 64), null, InvalidSettingsReason.Malformed);
            var policyB = new FrozenPolicyResolution(FrozenPolicyKind.Invalid, new string('b', 64), null, InvalidSettingsReason.OldFormat);
            FrozenPolicyRead heldA = ColdRead(state, a, policyA);
            Assert.NotNull(heldA);
            long one = state.RetainedBytes;
            FrozenPolicyRead heldB = ColdRead(state, b, policyB);
            Assert.NotNull(heldB);
            Assert.True(state.RetainedBytes > one, "evicted A remains charged while the first operation holds it");
            Assert.Null(state.BorrowResident(a));
            Assert.Null(ColdRead(state, a, policyB));
            state.Release(heldA);
            FrozenPolicyRead aAgain = ColdRead(state, a, policyA);
            Assert.NotNull(aAgain);
            Assert.Equal(policyA.Digest, aAgain.Policy.Digest);
            Assert.Equal(policyA.InvalidReason, aAgain.Policy.InvalidReason);
            Assert.Null(state.BorrowResident(b));
            state.Release(heldB);
            state.Release(aAgain);
            state.Release(aAgain);
            FrozenPolicyRead alias = state.BorrowResident(InventorySpecimen.Binding("root", "exec-a"));
            Assert.NotNull(alias);
            Assert.Equal(policyA.Digest, alias.Policy.Digest);
            state.Release(alias);
            Assert.True(state.RetainedBytes <= limits.MaxStateBytesTotal);
        }

        [Fact]
        public void PolicyGraphThatCannotBeAdmitted_IsNotCached_AndASufficientFreshOwnerCanBorrowIt()
        {
            var binding = InventorySpecimen.Binding("root");
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Invalid, new string('d', 64), null, InvalidSettingsReason.Malformed);
            var small = new InventoryReadMemory(new SourceReadAdmissionLimits(1, 1, 4096, 1, TimeSpan.FromSeconds(30)));
            Assert.Null(ColdRead(small, binding, policy));
            Assert.Null(small.BorrowResident(binding));
            var sufficient = new InventoryReadMemory(new SourceReadAdmissionLimits(1, 4096, 8192, 4096, TimeSpan.FromSeconds(30)));
            FrozenPolicyRead read = ColdRead(sufficient, binding, policy);
            Assert.NotNull(read);
            Assert.Equal(policy.Digest, read.Policy.Digest);
            sufficient.Release(read);
        }
    }
}
