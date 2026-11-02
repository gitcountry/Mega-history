//◆ Declares owed live command, release and exact boundary observations.
//◆ Best-known arts: public contract testing; causal concurrency controls.
//◇ Minimal sufficiency: Foreground cleanup is independent of media completion and needs no grant platform.
using System.Collections.Immutable;
using System.Threading;
using Xunit;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Controls_LiveExecution
{
    public sealed class RecordedRunControlTest
    {
        //◆ Establish valid activation and frozen policy, then exact retry and changed/foreign request twins.
        [Fact]
        public void Activate_RejectsConflictingOrForeignRequestsBeforeAnyEffect()
        {
            using (var world = new LiveExecutionArrangement("activate", "invocation-1"))
            {
                ProcessRef runnerA = world.Runner(4100);
                //◇ Both twins are valid overriding durations (ExecutionLifecycle's accepted profile is
                //◇ [20 s, 20 min]), so the only difference the owner can answer on is the changed meaning
                //◇ itself, not a rejected out-of-profile input.
                System.TimeSpan originalDuration = System.TimeSpan.FromMinutes(20);
                System.TimeSpan changedDuration = System.TimeSpan.FromMinutes(10);
                RunActivationRequest original = world.ActivationRequest(runnerA, originalDuration, 3);

                RunActivationAnswer activated = world.RunControl.Activate(original, world.ScriptStop,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                Assert.NotNull(activated.Binding);

                //◇ A successful activation legitimately starts capture (never session/effect work): snapshot
                //◇ calls here so the refusal twins below are checked for making no additional calls, not for a
                //◇ false zero baseline.
                //◇ Mutating calls only. An accepted activation also starts this owner's own autonomous pace,
                //◇ which READS the browser's boundary and diagnostics ledgers; those change nothing, and on
                //◇ this box's real clock their number is not something a case can pin down. Counting them as
                //◇ session work would make a read-only observation look like an effect.
                Assert.Equal(0, world.Sessions.MutatingCalls);
                Assert.Equal(0, world.Sessions.EstablishDispatchCount);
                Assert.Equal(0, world.Effects.PerformCalls);
                int sessionsAfterActivate = world.Sessions.MutatingCalls;
                int effectsAfterActivate = world.Effects.PerformCalls;
                int captureAfterActivate = world.Capture.Calls;

                //◇ Exact retry: bit-for-bit the same request answers Existing with the same binding, never a
                //◇ second activation.
                RunActivationAnswer retried = world.RunControl.Activate(original, world.ScriptStop,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Existing, retried.Status);
                Assert.Equal(activated.Binding.ExecutionId, retried.Binding.ExecutionId);
                Assert.Equal(activated.Binding.ActivationId, retried.Binding.ActivationId);

                //◇ Changed twin: the same invocation and runner, a valid but different authored duration, so the
                //◇ answer discriminates a changed meaning from accepted input and from an exact retry.
                RunActivationRequest changed = world.ActivationRequest(runnerA, changedDuration, 3);
                RunActivationAnswer conflicting = world.RunControl.Activate(changed, world.ScriptStop,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, conflicting.Status);
                Assert.Equal(RefusalExplanation.Conflict, conflicting.Refusal);

                //◇ Neither refusal twin caused any new effect: no session was touched or established, no
                //◇ browser effect performed and no further capture work started.
                Assert.Equal(sessionsAfterActivate, world.Sessions.MutatingCalls);
                Assert.Equal(0, world.Sessions.EstablishDispatchCount);
                Assert.Equal(effectsAfterActivate, world.Effects.PerformCalls);
                Assert.Equal(captureAfterActivate, world.Capture.Calls);
            }

            //◇ Foreign twin needs its own never-activated RunControl: this box's own first activation already
            //◇ retained above would otherwise answer a different invocation Conflict before Record is ever
            //◇ opened. A genuinely different activation recorded first under invocation-2's own execution
            //◇ identity disagrees with this fresh instance's first activation attempt for it.
            using (var foreignWorld = new LiveExecutionArrangement("activate-foreign", "invocation-2"))
            {
                foreignWorld.SeedForeignActivation();
                RunActivationRequest foreignInvocation = foreignWorld.ActivationRequest(foreignWorld.Runner(4100),
                    System.TimeSpan.FromMinutes(20), 3);
                RunActivationAnswer foreignAnswer = foreignWorld.RunControl.Activate(foreignInvocation,
                    foreignWorld.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, foreignAnswer.Status);
                Assert.Equal(RefusalExplanation.Foreign, foreignAnswer.Refusal);

                //◇ This attempt itself refused before ever reaching capture/session/effect work.
                Assert.Equal(0, foreignWorld.Sessions.MutatingCalls);
                Assert.Equal(0, foreignWorld.Effects.PerformCalls);
                Assert.Equal(0, foreignWorld.Capture.Calls);
            }
        }

        //◆ A calibrated effect probe observes the real public path; lost reply is not a fresh dispatch
        //◆ permission.
        [Fact]
        public void Execute_ProtectsBeforeDispatchAndNeverRepeatsUncertainEffects()
        {
            using (var world = new LiveExecutionArrangement("execute", "invocation-1"))
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);

                //◇ EnterText needs an actually established session first; this line reaches it over the exact
                //◇ same public path, asking the real Record for issuance before reporting Established.
                LineAnswer established = world.RunControl.Execute(
                    world.ExecuteLine("req-establish", world.EstablishSessionLine("line-0",
                        "https://example.test/login")),
                    CancellationToken.None);
                Assert.Equal(LineStatus.Passed, established.Status);
                Assert.Equal(1, world.Sessions.EstablishDispatchCount);

                ExecuteRequest request = world.ExecuteLine("req-1", world.Line("line-1", "LoginButton"));

                //◇ The probe genuinely asks the real Record for issuance before its dispatch; an exact re-ask of
                //◇ the same request after that fact is retained reads it back rather than asking the provider a
                //◇ second time.
                LineAnswer first = world.RunControl.Execute(request, CancellationToken.None);
                LineAnswer retry = world.RunControl.Execute(request, CancellationToken.None);

                Assert.Equal(1, world.Effects.PerformCalls);
                Assert.Equal(1, world.Effects.DispatchCount);

                //◇ An effect whose completion was never observed is not a pass: the answer stays Unestablished
                //◇ with no terminal and no durability claim, and the re-ask answers that same standing.
                Assert.Equal(LineStatus.Unestablished, first.Status);
                Assert.Null(first.Terminal);
                Assert.Equal(TerminalPersistence.NotApplicable, first.Persistence);
                Assert.Equal(first.Status, retry.Status);
                Assert.Equal(LineStatus.Unestablished, retry.Status);

                //◇ And the record holds exactly one uncertainty fact for it, naming what was actually unknown:
                //◇ the dispatch was delivered, its completion was not observed, so the command stays Uncertain
                //◇ rather than being settled as a result.
                ImmutableArray<RecordedCommand> facts = world.ReadCommandFacts();
                var uncertain = new System.Collections.Generic.List<RecordedCommand>();
                for (int at = 0; at < facts.Length; at++)
                    if (facts[at].Kind == CommandFactKind.Uncertainty) uncertain.Add(facts[at]);
                Assert.Equal(1, uncertain.Count);
                Assert.NotNull(uncertain[0].Command);
                Assert.Equal(CommandStage.Uncertain, uncertain[0].Command.Stage);
                Assert.Equal(UncertaintyKind.CompletionUnobserved, uncertain[0].Command.Uncertainty);
                Assert.Null(uncertain[0].Command.Result);
                //◇ It is the issued attempt that stayed unknown, not an unissued one: the fact names the record's
                //◇ own issuance for this command.
                Assert.NotNull(uncertain[0].Command.Issuance);
                Assert.False(string.IsNullOrEmpty(uncertain[0].Command.Issuance.AttemptId));
            }
        }

        //◆ Retry the original observed cause rather than taking a later clock reading or inventing a new
        //◆ terminal.
        [Fact]
        public void End_PreservesOriginalTerminalFactsAcrossUncertainDurability()
        {
            //◇ This case owns timer delivery through the clock the box already takes, so the foreground retry is
            //◇ the pass that converges rather than racing the owner's own autonomous ending attempt. Readings and
            //◇ cuts stay real values of one controlled domain; the record's file append, read and close stay real.
            //◇ It therefore proves nothing about autonomous or native elapsed progress, which stays owed.
            var clock = new UndeliveredTimerClock();
            using (var world = new LiveExecutionArrangement("end", "invocation-1", clock))
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                int armedAfterActivate = clock.ArmedTimers;

                //◇ Armed after activation so the one lost acknowledgement lands on this ending's own first
                //◇ lifecycle append, not on the activation row.
                world.Commands.LoseNextLifecycleAcknowledgement();

                EndAnswer first = world.RunControl.End(world.EndRun("end-1"), CancellationToken.None);

                //◇ The owner asks for autonomous advance of its owed ending by re-enabling the ONE activity it
                //◇ already armed at activation, so no further timer appears here. An extra timer would be the
                //◇ defect: this owner must never run a second activity. Only delivery is withheld, so what
                //◇ follows is this caller's own pass, and the owed ending below is what witnesses resumption.
                Assert.Equal(armedAfterActivate, clock.ArmedTimers);

                //◇ The record really appended and accepted that row (its own Committed answer); only the
                //◇ acknowledgement was lost, so this owner may report no terminal it never saw acknowledged.
                Assert.True(world.Commands.LostAckDelivered);
                Assert.Equal(FactWriteStatus.Committed, world.Commands.TargetRealStatuses[0]);
                Assert.Equal(EndStatus.Owed, first.Status);
                Assert.Null(first.Terminal);
                Assert.True(first.ReleaseOwed);
                Assert.True(first.Blockers.Contains(ReleaseBlocker.TerminalOwed));
                Assert.True(first.Blockers.Contains(ReleaseBlocker.WritersOwed));

                //◇ A typed read of the real course shows which cause and latched terminal were durable already
                //◇ while the public answer stayed owed: visibility is not a prior acknowledgement.
                string causeIdentity = world.Commands.TargetIdentity;
                Assert.NotNull(causeIdentity);
                ImmutableArray<RecordedCommand> durableRows =
                    LiveExecutionArrangement.LifecycleRows(world.ReadCommandFacts(), causeIdentity);
                Assert.Equal(1, durableRows.Length);
                TerminalSnapshot durable = durableRows[0].Terminal;
                Assert.NotNull(durable);
                //◇ That latched terminal carries the ending cause's own observed time, not a later reading.
                Assert.NotNull(durableRows[0].Lifecycle);
                Assert.Equal(durableRows[0].Lifecycle.Observed.ReceiptTick, durable.Observed.ReceiptTick);
                Assert.Equal(durableRows[0].Lifecycle.Observed.ClockDomain, durable.Observed.ClockDomain);

                //◇ A later reading must not be able to replace the original terminal's own tick; timer
                //◇ delivery stays withheld.
                clock.Advance(System.TimeSpan.FromSeconds(5));

                //◇ The retry re-submits that same frozen fact, so the record converges on the same bytes.
                EndAnswer retry = world.RunControl.End(world.EndRun("end-2"), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, retry.Status);
                Assert.NotNull(retry.Terminal);
                Assert.Equal(durable.Identity, retry.Terminal.Identity);
                Assert.Equal(durable.Revision, retry.Terminal.Revision);
                Assert.Equal(durable.Outcome, retry.Terminal.Outcome);
                //◇ SourceKnown is false here, so SourceTick equality would prove nothing; assert that honest
                //◇ absence instead.
                Assert.False(durable.Observed.SourceKnown);
                Assert.False(retry.Terminal.Observed.SourceKnown);
                Assert.Equal(durable.Observed.ReceiptTick, retry.Terminal.Observed.ReceiptTick);
                Assert.Equal(durable.Observed.ClockDomain, retry.Terminal.Observed.ClockDomain);

                //◇ No additional physical append of that same fact: every later real answer for this exact
                //◇ identity is the record's own Existing, and the course still holds exactly one such row. The
                //◇ sealing and handoff rows this ending legitimately adds are other identities.
                ImmutableArray<FactWriteStatus> real = world.Commands.TargetRealStatuses;
                Assert.True(real.Length >= 2);
                for (int at = 1; at < real.Length; at++) Assert.Equal(FactWriteStatus.Existing, real[at]);
                Assert.Equal(1,
                    LiveExecutionArrangement.LifecycleRows(world.ReadCommandFacts(), causeIdentity).Length);

                //◇ Healthy progress, not two equal answers: name the exact remaining blockers before the bare
                //◇ boolean, since ReleaseOwed alone gives no cause.
                Assert.True(retry.Blockers.Length == 0,
                    "retry did not release; blockers=[" + string.Join(", ", retry.Blockers) + "]");
                Assert.False(retry.ReleaseOwed);
                ReleaseAnswer released = world.RunControl.AwaitRelease(
                    new AwaitReleaseRequest(world.Binding, retry.Terminal.Identity, world.Cut()),
                    CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
            }
        }

        //◆ Released needs foreground source/browser/deadline/record custody ended; video may still be pending.
        [Fact]
        public void AwaitRelease_WaitsForNativeCustodyButNotQueuedMedia()
        {
            using (var world = new LiveExecutionArrangement("await-release", "invocation-1"))
            {
                //◇ Queued durable work stays Busy for the whole case: the kick admits nothing and settles
                //◇ nothing, which is the standing of media still pending. Release must not wait for it.
                world.Kick.Standing = KickStatus.Busy;
                //◇ Real owned native custody held open: this is the foreground join release DOES wait for.
                world.Processes.OweRetirementUntilReleased();

                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);

                EndAnswer ended = world.RunControl.End(world.EndRun("end-1"), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                Assert.NotNull(ended.Terminal);
                Assert.True(ended.ReleaseOwed);
                //◇ The owed join is named as the native cleanup it actually is, and the record course cannot be
                //◇ claimed closed over it.
                Assert.True(ended.Blockers.Contains(ReleaseBlocker.CleanupNotObserved));
                Assert.True(ended.Blockers.Contains(ReleaseBlocker.RecordCloseOwed));
                Assert.True(world.Processes.RetireCalls > 0);

                ReleaseAnswer owed = world.RunControl.AwaitRelease(
                    new AwaitReleaseRequest(world.Binding, ended.Terminal.Identity, world.Cut()),
                    CancellationToken.None);
                Assert.NotEqual(ReleaseStatus.Released, owed.Status);
                Assert.True(owed.Blockers.Contains(ReleaseBlocker.CleanupNotObserved));
                //◇ Nothing was sealed while that custody was open.
                Assert.Equal(0, world.Commands.BoundHandoffCount);

                //◇ Only the native custody ends. The queued work is still Busy and no media completed.
                world.Processes.ReleaseRetirement();

                ReleaseAnswer released = world.RunControl.AwaitRelease(
                    new AwaitReleaseRequest(world.Binding, ended.Terminal.Identity, world.Cut()),
                    CancellationToken.None);

                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                //◇ Release happened with the handed-over work still unadmitted, so it waited for the foreground
                //◇ join and not for the queue; the kick really was attempted and really answered Busy.
                Assert.Equal(KickStatus.Busy, world.Kick.Standing);
                Assert.True(world.Kick.Calls > 0);
                Assert.Equal(1, world.Commands.BoundHandoffCount);
            }
        }

        //◆ Hold then release an actual collaborator boundary and observe owned ending progress without invoking
        //◆ End again.
        [Fact]
        public void Release_ProgressesAutonomouslyWithoutAnotherPublicCall()
        {
            //◇ Real system clock: LifecycleProgress's own timer must actually fire on its own, not be withheld.
            using (var world = new LiveExecutionArrangement("release", "invocation-1"))
            {
                //◇ This case races a real autonomous pass, so its own records are kept if anything below
                //◇  fails, and only then: cleared at the end once every assertion held. Cleanup of the owners
                //◇  themselves is unaffected and still joined.
                world.RetainRecordsForDiagnosis = true;
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);

                //◇ Name the exact collaborator debt this pass cannot clear on its own.
                world.Sessions.OweNextRetirement();

                EndAnswer first = world.RunControl.End(world.EndRun("end-1"), CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, first.Status);
                Assert.True(first.ReleaseOwed);
                Assert.True(first.Blockers.Contains(ReleaseBlocker.BrowserOwed));
                Assert.True(world.Sessions.OwedRetirementDelivered);
                string causeIdentity = first.Terminal.Basis.FactId;

                //◇ No further public End/Execute/AwaitRelease/Retire call below: only a bounded read-only
                //◇ origin probe observes whether the owner's own autonomous pass actually released.
                //◇ The probe is two reads of a file the owner is still appending to: it takes the Commands
                //◇  prefix first and only then opens denying writers. WriterExcluded alone is therefore a
                //◇  reachable intermediate, not the fact under test. The owner closes that file only after the
                //◇  handoff is bound, so a WriterExcluded answer whose scan found no handoff means the prefix
                //◇  was frozen before that row, not that a record was left unhanded. The release this case
                //◇  claims is the whole conjunction, so that is what ends the wait.
                ReleaseRead released = null;
                ReleaseRead frozenBeforeHandoff = null;
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    released = world.ObserveReleasedHandoff();
                    if (released.Status == ReleaseReadStatus.WriterExcluded
                        && released.Fault == RecordFault.None && released.Handoff != null) break;
                    if (released.Status == ReleaseReadStatus.WriterExcluded
                        && released.Fault == RecordFault.PrerequisiteMissing && frozenBeforeHandoff == null)
                        frozenBeforeHandoff = released;
                    System.Threading.Thread.Sleep(50);
                }

                Assert.NotNull(released);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.Equal(RecordFault.None, released.Fault);
                Assert.NotNull(released.Handoff);
                Assert.Equal(BasisKind.Lifecycle, released.Handoff.Terminal.Kind);
                Assert.Equal(causeIdentity, released.Handoff.Terminal.FactId);
                //◇ If an intermediate was seen, name its actual cause from the reader's own prefix rather than
                //◇  leaving it as an unexplained flake: the released answer scanned strictly further, which is
                //◇  the handoff row the earlier prefix stopped short of.
                if (frozenBeforeHandoff != null)
                {
                    Assert.NotNull(frozenBeforeHandoff.Commands);
                    Assert.NotNull(released.Commands);
                    Assert.True(released.Commands.End > frozenBeforeHandoff.Commands.End,
                        "a PrerequisiteMissing probe was not explained by a shorter frozen prefix: earlier end="
                        + frozenBeforeHandoff.Commands.End + ", released end=" + released.Commands.End);
                }
                //◇ The named port really did retire a second time; the first Owed was not left unused.
                Assert.True(world.Sessions.RetireBrowserCalls >= 2);
                //◇ Every assertion held, so the owned records need not be kept for inspection.
                world.RetainRecordsForDiagnosis = false;
            }
        }

        //◆ PID-only disappearance, transport loss, auxiliary exits and own closure are not the same
        //◆ observation.
        [Fact]
        public void ObserveBoundary_PreservesExactBirthSessionOwnCloseAndUnknownLoss()
        {
            using (var world = new LiveExecutionArrangement("observe-boundary", "invocation-1"))
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);

                //◇ Five observations that must not collapse into one another: a runner present only as an
                //◇ absent PID, a lost Chrome control transport, an auxiliary member exit, this owner's own
                //◇ observed stop, and a loss whose nature is explicitly unknown. Each carries its own exact
                //◇ birth identity (pid AND start time), and each is a real append to the real record course.
                ObservationTime seen = world.Observation.ReadClock().Observed;
                Assert.Equal(ObservationAnswer.Recorded, world.RunControl.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", world.Binding, BoundaryKind.Runner,
                        BoundaryObservationKind.ProcessNotPresent, world.Runner(4100), seen),
                    CancellationToken.None));
                Assert.Equal(ObservationAnswer.Recorded, world.RunControl.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", world.Binding, BoundaryKind.Chrome,
                        BoundaryObservationKind.Disconnected, world.Runner(4201), seen),
                    CancellationToken.None));
                Assert.Equal(ObservationAnswer.Recorded, world.RunControl.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", world.Binding, BoundaryKind.PageLifecycle,
                        BoundaryObservationKind.ProcessExitObserved, world.Runner(4202), seen),
                    CancellationToken.None));
                Assert.Equal(ObservationAnswer.Recorded, world.RunControl.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", world.Binding, BoundaryKind.PageLifecycle,
                        BoundaryObservationKind.StopObserved, world.Runner(4203), seen),
                    CancellationToken.None));
                Assert.Equal(ObservationAnswer.Recorded, world.RunControl.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1", world.Binding, BoundaryKind.RuntimeHost,
                        BoundaryObservationKind.Unknown, world.Runner(4204), seen),
                    CancellationToken.None));

                //◇ A foreign execution's binding is not this execution's observation: it is refused outright,
                //◇ before any append. The owner discriminates on the actual binding, not on a request label.
                Assert.Equal(ObservationAnswer.Ignored, world.RunControl.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1",
                        new ExecutionBinding(world.Root, "exec-foreign", "activation-foreign"),
                        BoundaryKind.Runner, BoundaryObservationKind.ProcessNotPresent, world.Runner(4100),
                        seen),
                    CancellationToken.None));

                //◇ Read the real course back through the public typed reader: five distinct durable rows, each
                //◇ keeping the exact participant birth identity it was given, and none merged with another.
                ImmutableArray<RecordedCommand> facts = world.ReadCommandFacts();
                var observed = new System.Collections.Generic.List<LifecycleFact>();
                for (int at = 0; at < facts.Length; at++)
                    if (facts[at].Kind == CommandFactKind.Lifecycle && facts[at].Lifecycle != null
                        && facts[at].Lifecycle.Kind == LifecycleFactKind.BoundaryObservation)
                        observed.Add(facts[at].Lifecycle);

                Assert.Equal(5, observed.Count);
                Assert.Equal(5, new System.Collections.Generic.HashSet<string>(
                    observed.ConvertAll(each => each.Identity)).Count);
                //◇ Every row names a participant, with the pid AND the start time it was born with: a pid alone
                //◇ would make two generations of one pid the same observation.
                for (int at = 0; at < observed.Count; at++)
                {
                    Assert.NotNull(observed[at].Participant);
                    Assert.Equal(world.Moment(1), observed[at].Participant.StartTime);
                }
                var pids = new System.Collections.Generic.List<int>();
                for (int at = 0; at < observed.Count; at++) pids.Add(observed[at].Participant.Pid);
                Assert.Contains(4100, pids);
                Assert.Contains(4201, pids);
                Assert.Contains(4202, pids);
                Assert.Contains(4203, pids);
                Assert.Contains(4204, pids);
                //◇ None of these observations elected an outcome or claimed a cause of its own.
                for (int at = 0; at < observed.Count; at++) Assert.Null(observed[at].Command);
            }
        }

        //◆ The real response path is first-answer-wins and cannot wait for blocked dispatch or record calls.
        //◆ Known terminal durability stays distinct from a merely proposed or undeliverable answer.
        [Fact]
        public void AnswerTimeout_IsFirstAnswerWinsWithoutWaitingForBlockedDispatchOrRecordIo()
        {
            //◇ A delivering controlled clock: this case needs the deadline's own callback to actually run, so
            //◇ it uses the neutral facility clock that fires what it arms rather than withholding it. The
            //◇ record's append, read and close stay real; only the clock and the collaborator ports are local.
            var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
            using (var world = new LiveExecutionArrangement("answer-timeout", "invocation-1", clock))
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                Assert.False(world.ScriptStop.Answered.IsSet);

                //◇ Hold every lifecycle append inside the record port. The ending pass this lapse requests
                //◇ cannot get past it, so anything the runner is told must have been told without waiting.
                world.Commands.Held.Reset();

                //◇ Lapse the original execution deadline on another thread, because the held append will stop
                //◇ that thread inside the owner's own ending pass.
                var lapsing = System.Threading.Tasks.Task.Run(
                    () => clock.Advance(System.TimeSpan.FromMinutes(20)));

                //◇ First answer wins: the runner is answered while every lifecycle append is still held, so the
                //◇ ending this lapse requested cannot have completed, and the owed durable work has not been
                //◇ dispatched at all. Neither is a precondition of answering.
                Assert.True(world.ScriptStop.Answered.Wait(System.TimeSpan.FromSeconds(10)));
                ScriptStopRequest notice = Assert.Single(world.ScriptStop.Requests);
                Assert.Equal(0, world.Kick.Calls);
                Assert.Equal(0, world.Commands.BoundHandoffCount);

                //◇ It carries this execution's own identity, the lapse observation it was given, and the
                //◇ terminal durability actually known at the lapse, which is none: a proposed or unacknowledged
                //◇ terminal is reported Unconfirmed and never as a durable one.
                Assert.Equal(world.Binding.ExecutionId, notice.Binding.ExecutionId);
                Assert.Equal("invocation-1", notice.RequestId);
                Assert.NotNull(notice.Notice);
                Assert.NotNull(notice.Notice.Lapsed);
                Assert.Equal(TerminalPersistence.Unconfirmed, notice.Notice.Persistence);
                Assert.Null(notice.Notice.Terminal);

                //◇ Release the record and let the owner finish. The runner is never answered a second time,
                //◇ however many further ending passes this owner then runs.
                world.Commands.Held.Set();
                Assert.True(lapsing.Wait(System.TimeSpan.FromSeconds(30)));
                clock.Advance(System.TimeSpan.FromSeconds(1));
                world.RunControl.AwaitRelease(
                    new AwaitReleaseRequest(world.Binding, null, world.Cut()), CancellationToken.None);

                Assert.Single(world.ScriptStop.Requests);
            }
        }

    }
}
