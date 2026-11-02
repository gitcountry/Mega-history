//◆ Checks one original-cut settings read, typed failure classification and elapsed-first answers.
//◆ Best-known arts: controlled-time protocol tests; scripted file port.
//◇ Minimal sufficiency: no filesystem behavior is inferred from scripted snapshots.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    public sealed class Validates_DeployedSettingsFileUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan OneTick = TimeSpan.FromTicks(1);

        [Fact]
        public void ResolvePolicy_ReadsOnce_WithTheOriginalCutAndToken()
        {
            var clock = new UndeliveredTimerClock();
            var file = new ScriptedSettingsFile(Snapshot(SettingsReadStatus.Absent));
            PolicyResolutionRequest request = Request(clock);
            using (var caller = new CancellationTokenSource())
            {
                new SettingsResolution(file, clock).ResolvePolicy(request, caller.Token);
                Assert.Equal(1, file.Reads);
                Assert.Equal(request.Cut.EntryTimestamp, file.LastCut.EntryTimestamp);
                Assert.Equal(request.Cut.Bound, file.LastCut.Bound);
                Assert.Equal(caller.Token, file.LastToken);
            }
        }

        [Fact]
        public void ResolvePolicy_ClassifiesEveryNonReadOutcome_WithoutTermsOrDigest()
        {
            AssertAnswer(PolicyResolutionStatus.NoConfiguredCoverage, InvalidSettingsReason.None, Resolve(Snapshot(SettingsReadStatus.Absent)));
            AssertAnswer(PolicyResolutionStatus.Unavailable, InvalidSettingsReason.None, Resolve(Snapshot(SettingsReadStatus.TornReplacement)));
            AssertAnswer(PolicyResolutionStatus.Unavailable, InvalidSettingsReason.None, Resolve(Snapshot(SettingsReadStatus.Unavailable)));
            AssertAnswer(PolicyResolutionStatus.Expired, InvalidSettingsReason.None, Resolve(Snapshot(SettingsReadStatus.Expired)));
            AssertAnswer(PolicyResolutionStatus.Unavailable, InvalidSettingsReason.None, Resolve(new SettingsSnapshot(SettingsReadStatus.Read, null)));
            AssertAnswer(PolicyResolutionStatus.Unavailable, InvalidSettingsReason.None, Resolve(null));
        }

        //◇ one tick less keeps the classification.
        [Fact]
        public void ResolvePolicy_AnswersExpired_WhenTheCutLapsesExactlyAfterTheRead()
        {
            foreach (SettingsReadStatus status in new[] { SettingsReadStatus.Absent, SettingsReadStatus.TornReplacement, SettingsReadStatus.Unavailable })
            {
                var clock = new UndeliveredTimerClock();
                var file = new ScriptedSettingsFile(Snapshot(status)) { AfterRead = () => clock.Advance(Bound) };
                AssertAnswer(PolicyResolutionStatus.Expired, InvalidSettingsReason.None, new SettingsResolution(file, clock).ResolvePolicy(Request(clock), CancellationToken.None));
            }
            var twinClock = new UndeliveredTimerClock();
            var twin = new ScriptedSettingsFile(Snapshot(SettingsReadStatus.Absent)) { AfterRead = () => twinClock.Advance(Bound - OneTick) };
            AssertAnswer(PolicyResolutionStatus.NoConfiguredCoverage, InvalidSettingsReason.None, new SettingsResolution(twin, twinClock).ResolvePolicy(Request(twinClock), CancellationToken.None));
        }

        [Fact]
        public void ResolvePolicy_AnswersCancelled_WhenWithdrawnAfterTheRead_AndExpiredWhenAlsoLapsed()
        {
            using (var withdrawn = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var file = new ScriptedSettingsFile(Snapshot(SettingsReadStatus.Absent)) { AfterRead = () => withdrawn.Cancel() };
                AssertAnswer(PolicyResolutionStatus.Cancelled, InvalidSettingsReason.None, new SettingsResolution(file, clock).ResolvePolicy(Request(clock), withdrawn.Token));
            }
            using (var both = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var file = new ScriptedSettingsFile(Snapshot(SettingsReadStatus.Absent)) { AfterRead = () => { both.Cancel(); clock.Advance(Bound); } };
                AssertAnswer(PolicyResolutionStatus.Expired, InvalidSettingsReason.None, new SettingsResolution(file, clock).ResolvePolicy(Request(clock), both.Token));
            }
        }

        [Fact]
        public void ResolvePolicy_RefusesCallerDefects_BeforeReading()
        {
            var clock = new UndeliveredTimerClock();
            var file = new ScriptedSettingsFile(Snapshot(SettingsReadStatus.Absent));
            var resolution = new SettingsResolution(file, clock);
            Assert.Throws<ArgumentNullException>(() => resolution.ResolvePolicy(null, CancellationToken.None));
            Assert.Throws<ArgumentException>(() => resolution.ResolvePolicy(new PolicyResolutionRequest(null, new MonotonicCut(0, Bound)), CancellationToken.None));
            Assert.Throws<ArgumentException>(() => resolution.ResolvePolicy(new PolicyResolutionRequest("", new MonotonicCut(0, Bound)), CancellationToken.None));
            Assert.Equal(0, file.Reads);
        }

        [Fact]
        public void ResolvePolicy_AnswersTheGrammarForReadBytes_AndExpiredAfterALapse()
        {
            var clock = new UndeliveredTimerClock();
            byte[] bytes = SettingsSpecimen.Lf(SettingsSpecimen.Typical);
            PolicyResolutionResult resolved = new SettingsResolution(new ScriptedSettingsFile(new SettingsSnapshot(SettingsReadStatus.Read, bytes)), clock).ResolvePolicy(Request(clock), CancellationToken.None);
            Assert.Equal(PolicyResolutionStatus.Resolved, resolved.Status);
            Assert.Equal(SettingsSpecimen.TypicalLfDigest, resolved.Digest);
            Assert.NotNull(resolved.Terms);
            var lapsing = new UndeliveredTimerClock();
            var file = new ScriptedSettingsFile(new SettingsSnapshot(SettingsReadStatus.Read, bytes)) { AfterRead = () => lapsing.Advance(Bound) };
            AssertAnswer(PolicyResolutionStatus.Expired, InvalidSettingsReason.None, new SettingsResolution(file, lapsing).ResolvePolicy(Request(lapsing), CancellationToken.None));
        }

        private static PolicyResolutionResult Resolve(SettingsSnapshot snapshot)
        {
            var clock = new UndeliveredTimerClock();
            return new SettingsResolution(new ScriptedSettingsFile(snapshot), clock).ResolvePolicy(Request(clock), CancellationToken.None);
        }

        private static SettingsSnapshot Snapshot(SettingsReadStatus status)
        {
            return new SettingsSnapshot(status, null);
        }

        private static PolicyResolutionRequest Request(TimeProvider clock)
        {
            return new PolicyResolutionRequest(EvidenceSettingsSchema.Current, new MonotonicCut(clock.GetTimestamp(), Bound));
        }

        private static void AssertAnswer(PolicyResolutionStatus status, InvalidSettingsReason reason, PolicyResolutionResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(status, result.Status);
            Assert.Equal(reason, result.InvalidReason);
            Assert.Null(result.Digest);
            Assert.Null(result.Terms);
        }
    }
}
