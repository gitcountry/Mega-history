// ◆ Owed unit cases for MonotonicCut: lapse at the bound, remaining time, elapsed-first end precedence and the timer
//   wake interval; each Fact fails as owed until implemented.
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Xunit;

namespace Mega.Tests.SharedPrimitives.Calculates_MonotonicCuts
{
    public sealed class TimingUnitTest
    {

        [Fact]
        public void Lapsed_IsTrue_ExactlyFromTheBound() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void Remaining_CountsDownAndNeverGoesNegative() { throw new global::System.NotImplementedException("owed"); }

        // [Constraint] Both happened: the lapse is reported, whatever the token says.
        [Fact]
        public void End_ReadsElapsedTimeBeforeCancellation() { throw new global::System.NotImplementedException("owed"); }

        [Fact]
        public void ArmInterval_IsFinitePositiveAndRoundedUpToWholeMilliseconds() { throw new global::System.NotImplementedException("owed"); }
    }
}
