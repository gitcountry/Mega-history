# Startup checks and first-wave packets

Work material for the lead, derived from the frozen execution plan (`73f3a3a0…`, see [RESEARCH](RESEARCH.md)) as corrected by D35. It names no worker and starts nothing. When the owner authorizes the wave, the lead binds each packet's writable root, exact freeze and nonbuilder reviewer.

## Structural bootstrap: the first part of M0

D35 supersedes the plan's M0 import and re-verification of earlier rehearsal bodies (ValueDigest, ObservedOrder, FrameIngressQueue, PrivateHostLaunch, JobRules.Accept, the OwnedProcesses and AuthorityStore cases). This stage proves only:
- structure and access fences;
- fresh source and artifact binding;
- runner calibration;
- refusal of empty and owed selections.

Native authority, process, host, helper and domain cases stay owed until a fresh owner implementation proves them with real effects. The rest of M0 completes with the first wave: I3 child entries, and the inheritable-handle witness and owned-root deletion refusal in their owners. This is an honest substage, not a weaker product acceptance.

Run from the repository root in a console-attached Windows PowerShell, with fresh names each time:

| # | Check | Command | Expected |
|---|---|---|---|
| 1 | Whole guarded build | `& ./BuildVerification/Invoke-VerifiedBuild.ps1 -OutName out-boot1` | `PASS build provenance written`. `inventory.json` lists 130 projects; every compilation declares the 19 guard rules with no MEGA or AD0001 result; `owed.json` reports measured owed bodies, not completed behavior |
| 2 | Fresh source and artifact identity | compare `out-boot1/provenance.json` `workspace` hashes with the startup source freeze | every snapshotted source equals its freeze hash. Artifacts are this build's outputs, with no older output or receipt reused |
| 3 | Facility calibration, positive | `& ./BuildVerification/Invoke-Acceptance.ps1 -BuildName out-boot1 -Assemblies Mega.Tests.TestFacilities.Controls_TestTime -RunName boot-time1` | PASS: exactly the 4 calibration Facts executed and passed, with normal owned cleanup |
| 4 | Owned-Job inheritance calibration | `& ./BuildVerification/Calibrate-Inheritance.ps1 -RunName boot-inherit1` | `runs/boot-inherit1/results.md`: both rows pass. The listed handle is inherited, the unlisted one is not, the marker output is present and completion is normal |
| 5 | Empty selection refused | `& ./BuildVerification/Invoke-Acceptance.ps1 -BuildName out-boot1 -Assemblies Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions -RunName boot-empty1` | FAIL: empty scope (the assembly declares no Fact) |
| 6 | Reached owed product case refused | `& ./BuildVerification/Invoke-Acceptance.ps1 -BuildName out-boot1 -Assemblies Mega.Tests.SharedPrimitives.Calculates_MonotonicCuts -RunName boot-owed1` | FAIL: the 4 Timing Facts run and fail as owed; nothing reports a pass |

The earlier flat-bin probe scripts are not a supported command route for the current per-project outputs. A paired focused scratch build can exercise a shared permission rule with the unchanged guard.

A whole build and these controls are structural proof only. They cannot pass a native, durable or product claim while its body is owed.

## First-wave packets

All four packages author against frozen contracts; joined acceptance follows prerequisites.
- **Case intent:** each case home below holds its owed intent as specification; the packet does not restate it.
- **Writers and review:** one writer per shared State or protocol, and a nonbuilder reviews each coherent code-and-test freeze. Root gates the first authority and independent-launch mechanisms and M1.
- **Focused commands:**
  - `Invoke-VerifiedBuild.ps1 -OutName out-<unique> -Project <test csproj>`;
  - then `Invoke-Acceptance.ps1 -BuildName out-<unique> -Assemblies <assembly> -RunName <unique>`.
- **Exclusions:** `-ExcludeClasses` names a partition whose milestone is not yet due. It never hides a due owed case.

### A. Writer authority: critical path to M1

- **Owner:** `ProductionRealization/TestExecution/Enforces_SingleExecutionWriter/Leases_ExecutionWriteAuthority`: WriteAuthority, AuthorityLedger and AuthorityStore.
- **Contracts:** IExecutionAuthority, IAuthorityRead, IExecutionWriteTail, IAuthorityStore.
- **Unit partitions** (assembly `Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority`):
  - `Leases_ExecutionWriteAuthorityUnitTest`: protocol cases over a controlled store and time (G2).
  - `AuthorityStoreUnitTest`: native exclusion on an owned root with owned children (G3/G4; 14 owed Facts).
  - `AuthorityStoreOplockUnitTest`: the native tail under an oplock stall (G5; 4 owed Facts).
  - Proposed new `Assertion.Unit___AuthorityStoreEpoch.cs`: real epoch/fence persistence under interrupted or torn writes, a competing writer and restart. It is kept apart so the exclusion cases can be accepted without it.
