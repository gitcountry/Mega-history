// ◆ A fixed clock of 1000 timestamps per second, so Begin's ObservedDuration conversion is exercised at a frequency
//   other than persisted units.
using System;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class MillisecondClock : TimeProvider
    {
        private readonly long _timestamp;

        internal MillisecondClock(long timestamp)
        {
            _timestamp = timestamp;
        }

        public override long TimestampFrequency
        {
            get { return 1000; }
        }

        public override long GetTimestamp()
        {
            return _timestamp;
        }
    }
}
