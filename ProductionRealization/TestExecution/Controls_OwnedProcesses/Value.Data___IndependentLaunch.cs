// ◆ The independent launch request and its two-part answer: what was observed to exist, and how the bounded attempt
//   ended.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    // [Constraint] the arguments for the configured independent image and the attempt's one cut, stamped by the caller
    //   when it admitted the attempt and never restamped here.
    public sealed class IndependentLaunchRequest
    {
        public IndependentLaunchRequest(ImmutableArray<string> arguments, MonotonicCut cut) { Arguments = arguments; Cut = cut; }
        public ImmutableArray<string> Arguments { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] the attempt's disposition, elapsed first and then cancellation, as for an owned launch. Launched:
    //   created and identified within the cut and before cancellation. Failed: creation failed (Win32Error). Refused:
    //   no independent image is configured. Expired or Cancelled: the cut lapsed or the caller withdrew, before or
    //   after creation. Unknown: within the cut and before cancellation, a required launch fact (whether creation
    //   happened, or the created process's exact identity) could not be established; Creation still says what was
    //   observed, so CreatedIdentityUnknown with Unknown means a process exists.
    public enum IndependentLaunchDisposition { Launched, Failed, Refused, Expired, Cancelled, Unknown }

    // [Constraint] the observed effect, whatever the disposition. Created: Process is its exact identity.
    //   CreatedIdentityUnknown: a process was created but its start identity could not be read, so Process is null and
    //   no identity is invented. Unknown: whether a process exists could not be established.
    public enum IndependentCreation { NotCreated, Created, CreatedIdentityUnknown, Unknown }

    // [Constraint] no pin is held when this answer exists; the launch call itself is the only tail, joined by its
    //   caller's retirement.
    public sealed class IndependentLaunchResult
    {
        public IndependentLaunchResult(IndependentLaunchDisposition disposition, IndependentCreation creation, ProcessRef process, int win32Error, OwnedRefusal refusal)
        { Disposition = disposition; Creation = creation; Process = process; Win32Error = win32Error; Refusal = refusal; }
        public IndependentLaunchDisposition Disposition { get; }
        public IndependentCreation Creation { get; }
        public ProcessRef Process { get; }
        // [Constraint] With Failed, the Win32 error of the failed creation, or 0 when no error code was established (a
        //   failure of unknown cause, never ERROR_SUCCESS); 0 with every other disposition.
        public int Win32Error { get; }
        public OwnedRefusal Refusal { get; }
    }
}
