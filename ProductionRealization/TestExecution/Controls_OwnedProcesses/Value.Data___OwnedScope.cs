//◆ Scope:        Process ownership scope and exact process identity, not persisted record write authority.
using System;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public enum OwnedScopeKind { Execution, SharedWorker }

    public sealed class OwnedScope
    {
        public OwnedScope(string scopeId, OwnedScopeKind kind) { ScopeId = scopeId; Kind = kind; }
        public string ScopeId { get; }
        public OwnedScopeKind Kind { get; }
    }

    public sealed class ProcessRef
    {
        public ProcessRef(int pid, DateTimeOffset startTime, OwnedScope scope) { Pid = pid; StartTime = startTime; Scope = scope; }
        public int Pid { get; }
        public DateTimeOffset StartTime { get; }
        public OwnedScope Scope { get; }
    }

    //◆ Invariant:    RetiredScope: the scope was already closed by its retirement, so nothing new is admitted to it.
    //◆               Unsupported: a valid request this box does not yet perform (InterventionKind.Stop,
    //◆               StdioInheritance.OwnedPipes), refused before any native submission; it never means Invalid and
    //◆               never reports success. AcquisitionBusy: this box's one native acquisition is still acting (an
    //◆               earlier request's, which stays owed), so nothing was submitted for this request and no ProcessRef
    //◆               exists. AcquisitionClosed: the box's root retirement has begun, so nothing was submitted.
    public enum OwnedRefusal { None, Invalid, ForeignScope, InvalidImage, Foreign, RetiredScope, Unsupported, AcquisitionBusy, AcquisitionClosed }

    //◆ Invariant:    the exact Mega processes of one execution as this box holds them: Self, this host process, and
    //◆               Members, the processes launched or adopted into the scope and not yet retired (each by PID and
    //◆               start time). Self is observed at each read and carries the read's scope without being a member; it
    //◆               is absent (null) only when this host's own start time could not be read at that read, never a
    //◆               substitute identity. Members are returned either way.
    public sealed class OwnedMembers
    {
        public OwnedMembers(ProcessRef self, System.Collections.Immutable.ImmutableArray<ProcessRef> members) { Self = self; Members = members; }
        public ProcessRef Self { get; }
        public System.Collections.Immutable.ImmutableArray<ProcessRef> Members { get; }
    }
}
