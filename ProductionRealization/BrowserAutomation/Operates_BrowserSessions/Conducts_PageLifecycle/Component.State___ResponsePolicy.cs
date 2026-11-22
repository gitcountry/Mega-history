//◆ Scope: Freeze one execution's response selection and serialize request decisions against its closed first fault.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum ProfileSelection { Disabled, Load, Ready, Pending, Refused }

    internal sealed class ResponsePolicy
    {
        private readonly object gate = new object();
        private bool selected;
        private string name;
        private bool loading;
        private ProfileReadAnswer captured;
        private ResponsePolicyFault firstFault;
        private ResponsePolicyClosure closure;

        //◆ Precondition: Called only after the establishment's exact authored issuance, before browser launch.
        //◆ Invariant:    Omission inherits; the first omission freezes disabled. A failed load is retained too,
        //◆               so editing a file cannot turn a later session in this execution into a different profile.
        internal ProfileSelection Select(string requestedName, out ProfileReadAnswer prior)
        {
            lock (this.gate)
            {
                prior = null;
                if (this.closure != null) return ProfileSelection.Refused;
                if (this.selected)
                {
                    if (requestedName != null && !string.Equals(requestedName, this.name, StringComparison.Ordinal))
                        return ProfileSelection.Refused;
                    prior = this.captured;
                    return this.name == null ? ProfileSelection.Disabled
                        : this.loading ? ProfileSelection.Pending : ProfileSelection.Ready;
                }
                this.selected = true;
                this.name = requestedName;
                this.loading = requestedName != null;
                return this.loading ? ProfileSelection.Load : ProfileSelection.Disabled;
            }
        }

        internal void Capture(ProfileReadAnswer answer)
        {
            lock (this.gate)
            {
                if (!this.loading) return;
                this.captured = answer ?? new ProfileReadAnswer(ProfileReadStatus.Unavailable, null,
                    "the profile reader returned no observation");
                this.loading = false;
            }
        }

        //◆ Precondition: The provider supplies canonical bounded method/HTTP(S) address/host and its own session.
        //◆ Invariant:    The same gate closes admission and freezes the first fault. Choosing a reply is not proof
        //◆               that the SDK submitted, delivered or completed it. Those remain the provider's own facts.
        internal ProfileRouteAnswer Choose(SessionRef session, string method, string address, string host,
            ObservationTime observed)
        {
            lock (this.gate)
            {
                if (this.closure != null) return new ProfileRouteAnswer(ProfileRoute.Denied, null);
                if (!this.selected) return new ProfileRouteAnswer(ProfileRoute.Denied, null);
                if (this.name == null) return new ProfileRouteAnswer(ProfileRoute.Unprofiled, null);
                ResponseProfile profile = this.captured != null && this.captured.Status == ProfileReadStatus.Frozen
                    ? this.captured.Profile : null;
                ProfileRouteAnswer answer = profile != null
                    ? ResponseProfileMatching.Choose(profile, method, address, host)
                    : new ProfileRouteAnswer(ProfileRoute.Denied, null);
                if (answer.Route == ProfileRoute.Denied && this.firstFault == null)
                    this.firstFault = new ResponsePolicyFault(session, method, address, observed);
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
                        : this.loading ? ResponsePolicyClosureKind.Unestablished
                        : this.firstFault != null ? ResponsePolicyClosureKind.Fault : ResponsePolicyClosureKind.Closed;
                    this.closure = new ResponsePolicyClosure(kind, this.firstFault);
                }
                return this.closure;
            }
        }
    }
}
