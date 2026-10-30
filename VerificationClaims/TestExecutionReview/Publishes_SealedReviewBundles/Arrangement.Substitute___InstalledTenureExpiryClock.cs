//◆ One case's arranged clock: expire once only after a real public observation positively finds installed tenure.
using System;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    //◆ Synchronous, case-owned logical time. The callback observes the actual offered writer-authority standing;
    //◆  it never supplies a writer-authority answer. Nested clock reads return the same raw time without recursively
    //◆  observing anything.
    //◆  Once actual installation is found, advancing 31 s expires the original 30 s cut; fresh cleanup cuts remain
    //◆  independent. The acceptance watchdog is real time, not this arranged clock.
    internal sealed class InstalledTenureExpiryClock : TimeProvider
    {
        private bool _observing;
        private long _timestamp;
        internal Func<bool> ObserveInstalled { get; set; }
        internal bool Tripped { get; private set; }
        internal long RawTimestamp { get { return _timestamp; } }
        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            if (_observing || Tripped || ObserveInstalled == null) return _timestamp;
            _observing = true;
            try
            {
                if (ObserveInstalled())
                {
                    Tripped = true;
                    ObserveInstalled = null;
                    _timestamp = TimeSpan.FromSeconds(31).Ticks;
                }
            }
            finally { _observing = false; }
            return _timestamp;
        }
    }
}
