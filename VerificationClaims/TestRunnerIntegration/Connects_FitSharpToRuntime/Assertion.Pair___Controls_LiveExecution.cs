//◆ Scope: Checks fixture and lifecycle refusal, predecessor, loss and completion evidence over a real pipe.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public sealed class Controls_LiveExecutionPairTest
    {
        private static readonly TimeSpan Budget = ChannelPairing.Budget;
        private const string Opening = "inv-pair-live-opening";
        private const string Malformed = "inv-pair-live-malformed";
        private const string Blocked = "inv-pair-live-blocked";
        private const string Successor = "inv-pair-live-successor";
        private const string OverFrame = "inv-pair-live-overframe";
        private const string BadVocabulary = "inv-pair-live-authoring";
        private const string Quiet = "inv-pair-live-quiet";
        private const string ClockOutage = "inv-pair-live-clockoutage";
        private const string AfterOutage = "inv-pair-live-afteroutage";
        private const string RowDeadline = "inv-pair-live-rowdeadline";
        private const string AfterDeadline = "inv-pair-live-afterdeadline";
        //◇ CiteReliedOnFact:
        //◇   Source:     ExecutionLifecycle's own accepted override range.
        //◇   Fact:       20 seconds is the shortest execution duration the runtime accepts, so it is the least real
        //◇               elapsed time a case can wait for an actual deadline lapse.
        private const string ShortestDurationOverride = "20";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the authored row and every bounded wait far more budget than that duration.
        //◇   Because:    The row's own exchange must still be waiting when the lapse arrives, and the shared 20s
        //◇               pairing budget could not promise that.
        private static readonly TimeSpan DeadlineAllowance = TimeSpan.FromMinutes(2);

        //◆ Scope:
        //◆   Covers:     A runtime refusal and a client envelope refusal followed by real admission on the same gate.
        //◆   Excludes:   Native host launch and browser work.
        [Fact]
        public void Activate_AdmitsTheNextInvocation_AfterTheRuntimeRefusedAFreshActivation()
        {
            ProveAdmissionAfterFreshDecline(false);
        }

        [Fact]
        public void Activate_AdmitsTheNextInvocation_AfterTheClientRefusedTheWholeActivationFrame()
        {
            ProveAdmissionAfterFreshDecline(true);
        }

        private static void ProveAdmissionAfterFreshDecline(bool overBound)
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                    LivePairHost refused = Host(hosts, "fresh-decline");
                    ChannelPairing first = pairings.Create(runner, refused.Served);
                    Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                    var request = overBound
                        ? new ScriptActivateRequest("near-bound", new ExternalReferences(new string('x', 32715), "t", "a"),
                            null, null, Budget, Budget)
                        : Activation("invalid-duration", "1");
                    ScriptActivateAnswer declined = first.Fixture.Activate(request, CancellationToken.None);
                    if (declined.Status == ScriptActivateStatus.Activated)
                        first.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.Equal(overBound ? ScriptActivateStatus.Failed : ScriptActivateStatus.Refused, declined.Status);
                    Assert.Contains(overBound ? "OverBound" : "Invalid", declined.Message);
                    Assert.Equal(overBound ? 0 : 1, refused.Served.ActivateCalls);
                    Assert.Equal(0, refused.Neighbours.CaptureStarts);

                    LivePairHost healthy = Host(hosts, "after-fresh-decline");
                    ChannelPairing next = pairings.Create(runner, healthy.Served);
                    Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                    AssertTheRuntimeActivated(next.Fixture.Activate(Activation("healthy", null),
                        CancellationToken.None), healthy, "healthy");
                    Assert.Equal(ScriptEndStatus.Released, next.Fixture.EndExecution(
                        new ScriptEndRequest(Budget), CancellationToken.None).Status);
                    Assert.Equal(TerminalOutcome.Succeeded, healthy.ReadCommandFacts("healthy")
                        .First(fact => fact.Terminal != null).Terminal.Outcome);
                });
            }
            catch (Exception error) { primary = error; }
            finally { DisposeHosts(hosts, primary); }
        }

        //◆ Scope:
        //◆   Covers:     Real End while the deadline's own ending pass holds its Record write, then known release.
        //◆   Excludes:   Stock-runner or browser behavior. The shortest real execution deadline costs 20 seconds.
        [Fact]
        public void EndExecution_UsesTheAcceptedReleaseOutcome_WhenTheDeadlinePassHoldsItsRecordWrite()
        {
            using (var entered = new ManualResetEventSlim(false))
            using (var forward = new ManualResetEventSlim(false))
            {
                var hosts = new List<LivePairHost>();
                Exception primary = null;
                try
                {
                    ChannelPairings.With(pairings =>
                    {
                        const string invocation = "release-after-held-deadline";
                        var host = new LivePairHost("release-held-deadline", ChannelPairing.SelfIdentity(),
                            TimeProvider.System, beforeLifecycleWrite: fact =>
                            {
                                if (fact.Kind != LifecycleFactKind.Deadline) return;
                                entered.Set();
                                if (!forward.Wait(DeadlineAllowance))
                                    throw new TimeoutException("the held deadline write was not released");
                            });
                        hosts.Add(host);
                        host.Served.ObserveRelease = true;
                        ChannelPairing pair = pairings.Create(FitSharpToRuntimeBox.CreateRunnerScope(), host.Served);
                        Assert.Equal(StartRuntimeStatus.Started, pair.Start().Status);
                        AssertTheRuntimeActivated(pair.Fixture.Activate(Activation(invocation,
                            ShortestDurationOverride), CancellationToken.None), host, invocation);
                        Task<ScriptEndAnswer> ending = null;
                        Exception observationFailure = null;
                        Exception joinFailure = null;
                        try
                        {
                            Assert.True(entered.Wait(DeadlineAllowance), "the deadline never reached its Record write");
                            ending = Task.Run(() => pair.Fixture.EndExecution(new ScriptEndRequest(Budget),
                                CancellationToken.None));
                            Assert.True(SpinWait.SpinUntil(() => host.Served.ObservedEndAnswer != null
                                && host.Served.ObservedReleaseAnswer != null, Budget),
                                "the fixture never observed the held ending and release answers");
                            Assert.Equal(EndStatus.Owed, host.Served.ObservedEndAnswer.Status);
                            Assert.Null(host.Served.ObservedEndAnswer.Terminal);
                            Assert.Equal(ReleaseStatus.Owed, host.Served.ObservedReleaseAnswer.Status);
                        }
                        catch (Exception error) { observationFailure = error; }
                        finally
                        {
                            forward.Set();
                            if (ending != null)
                                try
                                {
                                    if (!ending.Wait(Budget)) throw new TimeoutException("fixture End did not join");
                                }
                                catch (Exception error) { joinFailure = error; }
                        }
                        if (observationFailure != null && joinFailure != null)
                            throw new AggregateException(observationFailure, joinFailure);
                        if (observationFailure != null) ExceptionDispatchInfo.Capture(observationFailure).Throw();
                        if (joinFailure != null) ExceptionDispatchInfo.Capture(joinFailure).Throw();
                        ScriptEndAnswer ended = ending.GetAwaiter().GetResult();
                        TerminalSnapshot terminal = host.ReadCommandFacts(invocation)
                            .First(fact => fact.Terminal != null).Terminal;
                        Assert.Equal(ScriptEndStatus.Released, ended.Status);
                        Assert.True(ended.OutcomeKnown);
                        Assert.Equal(terminal.Outcome, ended.Outcome);
                        Assert.Equal(ReleaseStatus.Released, host.Served.ObservedReleaseAnswer.Status);
                        Assert.NotNull(host.Served.ObservedReleaseAnswer.Terminal);
                        Assert.Equal(terminal.Identity, host.Served.ObservedReleaseAnswer.Terminal.Identity);
                        Assert.Single(host.Served.Ends);
                        Assert.Single(host.ReadCommandFacts(invocation)
                            .Where(fact => fact.Lifecycle?.Kind == LifecycleFactKind.Deadline));
                    });
                }
                catch (Exception error) { primary = error; }
                finally
                {
                    forward.Set();
                    DisposeHosts(hosts, primary);
                }
            }
        }

        [Fact]
        public void ReadCommandFacts_RefusesAnUnavailableCommandsSource()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                LivePairHost host = Host(hosts, "missing-command-source");
                InvalidDataException failure = Assert.Throws<InvalidDataException>(
                    () => host.ReadCommandFacts("never-activated"));
                Assert.Contains("status=Absent; fault=Missing; commands=False; evidence=False", failure.Message);
                Assert.Contains("root=" + host.Root.Identity, failure.Message);
            }
            catch (Exception error) { primary = error; }
            finally { DisposeHosts(hosts, primary); }
        }

        private static ScriptActivateRequest Activation(string invocation, string durationOverride)
        {
            return new ScriptActivateRequest(invocation,
                new ExternalReferences("run-pair-live", "test-pair-live", "1"), durationOverride, null, Budget, Budget);
        }

        //◆ Scope:
        //◆   Covers:     Authenticated Commands beside a real, reversible Evidence read refusal after release.
        //◆   Excludes:   Attribution of a failure on another host or a readable Evidence claim while held.
        [Fact]
        public void ReadCommandFacts_KeepsUsableCommands_WhenOnlyEvidenceIsLocked_AndBothReadAfterUnlock()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    LivePairHost host = Host(hosts, "locked-evidence-read");
                    ChannelPairing pair = pairings.Create(FitSharpToRuntimeBox.CreateRunnerScope(), host.Served);
                    Assert.Equal(StartRuntimeStatus.Started, pair.Start().Status);
                    AssertTheRuntimeActivated(pair.Fixture.Activate(Activation(Opening, null),
                        CancellationToken.None), host, Opening);
                    ActivationSnapshot activation = host.ReadCommandFacts(Opening)
                        .Single(fact => fact.Kind == CommandFactKind.Activation).Activation;
                    var gap = new GapFact("pair-read-lock", "BrowserFrames", EvidenceSourceKind.BrowserFrames,
                        GapKind.Unknown, "read hold control", null, null, null, null, activation.Activated);
                    string path = host.AppendGapAndFindEvidence(gap, out RecordPrefix prefix);
                    Assert.Equal(ScriptEndStatus.Released,
                        pair.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);

                    using (host.LockEvidencePrefix(path, prefix))
                    {
                        SourceRead sources = host.ReadSources(Opening);
                        Assert.Equal(RecordReadStatus.Unavailable, sources.Status);
                        Assert.Equal(RecordFault.IoFailure, sources.Fault);
                        Assert.NotNull(sources.Commands);
                        Assert.Null(sources.Evidence);
                        var commands = host.ReadCommandFacts(Opening);
                        Assert.Single(commands.Where(fact => fact.Kind == CommandFactKind.Activation));
                        Assert.Equal(TerminalOutcome.Succeeded, commands.First(fact => fact.Terminal != null).Terminal.Outcome);
                        Assert.Throws<InvalidDataException>(() => host.ReadEvidenceFacts(Opening));
                    }
                    Assert.NotEmpty(host.ReadCommandFacts(Opening));
                    Assert.Single(host.ReadEvidenceFacts(Opening).Where(fact => fact.Gap?.Identity == gap.Identity));
                });
            }
            catch (Exception failure) { primary = failure; }
            finally { DisposeHosts(hosts, primary); }
        }

        //◆ Scope:
        //◆   Covers:     One in-process lifecycle and record course per fixture, with predecessor facts read at the
        //◆               predecessor's own root. An optional clock wrapper affects only the host observation.
        //◆   Excludes:   A launched shipping host.
        private static LivePairHost Host(List<LivePairHost> hosts, string name,
            Func<IHostObservation, IHostObservation> arrangeClock = null)
        {
            var host = new LivePairHost(name, ChannelPairing.SelfIdentity(), TimeProvider.System,
                arrangeClock: arrangeClock);
            hosts.Add(host);
            return host;
        }

        private static string Course(LivePairHost host)
        {
            List<RunActivationAnswer> answers = host.Served.ActivationAnswers;
            return "root=" + host.Root.Identity + " dispatches=" + host.Served.ActivateCalls
                + " first=" + (answers.Count == 0 ? "none" : answers[0].Status.ToString())
                + " last=" + (answers.Count == 0 ? "none" : answers[answers.Count - 1].Status.ToString())
                + " opens=" + host.Opens.OpenCalls + " settlementAsks=" + host.Handoff.Asked.Count
                + " captureStarts=" + host.Neighbours.CaptureStarts;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Distinguish dispatch, runtime Activated and fixture Activated in the refusal diagnostic.
        //◇   Because:    A pre-dispatch lapse, a retryable dispatched refusal and an actual activation require
        //◇               different evidence.
        private static void AssertTheRuntimeActivated(ScriptActivateAnswer answer, LivePairHost host, string invocation)
        {
            Assert.True(host.Served.ActivateCalls == 1 && host.Served.ActivationAnswers.Count == 1
                && host.Served.ActivationAnswers[0].Status == RunActivationStatus.Activated
                && answer.Status == ScriptActivateStatus.Activated,
                invocation + " did not activate: fixture=" + answer.Status + " message=" + answer.Message + " "
                    + Course(host));
        }

        [Fact]
        public void EndExecution_ReleasesSuccessorAfterDurableDisclosureOfConflictingCaptureGap()
        {
            ProveCaptureGapDisclosure(false);
        }

        [Fact]
        public void EndExecution_RefusesSuccessorWhileCaptureGapDisclosureRemainsOwed()
        {
            ProveCaptureGapDisclosure(true);
        }

        //◆ Scope:
        //◆   Covers:     An actual Evidence append failure, Commands-only handoff, writer exclusion and next test.
        //◆   Excludes:   Native browser or external host exit. The real owners run together in the paired host.
        [Fact]
        public void EndExecution_ReleasesTheSameRunnerAfterARealEvidenceAppendEndBecomesUnestablished()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                    LivePairHost original = null;
                    FactWriteAnswer failed = null;
                    ReleaseRead whileOpen = null;
                    bool endUnestablished = false;
                    Exception injection = null;
                    original = new LivePairHost("evidence-end-failure", ChannelPairing.SelfIdentity(),
                        TimeProvider.System, new ProviderLossOnRetirement(), beforeLifecycleWrite: fact =>
                        {
                            if (fact.Kind != LifecycleFactKind.NormalEnd || failed != null || injection != null) return;
                            try
                            {
                                var retained = new GapFact("pair-retained-gap", "BrowserFrames",
                                    EvidenceSourceKind.BrowserFrames, GapKind.Unknown, "extent unestablished",
                                    null, null, null, null, fact.Observed);
                                var blocked = new GapFact("pair-blocked-gap", "BrowserFrames",
                                    EvidenceSourceKind.BrowserFrames, GapKind.Unknown, new string('x', 16384),
                                    null, null, null, null, fact.Observed);
                                failed = original.AppendGapWithLockedEvidence(retained, blocked);
                                endUnestablished = original.CaptureFacts.IsEvidenceEndUnestablished();
                                whileOpen = original.ReadReleasedHandoff(Opening);
                            }
                            catch (Exception error) { injection = error; }
                        });
                    hosts.Add(original);
                    ChannelPairing first = pairings.Create(runner, original.Served);
                    Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                    AssertTheRuntimeActivated(first.Fixture.Activate(Activation(Opening, null),
                        CancellationToken.None), original, Opening);

                    ScriptEndAnswer end = first.Fixture.EndExecution(new ScriptEndRequest(TimeSpan.FromSeconds(5)),
                        CancellationToken.None);
                    Assert.Null(injection);
                    Assert.NotNull(failed);
                    Assert.Equal(FactWriteStatus.Uncertain, failed.Status);
                    Assert.Equal(RecordFault.IoFailure, failed.Fault);
                    Assert.True(endUnestablished);
                    Assert.Equal(ReleaseReadStatus.Busy, whileOpen.Status);
                    Assert.True(end.Status == ScriptEndStatus.Released, end.Message);
                    Assert.False(original.CaptureFacts.IsEvidenceEndUnestablished());

                    ReleaseRead released = original.ReadReleasedHandoff(Opening);
                    Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                    Assert.Equal(RecordFault.None, released.Fault);
                    HandoffFact handoff = released.Handoff;
                    Assert.NotNull(handoff);
                    Assert.Null(handoff.Capture);
                    Assert.Null(handoff.Evidence);
                    Assert.Equal(RecordFault.Unestablished, handoff.EvidenceFault);
                    Assert.Equal(ObservedEffect.Observed, handoff.ForegroundCleanup);
                    var commands = original.ReadCommandFacts(Opening);
                    TerminalSnapshot terminal = commands.First(fact => fact.Terminal != null).Terminal;
                    Assert.Equal(TerminalOutcome.Succeeded, terminal.Outcome);
                    Assert.Equal(terminal.Basis.FactId, handoff.Terminal.FactId);
                    var evidence = original.ReadEvidenceFacts(Opening);
                    Assert.Single(evidence.Where(row => row.Gap?.Identity == "pair-retained-gap"));
                    Assert.DoesNotContain(evidence, row => row.Kind == EvidenceFactKind.CaptureClosed
                        || row.Gap?.Identity == "pair-blocked-gap");

                    LivePairHost admitted = Host(hosts, "after-evidence-end-failure");
                    ChannelPairing next = pairings.Create(runner, admitted.Served);
                    Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                    AssertTheRuntimeActivated(next.Fixture.Activate(Activation(Successor, null),
                        CancellationToken.None), admitted, Successor);
                    Assert.Equal(ScriptEndStatus.Released,
                        next.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
                });
            }
            catch (Exception error) { primary = error; }
            DisposeHosts(hosts, primary);
        }

        //◆ Scope:
        //◆   Covers:     Healthy held Evidence and release without a combined history read, with the real Commands
        //◆               writer and named probes, actual Record close and the next test.
        //◆   Excludes:   Native browser or external host exit. The Record unit owns the exact row selection.
        [Fact]
        public void EndExecution_BindsHeldEvidenceAndReleasesTheSameRunner_WithoutReadingCombinedHistory()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                    LivePairHost original = null;
                    ForbidsCombinedHistoryRead history = null;
                    FactWriteAnswer appended = null;
                    Exception injection = null;
                    original = new LivePairHost("without-combined-history", ChannelPairing.SelfIdentity(),
                        TimeProvider.System, beforeLifecycleWrite: fact =>
                        {
                            if (fact.Kind != LifecycleFactKind.NormalEnd || appended != null || injection != null)
                                return;
                            try
                            {
                                appended = original.AppendGap(new GapFact("pair-healthy-gap", "BrowserFrames",
                                    EvidenceSourceKind.BrowserFrames, GapKind.Unknown, "a healthy Evidence row",
                                    null, null, null, null, fact.Observed));
                            }
                            catch (Exception error) { injection = error; }
                        },
                        arrangeRead: read => history = new ForbidsCombinedHistoryRead(read));
                    hosts.Add(original);
                    ChannelPairing first = pairings.Create(runner, original.Served);
                    Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                    AssertTheRuntimeActivated(first.Fixture.Activate(Activation(Opening, null),
                        CancellationToken.None), original, Opening);

                    ScriptEndAnswer end = first.Fixture.EndExecution(new ScriptEndRequest(TimeSpan.FromSeconds(5)),
                        CancellationToken.None);
                    Assert.Null(injection);
                    Assert.NotNull(appended);
                    Assert.Equal(FactWriteStatus.Committed, appended.Status);
                    Assert.True(end.Status == ScriptEndStatus.Released, end.Message);

                    ReleaseRead released = original.ReadReleasedHandoff(Opening);
                    Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                    HandoffFact handoff = released.Handoff;
                    Assert.NotNull(handoff);
                    Assert.Equal(RecordFault.None, handoff.EvidenceFault);
                    Assert.NotNull(handoff.Evidence);
                    RecordPrefix held = original.ReadEvidencePrefix(Opening);
                    Assert.Equal(held.SourceId, handoff.Evidence.SourceId);
                    Assert.Equal(held.End, handoff.Evidence.End);
                    Assert.Equal(held.LastSequence, handoff.Evidence.LastSequence);
                    Assert.Equal(held.ChainDigest, handoff.Evidence.ChainDigest);
                    Assert.True(handoff.Evidence.LastSequence >= appended.Prefix.LastSequence);
                    Assert.Equal(0, history.SourceReads);
                    var evidence = original.ReadEvidenceFacts(Opening);
                    Assert.Single(evidence.Where(row => row.Gap?.Identity == "pair-healthy-gap"));

                    LivePairHost admitted = Host(hosts, "after-without-combined-history");
                    ChannelPairing next = pairings.Create(runner, admitted.Served);
                    Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                    AssertTheRuntimeActivated(next.Fixture.Activate(Activation(Successor, null),
                        CancellationToken.None), admitted, Successor);
                    Assert.Equal(ScriptEndStatus.Released,
                        next.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
                });
            }
            catch (Exception error) { primary = error; }
            DisposeHosts(hosts, primary);
        }

        private static void ProveCaptureGapDisclosure(bool withhold)
        {
            const string gapId = "gap-frames-Provider-Ordinary";
            const string disclosureId = "capture-gap-disclosure:" + gapId;
            WithheldDisclosure disclosure = null;
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                    var opened = new LivePairHost("capture-gap", ChannelPairing.SelfIdentity(), TimeProvider.System,
                        new ProviderLossOnRetirement(),
                        record => disclosure = new WithheldDisclosure(record, disclosureId));
                    hosts.Add(opened);
                    if (!withhold) disclosure.Enable();
                    ChannelPairing first = pairings.Create(runner, opened.Served);
                    Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                    AssertTheRuntimeActivated(first.Fixture.Activate(Activation(Opening, null),
                        CancellationToken.None), opened, Opening);
                    ActivationSnapshot activation = opened.ReadCommandFacts(Opening)
                        .Single(fact => fact.Kind == CommandFactKind.Activation).Activation;
                    var conflicting = new GapFact(gapId, "BrowserFrames", EvidenceSourceKind.BrowserFrames,
                        GapKind.Withdrawn, "different content", null, null, null, null, activation.Activated);
                    FactWriteAnswer seededWrite = null;
                    bool answered = SpinWait.SpinUntil(() =>
                    {
                        seededWrite = opened.CaptureFacts.RecordGap(conflicting, opened.Cut(), CancellationToken.None);
                        return seededWrite.Fault != RecordFault.Busy;
                    }, TimeSpan.FromSeconds(3));
                    Assert.True(answered && seededWrite.Status == FactWriteStatus.Committed,
                        "Could not seed the conflicting gap: " + seededWrite?.Status + "/" + seededWrite?.Fault);

                    ScriptEndAnswer end = first.Fixture.EndExecution(
                        new ScriptEndRequest(withhold ? TimeSpan.FromSeconds(3) : Budget), CancellationToken.None);
                    var commands = opened.ReadCommandFacts(Opening);
                    var evidence = opened.ReadEvidenceFacts(Opening);
                    GapFact seeded = evidence.Single(row => row.Gap?.Identity == gapId).Gap;
                    Assert.Equal(conflicting.Kind, seeded.Kind);
                    Assert.Equal(conflicting.Source, seeded.Source);
                    Assert.Equal(conflicting.Reason, seeded.Reason);
                    TerminalSnapshot terminal = commands.First(fact => fact.Terminal != null).Terminal;
                    Assert.Equal(TerminalOutcome.Succeeded, terminal.Outcome);
                    if (withhold)
                    {
                        Exception primaryAssertion = null;
                        try
                        {
                            Assert.True(disclosure.Withheld.IsSet);
                            Assert.Equal(ScriptEndStatus.Expired, end.Status);
                            Assert.Contains(nameof(ReleaseBlocker.CaptureOwed), end.Message);
                            Assert.DoesNotContain(commands, fact => fact.Kind == CommandFactKind.Handoff);
                            Assert.DoesNotContain(evidence, row => row.Gap?.Identity == disclosureId
                                || row.Kind == EvidenceFactKind.CaptureClosed);
                            LivePairHost held = Host(hosts, "capture-gap-blocked");
                            ChannelPairing blocked = pairings.Create(runner, held.Served);
                            Assert.Equal(StartRuntimeStatus.Started, blocked.Start().Status);
                            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled,
                                blocked.Fixture.Activate(Activation(Blocked, null), CancellationToken.None).Status);
                            Assert.Equal(0, held.Opens.OpenCalls);
                        }
                        catch (Exception failure) { primaryAssertion = failure; }
                        try
                        {
                            disclosure.HoldNextEnabledWrite(Budget);
                            disclosure.Enable();
                            var request = new AwaitReleaseRequest(activation.Binding, terminal.Basis.FactId, opened.Cut());
                            try
                            {
                                Assert.True(SpinWait.SpinUntil(() => disclosure.ForwardingEntered, Budget),
                                    "the enabled real gap write did not reach its hold");
                                ReleaseAnswer firstRelease = opened.Served.AwaitRelease(request, CancellationToken.None);
                                Assert.Equal(ReleaseStatus.Owed, firstRelease.Status);
                                Assert.Empty(firstRelease.Blockers);
                                disclosure.ReleaseForwarding();
                                while (firstRelease.Status == ReleaseStatus.Owed
                                    && !request.Cut.Lapsed(TimeProvider.System.GetElapsedTime(request.Cut.EntryTimestamp)))
                                {
                                    Thread.Yield();
                                    firstRelease = opened.Served.AwaitRelease(request, CancellationToken.None);
                                }
                                Assert.True(firstRelease.Status == ReleaseStatus.Released,
                                    "enabled capture disclosure did not release: " + firstRelease.Status
                                        + " [" + string.Join(",", firstRelease.Blockers) + "]");
                            }
                            finally { disclosure.ReleaseForwarding(); }
                        }
                        catch (Exception cleanup)
                        {
                            if (primaryAssertion != null)
                                throw new AggregateException(primaryAssertion, cleanup);
                            throw;
                        }
                        if (primaryAssertion != null) ExceptionDispatchInfo.Capture(primaryAssertion).Throw();
                    }
                    else
                    {
                        Assert.True(end.Status == ScriptEndStatus.Released, end.Message);
                        Assert.False(disclosure.Withheld.IsSet);
                    }
                    commands = opened.ReadCommandFacts(Opening);
                    evidence = opened.ReadEvidenceFacts(Opening);
                    Assert.Single(evidence.Where(row => row.Gap?.Identity == disclosureId));
                    CaptureClosure closure = evidence.Single(row => row.Kind == EvidenceFactKind.CaptureClosed).CaptureClosed;
                    Assert.DoesNotContain(gapId, closure.GapIds);
                    Assert.Contains(disclosureId, closure.GapIds);
                    HandoffFact handoff = commands.Single(fact => fact.Kind == CommandFactKind.Handoff).Handoff;
                    Assert.Equal(terminal.Basis.FactId, handoff.Terminal.FactId);
                    Assert.Equal(closure.Identity, handoff.Capture.Identity);
                    if (withhold) return;

                    LivePairHost admitted = Host(hosts, "capture-gap-successor");
                    ChannelPairing next = pairings.Create(runner, admitted.Served);
                    Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                    AssertTheRuntimeActivated(next.Fixture.Activate(Activation(Successor, null),
                        CancellationToken.None), admitted, Successor);
                    Assert.Equal(PredecessorStanding.None, admitted.Served.Activations.Single().Predecessor.Standing);
                    Assert.Equal(ScriptEndStatus.Released,
                        next.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None).Status);
                });
            }
            catch (Exception error) { primary = error; }
            try { DisposeHosts(hosts, primary); }
            finally { disclosure?.Dispose(); }
        }

        //◆ Scope:
        //◆   Covers:     A real pipe break while the live lifecycle's ending Record call is held at its port.
        //◆   Excludes:   Native write latency or shipping-process timing. The test owns hold and release.
        [Fact]
        public void EndExecution_KeepsThePredecessorUnreleased_WhenTheChannelBreaksDuringTheEndingRecordCall()
        {
            using (var entered = new ManualResetEventSlim())
            using (var lossObserved = new ManualResetEventSlim())
            using (var forward = new ManualResetEventSlim())
            {
                var hosts = new List<LivePairHost>();
                Exception primary = null;
                try
                {
                    ChannelPairings.With(pairings =>
                    {
                        RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                        BoundaryObservationRequest loss = null;
                        ObservationAnswer observed = default;
                        string endingIdentity = null;
                        var original = new LivePairHost("held-ending", ChannelPairing.SelfIdentity(), TimeProvider.System,
                            beforeLifecycleWrite: fact =>
                            {
                                if (fact.Kind != LifecycleFactKind.NormalEnd) return;
                                endingIdentity = fact.Identity;
                                entered.Set();
                                if (!forward.Wait(Budget)) throw new TimeoutException("Ending Record hold did not release");
                            },
                            observeBoundary: (request, answer) =>
                            {
                                if (request.Boundary != BoundaryKind.Runner || request.Observation != BoundaryObservationKind.Disconnected)
                                    return;
                                loss = request;
                                observed = answer;
                                lossObserved.Set();
                            });
                        hosts.Add(original);

                        ChannelPairing first = pairings.Create(runner, original.Served, original.Clock);
                        Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                        AssertTheRuntimeActivated(first.Fixture.Activate(Activation(Opening, null),
                            CancellationToken.None), original, Opening);
                        ExecutionBinding binding = original.Binding(Opening);
                        Task<ScriptEndAnswer> ending = Task.Run(() => first.Fixture.EndExecution(
                            new ScriptEndRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
                        try
                        {
                            Assert.True(entered.Wait(Budget), "End never reached its Record port");
                            Assert.True(lossObserved.Wait(Budget), "The live server did not observe loss during the hold");
                            Assert.True(ending.Wait(Budget), "The fixture End did not return");
                            Assert.Equal(ScriptEndStatus.Expired, ending.Result.Status);
                            Assert.Contains(ending.Result.Message, new[]
                            {
                                "the channel exchange expired; the outcome is unknown",
                                "the release budget ended before AwaitRelease",
                            });
                            Assert.False(ending.Result.OutcomeKnown);
                            Assert.Equal(ObservationAnswer.Owed, observed);
                            Assert.Equal(Opening, loss.InvocationId);
                            Assert.Equal(binding.ExecutionId, loss.Binding.ExecutionId);
                            Assert.Equal(binding.ActivationId, loss.Binding.ActivationId);
                            Assert.False(loss.RunnerExitObserved);
                            ReleaseAnswer heldRelease = original.Served.AwaitRelease(
                                new AwaitReleaseRequest(binding, null, original.Cut()), CancellationToken.None);
                            Assert.Equal(ReleaseStatus.Owed, heldRelease.Status);
                            Assert.Empty(heldRelease.Blockers);

                            LivePairHost blocked = Host(hosts, "held-ending-successor");
                            ChannelPairing next = pairings.Create(runner, blocked.Served);
                            Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled,
                                next.Fixture.Activate(Activation(Blocked, null), CancellationToken.None).Status);
                            Assert.Equal(0, blocked.Opens.OpenCalls);
                        }
                        finally
                        {
                            forward.Set();
                            if (!ending.Wait(Budget)) throw new TimeoutException("The fixture End activity did not join");
                        }

                        ReleaseAnswer release = null;
                        Assert.True(SpinWait.SpinUntil(() =>
                        {
                            release = original.Served.AwaitRelease(new AwaitReleaseRequest(binding, null, original.Cut()),
                                CancellationToken.None);
                            return release.Status == ReleaseStatus.Released;
                        }, Budget), "The original lifecycle did not release after the held Record call returned");
                        var facts = original.ReadCommandFacts(Opening);
                        LifecycleFact ended = facts.Single(fact => fact.Lifecycle?.Identity == endingIdentity).Lifecycle;
                        LifecycleFact disconnected = facts.Single(fact => fact.Lifecycle?.Observation
                            == BoundaryObservationKind.Disconnected).Lifecycle;
                        Assert.Equal(loss.Participant.Pid, disconnected.Participant.Pid);
                        Assert.Equal(loss.Participant.StartTime, disconnected.Participant.StartTime);
                        Assert.Equal(loss.Observed.ReceiptTick, disconnected.Observed.ReceiptTick);
                        Assert.True(facts.IndexOf(facts.Single(fact => fact.Lifecycle == ended))
                            < facts.IndexOf(facts.Single(fact => fact.Lifecycle == disconnected)));
                    });
                }
                catch (Exception error) { primary = error; }
                DisposeHosts(hosts, primary);
            }
        }


        //◆ Scope:
        //◆   Covers:     A real pipe break while the lifecycle has yet to receive an already committed ending write.
        //◆   Excludes:   A pending native file write and shipping-process timing.
        [Fact]
        public void EndExecution_KeepsThePredecessorUnreleased_WhenTheChannelBreaksAfterACommittedEndingWrite()
        {
            using (var committed = new ManualResetEventSlim())
            using (var lossObserved = new ManualResetEventSlim())
            using (var deliver = new ManualResetEventSlim())
            {
                var hosts = new List<LivePairHost>();
                Exception primary = null;
                try
                {
                    ChannelPairings.With(pairings =>
                    {
                        RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                        FactWriteAnswer written = null;
                        LifecycleFact normalEnd = null;
                        ObservationAnswer lossAnswer = default;
                        var original = new LivePairHost("held-committed-ending", ChannelPairing.SelfIdentity(),
                            TimeProvider.System, observeBoundary: (request, answer) =>
                            {
                                if (request.Boundary != BoundaryKind.Runner
                                    || request.Observation != BoundaryObservationKind.Disconnected) return;
                                lossAnswer = answer;
                                lossObserved.Set();
                            },
                            afterLifecycleWrite: (fact, answer) =>
                            {
                                if (fact.Kind != LifecycleFactKind.NormalEnd) return;
                                normalEnd = fact;
                                written = answer;
                                committed.Set();
                                if (!deliver.Wait(Budget)) throw new TimeoutException("The ending acknowledgement did not release");
                            });
                        hosts.Add(original);
                        ChannelPairing first = pairings.Create(runner, original.Served, original.Clock);
                        Assert.Equal(StartRuntimeStatus.Started, first.Start().Status);
                        AssertTheRuntimeActivated(first.Fixture.Activate(Activation(Opening, null),
                            CancellationToken.None), original, Opening);
                        ExecutionBinding binding = original.Binding(Opening);
                        Task<ScriptEndAnswer> ending = Task.Run(() => first.Fixture.EndExecution(
                            new ScriptEndRequest(TimeSpan.FromSeconds(3)), CancellationToken.None));
                        try
                        {
                            Assert.True(committed.Wait(Budget), "The real Record did not return an ending write");
                            Assert.Equal(FactWriteStatus.Committed, written.Status);
                            var durable = original.ReadCommandFacts(Opening);
                            Assert.Single(durable, fact => fact.Lifecycle?.Identity == normalEnd.Identity);
                            Assert.DoesNotContain(durable, fact => fact.Kind == CommandFactKind.Handoff);

                            Assert.True(lossObserved.Wait(Budget), "The live server did not observe the pipe break");
                            Assert.True(ending.Wait(Budget), "The fixture End did not return");
                            Assert.Equal(ScriptEndStatus.Expired, ending.Result.Status);
                            Assert.False(ending.Result.OutcomeKnown);
                            Assert.Equal(ObservationAnswer.Owed, lossAnswer);
                            ReleaseAnswer before = original.Served.AwaitRelease(
                                new AwaitReleaseRequest(binding, null, original.Cut()), CancellationToken.None);
                            Assert.Equal(ReleaseStatus.Owed, before.Status);

                            LivePairHost blocked = Host(hosts, "held-committed-successor");
                            ChannelPairing next = pairings.Create(runner, blocked.Served);
                            Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                            Assert.Equal(ScriptActivateStatus.PredecessorUnsettled,
                                next.Fixture.Activate(Activation(Blocked, null), CancellationToken.None).Status);
                            Assert.Equal(0, blocked.Opens.OpenCalls);
                        }
                        finally
                        {
                            deliver.Set();
                            if (!ending.Wait(Budget)) throw new TimeoutException("The fixture End activity did not join");
                        }

                        Assert.True(SpinWait.SpinUntil(() => original.Served.AwaitRelease(
                            new AwaitReleaseRequest(binding, null, original.Cut()), CancellationToken.None).Status
                            == ReleaseStatus.Released, Budget), "The original lifecycle did not release after acknowledgement");
                        Assert.Single(original.ReadCommandFacts(Opening),
                            fact => fact.Lifecycle?.Identity == normalEnd.Identity);

                        ReleaseRead released = original.ReadReleasedHandoff(Opening);
                        Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                        Assert.NotNull(released.Handoff);
                        Assert.Equal(normalEnd.Identity, released.Handoff.Terminal.FactId);
                        Assert.Equal(ObservedEffect.Observed, released.Handoff.ForegroundCleanup);
                    });
                }
                catch (Exception error) { primary = error; }
                DisposeHosts(hosts, primary);
            }
        }

        //◆ Scope:
        //◆   Covers:     The fixture, codec, gate, authenticated pipe and lifecycle. A valid numeric twin opens Record,
        //◆               while malformed duration dispatches nothing and cannot disturb the acknowledged predecessor. A
        //◆               healthy successor follows the predecessor's release.
        //◆   Excludes:   Stock-runner execution, durable-storage proof or native host death in this case.
        [Fact]
        public void Activate_RefusesInvalidDurationBeforeRecordOpenAndKeepsPredecessorUntilHealthyRelease()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();

                    LivePairHost opened = Host(hosts, "opening");
                    ChannelPairing openingPairing = pairings.Create(runner, opened.Served);
                    Assert.Equal(StartRuntimeStatus.Started, openingPairing.Start().Status);
                    ExecutionBinding openingBinding = opened.Binding(Opening);
                    ScriptActivateAnswer activated =
                        openingPairing.Fixture.Activate(Activation(Opening, null), CancellationToken.None);
                    AssertTheRuntimeActivated(activated, opened, Opening);
                    Assert.Equal(openingBinding.ExecutionId, activated.ExecutionId);
                    Assert.Equal(openingBinding.ExecutionId, opened.Opens.Opened.Single().ExecutionId);
                    Assert.Equal(openingBinding.ActivationId, opened.Opens.Opened.Single().ActivationId);
                    RunActivationRequest openingRequest = opened.Served.Activations.Single();
                    Assert.Equal(Opening, openingRequest.InvocationId);
                    Assert.Equal(PredecessorStanding.None, openingRequest.Predecessor.Standing);
                    Assert.Empty(opened.Handoff.Asked);

                    LivePairHost unreached = Host(hosts, "malformed");
                    ChannelPairing malformedPairing = pairings.Create(runner, unreached.Served);
                    Assert.Equal(StartRuntimeStatus.Started, malformedPairing.Start().Status);
                    ScriptActivateAnswer refused =
                        malformedPairing.Fixture.Activate(Activation(Malformed, "7.5"), CancellationToken.None);
                    Assert.Equal(ScriptActivateStatus.Failed, refused.Status);
                    Assert.Equal("malformed DurationOverride", refused.Message);
                    Assert.Null(refused.ExecutionId);
                    Assert.True(unreached.Served.ActivateCalls == 0 && unreached.Opens.OpenCalls == 0
                        && unreached.Neighbours.CaptureStarts == 0 && unreached.Handoff.Asked.Count == 0,
                        Malformed + " reached its runtime: " + Course(unreached));

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Ask a valid successor before the predecessor releases.
                    //◇   Because:    The predecessor gate must run before any Record acquisition for the successor.
                    LivePairHost held = Host(hosts, "blocked");
                    ChannelPairing blockedPairing = pairings.Create(runner, held.Served);
                    Assert.Equal(StartRuntimeStatus.Started, blockedPairing.Start().Status);
                    ScriptActivateAnswer unsettled =
                        blockedPairing.Fixture.Activate(Activation(Blocked, null), CancellationToken.None);
                    Assert.True(held.Served.ActivateCalls == 1 && held.Served.ActivationAnswers.Count == 1
                        && held.Served.ActivationAnswers[0].Status == RunActivationStatus.PredecessorUnsettled
                        && unsettled.Status == ScriptActivateStatus.PredecessorUnsettled,
                        Blocked + " was not refused for its predecessor: fixture=" + unsettled.Status
                            + " message=" + unsettled.Message + " " + Course(held));
                    Assert.Equal("the runner's earlier execution is not settled", unsettled.Message);
                    Assert.Null(unsettled.ExecutionId);
                    RunnerPredecessor named = held.Served.Activations.Single().Predecessor;
                    Assert.Equal(PredecessorStanding.Unreleased, named.Standing);
                    Assert.Equal(Opening, named.InvocationId);
                    Assert.Equal(openingBinding.ExecutionId, named.Execution.ExecutionId);
                    Assert.Equal(openingBinding.ActivationId, named.Execution.ActivationId);
                    Assert.True(named.ActivationAcknowledged);
                    Assert.Equal(0, held.Opens.OpenCalls);
                    Assert.Equal(0, held.Neighbours.CaptureStarts);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Check settlement against the predecessor's own execution.
                    //◇   Because:    This in-process origin stays alive and reports Owed. The arrangement cannot claim
                    //◇               discharge.
                    SettlementRequest asked = held.Handoff.Asked.Single();
                    Assert.Equal(openingBinding.ExecutionId, asked.Execution.ExecutionId);
                    Assert.Equal(opened.Root.Identity, asked.Execution.Root.Identity);
                    Assert.True(asked.ActivationAcknowledged);

                    ScriptEndAnswer released =
                        openingPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(released.Status == ScriptEndStatus.Released, Opening + " was not released: end="
                        + released.Status + " message=" + released.Message + " " + Course(opened));
                    Assert.Single(opened.Served.Ends);
                    Assert.NotEmpty(opened.Served.Releases);
                    ImmutableArray<RecordedCommand> accepted = opened.ReadCommandFacts(Opening);
                    Assert.True(accepted.Any(fact => fact.Kind == CommandFactKind.Handoff),
                        Opening + " has no durable released handoff among " + accepted.Length
                            + " accepted facts at root=" + opened.Root.Identity);

                    LivePairHost admitted = Host(hosts, "successor");
                    ChannelPairing successorPairing = pairings.Create(runner, admitted.Served);
                    Assert.Equal(StartRuntimeStatus.Started, successorPairing.Start().Status);
                    ExecutionBinding successorBinding = admitted.Binding(Successor);
                    ScriptActivateAnswer proceeded =
                        successorPairing.Fixture.Activate(Activation(Successor, null), CancellationToken.None);
                    AssertTheRuntimeActivated(proceeded, admitted, Successor);
                    Assert.Equal(successorBinding.ExecutionId, proceeded.ExecutionId);
                    RunnerPredecessor cleared = admitted.Served.Activations.Single().Predecessor;
                    Assert.Equal(PredecessorStanding.None, cleared.Standing);
                    Assert.Null(cleared.InvocationId);
                    Assert.Empty(admitted.Handoff.Asked);
                    Assert.Equal(successorBinding.ExecutionId, admitted.Opens.Opened.Single().ExecutionId);

                    ScriptEndAnswer successorEnd =
                        successorPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(successorEnd.Status == ScriptEndStatus.Released, Successor + " was not released: end="
                        + successorEnd.Status + " message=" + successorEnd.Message + " " + Course(admitted));

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Count the Record courses for all four fixtures.
                    //◇   Because:    Exactly two openings detect a delayed frame opening one after an expected refusal.
                    Assert.Equal(1, opened.Opens.OpenCalls);
                    Assert.Equal(0, unreached.Opens.OpenCalls);
                    Assert.Equal(0, held.Opens.OpenCalls);
                    Assert.Equal(1, admitted.Opens.OpenCalls);
                    Assert.Equal(0, unreached.Served.ActivateCalls);
                });
            }
            catch (Exception error) { primary = error; }
            DisposeHosts(hosts, primary);
        }

        //◆ Scope:
        //◆   Covers:     An accepted-vocabulary over-bound row, a malformed authoring twin and a no-row twin over the
        //◆               real fixture, codec, authenticated pipe and lifecycle of one runner.
        //◆   Excludes:   An independently observed browser effect outside the recorded course.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read SupportedCompletionFailed on the exact decoded End and assert its terminal.
        //◇   Because:    The unsent supported operation must elect Failed. The malformed and no-row twins end
        //◇               Succeeded, separating an unsupported completion from mere authoring refusal or stopping.
        [Fact]
        public void EndExecution_ElectsFailed_WhenASupportedRowsCompletionWasNeverEstablished()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Make the EnterText value exceed the frame bound.
                    //◇   Because:    The encoded value appears in both the protected and original fields.
                    var authored = new string('x', ChannelPairing.MaxFrameBytes);
                    LivePairHost unsent = Host(hosts, "overframe");
                    ChannelPairing overFramePairing = pairings.Create(runner, unsent.Served);
                    Assert.Equal(StartRuntimeStatus.Started, overFramePairing.Start().Status);
                    ScriptActivateAnswer running =
                        overFramePairing.Fixture.Activate(Activation(OverFrame, null), CancellationToken.None);
                    AssertTheRuntimeActivated(running, unsent, OverFrame);

                    ScriptRowAnswer refusedRow = overFramePairing.Fixture.Execute(
                        Row(ImmutableArray.Create("EnterText", "#name", authored)), CancellationToken.None);
                    Assert.True(refusedRow.Status == ScriptRowStatus.Refused && !refusedRow.ContinueScript,
                        OverFrame + " was not refused before dispatch: " + refusedRow.Status + " "
                            + refusedRow.Message);
                    Assert.Equal("Refused: the line cannot be encoded within the frame bound; call #1; source row 4", refusedRow.Message);

                    ScriptEndAnswer failed =
                        overFramePairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(failed.Status == ScriptEndStatus.Released, OverFrame + " was not released: end="
                        + failed.Status + " message=" + failed.Message + " " + Course(unsent));
                    Assert.True(unsent.Served.Ends.Single().SupportedCompletionFailed,
                        OverFrame + " ended without reporting its unestablished supported completion: "
                            + Course(unsent));
                    Assert.True(failed.OutcomeKnown && failed.Outcome == TerminalOutcome.Failed,
                        OverFrame + " did not end Failed: known=" + failed.OutcomeKnown + " outcome="
                            + failed.Outcome + " " + Course(unsent));
                    AssertNoOperationWasRecorded(unsent, OverFrame);

                    LivePairHost authoring = Host(hosts, "authoring");
                    ChannelPairing authoringPairing = pairings.Create(runner, authoring.Served);
                    Assert.Equal(StartRuntimeStatus.Started, authoringPairing.Start().Status);
                    AssertTheRuntimeActivated(
                        authoringPairing.Fixture.Activate(Activation(BadVocabulary, null), CancellationToken.None),
                        authoring, BadVocabulary);
                    ScriptRowAnswer malformedRow = authoringPairing.Fixture.Execute(
                        Row(ImmutableArray.Create("NotACommand", "#name")), CancellationToken.None);
                    Assert.Equal(ScriptRowStatus.Refused, malformedRow.Status);
                    Assert.Equal("Refused: unsupported command NotACommand; call #1; source row 4", malformedRow.Message);
                    ScriptEndAnswer authoringEnd =
                        authoringPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(authoringEnd.Status == ScriptEndStatus.Released, BadVocabulary
                        + " was not released: end=" + authoringEnd.Status + " " + Course(authoring));
                    Assert.False(authoring.Served.Ends.Single().SupportedCompletionFailed,
                        BadVocabulary + " reported a runtime completion failure for an authoring fault");
                    Assert.True(authoringEnd.OutcomeKnown && authoringEnd.Outcome == TerminalOutcome.Succeeded,
                        BadVocabulary + " invented a runtime failure: outcome=" + authoringEnd.Outcome + " "
                            + Course(authoring));
                    AssertNoOperationWasRecorded(authoring, BadVocabulary);

                    LivePairHost quiet = Host(hosts, "quiet");
                    ChannelPairing quietPairing = pairings.Create(runner, quiet.Served);
                    Assert.Equal(StartRuntimeStatus.Started, quietPairing.Start().Status);
                    AssertTheRuntimeActivated(
                        quietPairing.Fixture.Activate(Activation(Quiet, null), CancellationToken.None), quiet, Quiet);
                    ScriptEndAnswer quietEnd =
                        quietPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(quietEnd.Status == ScriptEndStatus.Released, Quiet + " was not released: end="
                        + quietEnd.Status + " " + Course(quiet));
                    Assert.False(quiet.Served.Ends.Single().SupportedCompletionFailed,
                        Quiet + " reported a completion failure with no authored row at all");
                    Assert.True(quietEnd.OutcomeKnown && quietEnd.Outcome == TerminalOutcome.Succeeded,
                        Quiet + " did not end Succeeded: outcome=" + quietEnd.Outcome + " " + Course(quiet));
                });
            }
            catch (Exception error) { primary = error; }
            DisposeHosts(hosts, primary);
        }

        //◆ Scope:
        //◆   Covers:     One pre-admission Unestablished reply over the real pipe. The runtime sees one Execute, End
        //◆               reports failed completion, and a later End keeps the Failed terminal.
        //◆   Excludes:   An independently observed browser effect outside the recorded course.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Withhold the real clock during the single Execute and require WithheldReads.
        //◇   Because:    The activation, cut and acknowledgement already exist, with no pending work. The observed
        //◇               outage reaches the pre-line read without depending on call count, sleep or a scripted runtime
        //◇               answer.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Finish a healthy successor on the same runner.
        //◇   Because:    Its Succeeded result and fresh activation show the gate and completion witness do not carry
        //◇               the outage forward.
        [Fact]
        public void EndExecution_ElectsFailedImmutably_WhenTheRuntimeCouldNotEstablishASupportedRowsCompletion()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            try
            {
                ChannelPairings.With(pairings =>
                {
                    RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();

                    HeldClockHost held = null;
                    LivePairHost outage = Host(hosts, "clockoutage", real => held = new HeldClockHost(real));
                    outage.Served.ObserveRelease = true;
                    ChannelPairing outagePairing = pairings.Create(runner, outage.Served);
                    Assert.Equal(StartRuntimeStatus.Started, outagePairing.Start().Status);
                    AssertTheRuntimeActivated(
                        outagePairing.Fixture.Activate(Activation(ClockOutage, null), CancellationToken.None),
                        outage, ClockOutage);
                    Assert.NotNull(held);

                    held.Withholding = true;
                    ScriptRowAnswer unestablished;
                    try
                    {
                        unestablished = outagePairing.Fixture.Execute(
                            Row(ImmutableArray.Create("EnterText", "#name", "Ada")), CancellationToken.None);
                    }
                    finally { held.Withholding = false; }
                    Assert.True(held.WithheldReads > 0,
                        ClockOutage + " never reached a withheld reading, so its answer proves nothing");
                    Assert.True(unestablished.Status == ScriptRowStatus.Unestablished
                        && !unestablished.ContinueScript, ClockOutage
                        + " did not answer an unestablished completion: " + unestablished.Status + " "
                        + unestablished.Message);
                    Assert.Equal(1, outage.Served.Executes.Count);

                    long endStarted = TimeProvider.System.GetTimestamp();
                    ScriptEndAnswer failed =
                        outagePairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(failed.Status == ScriptEndStatus.Released, ClockOutage + " was not released: end="
                        + failed.Status + " message=" + failed.Message + " " + Course(outage)
                        + (failed.Status == ScriptEndStatus.Released ? "" : " elapsedMs="
                            + (long)TimeProvider.System.GetElapsedTime(endStarted).TotalMilliseconds
                            + " " + outage.Served.ReleaseObservations()));
                    Assert.True(outage.Served.Ends.Single().SupportedCompletionFailed,
                        ClockOutage + " ended without reporting the completion the runtime could not establish: "
                            + Course(outage));
                    Assert.True(failed.OutcomeKnown && failed.Outcome == TerminalOutcome.Failed,
                        ClockOutage + " did not end Failed: known=" + failed.OutcomeKnown + " outcome="
                            + failed.Outcome + " " + Course(outage));
                    AssertNoOperationWasRecorded(outage, ClockOutage);

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Ask real run control to End again with a false witness.
                    //◇   Because:    The first Failed terminal must remain immutable even when the later caller reports
                    //◇               no failure.
                    EndAnswer reasked = outage.Served.End(new EndRequest(outage.Binding(ClockOutage),
                        "pair-reask-" + ClockOutage, outage.Cut(), false), CancellationToken.None);
                    Assert.True(reasked.Terminal != null && reasked.Terminal.Outcome == TerminalOutcome.Failed,
                        ClockOutage + " did not keep its Failed terminal on a later end reporting no failure: "
                            + reasked.Status + "/" + (reasked.Terminal == null
                                ? "no terminal" : reasked.Terminal.Outcome.ToString()));
                    Assert.Equal(1, outage.Served.Executes.Count);
                    AssertNoOperationWasRecorded(outage, ClockOutage);

                    LivePairHost healthy = Host(hosts, "afteroutage");
                    ChannelPairing healthyPairing = pairings.Create(runner, healthy.Served);
                    Assert.Equal(StartRuntimeStatus.Started, healthyPairing.Start().Status);
                    AssertTheRuntimeActivated(
                        healthyPairing.Fixture.Activate(Activation(AfterOutage, null), CancellationToken.None),
                        healthy, AfterOutage);
                    ScriptEndAnswer next =
                        healthyPairing.Fixture.EndExecution(new ScriptEndRequest(Budget), CancellationToken.None);
                    Assert.True(next.Status == ScriptEndStatus.Released, AfterOutage + " was not released: end="
                        + next.Status + " " + Course(healthy));
                    Assert.False(healthy.Served.Ends.Single().SupportedCompletionFailed,
                        AfterOutage + " inherited a completion failure from the previous execution");
                    Assert.True(next.OutcomeKnown && next.Outcome == TerminalOutcome.Succeeded,
                        AfterOutage + " did not end Succeeded: outcome=" + next.Outcome + " " + Course(healthy));
                });
            }
            catch (Exception error) { primary = error; }
            DisposeHosts(hosts, primary);
        }

        //◆ Scope:
        //◆   Covers:     One real authenticated pipe, fixture, lifecycle and Record course where the runtime's own
        //◆               execution deadline answers the exact authored row frame still waiting on it, while that
        //◆               row's record command admission is held inside the live lifecycle. The released ordinary
        //◆               answer loses without replay and the durable handoff establishes no delivery. The same
        //◆               fixture's own End and release frames then reach a real release path on that same lapsed
        //◆               execution's channel and open the next-test gate, and the next execution runs healthily on
        //◆               that same runner scope over its own host and pipe.
        //◆   Excludes:   A launched shipping host or any Product claim, a browser effect, and the typed valid or
        //◆               malformed timeout decode, which the fixture's own Unit owns.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     One real clock, TimeProvider.System, in every participant.
        //◇   Because:    The stimulus is the lifecycle's own elapsed-first lapse against the cut it retained, so no
        //◇               participant may answer from a second time domain.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the row at its record command admission rather than at the ending lifecycle write.
        //◇   Because:    The existing ending hold starts the ending first and asks the deadline to stop, so it could
        //◇               never present a waiting authored frame for a lapse to answer.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Author a timeout-reset row.
        //◇   Because:    This arrangement establishes no browser session and refuses any line effect, so only a
        //◇               runtime-local setting row reaches its record admission at all.
        [Fact]
        public void Execute_WhoseWaitingFrameTheRealDeadlineAnswers_IsTypedExpired_ThenItsOwnCleanupFramesReleaseAndOpenTheNextTest()
        {
            var hosts = new List<LivePairHost>();
            Exception primary = null;
            int held = 0;
            using (var entered = new ManualResetEventSlim())
            using (var forward = new ManualResetEventSlim())
            {
                try
                {
                    ChannelPairings.With(pairings =>
                    {
                        RunnerScope runner = FitSharpToRuntimeBox.CreateRunnerScope();
                        var deadlineHost = new LivePairHost("rowdeadline", ChannelPairing.SelfIdentity(),
                            TimeProvider.System,
                            beforeCommandAdmission: admission =>
                            {
                                if (Interlocked.Exchange(ref held, 1) != 0) return;
                                entered.Set();
                                if (!forward.Wait(DeadlineAllowance))
                                    throw new TimeoutException("the held row admission was never released");
                            });
                        hosts.Add(deadlineHost);
                        ChannelPairing pairing = pairings.Create(runner, deadlineHost.Served);
                        Assert.Equal(StartRuntimeStatus.Started, pairing.Start().Status);
                        AssertTheRuntimeActivated(pairing.Fixture.Activate(
                            Activation(RowDeadline, ShortestDurationOverride), CancellationToken.None),
                            deadlineHost, RowDeadline);

                        Task<ScriptRowAnswer> row = Task.Run(() => pairing.Fixture.Execute(
                            Row(ImmutableArray.Create("ResetOperationTimeout", ""), DeadlineAllowance),
                            CancellationToken.None));
                        try
                        {
                            Assert.True(entered.Wait(DeadlineAllowance), RowDeadline
                                + " never reached its record command admission: " + Course(deadlineHost));
                            Assert.True(row.Wait(DeadlineAllowance), RowDeadline
                                + " was never answered while its own admission stayed held");
                        }
                        finally
                        {
                            forward.Set();
                            if (!row.Wait(DeadlineAllowance))
                                throw new TimeoutException("the authored row activity did not join");
                        }

                        //◆ BoundInference:
                        //◆   From:       The fixture’s own answer to the frame it was still waiting on.
                        //◆   Warrants:   The deadline won that exact dispatch’s first answer, in its own words, and
                        //◆               stopped the script without a second failure.
                        //◆   LeavesOpen: Receipt by the stock runner process.
                        Assert.Equal(ScriptRowStatus.Expired, row.Result.Status);
                        Assert.False(row.Result.ContinueScript);
                        Assert.Equal("Expired: the execution deadline answered this line; call #1; source row 4", row.Result.Message);

                        //◆ BoundInference:
                        //◆   From:       The one authored line that reached run control.
                        //◆   Warrants:   The answered frame belonged to this invocation, whose identity is not the
                        //◆               frame ID the fixture generated, and no row was sent again.
                        ExecuteRequest dispatched = Assert.Single(deadlineHost.Served.Executes);
                        Assert.Equal(RowDeadline, Assert.Single(deadlineHost.Served.Activations).InvocationId);
                        Assert.NotEqual(RowDeadline, dispatched.RequestId);

                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     Use a direct run-control AwaitRelease, retried while it answers Owed, only
                        //◇               as the drain rendezvous for the answered row.
                        //◇   Because:    That row still holds this execution's one attempt slot and the channel's
                        //◇               one request slot until its dispatch returns, and run control answers Owed
                        //◇               without effect until then. Taking the attempt and driving a whole real
                        //◇               ending pass is the existing observable join that the dispatch drained; the
                        //◇               fixture's own cleanup frames below then run against a settled execution.
                        //◇               No sleep and no second clock is involved.
                        ExecutionBinding binding = deadlineHost.Binding(RowDeadline);
                        ReleaseAnswer released = null;
                        Assert.True(SpinWait.SpinUntil(() =>
                        {
                            released = deadlineHost.Served.AwaitRelease(new AwaitReleaseRequest(binding, null,
                                deadlineHost.Cut()), CancellationToken.None);
                            return released.Status == ReleaseStatus.Released;
                        }, DeadlineAllowance), RowDeadline + " did not release after its deadline: last="
                            + released?.Status + " blockers=" + (released == null ? "none"
                                : string.Join(",", released.Blockers)) + " " + Course(deadlineHost));

                        //◆ BoundInference:
                        //◆   From:       One recorded deadline cause and one handoff for this execution.
                        //◆   Warrants:   The lapse was answered and recorded once. No second ending pass asked the
                        //◆               stop port again or bound a second handoff.
                        ImmutableArray<RecordedCommand> commands =
                            deadlineHost.ReadCommandFacts(RowDeadline);
                        Assert.Single(commands.Where(fact => fact.Lifecycle != null
                            && fact.Lifecycle.Kind == LifecycleFactKind.Deadline));
                        Assert.Single(deadlineHost.Served.Executes);

                        //◆ BoundInference:
                        //◆   From:       The durable handoff of an execution whose live channel admitted the notice.
                        //◆   Warrants:   That admission left the recorded delivery standing None.
                        //◆   LeavesOpen: Whether the runner received the notice.
                        HandoffFact handoff =
                            Assert.Single(commands.Where(fact => fact.Kind == CommandFactKind.Handoff)).Handoff;
                        Assert.Equal(TerminalDeliveryStanding.None, handoff.Delivery);

                        //◆ BoundInference:
                        //◆   From:       The same fixture’s End and AwaitRelease frames after the authenticated
                        //◆               execution’s drain rendezvous settled it.
                        //◆   Warrants:   Cleanup returned the elected terminal and a confirmed release, and opened the
                        //◆               next-test gate. These frames received cleanup answers.
                        ScriptEndAnswer cleanup = pairing.Fixture.EndExecution(new ScriptEndRequest(Budget),
                            CancellationToken.None);
                        Assert.True(cleanup.Status == ScriptEndStatus.Released, RowDeadline
                            + " cleanup reached no real release path: end=" + cleanup.Status + " message="
                            + cleanup.Message + " " + Course(deadlineHost));
                        Assert.DoesNotContain("the execution deadline answered", cleanup.Message ?? "");
                        Assert.True(cleanup.OutcomeKnown, RowDeadline
                            + " cleanup released without the elected terminal: " + Course(deadlineHost));
                        Assert.False(Assert.Single(deadlineHost.Served.Ends).SupportedCompletionFailed,
                            RowDeadline + " reported the runtime's own deadline as a second completion failure");

                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     Pair the successor to the same RunnerScope over its own host and pipe.
                        //◇   Because:    The next-test gate lives in that scope, so only reusing it shows the lapsed
                        //◇               predecessor actually released, the same way the held-ending case pairs its
                        //◇               predecessor and successor. A fresh scope would prove nothing about release.
                        LivePairHost healthy = Host(hosts, "afterrowdeadline");
                        ChannelPairing next = pairings.Create(runner, healthy.Served);
                        Assert.Equal(StartRuntimeStatus.Started, next.Start().Status);
                        AssertTheRuntimeActivated(next.Fixture.Activate(Activation(AfterDeadline, null),
                            CancellationToken.None), healthy, AfterDeadline);
                        Assert.Equal(PredecessorStanding.None,
                            healthy.Served.Activations.Single().Predecessor.Standing);
                        ScriptEndAnswer after = next.Fixture.EndExecution(new ScriptEndRequest(Budget),
                            CancellationToken.None);
                        Assert.True(after.Status == ScriptEndStatus.Released, AfterDeadline
                            + " was not released: end=" + after.Status + " message=" + after.Message + " "
                            + Course(healthy));
                        Assert.True(after.OutcomeKnown && after.Outcome == TerminalOutcome.Succeeded,
                            AfterDeadline + " did not end Succeeded: outcome=" + after.Outcome + " "
                                + Course(healthy));
                        Assert.False(healthy.Served.Ends.Single().SupportedCompletionFailed,
                            AfterDeadline + " inherited a completion failure from the lapsed execution");
                    });
                }
                catch (Exception error) { primary = error; }
                DisposeHosts(hosts, primary);
            }
        }

        private static ScriptRowRequest Row(ImmutableArray<string> cells, TimeSpan? budget = null)
        {
            return new ScriptRowRequest(4, cells, "group-pair-live", "page-pair-live", budget ?? Budget);
        }

        //◆ BoundInference:
        //◆   From:       The Commands facts returned by the reader.
        //◆   Warrants:   The complete authenticated prefix contains no admission, issuance, result or uncertainty.
        //◆   LeavesOpen: Effects outside the recorded course.
        private static void AssertNoOperationWasRecorded(LivePairHost host, string invocation)
        {
            ImmutableArray<RecordedCommand> accepted = host.ReadCommandFacts(invocation);
            foreach (RecordedCommand fact in accepted)
                Assert.True(fact.Kind != CommandFactKind.Admission && fact.Kind != CommandFactKind.Issuance
                    && fact.Kind != CommandFactKind.Result && fact.Kind != CommandFactKind.Uncertainty,
                    invocation + " recorded " + fact.Kind + " for an operation that was never sent");
        }

        private static void DisposeHosts(List<LivePairHost> hosts, Exception primary)
        {
            var errors = new List<Exception>();
            for (int index = hosts.Count - 1; index >= 0; --index)
            {
                try { hosts[index].Dispose(); }
                catch (Exception error) { errors.Add(error); }
            }
            if (errors.Count != 0)
            {
                if (primary != null) errors.Insert(0, primary);
                throw new AggregateException("live pair host retirement did not complete", errors);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }
    }
}
