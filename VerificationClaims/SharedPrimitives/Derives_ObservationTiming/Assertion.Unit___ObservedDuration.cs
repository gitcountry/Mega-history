// ◆ Owed unit cases for ObservedDuration: each Fact fails as owed until implemented; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.SharedPrimitives.Derives_ObservationTiming
{
    public sealed class ObservedDurationUnitTest
    {
        [global::Xunit.Fact]
        public void ToPersistedUnits_Yields10000000Units_When3579545TicksAt3579545Hz()
        {
            _ = nameof(global::Mega.SharedPrimitives.Derives_ObservationTiming.ObservedDuration.ToPersistedUnits);
            throw new global::System.NotImplementedException("owed: T7/T8 exact conversion");
        }

        [global::Xunit.Fact]
        public void ToPersistedUnits_AnswersUnavailable_WhenClockDomainsDiffer()
        {
            _ = nameof(global::Mega.SharedPrimitives.Derives_ObservationTiming.ObservedDuration);
            throw new global::System.NotImplementedException("owed: cross-domain time is Unavailable");
        }
    }
}
