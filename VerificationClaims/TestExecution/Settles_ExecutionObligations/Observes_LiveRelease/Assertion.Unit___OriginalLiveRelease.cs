//◆ Proves origin-bound handoff validity, exact host-exit observation and the order of the two reads.
//◆ Best-known arts: state-transition testing; controlled observation partitions.
//◇ Minimal sufficiency: One read-only settlement route needs no writer epoch or publication lookup.
using System;
using System.Collections.Immutable;
using System.Threading;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease
{
    //◆ Composition limit: both ports are scripted here, so no fact below claims a real file exclusion, an
    //◆ operating-system process observation or a cross-process release. They establish what this observer does
    //◆ with the answers those ports offer; the actual native join is its own later Pair and Product proof.
    //◆ The observer receives only the two read ports, so no writer, dispatcher or worker state can reach it.
    public sealed class OriginalLiveReleaseTest
    {
        private const string ExecutionId = "exec-7";
        private const string TerminalId = "terminal-7";
        private const int HostPid = 4242;
        private const long HostBirth = 637000000000000000L;

        //◆ An accepted handoff alone is insufficient; use exact host exit then reread or origin-strict
        //◆ deny-writer hold.
        [Fact]
        public void ReadSettlement_RequiresValidHandoffAndExactOriginRelease()
        {
            ExecutionBinding binding = Binding();
            RecordPrefix bound = Commands(binding);
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.SourceCommands = bound;
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            MonotonicCut cut = Cut();
            var request = new SettlementRequest(binding, TerminalId, true, host, cut);
            using (var withdrawal = new CancellationTokenSource())
            {
                //◆ The handoff is bound in the origin's Commands and the exact host has exited, yet a writer
                //◆ still holds that source: an accepted handoff is not a release, and that holder is named as
                //◆ the present holder it is rather than as a host that may still write.
                SettlementAnswer held = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, held.Status);
                Assert.Equal(SettlementBasis.None, held.Basis);
                Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(held.Blockers));
                //◆ The origin reread comes after the exact host observation, which is what makes an observed
                //◆ exit precede it, and it is given exactly the extent the first read bound, at the origin.
                Assert.Equal(new[] { "sources", "host", "release" }, ports.Calls);
                Assert.Same(bound, Assert.Single(ports.RereadExtents));
                Assert.Same(binding, Assert.Single(ports.RereadBindings));
                Assert.Same(binding.Root, Assert.Single(ports.ReadRoots));
                Assert.All(ports.Cuts, taken =>
                {
                    Assert.Equal(cut.EntryTimestamp, taken.EntryTimestamp);
                    Assert.Equal(cut.Bound, taken.Bound);
                });
                Assert.All(ports.Tokens, taken => Assert.Equal(withdrawal.Token, taken));

                //◆ Healthy progress on the same subject: once the origin excludes the writer, the same arranged
                //◆ facts settle on the durable terminal the caller expects.
                ports.Calls.Clear();
                ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
                SettlementAnswer settled = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Settled, settled.Status);
                Assert.Equal(SettlementBasis.Discharged, settled.Basis);
                Assert.Empty(settled.Blockers);
                Assert.Equal(new[] { "sources", "host", "release" }, ports.Calls);

                //◆ A live exact host can append again whatever the origin answers, so the origin is not read.
                ports.Calls.Clear();
                ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
                SettlementAnswer live = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, live.Status);
                Assert.Equal(SettlementBasis.None, live.Basis);
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(live.Blockers));
                Assert.Equal(new[] { "sources", "host" }, ports.Calls);

                //◇ A subject matching the PID alone would read this reused identity as the same exited host.
                ports.Calls.Clear();
                ports.Standings = ImmutableArray.Create(
                    Standing(Host(HostPid, HostBirth + 1L), ProcessState.Exited));
                SettlementAnswer reused = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Unavailable, reused.Status);
                Assert.Equal(SettlementBasis.None, reused.Basis);
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(reused.Blockers));
                Assert.Equal(new[] { "sources", "host" }, ports.Calls);

                //◆ The extent moved between the two reads, so the origin refuses the stale one it was given and
                //◆ that late publication cannot be settled.
                ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
                ports.ReleaseStatus = ReleaseReadStatus.Refused;
                ports.MovedExtent = new RecordPrefix(binding, RecordStream.Commands, "commands-source-7", 640L,
                    6L, "commands-chain-6");
                SettlementAnswer moved = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, moved.Status);
                Assert.Equal(SettlementBasis.None, moved.Basis);
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(moved.Blockers));

                //◆ An excluded writer that bound no handoff, a handoff with no durable terminal basis, and one
                //◆ handing over another terminal are each unsettled with their own blocker.
                ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
                ports.BoundHandoff = null;
                SettlementAnswer unbound = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, unbound.Status);
                Assert.Equal(SettlementBasis.None, unbound.Basis);
                Assert.Equal(SettlementBlocker.HandoffNotBound, Assert.Single(unbound.Blockers));

                ports.BoundHandoff = Handoff(null, Evidence(binding));
                SettlementAnswer undurable = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, undurable.Status);
                Assert.Equal(SettlementBasis.None, undurable.Basis);
                Assert.Equal(SettlementBlocker.TerminalNotDurable, Assert.Single(undurable.Blockers));

                ports.BoundHandoff = Handoff("terminal-other", Evidence(binding));
                SettlementAnswer mismatched = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, mismatched.Status);
                Assert.Equal(SettlementBasis.None, mismatched.Basis);
                Assert.Equal(SettlementBlocker.TerminalMismatch, Assert.Single(mismatched.Blockers));

                //◆ The record admits a handoff on a nonnull basis alone, so a basis naming no terminal fact
                //◆ reaches this comparison and is no durable terminal.
                //◇ Every case below keeps the writer excluded and the exact host exited, so each really reaches
                //◇ the terminal decision instead of being refused earlier by the origin read.
                ports.BoundHandoff = Handoff(string.Empty, Evidence(binding));
                SettlementAnswer unnamed = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, unnamed.Status);
                Assert.Equal(SettlementBasis.None, unnamed.Basis);
                Assert.Equal(SettlementBlocker.TerminalNotDurable, Assert.Single(unnamed.Blockers));

                //◆ An acknowledged activation with no expected terminal identity is a legitimate request, and
                //◆ two unestablished identities are never a match: nothing settles without one.
                //◇ A subject comparing the two identities directly would settle here on null equal to null, and
                //◇ on empty equal to empty, with no terminal identity established on either side.
                ports.BoundHandoff = Handoff(null, Evidence(binding));
                foreach (string absent in new[] { null, string.Empty })
                {
                    SettlementAnswer nameless = subject.ReadSettlement(
                        new SettlementRequest(binding, absent, true, host, cut), withdrawal.Token);
                    Assert.NotEqual(SettlementStatus.Settled, nameless.Status);
                    Assert.Equal(SettlementBasis.None, nameless.Basis);
                    Assert.Equal(SettlementBlocker.TerminalNotDurable, Assert.Single(nameless.Blockers));
                }

                //◆ The same absent expectation against a handoff that does name its durable terminal cannot
                //◆ settle either; the caller named no terminal to match.
                ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
                foreach (string absent in new[] { null, string.Empty })
                {
                    SettlementAnswer unexpected = subject.ReadSettlement(
                        new SettlementRequest(binding, absent, true, host, cut), withdrawal.Token);
                    Assert.NotEqual(SettlementStatus.Settled, unexpected.Status);
                    Assert.Equal(SettlementBasis.None, unexpected.Basis);
                    Assert.Equal(SettlementBlocker.TerminalMismatch, Assert.Single(unexpected.Blockers));
                }

                //◇ Control that these refusals are the terminal decision and not a dead arrangement: the exact
                //◇ expected identity on the same ports still settles.
                SettlementAnswer again = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Settled, again.Status);
                Assert.Equal(SettlementBasis.Discharged, again.Basis);
                Assert.Empty(again.Blockers);
            }
        }

        //◆ Busy named as itself: at this point the exact original host is positively Exited or NotPresent and
        //◆ the origin's own deny-writers open was refused, so SOME writer holds that exact file now. It is the
        //◆ one blocker whose condition is a present holder, and it is no handoff, no release and no promise of
        //◆ one — only the writer exclusion plus the terminal gates below it can still settle.
        //◇ A live exact host is the discrimination: the origin is never read for it, so a held file cannot even
        //◇ be observed there and the answer keeps the unchanged may-still-write blocker. An unestablished
        //◇ identity keeps it too, because an unreadable reading says nothing at all about a holder.
        [Fact]
        public void ReadSettlement_NamesTheOriginWriterItselfAsTheBlocker_OnlyWhileTheExactHostIsGoneAndThatFileIsHeld()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.SourceCommands = Commands(binding);
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());

            //◆ Both positively gone states reach the origin read and both name the holder.
            foreach (ProcessState gone in new[] { ProcessState.Exited, ProcessState.NotPresent })
            {
                ports.Calls.Clear();
                ports.Standings = ImmutableArray.Create(Standing(host, gone));
                SettlementAnswer busy = subject.ReadSettlement(request, CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, busy.Status);
                Assert.Equal(SettlementBasis.None, busy.Basis);
                Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(busy.Blockers));
                Assert.Equal(new[] { "sources", "host", "release" }, ports.Calls);
            }

            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
            SettlementAnswer live = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, live.Status);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(live.Blockers));
            Assert.Equal(new[] { "sources", "host" }, ports.Calls);

            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Unknown));
            SettlementAnswer unknown = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, unknown.Status);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unknown.Blockers));
            Assert.Equal(new[] { "sources", "host" }, ports.Calls);

            //◇ Control that these are the origin read's own answers and not an arrangement that never settles:
            //◇ the same gone host with the writer excluded discharges on the same bound handoff.
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer settled = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, settled.Status);
            Assert.Equal(SettlementBasis.Discharged, settled.Basis);
            Assert.Empty(settled.Blockers);
        }

        //◆ Keep origin writer live while its exact copied pair is readable; settlement must remain
        //◆ unestablished.
        [Fact]
        public void ReadSettlement_DoesNotInferOriginReleaseFromAnUnlockedCopy()
        {
            //◇ A faithful copy keeps the original binding, source identity and chain digest, so nothing in a
            //◇ readable prefix distinguishes the copy from the origin and only the origin probe can tell.
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.SourceCommands = Commands(binding);
            ports.SourceEvidence = Evidence(binding);
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());

            //◆ Both sources of the copied pair read cleanly while the exact origin host is live: no release.
            SettlementAnswer unlocked = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, unlocked.Status);
            Assert.Equal(SettlementBasis.None, unlocked.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unlocked.Blockers));

            //◆ A probe the port refuses as foreign, which is what a binding rooted at a copy is answered, is no
            //◆ release either.
            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.NotPresent));
            ports.ReleaseStatus = ReleaseReadStatus.Refused;
            SettlementAnswer refused = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, refused.Status);
            Assert.Equal(SettlementBasis.None, refused.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(refused.Blockers));
            Assert.Equal(new[] { "sources", "host", "release" }, ports.Calls);

            //◆ Discharge rests on the origin-strict exclusion, so an identity no process holds now does not
            //◆ block it; only the never-activated shortcut needs a true observed exit.
            //◇ Control for the two refusals above: the same readable pair and bound handoff do settle once the
            //◇ origin itself excludes the writer, so neither refusal is an arrangement that could never settle.
            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer released = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, released.Status);
            Assert.Equal(SettlementBasis.Discharged, released.Basis);
            Assert.Empty(released.Blockers);
        }

        //◆ Absent activation while the host is live or activation was acknowledged is not a harmless
        //◆ never-started case.
        [Fact]
        public void ReadSettlement_NeverActivatedRequiresNoExpectationAndObservedHostExit()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var unexpected = new SettlementRequest(binding, null, false, host, Cut());

            //◆ A true exit of the exact host and then a source holding no activation row: never activated.
            SettlementAnswer never = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, never.Status);
            Assert.Equal(SettlementBasis.NeverActivated, never.Basis);
            Assert.Empty(never.Blockers);
            //◆ The exit precedes that second read, and neither the source pair nor the origin probe is used.
            Assert.Equal(new[] { "host", "activation" }, ports.Calls);

            //◆ An absent source states only that no record is there now: with the same true exit it stays
            //◆ unavailable and claims no never-started execution.
            //◇ A removed, relocated or not-yet-visible origin folder reads exactly like one that never
            //◇ activated, so a subject treating absence as proof would publish a positive basis from nothing.
            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Absent;
            SettlementAnswer missing = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, missing.Status);
            Assert.Equal(SettlementBasis.None, missing.Basis);
            Assert.Empty(missing.Blockers);
            Assert.Equal(new[] { "host", "activation" }, ports.Calls);

            //◆ Nonpresence carries no exit, so it opens no shortcut and the activation is not even read.
            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.NoActivation;
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.NotPresent));
            SettlementAnswer unheld = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, unheld.Status);
            Assert.Equal(SettlementBasis.None, unheld.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unheld.Blockers));
            Assert.Equal(new[] { "host" }, ports.Calls);

            //◆ A live host may still activate.
            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
            SettlementAnswer live = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, live.Status);
            Assert.Equal(SettlementBasis.None, live.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(live.Blockers));
            Assert.Equal(new[] { "host" }, ports.Calls);

            //◆ An acknowledged activation and an expected terminal identity each forbid the shortcut: both take
            //◆ the discharge route, which starts at the source pair, whatever the activation read would answer.
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            SettlementRequest[] expecting =
            {
                new SettlementRequest(binding, null, true, host, Cut()),
                new SettlementRequest(binding, TerminalId, false, host, Cut())
            };
            foreach (SettlementRequest expected in expecting)
            {
                ports.Calls.Clear();
                SettlementAnswer answer = subject.ReadSettlement(expected, CancellationToken.None);
                Assert.NotEqual(SettlementStatus.Settled, answer.Status);
                Assert.NotEqual(SettlementBasis.NeverActivated, answer.Basis);
                Assert.Equal("sources", ports.Calls[0]);
                Assert.DoesNotContain("activation", ports.Calls);
            }

            //◆ An activation that did land is no never-started case; its release stays owed.
            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.Activation = Activated(binding);
            SettlementAnswer landed = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, landed.Status);
            Assert.Equal(SettlementBasis.None, landed.Basis);
            Assert.Equal(SettlementBlocker.HandoffNotBound, Assert.Single(landed.Blockers));
            Assert.Equal(new[] { "host", "activation" }, ports.Calls);
        }

        //◆ Unavailable clock/source/process evidence stays unknown and cannot become confirmed native
        //◆ retirement.
        [Fact]
        public void ReadSettlement_PreservesUnknownProcessAndSourceObservations()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.SourceCommands = Commands(binding);
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());

            //◆ A damaged source is unavailable knowledge: no host or origin read follows, and nothing is
            //◆ asserted about a handoff that was never read.
            ports.SourceStatus = RecordReadStatus.Unavailable;
            ports.SourceFault = RecordFault.Corrupt;
            SettlementAnswer damaged = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, damaged.Status);
            Assert.Equal(SettlementBasis.None, damaged.Basis);
            Assert.Empty(damaged.Blockers);
            Assert.Equal(new[] { "sources" }, ports.Calls);

            //◆ A torn tail is equally unavailable, never a complete source.
            ports.Calls.Clear();
            ports.SourceStatus = RecordReadStatus.Incomplete;
            ports.SourceFault = RecordFault.IncompleteTail;
            Assert.Equal(SettlementStatus.Unavailable,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            Assert.Equal(new[] { "sources" }, ports.Calls);

            //◆ An unreadable process identity stays unknown: it is no death, so the origin is not read.
            ports.Calls.Clear();
            ports.SourceStatus = RecordReadStatus.Read;
            ports.SourceFault = RecordFault.None;
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Unknown));
            SettlementAnswer unknown = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, unknown.Status);
            Assert.Equal(SettlementBasis.None, unknown.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unknown.Blockers));
            Assert.Equal(new[] { "sources", "host" }, ports.Calls);

            //◆ An unavailable reading carries no standing at all, which is equally unknown.
            ports.Calls.Clear();
            ports.HostStatus = ReadingStatus.Unavailable;
            Assert.Equal(SettlementStatus.Unavailable,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            Assert.Equal(new[] { "sources", "host" }, ports.Calls);

            //◆ An unestablished origin probe is unavailable, never an excluded writer.
            ports.HostStatus = ReadingStatus.Found;
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ports.ReleaseStatus = ReleaseReadStatus.Unavailable;
            ports.BoundHandoff = Handoff(TerminalId, null);
            SettlementAnswer unestablished = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, unestablished.Status);
            Assert.Equal(SettlementBasis.None, unestablished.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unestablished.Blockers));

            //◆ An unreadable exit code or occurrence never erases an established exit, and no finding is
            //◆ compared against a wall clock: the scripted clock read would throw if one were taken.
            //◇ Control against an always-unknown subject: the same unknown values settle once the writer is
            //◇ excluded, so the unavailable answers above are the ports' and not a subject that never settles.
            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer settled = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, settled.Status);
            Assert.Equal(SettlementBasis.Discharged, settled.Basis);
            Assert.Empty(settled.Blockers);

            //◆ Each port's own elapsed-first end stays itself and becomes neither an observation nor a release.
            ports.SourceStatus = RecordReadStatus.Expired;
            Assert.Equal(SettlementStatus.Expired,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            ports.SourceStatus = RecordReadStatus.Read;
            ports.HostStatus = ReadingStatus.Cancelled;
            Assert.Equal(SettlementStatus.Cancelled,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            ports.HostStatus = ReadingStatus.Found;
            ports.ReleaseStatus = ReleaseReadStatus.Expired;
            Assert.Equal(SettlementStatus.Expired,
                subject.ReadSettlement(request, CancellationToken.None).Status);

            //◆ Without an exact host identity nothing is observed about further writing.
            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer nameless = subject.ReadSettlement(
                new SettlementRequest(binding, TerminalId, true, null, Cut()), CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, nameless.Status);
            Assert.Equal(SettlementBasis.None, nameless.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(nameless.Blockers));
        }

        private static ExecutionBinding Binding()
        {
            return new ExecutionBinding(new StorageRoot("C:/mega/origin"), ExecutionId, "activation-7");
        }

        private static MonotonicCut Cut() { return new MonotonicCut(9000L, TimeSpan.FromSeconds(30)); }

        private static ProcessRef Host(int pid, long birth)
        {
            return new ProcessRef(pid, new DateTimeOffset(birth, TimeSpan.Zero),
                new OwnedScope(ExecutionId, OwnedScopeKind.Execution));
        }

        private static RecordPrefix Commands(ExecutionBinding binding)
        {
            return new RecordPrefix(binding, RecordStream.Commands, "commands-source-7", 512L, 5L,
                "commands-chain-5");
        }

        private static RecordPrefix Evidence(ExecutionBinding binding)
        {
            return new RecordPrefix(binding, RecordStream.Evidence, "evidence-source-7", 128L, 1L,
                "evidence-chain-1");
        }

        //◆ One finding of this case's own scripted clock domain, claiming no source occurrence.
        private static ObservationTime Found(long tick)
        {
            return new ObservationTime("mega-clock-case", false, 0L, tick, Disposition.Observed,
                new DateTimeOffset(HostBirth, TimeSpan.Zero), new DateTimeOffset(HostBirth + 10L, TimeSpan.Zero),
                TimeShape.Point, TimeSpan.FromTicks(10L));
        }

        //◆ A finding whose UTC bracket and clock domain were never established; its ticks stay its own.
        private static ObservationTime WithoutClock(long tick)
        {
            return new ObservationTime(null, false, 0L, tick, Disposition.Unavailable, default(DateTimeOffset),
                default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(10L));
        }

        //◆ A handoff as the origin's Commands holds it: its own row identity, the durable terminal basis it hands
        //◆ over, and a declared Evidence degradation when it bound no Evidence prefix.
        private static HandoffFact Handoff(string terminalFactId, RecordPrefix evidence)
        {
            return new HandoffFact("handoff-7",
                terminalFactId == null ? null : new TerminalBasis(BasisKind.Command, terminalFactId),
                ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, null, evidence,
                evidence == null ? RecordFault.Missing : RecordFault.None,
                new ParticipantIdentity(HostPid, new DateTimeOffset(HostBirth, TimeSpan.Zero), "runtime-host"),
                WithoutClock(7000L));
        }

        //◆ An exit code is Observed only for an established exit and Absent while alive; here neither the code
        //◆ nor the occurrence was independently established, which is Unavailable and never a zero code.
        private static ProcessStanding Standing(ProcessRef process, ProcessState state)
        {
            return new ProcessStanding(process, state,
                new Measured<int>(state == ProcessState.Alive ? Disposition.Absent : Disposition.Unavailable, 0),
                WithoutClock(5000L), Found(5000L));
        }

        //◆ An activation that landed, with the frozen policy this observer never reads left unresolved.
        private static ActivationSnapshot Activated(ExecutionBinding binding)
        {
            return new ActivationSnapshot(binding, "invocation-7",
                new ExternalReferences("run-7", "test-7", "attempt-7"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false), null,
                new DeadlineCoordinates(4000L, "mega-clock-case", TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(HostPid, new DateTimeOffset(HostBirth, TimeSpan.Zero), "runtime-host"),
                new ParticipantIdentity(99, new DateTimeOffset(HostBirth, TimeSpan.Zero), "runner"),
                Found(4000L), 1L, "meaning-7");
        }
    }
}
