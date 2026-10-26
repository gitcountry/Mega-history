// ◆ ProtectedFrameBuffer's admission answers over a scripted store: Refused for input it does not admit, the exact
//   issued handle across two buffers and against a constructed equal value, and Begin's same-scope Existing, each
//   beside its healthy neighbor.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames.FrameFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public sealed class ProtectionAdmissionUnitTest
    {
        private static readonly TimeSpan Span = TimeSpan.FromSeconds(100);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();

        [Fact]
        public void Protect_InputItDoesNotAdmit_IsRefused_WhileAValidRequestOpens_AndCapacityStaysOverBound()
        {
            ProtectedFrameBuffer buffer = Buffer();
            long t0 = _clock.GetTimestamp();
            Assert.Equal(ProtectionStatus.Refused, buffer.Protect(Request(1, t0, Span)).Status);
            Assert.Equal(BufferBeginStatus.Begun, buffer.Begin(Scope(Terms(1000000, 100, 1))).Status);

            ProtectionAnswer foreign = buffer.Protect(new FrameProtectionRequest(Command(1, "exec-other"), Point(t0), Span, EvidenceRequirement.Required));
            ProtectionAnswer noFrom = buffer.Protect(new FrameProtectionRequest(Command(1), null, Span, EvidenceRequirement.Required));
            ProtectionAnswer negative = buffer.Protect(Request(1, t0, TimeSpan.FromSeconds(-1)));
            ProtectionAnswer unsupported = buffer.Protect(Request(1, t0, Span, (EvidenceRequirement)9));

            foreach (ProtectionAnswer refused in new[] { foreign, noFrom, negative, unsupported })
            {
                Assert.Equal(ProtectionStatus.Refused, refused.Status);
                Assert.Null(refused.Protection);
                Assert.Empty(refused.Displaced);
            }
            Assert.Equal(ProtectionStatus.Open, buffer.Protect(Request(1, t0, Span)).Status);
            Assert.Equal(ProtectionStatus.OverBound, buffer.Protect(Request(2, t0, Span)).Status);
        }

        [Fact]
        public void Protect_AfterFinish_IsRefused_NotOverBound()
        {
            ProtectedFrameBuffer buffer = Buffer();
            long t0 = _clock.GetTimestamp();
            Assert.Equal(BufferBeginStatus.Begun, buffer.Begin(Scope()).Status);
            Assert.Equal(BufferFinishStatus.Removed, buffer.Finish(Cut(), CancellationToken.None).Status);

            Assert.Equal(ProtectionStatus.Refused, buffer.Protect(Request(1, t0, Span)).Status);
        }

        // [Constraint] two buffers each issue Identity 1 first: the ordinals collide, the objects do not. Neither
        //   buffer narrows, ends or reads the other's handle, while its own handle and a genuine Protect retry work.
        [Fact]
        public void Handles_FromAnotherBufferWithACollidingIdentity_AreNeverThisBuffersOwn()
        {
            ProtectedFrameBuffer first = Buffer();
            ProtectedFrameBuffer second = Buffer();
            long t0 = _clock.GetTimestamp();
            Assert.Equal(BufferBeginStatus.Begun, first.Begin(Scope()).Status);
            Assert.Equal(BufferBeginStatus.Begun, second.Begin(Scope()).Status);
            FrameProtection mine = first.Protect(Request(1, t0, Span)).Protection;
            FrameProtection theirs = second.Protect(Request(1, t0, Span)).Protection;
            Assert.Equal(mine.Identity, theirs.Identity);

            ProtectionAnswer narrowed = first.NarrowToWindow(theirs, Window("w", t0, t0 + Second), 0);

            Assert.Equal(ProtectionStatus.Refused, narrowed.Status);
            Assert.Null(narrowed.Protection);
            Assert.False(first.End(theirs, ProtectionEnd.Released).Ended);
            Assert.Equal(FramesReadStatus.Unavailable, first.Read(theirs, Cut(), CancellationToken.None).Status);
            Assert.Equal(FramesReadStatus.Unavailable, first.ReadStill(theirs, Point(t0 + Second), 0, Cut(), CancellationToken.None).Status);
            Assert.Equal(1, first.Occupancy().OpenProtections);

            Assert.Same(mine, first.Protect(Request(1, t0, Span)).Protection);
            Assert.Equal(ProtectionStatus.Windowed, first.NarrowToWindow(mine, Window("w", t0, t0 + Second), 0).Status);
            Assert.Equal(ProtectionStatus.Windowed, first.NarrowToWindow(mine, Window("w", t0, t0 + Second), 0).Status);
            Assert.Equal(ProtectionStatus.Windowed, second.NarrowToWindow(theirs, Window("w", t0, t0 + Second), 0).Status);
            Assert.True(first.End(mine, ProtectionEnd.Released).Ended);
            ProtectionAnswer ended = first.NarrowToWindow(mine, Window("w", t0, t0 + Second), 0);
            Assert.Equal(ProtectionStatus.AlreadyEnded, ended.Status);
            Assert.Same(mine, ended.Protection);
        }

        // [Constraint] a value constructed with every field of the issued handle (FrameProtection's public data
        //   constructor) is not the issued protection: it neither narrows, ends nor reads it, and leaves it unchanged
        //   (a Protect retry still answers the same Open handle, unnarrowed and unended), while the issued handle
        //   itself still narrows and ends.
        [Fact]
        public void Handles_ConstructedWithTheIssuedFields_AreNeverTheIssuedProtection_AndLeaveItUnchanged()
        {
            ProtectedFrameBuffer buffer = Buffer();
            long t0 = _clock.GetTimestamp();
            Assert.Equal(BufferBeginStatus.Begun, buffer.Begin(Scope()).Status);
            FrameProtection issued = buffer.Protect(Request(1, t0, Span)).Protection;
            var constructed = new FrameProtection(issued.Identity, issued.Command, issued.From, issued.Cap);
            Assert.NotSame(issued, constructed);

            ProtectionAnswer narrowed = buffer.NarrowToWindow(constructed, Window("w", t0, t0 + Second), 0);

            Assert.Equal(ProtectionStatus.Refused, narrowed.Status);
            Assert.Null(narrowed.Protection);
            Assert.False(buffer.End(constructed, ProtectionEnd.Released).Ended);
            Assert.Equal(FramesReadStatus.Unavailable, buffer.Read(constructed, Cut(), CancellationToken.None).Status);
            Assert.Equal(FramesReadStatus.Unavailable, buffer.ReadStill(constructed, Point(t0 + Second), 0, Cut(), CancellationToken.None).Status);
            Assert.Equal(1, buffer.Occupancy().OpenProtections);
            ProtectionAnswer retried = buffer.Protect(Request(1, t0, Span));
            Assert.Equal(ProtectionStatus.Open, retried.Status);
            Assert.Same(issued, retried.Protection);

            Assert.Equal(ProtectionStatus.Windowed, buffer.NarrowToWindow(issued, Window("w", t0, t0 + Second), 0).Status);
            Assert.True(buffer.End(issued, ProtectionEnd.Released).Ended);
            Assert.False(buffer.End(constructed, ProtectionEnd.Released).Ended);
            Assert.Equal(ProtectionStatus.Refused, buffer.NarrowToWindow(constructed, Window("w", t0, t0 + Second), 0).Status);
            Assert.Equal(ProtectionStatus.AlreadyEnded, buffer.Protect(Request(1, t0, Span)).Status);
        }

        // [Constraint] the changed scopes carry a one-frame pool; after them two frames are still accepted with no
        //   deletion, so none of them changed the fixed scope.
        [Fact]
        public void Begin_RepeatedWithTheSameFixedScope_IsExisting_WhileAChangedScopeIsUnavailable_AndChangesNothing()
        {
            ProtectedFrameBuffer buffer = Buffer();
            long t0 = _clock.GetTimestamp();
            Assert.Equal(BufferBeginStatus.Begun, buffer.Begin(Scope()).Status);

            Assert.Equal(BufferBeginStatus.Existing, buffer.Begin(Scope()).Status);
            Assert.Equal(BufferBeginStatus.Unavailable, buffer.Begin(Scope(Terms(1000000, 1))).Status);
            Assert.Equal(BufferBeginStatus.Unavailable, buffer.Begin(new CaptureScope(Binding(), Terms(), new WriterGrant(Binding(), "holder-1", 3, "fence-2", GrantPurpose.Live))).Status);
            Assert.Equal(BufferBeginStatus.Unavailable, buffer.Begin(new CaptureScope(Binding(), null, Grant())).Status);
            Assert.Equal(BufferBeginStatus.Unavailable, buffer.Begin(new CaptureScope(Binding(), Terms(), null)).Status);
            var otherActivation = new ExecutionBinding(new StorageRoot(StorageIdentity), Execution, "activation-2");
            Assert.Equal(BufferBeginStatus.OtherExecution, buffer.Begin(new CaptureScope(otherActivation, Terms(), new WriterGrant(otherActivation, "holder-1", 3, "fence-1", GrantPurpose.Live))).Status);

            Assert.Equal(SinkAnswer.Accepted, buffer.Offer(Fresh(1, t0 + 1 * Second)));
            Assert.Equal(SinkAnswer.Accepted, buffer.Offer(Fresh(2, t0 + 2 * Second)));
            Assert.Equal(2, buffer.Occupancy().Frames);
        }

        private ProtectedFrameBuffer Buffer()
        {
            return new ProtectedFrameBuffer(new ScriptedTemporaryFrames(), new TemporaryFramePool(), _clock);
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
