// ◆ Controlled owned-process read for the sampling loop: Self or none per call, one member, and an action inside a
//   chosen call standing for preemption between admission and the read.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    internal sealed class ScriptedOwnedMembers : IOwnedProcessRead
    {
        private readonly object _gate = new object();
        private readonly HashSet<int> _selfless = new HashSet<int>();
        private int _calls;
        private int _actAt = -1;
        private Action _act;
        private int _throwAt = -1;
        private int _noListAt = -1;

        internal static readonly OwnedScope Scope = new OwnedScope("execution-1", OwnedScopeKind.Execution);
        internal static readonly ProcessRef Self = new ProcessRef(4100, new DateTimeOffset(2026, 10, 25, 9, 0, 0, TimeSpan.Zero), Scope);
        internal static readonly ProcessRef Member = new ProcessRef(4200, new DateTimeOffset(2026, 10, 25, 9, 0, 5, TimeSpan.Zero), Scope);

        internal void SelfUnreadable(int call) { lock (_gate) _selfless.Add(call); }

        internal void ActInside(int call, Action act) { lock (_gate) { _actAt = call; _act = act; } }

        // [Constraint] call `call` throws, as an unreadable owned-process read would surface a fault.
        internal void ThrowAt(int call) { lock (_gate) _throwAt = call; }

        // [Constraint] call `call` answers Self but a default (missing) member list.
        internal void NoMemberListAt(int call) { lock (_gate) _noListAt = call; }

        internal int Calls { get { lock (_gate) return _calls; } }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            int call;
            Action act;
            bool selfless, fail, noList;
            lock (_gate)
            {
                call = _calls++;
                act = call == _actAt ? _act : null;
                selfless = _selfless.Contains(call);
                fail = call == _throwAt;
                noList = call == _noListAt;
            }
            if (act != null) act();
            if (fail) throw new InvalidOperationException("scripted owned-process read fault");
            return new OwnedMembers(selfless ? null : Self, noList ? default(ImmutableArray<ProcessRef>) : ImmutableArray.Create(Member));
        }
    }
}
