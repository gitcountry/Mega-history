//◆ Scope: Freeze one execution's response selection and serialize request decisions against its closed first fault.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum ResponseProfileSelection { Disabled, Load, Ready, Pending, Refused }

    internal sealed class ResponsePolicy
    {
        private readonly object gate = new object();
        private bool selected;
        private string name;
        private ResponseProfileReadAnswer captured;
        private ResponsePolicyFault firstFault;
        private bool uncertain;
        private ResponsePolicyClosure closure;

        //◆ Precondition: Called only after the establishment's exact authored issuance, before browser launch.
        //◆ Invariant:    Omission inherits; the first omission freezes disabled. A failed load is retained too,
        //◆               so editing a file cannot turn a later session in this execution into a different profile.
        internal ResponseProfileSelection Select(string requestedName, out ResponseProfileReadAnswer prior)
        {
            lock (this.gate)
            {
                prior = null;
                if (this.closure != null || this.firstFault != null) return ResponseProfileSelection.Refused;
                if (this.selected)
                {
                    if (requestedName != null && !string.Equals(requestedName, this.name, StringComparison.Ordinal))
                        return ResponseProfileSelection.Refused;
                    prior = this.captured;
                    return this.name == null ? ResponseProfileSelection.Disabled
                        : this.captured == null ? ResponseProfileSelection.Pending
                        : this.captured.Status == ResponseProfileReadStatus.Frozen
                            ? ResponseProfileSelection.Ready : ResponseProfileSelection.Refused;
                }
                this.selected = true;
                this.name = requestedName;
                return requestedName != null ? ResponseProfileSelection.Load : ResponseProfileSelection.Disabled;
            }
        }

        internal void Capture(ResponseProfileReadAnswer answer)
        {
            lock (this.gate)
            {
                if (!this.selected || this.name == null || this.captured != null) return;
                this.captured = answer ?? new ResponseProfileReadAnswer(ResponseProfileReadStatus.Unavailable, null,
                    "the profile reader returned no observation");
            }
        }

        //◆ Precondition: The provider supplies the common canonical address, observed method and its own session.
        //◆               This form serves a request without a body; the other also carries the operation name the
        //◆               provider read from the body, or null.
        //◆ Invariant:    The same gate closes admission and freezes the first fault. Choosing a reply is not proof
        //◆               that the SDK submitted, delivered or completed it. Those remain the provider's own facts.
        internal ResponseProfileRouteAnswer Choose(SessionRef session, string method, ResponseProfileAddress address,
            ObservationTime observed)
        { return Choose(session, method, address, null, observed, out _); }

        //◆ BoundInference:
        //◆   From:       A nonnull newlyLatched fault.
        //◆   Warrants:   This call alone established the first denial; later decisions and closure return none.
        internal ResponseProfileRouteAnswer Choose(SessionRef session, string method, ResponseProfileAddress address,
            string operation, ObservationTime observed, out ResponsePolicyFault newlyLatched)
        {
            newlyLatched = null;
            lock (this.gate)
            {
                if (this.closure != null || this.firstFault != null)
                    return new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
                if (!this.selected || this.name == null) return new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
                ResponseProfile profile = this.captured != null && this.captured.Status == ResponseProfileReadStatus.Frozen
                    ? this.captured.Profile : null;
                ResponseProfileRouteAnswer answer = profile != null
                    ? ResponseProfileMatching.Choose(profile, method, address, operation)
                    : new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
                if (answer.Route == ResponseProfileRoute.Denied && this.firstFault == null)
                {
                    this.firstFault = new ResponsePolicyFault(session, method != null && method.Length <= 32 ? method : null,
                        address == null || address.Credentials || address.Url.Length > 4096 ? null : address.Url, observed);
                    newlyLatched = this.firstFault;
                }
                return answer;
            }
        }

        internal ResponsePolicyClosure Close()
        {
            lock (this.gate)
            {
                if (this.closure == null)
                {
                    ResponsePolicyClosureKind kind = !this.selected || this.name == null
                        ? ResponsePolicyClosureKind.Unprofiled
                        : this.captured == null || this.captured.Status != ResponseProfileReadStatus.Frozen
                            ? ResponsePolicyClosureKind.Unestablished
                        : this.firstFault != null ? ResponsePolicyClosureKind.Fault
                        : this.uncertain ? ResponsePolicyClosureKind.Unestablished : ResponsePolicyClosureKind.Closed;
                    this.closure = new ResponsePolicyClosure(kind, this.firstFault);
                }
                return this.closure;
            }
        }

        //◆ Invariant:    A handler failure before closure cannot qualify a clean policy. An existing denied request
        //◆               remains the stronger fact; a closed reading is never changed by a late SDK result.
        internal void Unestablished()
        { lock (this.gate) if (this.closure == null) this.uncertain = true; }

        internal ResponsePolicyFault ReadFault()
        { lock (this.gate) return this.firstFault; }
    }
}