- **Box partitions** (assembly `Mega.Tests.TestExecution.Enforces_SingleExecutionWriter`, through the public box factory, G8): ExecutionAuthority, AuthorityRead and ExecutionWriteTail.
- **Arrangements** (authored in the A1 freezes):
  - OwnedAuthorityRoot: a unique root under the run output, with a refused deletion reported;
  - AuthorityStoreChild: a compiled child entry (I3) inside the Controls_TestProcesses owned Job;
  - FileOpenOplock, now the neutral Controls_FileOplocks TestFacility shared with the M1 Pair.
- **Prerequisite:** MonotonicCut's owed methods (SharedPrimitives, below).
- **First join:** M1 with D.

### D. History and reached activation: authored alongside A

- **Owner:** `Maintains_ExecutionRecord/Commits_ExecutionHistory` (HistoryCommitter, HistoryFormat, HistoryStore), plus `ActivatesAndIndexes_Executions` only where the real activation/freeze path needs it.
- **Unit partitions:**
  - `Commits_ExecutionHistoryUnitTest`: closure scope and occurrence; a held IHistoryStore protocol (G2).
  - `HistoryStoreUnitTest`: lossless round trip on an owned root and the oplock stall (G3/G5).
  - `ActivationCatalogUnitTest` (1 owed Fact), `InvocationDiscoveryUnitTest` (2), `CatalogStoreUnitTest` and `ActivatesAndIndexes_ExecutionsUnitTest`.
- **Box partitions:**
  - `ExecutionActivationBoxTest` (3 owed Facts);
  - `ExecutionHistoryRecordBoxTest`, `ExecutionReadBoxTest`, `ExecutionRecoveryRecordBoxTest` and `EffectAuthorizationBoxTest`.
- **Prerequisites:** the SharedPrimitives helpers where reached, C's decisions in the real composition, and A accepted at the join.
- **First join, M1:** the actual ExecutionRecordBox factory composed with the actual SingleExecutionWriter authority, real decisions and the history/catalog stores. It must show:
  - activate/freeze, write, read, then restart and read;
  - closed or stale writer refusal and lost-reply settlement;
  - a predicted private-format change staying within its expected footprint.

  A scripted authority or privately seeded record cannot satisfy it.

### C. Pure decisions: first in the third author lane

- **Owners:** `Maintains_ExecutionRecord/Decides_CommandTransitions` (CommandStages) and `Decides_ContinuationAndExecutionOutcome` (Classification, TerminalElection). A distinct writer may own each.
- **Partitions:** `Decides_CommandTransitionsUnitTest` and `Decides_ContinuationAndExecutionOutcomeUnitTest`. Closed values (G1), independent literal expectations, no store, gate, clock or ambient service.
- **Case split:** the prefilled split of the 212 case list between the two units follows their responsibilities. The packet owner confirms it before writing assertions.
- **Join:** the actual HistoryCommitter at M1.

### B. Owned processes: after C in that lane, or a fourth lane if review and host capacity allow

- **Owner:** `Controls_OwnedProcesses/Holds_OwnedProcessHandles`: OwnedProcesses, OwnedProcessRegistry and NativeProcessHost.
- **Contracts:** IOwnedProcessControl, IOwnedProcessRead, IIndependentLaunch, IProcessHost.
- **Partitions** (assembly `Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles`):
  - **Controlled** (G2, over ScriptedProcessHost and UndeliveredTimerClock):
    - `OwnedProcessesUnitTest` (13);
    - `OwnedProcessOwnershipUnitTest` (19);
    - `OwnedProcessExitObservationUnitTest` (7);
    - `OwnedProcessBoundaryChallengesUnitTest` (3).
  - **Real Windows** (G4):
    - `NativeProcessHostUnitTest` (9);
    - `Holds_OwnedProcessHandlesUnitTest`: Create, Terminate, Intervene, LaunchIndependent and ReleaseExited.
  - **Calibration:** `OwnedChildSetupToolTest` (1) calibrates the child arrangement's cleanup claim.
  - **Box:** OwnedProcessControl and OwnedProcessRead.
- **Arrangements to author first:** OwnedChildSetup (a compiled child in the owned Job; the test project is WinExe for it) and ScriptedProcessHost. Both are owed shells now.
- **Prerequisites:** MonotonicCut, and calibration check 4 above.
- **First dependents (M3):** the private-runtime, Chrome and independent-worker launches, each a Pair in its caller box.

### SharedPrimitives helpers (P-0), beside A–D

- **MonotonicCut** (Lapsed, Remaining, End, ArmInterval) is owed and reached by every cut-reading body. `TimingUnitTest` holds its 4 owed Facts.
- **ValueDigest, ObservedOrder and ObservedDuration** are owed. Their homes are `IntegrityUnitTest`, `ObservationUnitTest` and `ObservedDurationUnitTest` (2 owed Facts). Author each fresh, with its own tests, before a consumer's acceptance relies on it.

### Integration lane

- **I1 executable shape and I2 copy loop:** the integration lane owns these from M0/M1. The I1 producer/parser vectors (four-position live bootstrap, the `mega-live-` endpoint grammar and the reserved `--mode=` tokens) are written together with their bodies; they stay plan intent until then.
- **I3 compiled test children:** the owed AuthorityStoreChild and OwnedChild shells above, extended later for the test-built host and worker children.
