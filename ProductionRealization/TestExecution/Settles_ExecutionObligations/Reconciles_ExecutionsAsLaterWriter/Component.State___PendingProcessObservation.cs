// ◆ Only the first conclusive process finding whose write has not yet been confirmed, per execution binding.
using System.Collections.Generic;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    // [Constraint] One dispatcher caller. No settled identities, attempt history, cleanup ownership or retry policy.
    //   A pending payload survives only until durable read/write settlement or explicit unpublishable seal handling.
    internal sealed class PendingProcessObservation
    {
        private readonly Dictionary<string, LifecycleFact> _held = new Dictionary<string, LifecycleFact>();
        internal LifecycleFact Held(string key) { LifecycleFact fact; return _held.TryGetValue(key, out fact) ? fact : null; }
        internal void Hold(string key, LifecycleFact fact) { _held[key] = fact; }
        internal void Clear(string key) { _held.Remove(key); }
    }
}
