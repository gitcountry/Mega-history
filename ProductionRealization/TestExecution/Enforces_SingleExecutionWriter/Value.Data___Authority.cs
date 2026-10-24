// ◆ Acquire, release, standing and the write-tail request; the tail itself is a capability, never Data.
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter
{
    // [Constraint] Holder is the acquiring owner's stable caller key, not a process or OS identity: equal across that
    //   owner's retries (an unknown reply re-acquires and answers Existing, "the same live holder reuses its grant")
    //   and distinct among the owners that acquire one execution in one process. Processes and generations are
    //   separated by the process-held exclusion and the conditional epoch write, never by Holder, and Holder is
    //   persisted nowhere beyond the grant. It needs no randomness.
    public sealed class AcquireRequest
    {
        public AcquireRequest(ExecutionBinding binding, string holder, GrantPurpose purpose, MonotonicCut cut) { Binding = binding; Holder = holder; Purpose = purpose; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public string Holder { get; }
        public GrantPurpose Purpose { get; }
        public MonotonicCut Cut { get; }
    }

    public enum AcquireStatus { Acquired, Existing, Busy, Refused, Unavailable, Expired, Cancelled }

    public sealed class AcquireResult
    {
        public AcquireResult(AcquireStatus status, WriterGrant grant, AuthorityRefusal refusal) { Status = status; Grant = grant; Refusal = refusal; }
        public AcquireStatus Status { get; }
        public WriterGrant Grant { get; }
        public AuthorityRefusal Refusal { get; }
    }

    public sealed class ReleaseRequest
    {
        public ReleaseRequest(WriterGrant grant, MonotonicCut cut) { Grant = grant; Cut = cut; }
        public WriterGrant Grant { get; }
        public MonotonicCut Cut { get; }
    }

    public enum AuthorityReleaseStatus { Released, Owed, Retained, StaleAuthority, Expired, Cancelled }

    public sealed class ReleaseResult
    {
        public ReleaseResult(AuthorityReleaseStatus status, int acting) { Status = status; Acting = acting; }
        public AuthorityReleaseStatus Status { get; }
        public int Acting { get; }
    }

    public sealed class ReadAuthorityRequest
    {
        public ReadAuthorityRequest(ExecutionBinding binding, WriterGrant grant, MonotonicCut cut) { Binding = binding; Grant = grant; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public WriterGrant Grant { get; }
        public MonotonicCut Cut { get; }
    }

    public enum AuthorityStanding { Valid, Stale, Released, Retained, Absent }
    public enum AuthorityReadStatus { Found, Unavailable, Expired, Cancelled, Refused }

    public sealed class ReadAuthorityResult
    {
        public ReadAuthorityResult(AuthorityReadStatus status, AuthorityStanding standing, long epoch, AuthorityRefusal refusal) { Status = status; Standing = standing; Epoch = epoch; Refusal = refusal; }
        public AuthorityReadStatus Status { get; }
        public AuthorityStanding Standing { get; }
        public long Epoch { get; }
        public AuthorityRefusal Refusal { get; }
    }

    public sealed class ReadTenureRequest
    {
        public ReadTenureRequest(ExecutionBinding binding, long epoch, MonotonicCut cut) { Binding = binding; Epoch = epoch; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public long Epoch { get; }
        public MonotonicCut Cut { get; }
    }

    public enum TenureStanding { Held, Ended, Unavailable, Expired, Cancelled }

    public sealed class TenureAnswer
    {
        public TenureAnswer(TenureStanding standing, long currentEpoch) { Standing = standing; CurrentEpoch = currentEpoch; }
        public TenureStanding Standing { get; }
        public long CurrentEpoch { get; }
    }

    public sealed class BeginTailRequest
    {
        public BeginTailRequest(WriterGrant grant) { Grant = grant; }
        public WriterGrant Grant { get; }
    }

    public enum BeginTailStatus { Admitted, Stale, Closed }

    // [Constraint] why an authority request was refused: Invalid (malformed), Foreign (another execution's scope).
    public enum AuthorityRefusal { None, Invalid, Foreign }

}
