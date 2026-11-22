//◆ Scope: Carry a response policy's closed reading and its first observed denied request into execution ending.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public enum ResponsePolicyClosureKind { Unestablished, Unprofiled, Closed, Fault }

    public sealed class ResponsePolicyFault
    {
        public ResponsePolicyFault(SessionRef session, string method, string address, ObservationTime observed)
        { Session = session; Method = method; Address = address; Observed = observed; }
        public SessionRef Session { get; }
        public string Method { get; }
        public string Address { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class ResponsePolicyClosure
    {
        public ResponsePolicyClosure(ResponsePolicyClosureKind kind, ResponsePolicyFault firstFault)
        { Kind = kind; FirstFault = firstFault; }
        //◆ BoundInference:
        //◆   From:       Closed.
        //◆   Warrants:   No fault was observed through this policy's admission gate before its closure.
        //◆   LeavesOpen: Native attempts whose callbacks had not reached that gate; they gain no new permission.
        public ResponsePolicyClosureKind Kind { get; }
        //◆ BoundInference:
        //◆   From:       Fault.
        //◆   Warrants:   The retained first fault's exact session. Required failure survives in NormalEnd's Effect
        //◆               and Session; the method/address are best-effort diagnostics, not its sole durable basis.
        public ResponsePolicyFault FirstFault { get; }
    }
}
