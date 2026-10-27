// ◆ A clock whose readings are counted: timestamp 0 until a chosen reading and a lapsed timestamp after it, with an
//   optional stimulus inside one reading, so a case places a lapse or an outside effect between two read steps.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    // [Constraint] reading n (1-based) is lapsed when n > LapseAfter; the lapsed timestamp is one hour past 0, beyond
    //   any cut a case stamps at 0. The stimulus runs once, inside reading StimulusAt, before it returns.
    internal sealed class CountingClock : TimeProvider
    {
        internal const long Never = long.MaxValue;

        private readonly long _lapseAfter;
        private readonly long _stimulusAt;
        private readonly Action _stimulus;
        private long _readings;

        internal CountingClock(long lapseAfter) : this(lapseAfter, 0, null) { }

        internal CountingClock(long lapseAfter, long stimulusAt, Action stimulus)
        {
            _lapseAfter = lapseAfter;
            _stimulusAt = stimulusAt;
            _stimulus = stimulus;
        }

        internal long Readings { get { return Interlocked.Read(ref _readings); } }

        public override long GetTimestamp()
        {
            long reading = Interlocked.Increment(ref _readings);
            if (reading == _stimulusAt && _stimulus != null) _stimulus();
            return reading > _lapseAfter ? TimestampFrequency * 3600 : 0;
        }
    }
}
