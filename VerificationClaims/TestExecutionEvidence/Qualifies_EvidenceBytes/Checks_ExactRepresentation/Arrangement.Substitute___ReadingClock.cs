// ◆ A clock whose readings are counted: it reads timestamp 0 until a chosen reading and a lapsed timestamp after it,
//   and can run a stimulus at one reading, so a case places a lapse or an outside effect between two steps.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    // [Constraint] reading n (1-based) is lapsed when n > LapseAfter; the lapsed timestamp is one hour past 0, beyond
    //   any cut a case stamps at 0. The stimulus runs once, inside reading StimulusAt, before it returns.
    internal sealed class ReadingClock : TimeProvider
    {
        private readonly long _lapseAfter;
        private readonly long _stimulusAt;
        private readonly Action _stimulus;
        private long _readings;

        internal ReadingClock(long lapseAfter) : this(lapseAfter, 0, null) { }

        internal ReadingClock(long lapseAfter, long stimulusAt, Action stimulus)
        {
            _lapseAfter = lapseAfter;
            _stimulusAt = stimulusAt;
            _stimulus = stimulus;
        }

        internal const long Never = long.MaxValue;

        internal long Readings { get { return Interlocked.Read(ref _readings); } }

        public override long GetTimestamp()
        {
            long reading = Interlocked.Increment(ref _readings);
            if (reading == _stimulusAt && _stimulus != null) _stimulus();
            return reading > _lapseAfter ? TimestampFrequency * 3600 : 0;
        }
    }
}
