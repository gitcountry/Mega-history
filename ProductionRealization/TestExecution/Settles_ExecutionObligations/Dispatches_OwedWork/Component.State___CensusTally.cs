//◆ One streamed census's observations and the finite initial held/kicked service markers that prevent double action.
using System.Collections.Generic;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Only initial held routes and the single kicked binding enter the marker map. Markers survive
    //◆  clearance until this sweep ends. Separate route-observation keys reset on every bounded owner snapshot,
    //◆  validate uniqueness only and never route work; no catalog membership or refused/pending history is retained.
    internal sealed class CensusTally
    {
        private readonly Dictionary<string, bool> _serviced = new Dictionary<string, bool>();
        private readonly Dictionary<string, bool> _observedRoutes = new Dictionary<string, bool>();

        internal void Begin()
        {
            _serviced.Clear();
            Complete = true;
            ProductOwed = false;
            Cancelled = false;
            RetryNeeded = false;
            Failed = false;
            Pending = 0;
        }

        internal bool Complete { get; private set; }
        internal bool ProductOwed { get; private set; }
        internal bool Cancelled { get; private set; }
        internal bool RetryNeeded { get; private set; }
        internal bool Failed { get; private set; }
        internal long? Pending { get; private set; }

        internal void Unclean() { Complete = false; }
        internal void Owe() { ProductOwed = true; }
        internal void Cancel() { Cancelled = true; Complete = false; }
        internal void MarkRetryNeeded() { RetryNeeded = true; }
        internal void Fail() { Failed = true; }
        internal void UnknownPending() { Pending = null; }
        internal void RememberService(string key) { if (!_serviced.ContainsKey(key)) _serviced.Add(key, false); }
        internal bool WasServiced(string key) { return _serviced.ContainsKey(key); }
        internal void BeginRouteObservation() { _observedRoutes.Clear(); }
        internal bool ObserveRoute(string key)
        {
            if (_observedRoutes.ContainsKey(key)) return false;
            _observedRoutes.Add(key, true);
            return true;
        }

        internal void CountPending(string key)
        {
            bool counted;
            if (_serviced.TryGetValue(key, out counted))
            {
                if (counted) return;
                _serviced[key] = true;
            }
            Pending = Advance(Pending);
        }

        internal static long? Advance(long? count)
        { return !count.HasValue || count.Value == long.MaxValue ? (long?)null : count.Value + 1; }
    }
}
