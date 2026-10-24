// ◆ Fresh effect issuance, asked for by the component that performs the effect, immediately before it acts.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IEffectAuthorization
    {
        // [Constraint] AuthorizeEffect [REQ-036, REQ-021, REQ-010]: Compare the actual operation binding with the
        //   admitted command's frozen meaning, then commit Issued for this attempt and answer FreshIssued only when the
        //   attempt is fresh; a repeat needs a recorded justification; Existing, Uncertain or Refused never permits an
        //   effect; never turn an existing result, uncertainty or a closed recording into issuance.
        IssueResult AuthorizeEffect(IssueRequest request, CancellationToken cancellation);
    }
}
