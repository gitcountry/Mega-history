// ◆ Owns the memory-only acquisition and retirement ledger; no process-handle operation runs under this State's lock.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal sealed class OwnedProcessRegistry
    {
        // [Constraint] a pending entry exists before the native call and remains owed until that call's ownership is
        //   settled. The opaque receipt is used only by this Protocol's try/finally; it grants no native access and is
        //   never public.
        internal object BeginAcquisition(OwnedScope scope) { throw new NotImplementedException(); }
        // [Constraint] Only an established identity becomes a member; an unidentified capability can only be retained.
        internal bool TryAdmit(object receipt, PinnedProcess process) { throw new NotImplementedException(); }
        internal void Retain(object receipt, PinnedProcess process) { throw new NotImplementedException(); }
        internal void EndAcquisition(object receipt) { throw new NotImplementedException(); }
        internal ImmutableArray<ProcessRef> Members(OwnedScope scope) { throw new NotImplementedException(); }
        // [Constraint] each entry has at most one native-use claimant. It stays owed until Release has returned and
        //   Finish runs.
        internal ImmutableArray<PinnedProcess> ClaimRetirement(OwnedScope scope) { throw new NotImplementedException(); }
        // [Constraint] claim only matching exact PID/start/scope entries, exclusively against retirement and passive
        //   release. An unidentified retained capability never matches a reference, by pid or otherwise; only scope
        //   retirement claims it. Present distinguishes no matching pin from an existing claim held by another
        //   operation. No scope tombstone or admission closure is added. FinishRetirement returns each claim, retaining
        //   it until actual Release completed.
        internal ImmutableArray<PinnedProcess> ClaimPins(ProcessRef process, out bool present) { throw new NotImplementedException(); }

        internal void FinishRetirement(PinnedProcess process, bool released) { throw new NotImplementedException(); }
        // [Constraint] StillOwned lists established identities only; an unidentified retained capability is owed with
        //   no reference.
        internal RetireOwnedResult ReadRetirement(OwnedScope scope) { throw new NotImplementedException(); }
    }
}
