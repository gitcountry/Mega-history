//◆ Scope: Checks a request-observation window's sealed facts, verdict and sealed-window rule with controlled offers.
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class RequestObservationWindowUnitTest
    {
        [Fact]
        public void Window_DecidesOnTheOnlyMatchsStatus_WhenItRespondedBeforeTheClose()
        {
            var window = new RequestObservationWindow();
            window.Open();
            Assert.Equal(0, window.AdmitRequest(false));
            long ticket = window.AdmitRequest(true);
            Assert.NotEqual(0, ticket);
            Assert.True(window.AdmitResponse(ticket, 201));
            Assert.Equal(0, window.AdmitRequest(false));

            RequestObservationFacts facts = window.Seal(true);

            Assert.Equal(1, facts.Matches);
            Assert.True(facts.Responded);
            Assert.Equal(201, facts.Status);
            Assert.True(facts.ReachedClose);
            Assert.Equal(RequestObservationVerdict.Observed, facts.Verdict(201));
            Assert.Equal(RequestObservationVerdict.StatusDiffers, facts.Verdict(200));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the first match answer with the expected status before the second match arrives.
        //◇   Because:    A verdict taken on the first expected response would pass a request it cannot attribute.
        [Fact]
        public void Window_CannotAttributeTwoMatches_EvenWhenTheFirstAnsweredWithTheExpectedStatus()
        {
            var window = new RequestObservationWindow();
            window.Open();
            long first = window.AdmitRequest(true);
            Assert.True(window.AdmitResponse(first, 200));
            Assert.Equal(0, window.AdmitRequest(true));
            Assert.False(window.AdmitResponse(first, 500));

            RequestObservationFacts facts = window.Seal(true);

            Assert.Equal(2, facts.Matches);
            Assert.Equal(200, facts.Status);
            Assert.Equal(RequestObservationVerdict.NotAttributable, facts.Verdict(200));
        }

        [Fact]
        public void Window_ReportsNotObservedWithoutAMatch_AndNoResponseForAnUnansweredMatch()
        {
            var window = new RequestObservationWindow();
            window.Open();
            window.AdmitRequest(false);
            RequestObservationFacts none = window.Seal(true);
            window.Open();
            window.AdmitRequest(true);
            RequestObservationFacts unanswered = window.Seal(true);

            Assert.Equal(0, none.Matches);
            Assert.Equal(RequestObservationVerdict.NotObserved, none.Verdict(200));
            Assert.Equal(1, unanswered.Matches);
            Assert.False(unanswered.Responded);
            Assert.Equal(RequestObservationVerdict.NoResponse, unanswered.Verdict(200));
        }

        [Fact]
        public void Window_IsUnknown_WhenSealedBeforeItsClosePoint_WhateverItHadSeen()
        {
            var window = new RequestObservationWindow();
            window.Open();
            window.AdmitResponse(window.AdmitRequest(true), 200);
            RequestObservationFacts answered = window.Seal(false);
            window.Open();
            RequestObservationFacts empty = window.Seal(false);

            Assert.False(answered.ReachedClose);
            Assert.Equal(RequestObservationVerdict.NotClosed, answered.Verdict(200));
            Assert.Equal(RequestObservationVerdict.NotClosed, empty.Verdict(200));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Offer the earlier window's ticket to a newly opened window.
        //◇   Because:    A late response of the previous row's match must not settle the next row.
        [Fact]
        public void Window_IgnoresOffersOutsideAnOpenWindow_AndAnEarlierWindowsTicket()
        {
            var window = new RequestObservationWindow();
            Assert.Equal(0, window.AdmitRequest(true));
            RequestObservationFacts unopened = window.Seal(true);
            window.Open();
            long earlier = window.AdmitRequest(true);
            window.Seal(true);

            Assert.Equal(0, window.AdmitRequest(true));
            Assert.False(window.AdmitResponse(earlier, 200));
            window.Open();
            Assert.False(window.AdmitResponse(earlier, 200));
            RequestObservationFacts later = window.Seal(true);

            Assert.Equal(0, unopened.Matches);
            Assert.False(unopened.ReachedClose);
            Assert.Equal(0, later.Matches);
            Assert.False(later.Responded);
            Assert.Equal(RequestObservationVerdict.NotObserved, later.Verdict(200));
        }
    }
}
