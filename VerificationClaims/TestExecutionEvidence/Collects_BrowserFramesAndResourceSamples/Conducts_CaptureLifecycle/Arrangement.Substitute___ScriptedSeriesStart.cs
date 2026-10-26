// ◆ The resource series as capture's lifecycle cases control it: Start throws for a scripted number of attempts (as a
//   Start whose loop never ran does), then starts; every attempt and its held cut are recorded; Stop answers Stopped.
using System;
using System.Collections.Generic;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class ScriptedSeriesStart : ISeriesControl
    {
        private readonly object _gate = new object();
        private readonly List<MonotonicCut> _attempts = new List<MonotonicCut>();
        private int _failuresLeft;
        private int _started;
        private int _stops;

        internal ScriptedSeriesStart(int failures) { _failuresLeft = failures; }

        internal int Attempts { get { lock (_gate) return _attempts.Count; } }
        internal int Started { get { lock (_gate) return _started; } }
        internal int Stops { get { lock (_gate) return _stops; } }
        internal MonotonicCut AttemptCut(int index) { lock (_gate) return _attempts[index]; }

        public void Start(TimeSpan cadence, string storageRoot, OwnedScope scope, MonotonicCut executionCut)
        {
            lock (_gate)
            {
                _attempts.Add(executionCut);
                if (_failuresLeft > 0)
                {
                    _failuresLeft--;
                    throw new InvalidOperationException("the scripted series start failed before its loop ran");
                }
                _started++;
            }
        }

        public SeriesStopAnswer Stop()
        {
            lock (_gate)
            {
                _stops++;
                return SeriesStopAnswer.Stopped;
            }
        }
    }
}
