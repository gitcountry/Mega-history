// ◆ Controlled resource-series admission: scripted failures/Started/Closed/Owed, exact attempts/cuts and a held
//   successful return. Stop answers Stopped; this proves protocol ordering, never an actual thread or sample.
using System;
using System.Collections.Generic;
using System.Threading;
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
        private SeriesStartAnswer _answer;
        private bool _holdReturn, _returnHeld, _returnReleased;

        internal ScriptedSeriesStart(int failures, SeriesStartAnswer answer = SeriesStartAnswer.Started) { _failuresLeft = failures; _answer = answer; }

        internal int Attempts { get { lock (_gate) return _attempts.Count; } }
        internal int Started { get { lock (_gate) return _started; } }
        internal int Stops { get { lock (_gate) return _stops; } }
        internal MonotonicCut AttemptCut(int index) { lock (_gate) return _attempts[index]; }
        internal SeriesStartAnswer Answer { set { lock (_gate) _answer = value; } }
        internal void HoldSuccessfulReturn() { lock (_gate) _holdReturn = true; }
        internal void ReleaseReturn() { lock (_gate) { _returnReleased = true; Monitor.PulseAll(_gate); } }
        internal bool AwaitHeldReturn()
        {
            DateTime limit = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            lock (_gate)
            {
                while (!_returnHeld)
                {
                    TimeSpan left = limit - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, left);
                }
                return true;
            }
        }

        public SeriesStartAnswer Start(TimeSpan cadence, string storageRoot, OwnedScope scope, MonotonicCut executionCut)
        {
            if (cadence <= TimeSpan.Zero) throw new ArgumentException("The sample cadence is positive.", nameof(cadence));
            if (scope == null) throw new ArgumentNullException(nameof(scope));
            lock (_gate)
            {
                _attempts.Add(executionCut);
                if (_failuresLeft > 0)
                {
                    _failuresLeft--;
                    throw new InvalidOperationException("the scripted series start failed before its loop ran");
                }
                if (_answer == SeriesStartAnswer.Started) _started++;
                if (_holdReturn && _answer == SeriesStartAnswer.Started)
                {
                    _holdReturn = false;
                    _returnHeld = true;
                    Monitor.PulseAll(_gate);
                    DateTime limit = DateTime.UtcNow + TimeSpan.FromSeconds(30);
                    while (!_returnReleased)
                    {
                        TimeSpan left = limit - DateTime.UtcNow;
                        if (left <= TimeSpan.Zero) throw new TimeoutException("the case never released the admitted series return");
                        Monitor.Wait(_gate, left);
                    }
                }
                return _answer;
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
