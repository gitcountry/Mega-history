// ◆ The ordered log of the calls the scripted record, browser and capture received.
using System.Collections.Generic;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] the calls every substitute received, in the order they were received.
    internal sealed class CallLog
    {
        private readonly object _gate = new object();
        private readonly List<string> _calls = new List<string>();

        internal void Add(string call)
        {
            lock (_gate) _calls.Add(call);
        }

        internal string[] Calls()
        {
            lock (_gate) return _calls.ToArray();
        }

        internal void Clear()
        {
            lock (_gate) _calls.Clear();
        }
    }
}
