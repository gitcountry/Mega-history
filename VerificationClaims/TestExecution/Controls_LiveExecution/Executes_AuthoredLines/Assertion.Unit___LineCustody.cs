// ◆ Cases for LineCustody: one line in progress, the returned line's attribution pair, and the one owed line with
//   its exclusive send claim.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class LineCustodyUnitTest
    {
        private static OwedLine Owed()
        {
            var conclusion = new LineConclusion(LineRecording.Nothing, null, UncertaintyKind.None, null, null, false);
            return new OwedLine(LineInputs.Grant, new CommandReference(LineInputs.ExecutionId, "adm-1", 1), 10, EffectiveClassification.Blocking, false, TimeSpan.FromSeconds(10), ImmutableArray<LifecycleFact>.Empty, ImmutableArray<FactStanding>.Empty, conclusion, null, null, false, FactStanding.Owed, null, null, FactStanding.Owed);
        }

        // [Constraint] a second line never begins while one is in progress, nor while an owed line is held; it
        //   begins again once the owed line is settled.
        [Fact]
        public void TryBegin_RefusesWhileALineIsInProgressOrAnOwedLineIsHeld()
        {
            var custody = new LineCustody();

            Assert.True(custody.TryBegin());
            Assert.False(custody.TryBegin());
            OwedLine owed = Owed();
            custody.Freeze(owed);
            custody.Release(owed, false);
            custody.Returned(owed.Command, 0);
            Assert.False(custody.TryBegin());
            OwedLine held;
            Assert.Equal(OwedLineClaim.Claimed, custody.TryClaim(out held));
            custody.Release(held, true);
            Assert.True(custody.TryBegin());
        }

        // [Constraint] the claim is exclusive: Run's own freeze is claimed, a second claimer is Busy and gets no
        //   ownership, and after Release exactly one later claimer holds it.
        [Fact]
        public void TryClaim_IsExclusive_UntilReleased()
        {
            var custody = new LineCustody();
            OwedLine owed = Owed();
            OwedLine seen;
            Assert.Equal(OwedLineClaim.Nothing, custody.TryClaim(out seen));
            Assert.Null(seen);
            custody.TryBegin();
            custody.Freeze(owed);

            Assert.Equal(OwedLineClaim.Busy, custody.TryClaim(out seen));
            custody.Release(owed, false);
            Assert.Equal(OwedLineClaim.Claimed, custody.TryClaim(out seen));
            Assert.Same(owed, seen);
            Assert.Equal(OwedLineClaim.Busy, custody.TryClaim(out seen));
        }

        // [Constraint] the pair names only the returned line, only for its own sequence, and is cleared as the next
        //   line begins.
        [Fact]
        public void Attributed_NamesOnlyTheReturnedLine_ForItsOwnSequence()
        {
            var custody = new LineCustody();
            var reference = new CommandReference(LineInputs.ExecutionId, "adm-1", 1);
            custody.TryBegin();
            Assert.Null(custody.Attributed(4));
            custody.Returned(reference, 4);

            Assert.Same(reference, custody.Attributed(4));
            Assert.Null(custody.Attributed(5));
            Assert.Null(custody.Attributed(0));
            custody.TryBegin();
            Assert.Null(custody.Attributed(4));
            custody.Returned(null, 4);
            Assert.Null(custody.Attributed(4));
        }
    }
}
