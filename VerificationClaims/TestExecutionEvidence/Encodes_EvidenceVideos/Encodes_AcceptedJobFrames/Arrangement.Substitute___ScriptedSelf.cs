// ◆ A scripted owned-process read for EncodingAttempt: this host process's identity as the case sets it.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] ReadMembers answers Self (null when the case makes this host's identity unreadable) and no members.
    internal sealed class ScriptedSelf : IOwnedProcessRead
    {
        internal ProcessRef Self { get; set; } = new ProcessRef(4242, new DateTimeOffset(2026, 10, 26, 8, 0, 0, TimeSpan.Zero), new OwnedScope("worker", OwnedScopeKind.SharedWorker));

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return new OwnedMembers(Self, ImmutableArray<ProcessRef>.Empty);
        }
    }
}
