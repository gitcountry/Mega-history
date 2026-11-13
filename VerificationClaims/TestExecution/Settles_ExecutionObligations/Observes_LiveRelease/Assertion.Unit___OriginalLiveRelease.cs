//◆ Scope: Proves handoff validity against the accepted terminal and exact host, host observation and read order.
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
    //◆ Scope:
    //◆   Covers:     Exercise the observer's port order and treatment of scripted origin and host answers.
    //◆   Excludes:   Actual exclusion, native process observation, writer actions and cross-process release.
    public sealed class OriginalLiveReleaseTest
    {
        private const string ExecutionId = "exec-7";
        private const string TerminalId = "terminal-7";
        private const int HostPid = 4242;
        private const long HostBirth = 637000000000000000L;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the observer both an accepted handoff and exact host exit while the origin still has a
        //◇               writer.
        //◇   Because:    It must reread the original extent after the host observation, and settle only after the
        //◇               origin excludes the writer.
        [Fact]
        public void ReadSettlement_RequiresValidHandoffAndExactOriginRelease()
        {
            ExecutionBinding binding = Binding();
            RecordPrefix bound = Commands(binding);
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.SourceCommands = bound;
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.Activation = Activated(binding);
            ports.AcceptedTerminal = Accepted(TerminalId);
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            MonotonicCut cut = Cut();
            var request = new SettlementRequest(binding, TerminalId, true, host, cut);
            using (var withdrawal = new CancellationTokenSource())
            {
                SettlementAnswer held = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, held.Status);
                Assert.Equal(SettlementBasis.None, held.Basis);
                Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(held.Blockers));
                Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);
                Assert.Same(bound, Assert.Single(ports.RereadExtents));
                Assert.Same(binding, Assert.Single(ports.RereadBindings));
                Assert.Same(binding.Root, Assert.Single(ports.ReadRoots));
                Assert.All(ports.Cuts, taken =>
                {
                    Assert.Equal(cut.EntryTimestamp, taken.EntryTimestamp);
                    Assert.Equal(cut.Bound, taken.Bound);
                });
                Assert.All(ports.Tokens, taken => Assert.Equal(withdrawal.Token, taken));

                ports.Calls.Clear();
                ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
                SettlementAnswer settled = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Settled, settled.Status);
                Assert.Equal(SettlementBasis.Discharged, settled.Basis);
                Assert.Empty(settled.Blockers);
                Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep the same excluded origin and live handoff with the exact host still alive.
                //◇   Because:    The acknowledged activation's live handoff after writer exclusion discharges a host
                //◇               that outlives its own Record close.
                ports.Calls.Clear();
                ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
                SettlementAnswer live = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Settled, live.Status);
                Assert.Equal(SettlementBasis.Discharged, live.Basis);
                Assert.Empty(live.Blockers);
                Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Report the same PID with a different birth identity.
                //◇   Because:    A PID-only check would treat the reused identity as the exited original host.
                ports.Calls.Clear();
                ports.Standings = ImmutableArray.Create(
                    Standing(Host(HostPid, HostBirth + 1L), ProcessState.Exited));
                SettlementAnswer reused = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Unavailable, reused.Status);
                Assert.Equal(SettlementBasis.None, reused.Basis);
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(reused.Blockers));
                Assert.Equal(new[] { "activation", "host" }, ports.Calls);

                //◆ BoundInference:
                //◆   From:       The origin refuses the stale extent after it changes between reads.
                //◆   Warrants:   The observer cannot settle against that older extent.
                ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
                ports.ReleaseStatus = ReleaseReadStatus.Refused;
                ports.MovedExtent = new RecordPrefix(binding, RecordStream.Commands, "commands-source-7", 640L,
                    6L, "commands-chain-6");
                SettlementAnswer moved = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, moved.Status);
                Assert.Equal(SettlementBasis.None, moved.Basis);
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(moved.Blockers));

                //◆ Scope:        Distinguish missing handoff, missing durable terminal basis and wrong terminal after
                //◆               the held-writer gate has passed.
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

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep the exact host exited and writer excluded for each terminal comparison.
                //◇   Because:    The cases reach the intended terminal decision, including a nonnull basis naming no
                //◇               actual terminal.
                ports.BoundHandoff = Handoff(string.Empty, Evidence(binding));
                SettlementAnswer unnamed = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Owed, unnamed.Status);
                Assert.Equal(SettlementBasis.None, unnamed.Basis);
                Assert.Equal(SettlementBlocker.TerminalNotDurable, Assert.Single(unnamed.Blockers));

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Test absent and empty expected identities against matching absence.
                //◇   Because:    A null-equals-null or empty-equals-empty check could incorrectly settle without an
                //◇               established terminal identity.
                ports.BoundHandoff = Handoff(null, Evidence(binding));
                foreach (string absent in new[] { null, string.Empty })
                {
                    SettlementAnswer nameless = subject.ReadSettlement(
                        new SettlementRequest(binding, absent, true, host, cut), withdrawal.Token);
                    Assert.NotEqual(SettlementStatus.Settled, nameless.Status);
                    Assert.Equal(SettlementBasis.None, nameless.Basis);
                    Assert.Equal(SettlementBlocker.TerminalNotDurable, Assert.Single(nameless.Blockers));
                }

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Ask again with no reported terminal while the handoff names the accepted one.
                //◇   Because:    A lost End reports nothing, so the accepted terminal is the expected one.
                ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
                foreach (string absent in new[] { null, string.Empty })
                {
                    SettlementAnswer lostEnd = subject.ReadSettlement(
                        new SettlementRequest(binding, absent, true, host, cut), withdrawal.Token);
                    Assert.Equal(SettlementStatus.Settled, lostEnd.Status);
                    Assert.Equal(SettlementBasis.Discharged, lostEnd.Basis);
                    Assert.Empty(lostEnd.Blockers);
                }

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Retry with the exact expected terminal through the same ports.
                //◇   Because:    A healthy control shows the prior refusal belongs to terminal identity.
                SettlementAnswer again = subject.ReadSettlement(request, withdrawal.Token);
                Assert.Equal(SettlementStatus.Settled, again.Status);
                Assert.Equal(SettlementBasis.Discharged, again.Basis);
                Assert.Empty(again.Blockers);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script a held origin for a host observed gone with and without an accepted terminal, then
        //◇               for a live host with and without one, and for an unestablished identity.
        //◇   Because:    The held writer is the blocker the caller retries once a terminal is durable in the
        //◇               extent or the exact host is gone. A live host with no terminal and an unreadable identity
        //◇               keep the older blocker.
        [Fact]
        public void ReadSettlement_NamesTheOriginWriterAsTheBlocker_WhileThatFileIsHeldAfterATerminalOrAfterTheHostIsGone()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.SourceCommands = Commands(binding);
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.Activation = Activated(binding);
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());

            foreach (ProcessState gone in new[] { ProcessState.Exited, ProcessState.NotPresent })
            foreach (TerminalSnapshot accepted in new[] { Accepted(TerminalId), null })
            {
                ports.Calls.Clear();
                ports.Standings = ImmutableArray.Create(Standing(host, gone));
                ports.AcceptedTerminal = accepted;
                SettlementAnswer busy = subject.ReadSettlement(request, CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, busy.Status);
                Assert.Equal(SettlementBasis.None, busy.Basis);
                Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(busy.Blockers));
                Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);
            }

            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
            ports.AcceptedTerminal = Accepted(TerminalId);
            SettlementAnswer ending = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, ending.Status);
            Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(ending.Blockers));
            Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);

            ports.Calls.Clear();
            ports.AcceptedTerminal = null;
            SettlementAnswer live = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, live.Status);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(live.Blockers));
            Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);

            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Unknown));
            SettlementAnswer unknown = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, unknown.Status);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unknown.Blockers));
            Assert.Equal(new[] { "activation", "host" }, ports.Calls);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Finish on the same gone host with the origin's writer excluded.
            //◇   Because:    The refusals above are then the origin read's own answers rather than an
            //◇               arrangement that could never settle.
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ports.AcceptedTerminal = Accepted(TerminalId);
            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer settled = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, settled.Status);
            Assert.Equal(SettlementBasis.Discharged, settled.Basis);
            Assert.Empty(settled.Blockers);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arrange a copied pair with the original binding and digest and leave the origin host live.
        //◇   Because:    A readable copy cannot establish origin release. The strict origin probe must distinguish it.
        [Fact]
        public void ReadSettlement_DoesNotInferOriginReleaseFromAnUnlockedCopy()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.SourceCommands = Commands(binding);
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.Activation = Activated(binding);
            ports.AcceptedTerminal = Accepted(TerminalId);
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());

            SettlementAnswer unlocked = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, unlocked.Status);
            Assert.Equal(SettlementBasis.None, unlocked.Basis);
            Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(unlocked.Blockers));
            Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);

            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.NotPresent));
            ports.ReleaseStatus = ReleaseReadStatus.Refused;
            SettlementAnswer refused = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, refused.Status);
            Assert.Equal(SettlementBasis.None, refused.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(refused.Blockers));
            Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);

            //◆ BoundInference:
            //◆   From:       The exact origin excludes its writer and supplies the accepted handoff while the host is
            //◆               not present.
            //◆   Warrants:   The ordinary handoff route may discharge. The unacknowledged never-activated shortcut
            //◆               still needs an actually observed exit.
            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer released = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, released.Status);
            Assert.Equal(SettlementBasis.Discharged, released.Basis);
            Assert.Empty(released.Blockers);
        }

        //◆ Scope:        Separate a true observed exit and absent activation from a live host, an acknowledged
        //◆               activation and unknown source evidence.
        [Fact]
        public void ReadSettlement_NeverActivatedRequiresNoExpectationAndObservedHostExit()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var unexpected = new SettlementRequest(binding, null, false, host, Cut());

            SettlementAnswer never = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, never.Status);
            Assert.Equal(SettlementBasis.NeverActivated, never.Basis);
            Assert.Empty(never.Blockers);
            Assert.Equal(new[] { "host", "activation" }, ports.Calls);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the same true exit with an absent source rather than an existing source without an
            //◇               activation.
            //◇   Because:    A missing folder cannot prove the execution never activated.
            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Absent;
            SettlementAnswer missing = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, missing.Status);
            Assert.Equal(SettlementBasis.None, missing.Basis);
            Assert.Empty(missing.Blockers);
            Assert.Equal(new[] { "host", "activation" }, ports.Calls);

            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.NoActivation;
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.NotPresent));
            SettlementAnswer unheld = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, unheld.Status);
            Assert.Equal(SettlementBasis.None, unheld.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unheld.Blockers));
            Assert.Equal(new[] { "host" }, ports.Calls);

            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
            SettlementAnswer live = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, live.Status);
            Assert.Equal(SettlementBasis.None, live.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(live.Blockers));
            Assert.Equal(new[] { "host" }, ports.Calls);

            ports.SourceCommands = Commands(binding);
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Alive));
            SettlementRequest[] expecting =
            {
                new SettlementRequest(binding, TerminalId, true, host, Cut()),
                new SettlementRequest(binding, null, true, host, Cut()),
                new SettlementRequest(binding, TerminalId, false, host, Cut())
            };
            foreach (SettlementRequest expected in expecting)
            {
                ports.Calls.Clear();
                SettlementAnswer answer = subject.ReadSettlement(expected, CancellationToken.None);
                Assert.Equal(SettlementStatus.Unavailable, answer.Status);
                Assert.Equal(SettlementBasis.None, answer.Basis);
                Assert.Empty(answer.Blockers);
                Assert.Equal(new[] { "activation" }, ports.Calls);
            }

            ports.Calls.Clear();
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.Activation = Activated(binding);
            SettlementAnswer landed = subject.ReadSettlement(unexpected, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, landed.Status);
            Assert.Equal(SettlementBasis.None, landed.Basis);
            Assert.Equal(SettlementBlocker.HandoffNotBound, Assert.Single(landed.Blockers));
            Assert.Equal(new[] { "host", "activation" }, ports.Calls);
        }

        //◆ Scope:
        //◆   Covers:     Observe unavailable source, clock and process evidence through scripted ports.
        //◆   Excludes:   An inferred exit, exclusion or physical retirement from an unknown observation.
        [Fact]
        public void ReadSettlement_PreservesUnknownProcessAndSourceObservations()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            var ports = new ScriptedReleasePorts();
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());

            Assert.Equal(SettlementStatus.Unavailable,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            Assert.Equal(new[] { "activation" }, ports.Calls);

            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Unavailable;
            ports.ActivationFault = RecordFault.Corrupt;
            SettlementAnswer damaged = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, damaged.Status);
            Assert.Equal(SettlementBasis.None, damaged.Basis);
            Assert.Empty(damaged.Blockers);
            Assert.Equal(new[] { "activation" }, ports.Calls);

            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Incomplete;
            ports.ActivationFault = RecordFault.IncompleteTail;
            Assert.Equal(SettlementStatus.Unavailable,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            Assert.Equal(new[] { "activation" }, ports.Calls);

            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.ActivationFault = RecordFault.None;
            ports.Activation = Activated(binding);
            ports.AcceptedTerminal = Accepted(TerminalId);
            ports.SourceCommands = Commands(binding);
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Unknown));
            SettlementAnswer unknown = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, unknown.Status);
            Assert.Equal(SettlementBasis.None, unknown.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unknown.Blockers));
            Assert.Equal(new[] { "activation", "host" }, ports.Calls);

            ports.Calls.Clear();
            ports.HostStatus = ReadingStatus.Unavailable;
            Assert.Equal(SettlementStatus.Unavailable,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            Assert.Equal(new[] { "activation", "host" }, ports.Calls);

            ports.HostStatus = ReadingStatus.Found;
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ports.ReleaseStatus = ReleaseReadStatus.Unavailable;
            ports.BoundHandoff = Handoff(TerminalId, null);
            SettlementAnswer unestablished = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Unavailable, unestablished.Status);
            Assert.Equal(SettlementBasis.None, unestablished.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(unestablished.Blockers));

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use an actual scripted exit with unavailable exit code and occurrence, and a clock port
            //◇               that throws if read.
            //◇   Because:    An established exit remains usable without a wall-clock comparison. A healthy
            //◇               origin-exclusion control rules out an always-unknown observer.
            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer settled = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, settled.Status);
            Assert.Equal(SettlementBasis.Discharged, settled.Basis);
            Assert.Empty(settled.Blockers);

            //◆ Scope:        Preserve each port's elapsed-first stop without inventing an observation or release.
            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Expired;
            Assert.Equal(SettlementStatus.Expired,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            Assert.Equal(new[] { "activation" }, ports.Calls);

            ports.Calls.Clear();
            ports.ActivationStatus = RecordReadStatus.Cancelled;
            Assert.Equal(SettlementStatus.Cancelled,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            Assert.Equal(new[] { "activation" }, ports.Calls);
            ports.ActivationStatus = RecordReadStatus.Read;
            ports.HostStatus = ReadingStatus.Cancelled;
            Assert.Equal(SettlementStatus.Cancelled,
                subject.ReadSettlement(request, CancellationToken.None).Status);
            ports.HostStatus = ReadingStatus.Found;
            ports.ReleaseStatus = ReleaseReadStatus.Expired;
            Assert.Equal(SettlementStatus.Expired,
                subject.ReadSettlement(request, CancellationToken.None).Status);

            ports.ReleaseStatus = ReleaseReadStatus.WriterExcluded;
            SettlementAnswer nameless = subject.ReadSettlement(
                new SettlementRequest(binding, TerminalId, true, null, Cut()), CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, nameless.Status);
            Assert.Equal(SettlementBasis.None, nameless.Basis);
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Assert.Single(nameless.Blockers));
        }

        [Fact]
        public void ReadSettlement_DischargesWithinTheOriginalCut_WithoutReadingEvidence()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            RecordPrefix commands = Commands(binding);
            ScriptedReleasePorts ports = Releasing(binding, host, ProcessState.Exited);
            ports.SourceCommands = commands;
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());
            using (var cancellation = new CancellationTokenSource())
            {
                SettlementAnswer answer = subject.ReadSettlement(request, cancellation.Token);
                Assert.Equal(SettlementStatus.Settled, answer.Status);
                Assert.Equal(SettlementBasis.Discharged, answer.Basis);
                Assert.Empty(answer.Blockers);
                Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);
                Assert.Same(commands, Assert.Single(ports.RereadExtents));
                Assert.All(ports.Cuts, seen => Assert.Equal(request.Cut, seen));
                Assert.All(ports.Tokens, seen => Assert.Equal(cancellation.Token, seen));
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the exact host gone and the origin writer excluded, and change one fact per case.
        //◇   Because:    Each refusal then belongs to the terminal or host the handoff names, and the healthy
        //◇               control rules out an arrangement that could never settle.
        [Fact]
        public void ReadSettlement_SettlesOnlyAHandoffNamingTheAcceptedTerminalAndTheExactHost()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            ScriptedReleasePorts ports = Releasing(binding, host, ProcessState.Exited);
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());

            ports.AcceptedTerminal = null;
            Assert.Equal(SettlementBlocker.TerminalNotDurable, Refused(subject, request));
            ports.AcceptedTerminal = Accepted(TerminalId);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Report and hand off the same terminal, other than the accepted one.
            //◇   Because:    The report and the handoff can agree with each other and still not name the winner.
            ports.BoundHandoff = Handoff("terminal-other", Evidence(binding));
            Assert.Equal(SettlementBlocker.TerminalMismatch,
                Refused(subject, new SettlementRequest(binding, "terminal-other", true, host, Cut())));

            ports.BoundHandoff = Handoff(new TerminalBasis(BasisKind.Lifecycle, TerminalId), ObservedEffect.Observed,
                Participant(HostPid, HostBirth));
            Assert.Equal(SettlementBlocker.TerminalMismatch, Refused(subject, request));

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Name another PID, another birth and no host on the handoff.
            //◇   Because:    A PID-only or null-tolerant comparison would accept a handoff of a different process.
            foreach (ParticipantIdentity other in new[]
                { Participant(HostPid + 1, HostBirth), Participant(HostPid, HostBirth + 1L), null })
            {
                ports.BoundHandoff = Handoff(new TerminalBasis(BasisKind.Command, TerminalId), ObservedEffect.Observed,
                    other);
                Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Refused(subject, request));
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Let the handoff agree with the activation but not the request, then with the request but
            //◇               not the activation.
            //◇   Because:    The handoff must name the activation's own host, and that host must be the one asked
            //◇               about.
            ProcessRef foreign = Host(HostPid + 1, HostBirth);
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            ports.Standings = ImmutableArray.Create(Standing(foreign, ProcessState.Exited));
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite,
                Refused(subject, new SettlementRequest(binding, TerminalId, true, foreign, Cut())));
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            ports.Activation = Activated(binding, Participant(HostPid + 1, HostBirth));
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Refused(subject, request));

            ports.Activation = Activated(binding);
            Discharged(subject, request);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the exact host alive and the origin writer excluded, and change one fact per case.
        //◇   Because:    Only the acknowledged activation's live handoff, bound after its foreground cleanup was
        //◇               observed, discharges a host that still lives. An unacknowledged activation can reopen, and a
        //◇               recovered handoff or none keeps the host's own blocker, which never wakes recovery.
        [Fact]
        public void ReadSettlement_DischargesAnAliveHostOnlyThroughTheAcknowledgedActivationsLiveHandoff()
        {
            ExecutionBinding binding = Binding();
            ProcessRef host = Host(HostPid, HostBirth);
            ScriptedReleasePorts ports = Releasing(binding, host, ProcessState.Alive);
            ILiveHandoff subject = UnitFactory.Create(ports, ports);
            var request = new SettlementRequest(binding, TerminalId, true, host, Cut());
            var unacknowledged = new SettlementRequest(binding, TerminalId, false, host, Cut());

            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Refused(subject, unacknowledged));
            Assert.Equal(new[] { "activation", "host", "release" }, ports.Calls);

            ports.BoundHandoff = null;
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Refused(subject, request));

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Hand off the accepted terminal and exact host with Unknown foreground cleanup.
            //◇   Because:    That is the recovered handoff's shape. Only its missing foreground warrant differs.
            ports.BoundHandoff = Handoff(new TerminalBasis(BasisKind.Command, TerminalId), ObservedEffect.Unknown,
                Participant(HostPid, HostBirth));
            Assert.Equal(SettlementBlocker.OriginalHostMayStillWrite, Refused(subject, request));

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Observe the same host gone with the same recovered handoff, then the unacknowledged ask.
            //◇   Because:    Each refusal above then belongs to the host that still lives.
            ports.Standings = ImmutableArray.Create(Standing(host, ProcessState.Exited));
            Discharged(subject, request);
            ports.BoundHandoff = Handoff(TerminalId, Evidence(binding));
            Discharged(subject, unacknowledged);
        }

        private static SettlementBlocker Refused(ILiveHandoff subject, SettlementRequest request)
        {
            SettlementAnswer answer = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Owed, answer.Status);
            Assert.Equal(SettlementBasis.None, answer.Basis);
            return Assert.Single(answer.Blockers);
        }

        private static void Discharged(ILiveHandoff subject, SettlementRequest request)
        {
            SettlementAnswer answer = subject.ReadSettlement(request, CancellationToken.None);
            Assert.Equal(SettlementStatus.Settled, answer.Status);
            Assert.Equal(SettlementBasis.Discharged, answer.Basis);
            Assert.Empty(answer.Blockers);
        }

        //◆ Scope:        The settling arrangement: the exact host in the given state, the excluded origin writer,
        //◆               the accepted terminal, and the live handoff naming it and the activation's own host.
        private static ScriptedReleasePorts Releasing(ExecutionBinding binding, ProcessRef host, ProcessState state)
        {
            return new ScriptedReleasePorts
            {
                ActivationStatus = RecordReadStatus.Read,
                Activation = Activated(binding),
                AcceptedTerminal = Accepted(TerminalId),
                SourceCommands = Commands(binding),
                Standings = ImmutableArray.Create(Standing(host, state)),
                ReleaseStatus = ReleaseReadStatus.WriterExcluded,
                BoundHandoff = Handoff(TerminalId, Evidence(binding))
            };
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

        private static ObservationTime Found(long tick)
        {
            return new ObservationTime("mega-clock-case", false, 0L, tick, Disposition.Observed,
                new DateTimeOffset(HostBirth, TimeSpan.Zero), new DateTimeOffset(HostBirth + 10L, TimeSpan.Zero),
                TimeShape.Point, TimeSpan.FromTicks(10L));
        }

        private static ObservationTime WithoutClock(long tick)
        {
            return new ObservationTime(null, false, 0L, tick, Disposition.Unavailable, default(DateTimeOffset),
                default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(10L));
        }

        //◆ BoundInference:
        //◆   From:       The scripted origin handoff.
        //◆   Warrants:   Its own row and durable terminal basis, plus declared Evidence degradation if no prefix was
        //◆               bound.
        private static HandoffFact Handoff(string terminalFactId, RecordPrefix evidence)
        {
            return new HandoffFact("handoff-7",
                terminalFactId == null ? null : new TerminalBasis(BasisKind.Command, terminalFactId),
                ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, null, evidence,
                evidence == null ? RecordFault.Missing : RecordFault.None, Participant(HostPid, HostBirth),
                WithoutClock(7000L));
        }

        //◆ BoundInference:
        //◆   From:       A scripted handoff with its terminal basis, foreground cleanup and host chosen by the case.
        //◆   Warrants:   Nothing about Evidence: it discloses an unestablished Evidence end, which the release
        //◆               observer never reads.
        private static HandoffFact Handoff(TerminalBasis terminal, ObservedEffect foreground, ParticipantIdentity host)
        {
            return new HandoffFact("handoff-7", terminal, foreground, TerminalDeliveryStanding.Delivered, null, null,
                RecordFault.Unestablished, host, WithoutClock(7000L));
        }

        private static ParticipantIdentity Participant(int pid, long birth)
        {
            return new ParticipantIdentity(pid, new DateTimeOffset(birth, TimeSpan.Zero), "runtime-host");
        }

        //◆ BoundInference:
        //◆   From:       The scripted first terminal of the Commands extent.
        //◆   Warrants:   The terminal the Record's first-terminal rule latched, named by its Command basis.
        private static TerminalSnapshot Accepted(string terminalFactId)
        {
            return new TerminalSnapshot(terminalFactId, TerminalOutcome.Failed, 5L, 1L, WithoutClock(6000L),
                new TerminalBasis(BasisKind.Command, terminalFactId));
        }

        //◆ BoundInference:
        //◆   From:       The scripted absent occurrence and unreadable exit code.
        //◆   Warrants:   Unavailable independent facts, not a zero exit code.
        private static ProcessStanding Standing(ProcessRef process, ProcessState state)
        {
            return new ProcessStanding(process, state,
                new Measured<int>(state == ProcessState.Alive ? Disposition.Absent : Disposition.Unavailable, 0),
                WithoutClock(5000L), Found(5000L));
        }

        private static ActivationSnapshot Activated(ExecutionBinding binding)
        {
            return Activated(binding, Participant(HostPid, HostBirth));
        }

        private static ActivationSnapshot Activated(ExecutionBinding binding, ParticipantIdentity host)
        {
            return new ActivationSnapshot(binding, "invocation-7",
                new ExternalReferences("run-7", "test-7", "attempt-7"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false), null,
                new DeadlineCoordinates(4000L, "mega-clock-case", TimeSpan.FromMinutes(20)), host,
                new ParticipantIdentity(99, new DateTimeOffset(HostBirth, TimeSpan.Zero), "runner"),
                Found(4000L), 1L, "meaning-7");
        }
    }
}
