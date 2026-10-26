// ◆ A scripted encoding admission for EncodingAttempt: exclusion answers and decisions chosen by the case, with every
//   decision input and every release kept.
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Acquire answers a queued status (Held unless queued otherwise) as a fresh answer for the asked scope;
    //   Release keeps the answer it was given. Decide answers a queued decision, otherwise Start when not running and
    //   Continue when running, and keeps (sample, running, maxOutputBytes) of every call. It applies no threshold of
    //   its own: the case states each decision.
    internal sealed class ScriptedAdmission : IEncodingAdmission
    {
        private readonly object _gate = new object();
        private readonly List<ExclusionAnswer> _acquired = new List<ExclusionAnswer>();
        private readonly List<ExclusionAnswer> _released = new List<ExclusionAnswer>();
        private readonly List<Decided> _decided = new List<Decided>();

        internal Queue<ExclusionStatus> Exclusions { get; } = new Queue<ExclusionStatus>();
        internal Queue<AdmissionDecision> Decisions { get; } = new Queue<AdmissionDecision>();

        internal ExclusionAnswer[] Acquired()
        {
            lock (_gate) return _acquired.ToArray();
        }

        internal ExclusionAnswer[] Released()
        {
            lock (_gate) return _released.ToArray();
        }

        internal Decided[] Inputs()
        {
            lock (_gate) return _decided.ToArray();
        }

        internal static AdmissionDecision Decision(AdmissionDecisionKind kind, PendingReason reason)
        {
            return new AdmissionDecision(kind, reason);
        }

        public ExclusionAnswer Acquire(string scope, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                var answer = new ExclusionAnswer(Exclusions.Count > 0 ? Exclusions.Dequeue() : ExclusionStatus.Held, scope);
                _acquired.Add(answer);
                return answer;
            }
        }

        public void Release(ExclusionAnswer held)
        {
            lock (_gate) _released.Add(held);
        }

        public AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running)
        {
            lock (_gate)
            {
                _decided.Add(new Decided(sample, running, maxOutputBytes));
                if (Decisions.Count > 0) return Decisions.Dequeue();
                return new AdmissionDecision(running ? AdmissionDecisionKind.Continue : AdmissionDecisionKind.Start, PendingReason.None);
            }
        }

        internal sealed class Decided
        {
            internal Decided(MachineSample sample, bool running, long maxOutputBytes) { Sample = sample; Running = running; MaxOutputBytes = maxOutputBytes; }
            internal MachineSample Sample { get; }
            internal bool Running { get; }
            internal long MaxOutputBytes { get; }
        }
    }
}
