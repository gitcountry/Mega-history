// ◆ The ordered record of every neighbour call one reconciliation made (operation, request and token), shared by this
//   unit's scripted neighbours so a case can assert the course across them.
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class NeighbourCall
    {
        internal NeighbourCall(string operation, object request, CancellationToken token) { Operation = operation; Request = request; Token = token; }
        internal string Operation { get; }
        internal object Request { get; }
        internal CancellationToken Token { get; }
    }

    internal sealed class NeighbourCalls
    {
        private readonly List<NeighbourCall> _calls = new List<NeighbourCall>();

        internal IReadOnlyList<NeighbourCall> All { get { return _calls; } }
        internal string[] Operations { get { return _calls.Select(c => c.Operation).ToArray(); } }

        internal void Add(string operation, object request, CancellationToken token) { _calls.Add(new NeighbourCall(operation, request, token)); }

        internal T[] Requests<T>(string operation) { return _calls.Where(c => c.Operation == operation).Select(c => (T)c.Request).ToArray(); }

        internal void Clear() { _calls.Clear(); }
    }
}
