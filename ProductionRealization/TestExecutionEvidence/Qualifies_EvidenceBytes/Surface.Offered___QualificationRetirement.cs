//◆ Observe actual qualification-reader and native-decoder retirement.
//◆ Best-known arts: resource ownership; explicit shutdown.
//◇ Minimal sufficiency: one retirement prevents timed-out native work becoming false cleanup.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IQualificationRetirement
    {
        //◆ from the first call no new decode starts (QualifyRepresentation then answers Unavailable, never
        //◆  Qualified and never a representation defect). Retired only after any held decode returned and its native
        //◆  context was torn down on its own thread; Owed while one still acts (the caller already had its bounded
        //◆  Unfinished or Busy); Expired when the cut lapsed before either could be established. A later call answers
        //◆  Retired once the held decode has returned and its context was torn down (Owed then Retired is the healthy
        //◆  progression); an Owed answer is never upgraded without that; repeated calls are safe.
        //◆ Failed answers a native custody the provider returned but would not release. That answer is not upgraded
        //◆  or retried by a later call's own cut or token: nothing here claims a later call overrides it. Any
        //◆  response to that retained native custody is the caller's own media policy, not this member's.
        //◆ Whether a platform decode can stay stuck permanently is an owed real-provider observation, not a promise.
        QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
