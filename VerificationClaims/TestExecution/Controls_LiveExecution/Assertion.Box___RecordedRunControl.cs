//◆ Scope: Checks live box admission, recorded observations, foreground release and prevention of uncertain replay.
using System;
using System.Collections.Immutable;
using System.Linq;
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
        //◆ BoundInference:
        //◆   From:       Identical, changed and foreign activation twins on the live box.
        //◆   Warrants:   Exact retry and the distinct refusal gates before additional effect work.
        [Fact]
        public void Activate_RejectsConflictingOrForeignRequestsBeforeAnyEffect()
        {
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("activate", "invocation-1"), world =>
            {
                ProcessRef runnerA = world.Runner(4100);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use valid duration overrides on both sides.
                //◇   Because:    A refusal must discriminate changed meaning rather than an out-of-range override.
                System.TimeSpan originalDuration = System.TimeSpan.FromMinutes(20);
                System.TimeSpan changedDuration = System.TimeSpan.FromMinutes(10);
                RunActivationRequest original = world.ActivationRequest(runnerA, originalDuration, 3);

                RunActivationAnswer activated = world.RunControl.Activate(original, world.ScriptStop,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                Assert.NotNull(activated.Binding);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Snapshot mutating calls after successful activation.
                //◇   Because:    Activation legitimately starts capture without producing session or browser effects.
                Assert.Equal(0, world.Sessions.MutatingCalls);
                Assert.Equal(0, world.Sessions.EstablishDispatchCount);
                Assert.Equal(0, world.Effects.PerformCalls);
                int sessionsAfterActivate = world.Sessions.MutatingCalls;
                int effectsAfterActivate = world.Effects.PerformCalls;
                int captureAfterActivate = world.Capture.Calls;

                RunActivationAnswer retried = world.RunControl.Activate(original, world.ScriptStop,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Existing, retried.Status);
                Assert.Equal(activated.Binding.ExecutionId, retried.Binding.ExecutionId);
                Assert.Equal(activated.Binding.ActivationId, retried.Binding.ActivationId);

                RunActivationRequest changed = world.ActivationRequest(runnerA, changedDuration, 3);
                RunActivationAnswer conflicting = world.RunControl.Activate(changed, world.ScriptStop,
                    CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, conflicting.Status);
                Assert.Equal(RefusalExplanation.Conflict, conflicting.Refusal);

                Assert.Equal(sessionsAfterActivate, world.Sessions.MutatingCalls);
                Assert.Equal(0, world.Sessions.EstablishDispatchCount);
                Assert.Equal(effectsAfterActivate, world.Effects.PerformCalls);
                Assert.Equal(captureAfterActivate, world.Capture.Calls);
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use a never-activated box for the foreign twin.
            //◇   Because:    An already activated box would conflict before the real Record sees its foreign header.
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("activate-foreign", "invocation-2"),
                foreignWorld =>
            {
                foreignWorld.SeedForeignActivation();
                RunActivationRequest foreignInvocation = foreignWorld.ActivationRequest(foreignWorld.Runner(4100),
                    System.TimeSpan.FromMinutes(20), 3);
                RunActivationAnswer foreignAnswer = foreignWorld.RunControl.Activate(foreignInvocation,
                    foreignWorld.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Refused, foreignAnswer.Status);
                Assert.Equal(RefusalExplanation.Foreign, foreignAnswer.Refusal);

                Assert.Equal(0, foreignWorld.Sessions.MutatingCalls);
                Assert.Equal(0, foreignWorld.Effects.PerformCalls);
                Assert.Equal(0, foreignWorld.Capture.Calls);
            });
        }

        //◆ BoundInference:
        //◆   From:       A real issuance gate and a scripted effect reply loss.
        //◆   Warrants:   The same public request retains one issuance and reports its original uncertainty.
        //◆   LeavesOpen: Native effect execution.
        [Fact]
        public void Execute_ProtectsBeforeDispatchAndNeverRepeatsUncertainEffects()
        {
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("execute", "invocation-1"), world =>
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);

                //◆ Precondition: Establish a session through the public path with real Record issuance.
                LineAnswer established = world.RunControl.Execute(
                    world.ExecuteLine("req-establish", world.EstablishSessionLine("line-0",
                        "https://example.test/login")),
                    CancellationToken.None);
                Assert.Equal(LineStatus.Passed, established.Status);
                Assert.Equal(1, world.Sessions.EstablishDispatchCount);

                ExecuteRequest request = world.ExecuteLine("req-1", world.Line("line-1", "LoginButton"));

                LineAnswer first = world.RunControl.Execute(request, CancellationToken.None);
                LineAnswer retry = world.RunControl.Execute(request, CancellationToken.None);

                Assert.Equal(1, world.Effects.PerformCalls);
                Assert.Equal(1, world.Effects.DispatchCount);

                Assert.Equal(LineStatus.Unestablished, first.Status);
                Assert.Null(first.Terminal);
                Assert.Equal(TerminalPersistence.NotApplicable, first.Persistence);
                Assert.Equal(first.Status, retry.Status);
                Assert.Equal(LineStatus.Unestablished, retry.Status);

                //◆ BoundInference:
                //◆   From:       The real uncertainty row.
                //◆   Warrants:   The issued operation's scripted delivery and unobserved completion remain distinct.
                ImmutableArray<RecordedCommand> facts = world.ReadCommandFacts();
                var uncertain = new System.Collections.Generic.List<RecordedCommand>();
                for (int at = 0; at < facts.Length; at++)
                    if (facts[at].Kind == CommandFactKind.Uncertainty) uncertain.Add(facts[at]);
                Assert.Equal(1, uncertain.Count);
                Assert.NotNull(uncertain[0].Command);
                Assert.Equal(CommandStage.Uncertain, uncertain[0].Command.Stage);
                Assert.Equal(UncertaintyKind.CompletionUnobserved, uncertain[0].Command.Uncertainty);
                Assert.Null(uncertain[0].Command.Result);
                Assert.NotNull(uncertain[0].Command.Issuance);
                Assert.False(string.IsNullOrEmpty(uncertain[0].Command.Issuance.AttemptId));
            });
        }

        //◆ BoundInference:
        //◆   From:       Typed lines that declare a browser request on an intent other than ActivateTarget, run
        //◆               through the live box against the real Record: one under a fresh request id, one reusing the
        //◆               id of an established session line.
        //◆   Warrants:   Each is refused before replay and admission: no command fact, session or effect work, and the
        //◆               reused id does not return its earlier answer. The valid lines around them still run and the
        //◆               valid id still answers its exact retry.
        [Fact]
        public void Execute_RefusesARequestDeclarationOnAnotherIntent_BeforeReplayOrAdmission()
        {
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("declared-elsewhere", "invocation-1"), world =>
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                var declared = new ExpectedRequest("POST", "https://example.test", "/api/save", 201,
                    System.TimeSpan.FromSeconds(2));

                LineAnswer fresh = world.RunControl.Execute(world.ExecuteLine("req-typed",
                    Declaring(world.Line("line-1", "LoginButton"), declared)), CancellationToken.None);
                Assert.Equal(LineStatus.Refused, fresh.Status);
                Assert.Equal(0, FactsOf(world.ReadCommandFacts(), "req-typed"));
                Assert.Equal(0, world.Sessions.MutatingCalls);
                Assert.Equal(0, world.Effects.PerformCalls);

                AuthoredLine establish = world.EstablishSessionLine("line-0", "https://example.test/login");
                LineAnswer established = world.RunControl.Execute(world.ExecuteLine("req-establish", establish),
                    CancellationToken.None);
                Assert.Equal(LineStatus.Passed, established.Status);
                Assert.Equal(1, world.Sessions.EstablishDispatchCount);
                int establishFacts = FactsOf(world.ReadCommandFacts(), "req-establish");
                Assert.True(establishFacts > 0, "the established session line left no command fact");

                LineAnswer reused = world.RunControl.Execute(world.ExecuteLine("req-establish",
                    Declaring(establish, declared)), CancellationToken.None);
                Assert.Equal(LineStatus.Refused, reused.Status);
                Assert.Equal(establishFacts, FactsOf(world.ReadCommandFacts(), "req-establish"));
                Assert.Equal(1, world.Sessions.EstablishDispatchCount);

                LineAnswer retried = world.RunControl.Execute(world.ExecuteLine("req-establish", establish),
                    CancellationToken.None);
                Assert.Equal(LineStatus.Passed, retried.Status);
                Assert.Equal(1, world.Sessions.EstablishDispatchCount);
                Assert.Equal(establishFacts, FactsOf(world.ReadCommandFacts(), "req-establish"));

                //◆ BoundInference:
                //◆   From:       The box's effect substitute, which answers every dispatched action with a lost
                //◆               reply.
                //◆   Warrants:   A valid activation after the refusals is admitted, dispatched once and answered
                //◆               from that reply, not refused. Passed progress is the session line and its retry.
                LineAnswer next = world.RunControl.Execute(world.ExecuteLine("req-1",
                    world.Line("line-1", "LoginButton")), CancellationToken.None);
                Assert.Equal(LineStatus.Unestablished, next.Status);
                Assert.Equal(1, world.Effects.PerformCalls);
                Assert.Equal(1, world.Effects.DispatchCount);
                Assert.True(FactsOf(world.ReadCommandFacts(), "req-1") > 0, "the next line was never admitted");
            });
        }

        //◆ BoundInference:
        //◆   From:       A typed activation through the live box against the real Record, with a valid body
        //◆               declaration and one protected value, whose own cells omit Close and carry a marked body
        //◆               cell in its place, and whose target carries a second marker.
        //◆   Warrants:   The real Record encoder wrote the target marker, so a recorded literal is visible in the
        //◆               Record bytes; the admitted cells are the declaration's own public form, and the body marker
        //◆               is absent from every Record byte.
        [Fact]
        public void Execute_RecordsADeclaredActivationsOwnPublicCells_AndNeverATypedBodyCellInTheRecordBytes()
        {
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("typed-body-cell", "invocation-1"), world =>
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                LineAnswer established = world.RunControl.Execute(
                    world.ExecuteLine("req-establish", world.EstablishSessionLine("line-0",
                        "https://example.test/login")),
                    CancellationToken.None);
                Assert.Equal(LineStatus.Passed, established.Status);

                const string Visible = "synthetic-visible-target";
                const string Hidden = "synthetic-protected-marker";
                var declared = new ExpectedRequest("POST", "https://example.test", "/api/save", 201,
                    System.TimeSpan.FromSeconds(2), ImmutableArray.Create("filters.status"));
                var typed = new AuthoredLine("line-1", 1, "ActivateTarget", CommandIntent.ActivateTarget,
                    WaitIntent.NotAWait, System.TimeSpan.FromSeconds(30), "#" + Visible, "",
                    ImmutableArray.Create("\"open\""), "group-A", "LoginPage",
                    ImmutableArray.Create("ActivateTarget", "#" + Visible, "expectRequest", "POST",
                        "https://example.test/api/save", "201", "filters.status=\"" + Hidden + "\""),
                    null, BrowserReadSelection.None, expectedRequest: declared);
                world.RunControl.Execute(world.ExecuteLine("req-typed", typed), CancellationToken.None);

                ProtectedCommandMeaning admitted = null;
                foreach (RecordedCommand each in world.ReadCommandFacts())
                    if (each.Command != null && each.Command.Admission != null
                        && each.Command.Admission.Reference.AdmissionId == "req-typed")
                        admitted = each.Command.Admission.Meaning;
                Assert.NotNull(admitted);
                Assert.Equal(new[] { "ActivateTarget", "#" + Visible, "expectRequest", "POST",
                    "https://example.test/api/save", "201", "2000", "filters.status=" + ExpectedRequest.WithheldValue },
                    admitted.OriginalFields.ToArray());
                Assert.True(world.RecordBytesContain(Visible), "the recorded target is not visible in the Record bytes");
                Assert.False(world.RecordBytesContain(Hidden), "the typed body cell reached the Record bytes");
            });
        }

        private static int FactsOf(ImmutableArray<RecordedCommand> facts, string requestId)
        {
            int found = 0;
            foreach (RecordedCommand each in facts)
                if (each.Command != null && each.Command.Admission != null
                    && each.Command.Admission.Reference.AdmissionId == requestId)
                    found++;
            return found;
        }

        private static AuthoredLine Declaring(AuthoredLine line, ExpectedRequest declared)
        {
            return new AuthoredLine(line.AuthoredId, line.Row, line.Command, line.Intent, line.WaitIntent,
                line.OperationTimeout, line.Target, line.ProtectedValue, line.ExpectedValues, line.Group, line.Page,
                line.OriginalFields, line.CollectionRowKey, line.ReadSelection, line.SingleObservationRequested,
                line.Match, line.Negated, line.ExpectedPatternFlags, declared);
        }

        //◆ BoundInference:
        //◆   From:       Typed read and retry after a withheld durable acknowledgement.
        //◆   Warrants:   The original cause and terminal survive a later retry without another physical append.
        [Fact]
        public void End_PreservesOriginalTerminalFactsAcrossUncertainDurability()
        {
            //◆ BoundInference:
            //◆   From:       This controlled foreground retry.
            //◆   Warrants:   Real record append, read and close with one clock domain.
            //◆   LeavesOpen: Autonomous timer delivery or native elapsed progress.
            var clock = new UndeliveredTimerClock();
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("end", "invocation-1", clock), world =>
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                int armedAfterActivate = clock.ArmedTimers;

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Arm the lost reply after activation.
                //◇   Because:    The ending's own lifecycle append, rather than the activation row, must lose its
                //◇               acknowledgement.
                world.Commands.LoseNextLifecycleAcknowledgement();

                EndAnswer first = world.RunControl.End(world.EndRun("end-1"), CancellationToken.None);

                //◆ Invariant:    The ending may re-enable the existing activity, but this clock leaves delivery to the
                //◆               case.
                Assert.Equal(armedAfterActivate, clock.ArmedTimers);

                Assert.True(world.Commands.LostAckDelivered);
                Assert.Equal(FactWriteStatus.Committed, world.Commands.TargetRealStatuses[0]);
                Assert.Equal(EndStatus.Owed, first.Status);
                Assert.Null(first.Terminal);
                Assert.True(first.ReleaseOwed);
                Assert.True(first.Blockers.Contains(ReleaseBlocker.TerminalOwed));
                Assert.True(first.Blockers.Contains(ReleaseBlocker.WritersOwed));

                //◆ BoundInference:
                //◆   From:       A typed read while the public answer stays owed.
                //◆   Warrants:   Durable cause and terminal.
                //◆   LeavesOpen: Receipt of the original acknowledgement.
                string causeIdentity = world.Commands.TargetIdentity;
                Assert.NotNull(causeIdentity);
                ImmutableArray<RecordedCommand> durableRows =
                    LiveExecutionArrangement.LifecycleRows(world.ReadCommandFacts(), causeIdentity);
                Assert.Equal(1, durableRows.Length);
                TerminalSnapshot durable = durableRows[0].Terminal;
                Assert.NotNull(durable);
                Assert.NotNull(durableRows[0].Lifecycle);
                Assert.Equal(durableRows[0].Lifecycle.Observed.ReceiptTick, durable.Observed.ReceiptTick);
                Assert.Equal(durableRows[0].Lifecycle.Observed.ClockDomain, durable.Observed.ClockDomain);

                clock.Advance(System.TimeSpan.FromSeconds(5));

                EndAnswer retry = world.RunControl.End(world.EndRun("end-2"), CancellationToken.None);

                Assert.Equal(EndStatus.TerminalReported, retry.Status);
                Assert.NotNull(retry.Terminal);
                Assert.Equal(durable.Identity, retry.Terminal.Identity);
                Assert.Equal(durable.Revision, retry.Terminal.Revision);
                Assert.Equal(durable.Outcome, retry.Terminal.Outcome);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert SourceKnown separately.
                //◇   Because:    The missing source tick carries no time for an equality check.
                Assert.False(durable.Observed.SourceKnown);
                Assert.False(retry.Terminal.Observed.SourceKnown);
                Assert.Equal(durable.Observed.ReceiptTick, retry.Terminal.Observed.ReceiptTick);
                Assert.Equal(durable.Observed.ClockDomain, retry.Terminal.Observed.ClockDomain);

                //◆ BoundInference:
                //◆   From:       Existing answers for the exact cause and one matching physical row.
                //◆   Warrants:   The retry converged. Sealing and handoff have different identities.
                ImmutableArray<FactWriteStatus> real = world.Commands.TargetRealStatuses;
                Assert.True(real.Length >= 2);
                for (int at = 1; at < real.Length; at++) Assert.Equal(FactWriteStatus.Existing, real[at]);
                Assert.Equal(1,
                    LiveExecutionArrangement.LifecycleRows(world.ReadCommandFacts(), causeIdentity).Length);

                Assert.True(retry.Blockers.Length == 0,
                    "retry did not release; blockers=[" + string.Join(", ", retry.Blockers) + "]");
                Assert.False(retry.ReleaseOwed);
                ReleaseAnswer released = world.RunControl.AwaitRelease(
                    new AwaitReleaseRequest(world.Binding, retry.Terminal.Identity, world.Cut()),
                    CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, released.Status);
            });
        }

        //◆ BoundInference:
        //◆   From:       Scripted retirement Owed then Retired, with kick held Busy.
        //◆   Warrants:   The live box waits for foreground retirement and can release with the kick unadmitted.
        //◆   LeavesOpen: Autonomous timer delivery, native process custody, actual queued video or the next
        //◆               runner test.
        [Fact]
        public void AwaitRelease_WaitsForNativeCustodyButNotQueuedMedia()
        {
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("await-release", "invocation-1"), world =>
            {
                world.Kick.Standing = KickStatus.Busy;
                world.Processes.OweRetirementUntilReleased();
                try
                {
                    RunActivationAnswer activated = world.RunControl.Activate(
                        world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                        world.ScriptStop, CancellationToken.None);
                    Assert.Equal(RunActivationStatus.Activated, activated.Status);

                    EndAnswer ended = world.RunControl.End(world.EndRun("end-1"), CancellationToken.None);
                    Assert.Equal(EndStatus.TerminalReported, ended.Status);
                    Assert.NotNull(ended.Terminal);
                    Assert.True(ended.ReleaseOwed);
                    Assert.True(ended.Blockers.Contains(ReleaseBlocker.CleanupNotObserved));
                    Assert.True(ended.Blockers.Contains(ReleaseBlocker.RecordCloseOwed));
                    Assert.True(world.Processes.RetireCalls > 0);

                    ReleaseAnswer owed = world.RunControl.AwaitRelease(
                        new AwaitReleaseRequest(world.Binding, ended.Terminal.Identity, world.Cut()),
                        CancellationToken.None);
                    Assert.NotEqual(ReleaseStatus.Released, owed.Status);
                    Assert.True(owed.Blockers.Contains(ReleaseBlocker.CleanupNotObserved));
                    Assert.Equal(0, world.Commands.BoundHandoffCount);

                    world.Processes.ReleaseRetirement();

                    ReleaseAnswer released = world.RunControl.AwaitRelease(
                        new AwaitReleaseRequest(world.Binding, ended.Terminal.Identity, world.Cut()),
                        CancellationToken.None);

                    Assert.Equal(ReleaseStatus.Released, released.Status);
                    Assert.Empty(released.Blockers);
                    //◆ BoundInference:
                    //◆   From:       One accepted handoff response and a Busy kick.
                    //◆   Warrants:   The case observed a real Record response and no admitted dispatch.
                    Assert.Equal(KickStatus.Busy, world.Kick.Standing);
                    Assert.True(world.Kick.Calls > 0);
                    Assert.Equal(1, world.Commands.BoundHandoffCount);
                }
                finally { world.Processes.ReleaseRetirement(); }
            });
        }

        //◆ BoundInference:
        //◆   From:       Autonomous release after one scripted Owed retirement reply.
        //◆   Warrants:   Owned ending progresses without another public run-control call.
        [Fact]
        public void Release_ProgressesAutonomouslyWithoutAnotherPublicCall()
        {
            //◆ Precondition: Use the system clock so the autonomous timer delivers its own wake.
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("release", "invocation-1",
                System.TimeProvider.System), world =>
            {
                //◆ Invariant:    Retain failure records without skipping owner cleanup.
                world.RetainRecordsForDiagnosis = true;
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);

                world.Sessions.OweNextRetirement();

                EndRequest ending = world.EndRun("end-1");
                EndAnswer first = world.RunControl.End(ending, CancellationToken.None);
                Assert.Equal(EndStatus.TerminalReported, first.Status);
                Assert.True(first.ReleaseOwed);
                Assert.True(first.Blockers.Contains(ReleaseBlocker.BrowserOwed));
                Assert.True(world.Sessions.OwedRetirementDelivered);
                string causeIdentity = first.Terminal.Basis.FactId;

                //◆ BoundInference:
                //◆   From:       A bounded probe finds both the handoff and writer exclusion.
                //◆   Warrants:   The autonomous pass reached release. Exclusion alone can follow a scan of a prefix
                //◆               that predates the handoff.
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
                //◆ BoundInference:
                //◆   From:       A prior writer-excluded probe without a handoff.
                //◆   Warrants:   Its prefix is shorter than the released probe's prefix.
                if (frozenBeforeHandoff != null)
                {
                    Assert.NotNull(frozenBeforeHandoff.Commands);
                    Assert.NotNull(released.Commands);
                    Assert.True(released.Commands.End > frozenBeforeHandoff.Commands.End,
                        "a PrerequisiteMissing probe was not explained by a shorter frozen prefix: earlier end="
                        + frozenBeforeHandoff.Commands.End + ", released end=" + released.Commands.End);
                }
                Assert.True(world.Sessions.RetireBrowserCalls >= 2);
                //◆ Invariant: The autonomous proof above is complete before a public cleanup rendezvous is asked.
                world.ObserveReleaseForCleanup(new AwaitReleaseRequest(world.Binding, first.Terminal.Identity,
                    ending.Cut));
                world.RetainRecordsForDiagnosis = false;
            });
        }

        //◆ BoundInference:
        //◆   From:       Five submitted boundary shapes in the real typed record.
        //◆   Warrants:   Distinct observations and participant birth identities without invented causal inference.
        [Fact]
        public void ObserveBoundary_PreservesParticipantBirthAndEachDistinctBoundaryObservation()
        {
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("observe-boundary", "invocation-1"), world =>
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);

                //◆ Invariant:    Keep PID absence, control loss, member exit, observed stop and unknown loss separate.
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

                Assert.Equal(ObservationAnswer.Ignored, world.RunControl.ObserveBoundary(
                    new BoundaryObservationRequest("invocation-1",
                        new ExecutionBinding(world.Root, "exec-foreign", "activation-foreign"),
                        BoundaryKind.Runner, BoundaryObservationKind.ProcessNotPresent, world.Runner(4100),
                        seen),
                    CancellationToken.None));

                ImmutableArray<RecordedCommand> facts = world.ReadCommandFacts();
                var observed = new System.Collections.Generic.List<LifecycleFact>();
                for (int at = 0; at < facts.Length; at++)
                    if (facts[at].Kind == CommandFactKind.Lifecycle && facts[at].Lifecycle != null
                        && facts[at].Lifecycle.Kind == LifecycleFactKind.BoundaryObservation)
                        observed.Add(facts[at].Lifecycle);

                Assert.Equal(5, observed.Count);
                Assert.Equal(5, new System.Collections.Generic.HashSet<string>(
                    observed.ConvertAll(each => each.Identity)).Count);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert both PID and start time.
                //◇   Because:    A PID alone can conflate separate births.
                for (int at = 0; at < observed.Count; at++)
                {
                    Assert.NotNull(observed[at].Participant);
                    Assert.Equal(world.Moment(1), observed[at].Participant.StartTime);
                }
                var expected = new[]
                {
                    Tuple.Create(4100, BoundaryKind.Runner, BoundaryObservationKind.ProcessNotPresent),
                    Tuple.Create(4201, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected),
                    Tuple.Create(4202, BoundaryKind.PageLifecycle, BoundaryObservationKind.ProcessExitObserved),
                    Tuple.Create(4203, BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved),
                    Tuple.Create(4204, BoundaryKind.RuntimeHost, BoundaryObservationKind.Unknown),
                };
                foreach (var row in expected)
                {
                    LifecycleFact fact = observed.Find(each => each.Participant.Pid == row.Item1);
                    Assert.NotNull(fact);
                    Assert.Equal(row.Item2, fact.Boundary);
                    Assert.Equal(row.Item3, fact.Observation);
                }
                for (int at = 0; at < observed.Count; at++) Assert.Null(observed[at].Command);
            });
        }

        //◆ BoundInference:
        //◆   From:       The scripted stop-port signal with lifecycle append forwarding closed.
        //◆   Warrants:   The notice carries the lapse and an unconfirmed terminal before any accepted handoff or kick.
        //◆   LeavesOpen: Whether an append was already waiting, runner receipt, competing dispatch or first-answer
        //◆               arbitration.
        [Fact]
        public void AnswerTimeout_RequestsTheStopBeforeTheHeldLifecycleAppendCanComplete()
        {
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use a controlled clock that delivers wakes.
            //◇   Because:    The real callback must reach the stop port while Record remains the genuine downstream
            //◇               append/read/close owner.
            var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
            LiveExecutionArrangement.Run(new LiveExecutionArrangement("answer-timeout", "invocation-1", clock), world =>
            {
                RunActivationAnswer activated = world.RunControl.Activate(
                    world.ActivationRequest(world.Runner(4100), System.TimeSpan.FromMinutes(20), 3),
                    world.ScriptStop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                Assert.False(world.ScriptStop.Answered.IsSet);

                //◆ Invariant:    Hold lifecycle forwarding to the real Record until the case releases it.
                world.Commands.Held.Reset();

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Advance time on a separate task.
                //◇   Because:    The ending pass it enables can reach the held append.
                var lapsing = System.Threading.Tasks.Task.Run(
                    () => clock.Advance(System.TimeSpan.FromMinutes(20)));
                Exception primary = null, cleanup = null;
                try
                {
                    //◆ BoundInference:
                    //◆   From:       The observed stop-port call before release of the append barrier.
                    //◆   Warrants:   The timeout path did not wait for a handoff or kick.
                    Assert.True(world.ScriptStop.Answered.Wait(System.TimeSpan.FromSeconds(10)));
                    ScriptStopRequest notice = Assert.Single(world.ScriptStop.Requests);
                    Assert.Equal(0, world.Kick.Calls);
                    Assert.Equal(0, world.Commands.BoundHandoffCount);

                    Assert.Equal(world.Binding.ExecutionId, notice.Binding.ExecutionId);
                    Assert.Equal("invocation-1", notice.InvocationId);
                    Assert.NotNull(notice.Notice);
                    Assert.NotNull(notice.Notice.Lapsed);
                    Assert.Equal(TerminalPersistence.Unconfirmed, notice.Notice.Persistence);
                    Assert.Null(notice.Notice.Terminal);
                }
                catch (Exception error) { primary = error; }
                finally
                {
                    world.Commands.Held.Set();
                    try { Assert.True(lapsing.Wait(System.TimeSpan.FromSeconds(30)), "the lapse caller did not join"); }
                    catch (Exception error) { cleanup = error; }
                    if (lapsing.IsCompleted && world.Commands.HoldFailure != null)
                        cleanup = cleanup == null ? world.Commands.HoldFailure
                            : new AggregateException(cleanup, world.Commands.HoldFailure);
                }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
                if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();

                //◆ BoundInference:
                //◆   From:       One recorded port call after later ending passes.
                //◆   Warrants:   The lifecycle did not request a second notice.
                //◆   LeavesOpen: Receipt of the requested notice by a runner.
                clock.Advance(System.TimeSpan.FromSeconds(1));
                ReleaseAnswer later = world.RunControl.AwaitRelease(
                    new AwaitReleaseRequest(world.Binding, null, world.Cut()), CancellationToken.None);
                Assert.Equal(ReleaseStatus.Released, later.Status);
                Assert.Single(world.ScriptStop.Requests);
            });
        }

    }
}
