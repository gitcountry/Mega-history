//◆ Scope: Check pre-binding retirement and a fresh healthy stream’s start and join through the Box.
//◆ Best-known arts: concurrency rendezvous; healthy-successor control.
//◇ Minimal sufficiency: Provider callbacks, admitted frames and post-binding races need separate cases.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    //◆ Scope:
    //◆   Covers:     Before-Bind closure and a fresh empty delivery lifetime.
    //◆   Excludes:   Native browser and visual results. Capture early stop, held reservation/callback/sink, actual
    //◆               cutoff membership and post-Bind pending start remain owed here.
    public sealed class FrameStreamControlBoxTest
    {
        [Fact]
        public void RetireFrames_SupersedesPendingStart_WhenStartPending()
        {
            BeforeBinding("open cut", false, false, FrameControlStatus.Refused, BrowserRefusal.SessionClosed);
            BeforeBinding("elapsed and withdrawn", true, true, FrameControlStatus.Expired, BrowserRefusal.None);
            BeforeBinding("withdrawn open cut", false, true, FrameControlStatus.Cancelled, BrowserRefusal.None);
            PendingFrameStartCase.Run("healthy fresh stream", owned =>
            {
                AssertStarted(owned.Frames.StartFrames(owned.StartRequest, owned.Sink, CancellationToken.None));
                AssertRefused(BrowserRefusal.ActiveSessionExists, owned.Frames.StartFrames(owned.StartRequest, owned.Sink, CancellationToken.None));
                Assert.Throws<ArgumentException>(() => owned.Frames.RetireFrames(owned.ForeignRetirement));
                AssertRefused(BrowserRefusal.ActiveSessionExists, owned.Frames.StartFrames(owned.StartRequest, owned.Sink, CancellationToken.None));
                AssertRetired(owned.RetireToEnd());
                Assert.Equal(0, owned.Frames.ReadAdmitted(owned.Binding));
                owned.RequireNoNeighboursOrImages();
            });
        }

        private static void BeforeBinding(string course, bool lapse, bool withdraw, FrameControlStatus expected, BrowserRefusal refusal)
        {
            PendingFrameStartCase.Run(course, owned =>
            {
                owned.StartHeld();
                AssertRetired(owned.RetireWhileHeld());
                AssertRetired(owned.Frames.RetireFrames(owned.ForeignRetirement));
                owned.RequireHeld();
                if (lapse) owned.Clock.Advance(PendingFrameStartCase.CallBudget);
                if (withdraw) owned.Withdraw();
                Assert.Equal(withdraw, owned.Withdrawn);
                Assert.Equal(owned.StartRequest.Cut.EntryTimestamp + (lapse ? PendingFrameStartCase.CallBudget.Ticks : 0), owned.Clock.Stamp);
                FrameControlAnswer late = owned.ReleaseAndJoinStart();
                Assert.Equal(expected, late.Status);
                Assert.Equal(refusal, late.Refusal);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Probe retirement with a different binding.
                //◇   Because:    A late wrong Bind can also answer Refused if delivery stopped. Only the never-bound
                //◇               path allows a foreign retirement.
                AssertRetired(owned.Frames.RetireFrames(owned.ForeignRetirement));
                Assert.Equal(0, owned.Frames.ReadAdmitted(owned.Binding));
                Assert.Equal(0, owned.Frames.ReadAdmitted(owned.Other));
                if (!lapse)
                    AssertRefused(BrowserRefusal.SessionClosed, owned.Frames.StartFrames(owned.StartRequest, owned.Sink, CancellationToken.None));
                owned.RequireNoNeighboursOrImages();
            });
        }

        private static void AssertStarted(FrameControlAnswer answer)
        {
            Assert.Equal(FrameControlStatus.Started, answer.Status);
            Assert.Equal(BrowserRefusal.None, answer.Refusal);
        }

        private static void AssertRefused(BrowserRefusal refusal, FrameControlAnswer answer)
        {
            Assert.Equal(FrameControlStatus.Refused, answer.Status);
            Assert.Equal(refusal, answer.Refusal);
        }

        private static void AssertRetired(FrameRetireAnswer answer)
        {
            Assert.NotNull(answer);
            Assert.Equal(FrameRetireStatus.Retired, answer.Status);
            Assert.Equal(FrameOwedStage.None, answer.Owed);
            Assert.Equal(0, answer.Delivered);
            Assert.Equal(0, answer.Discarded);
            Assert.False(answer.Losses.IsDefault);
            Assert.Empty(answer.Losses);
        }
    }
}
