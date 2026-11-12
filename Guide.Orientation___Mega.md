# Mega

> Development integration candidate. Focused desktop proofs exist; final release and laptop acceptance are still open.

Mega is a Windows browser automation and evidence system for supported Chrome test instructions. [Contract.Behavior___Product.md](Contract.Behavior___Product.md) is the approved behavior.

The implementation includes browser automation, process ownership and recovery, background video encoding, structured execution evidence and public review reads. Selected desktop courses exercise real process loss, merged footage and GIGA business flows. This does not establish that every declared test passes, that all runtime profiles fit, or that the receiving laptop is accepted. [Origin](#origin) records historical provenance.

## Run the GIGA/Jenkins showcase

Use a short Windows checkout path. Clone both repositories through your normal Git authentication, then select the pinned GIGA checkout:

```powershell
git clone https://github.com/gitcountry/Mega C:\work\Mega
git clone https://github.com/gitcountry/GIGA C:\work\GIGA
git -C C:\work\GIGA checkout 9213177f4e096bd604d2dab1864c7af5d51f0516
Set-Location C:\work\Mega
powershell -NoProfile -File .\BuildVerification\Initialize-GigaJenkinsDemo.ps1 -GigaRoot C:\work\GIGA -PrepareDependencies
```

For existing checkouts, pull Mega's published default branch instead of cloning it again. Git and the .NET Framework 4.7.2 targeting pack must already be available. Explicit `-PrepareDependencies` downloads missing portable tools and warms the package cache; it does not install a service or change global environment settings. The guarded build uses the pinned SDK, not whichever SDK happens to be on PATH.

On a managed laptop, Windows PowerShell follows the company execution policy. Check the effective policy with `Get-ExecutionPolicy -List` in Windows PowerShell 5.1. If the initial script or one of its child scripts is blocked, capture the policy output and error. On a managed laptop, use the company-approved script route. [PowerShell execution policies](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_execution_policies?view=powershell-5.1)

The default showcase schedules three repetitions of the real passing and missing-confirmation GIGA scenarios: six sequential executions, with distinct Jenkins labels, workspaces and runner processes. These are repeats of two scenarios, not six scenarios or a three-runner concurrency proof. Each failed result links to its own video, public timeline, resource observations and raw evidence. A missing prerequisite must fail the showcase rather than count as the intended business failure.

Open the loopback Jenkins URL printed by the command. The controller remains available for one hour after the course; `-ServeSeconds` changes that finite viewing window. Use `-GigaRepeats 1` for one passing/failing pair. Retained evidence belongs to that invocation's reported directory.

A certificate warning for the optional Jenkins plugin update-site check can appear even when the local showcase works. Check the build result and the expected per-case evidence. A required tool download, controller startup, scenario or evidence failure is a setup or course failure and must be reported separately from the deliberate GIGA assertion failure.

For a failed GIGA build, open the URL on the build console line beginning `MEGA_GIGA_HUMAN`. In the archive browser, click the `giga-index.html` filename to open the evidence index. Jenkins's adjacent View action can display its HTML source.

If an operator clears a known obstruction after the worker has drained, use the configured runtime with `--mega-recover EXECUTION ACTIVATION` for the exact binding. Use [final wait](ProductionRealization/TestExecution/Runs_RuntimeCommands/Contract.Interface___RuntimeCommandLine.md#modes) on that same binding to check readiness. A successful kick establishes that a worker was admitted or was already active. A generic `FinalizeOwed` result does not identify an obstruction.

Final unchanged-candidate reviews, the combined media/process/performance and 18-invocation/three-runner courses, and actual laptop receiving remain separate acceptance gates. The small showcase does not replace them.

## Tune a staged run

Keep editable settings beside the stage folder. For a folder named `stage`, use `stage.evidence.settings` for evidence and `stage.fixture.settings` for fixture timing. Edits take effect on the next test. No rebuild is needed.

- In [evidence settings](ProductionRealization/TestExecutionEvidence/Resolves_EvidenceSettings/Validates_DeployedSettingsFile/Contract.Format___EvidenceSettingsFile.md), `frame-cadence-ms` is the sampling interval in milliseconds. `video-fps` is the playback frame rate of the encoded video. To request 1.5 seconds of footage after a qualifying failure, add `failure-tail-ms=1500` before `end`. Use 0 or omit the line to turn the tail off. The allowed range is 0 to 10000 milliseconds. A normal End can hold the browser open for the rest of the requested tail. The run deadline or an urgent stop can end capture sooner.
- To set the operation timeout for each of the first seven company Login steps, create this optional UTF-8 file. Use a whole number from 100 to 90000. The example sets 30 seconds. With the file absent, those steps use the usual operation timeout. The final toolbar readiness wait keeps its 60-second limit. An unreadable or malformed file refuses Begin before launching the host.

```text
MEGA-FIXTURE-SETTINGS-V1
login-step-timeout-ms=30000
release-timeout-ms=60000
end
```

The optional `release-timeout-ms` key sets the fixture budget for End and AwaitRelease together. It accepts 5000–600000 ms and defaults to 60000 ms. Begin freezes the value. The table End row shows the effective budget and its source. Direct End shows it when release is owed or the key is set. A known test outcome and confirmation of release are separate.

Review output shows the effective timeout on each reached line. For the configured Login steps, `timeoutSource` is the normalized line's authored ID. The staged settings file holds the configured value.

## Develop Mega

The current task supplies authorization and the exact workspace and starting freeze. Saved instructions and passing checks do not authorize implementation.

**How this repo differs:** the source program is the Blueprint — ownership paths, names and file roles, types, offered/required declarations, composition and project references. Join tests make selected semantic obligations executable; they do not replace the full contract. [Source comments](Guide.Rules___SourceAndTests.md#source-comments-specification-and-rationale) carry the binding rules or nonobvious rationale that the rest of the Blueprint cannot express.

Start here, then read only the relevant authorities:

| Need | Source |
|---|---|
| What Mega must do | [Contract.Behavior___Product.md](Contract.Behavior___Product.md), then the reached operation contracts and their specification in source |
| Where code belongs and what it may use | [Guide.Rules___SourceAndTests.md](Guide.Rules___SourceAndTests.md), source ownership/exclusions and actual project references |
| What a test may claim, share and run | [Test design standards](Guide.Procedure___ChangeProofAndReview.md#test-design-standards), the owed case intent in each test home and [behavior research](#research-inputs) |
| Why the necessary design is sufficient | Each file's header, per [Source comments](Guide.Rules___SourceAndTests.md#source-comments-specification-and-rationale), plus [Owner-specific review considerations](Guide.Procedure___ChangeProofAndReview.md#owner-specific-review-considerations) |
| How work advances and is reviewed | [Guide.Procedure___ChangeProofAndReview.md](Guide.Procedure___ChangeProofAndReview.md) |
| Actual local commands and proof limits | [Commands](Guide.Procedure___ChangeProofAndReview.md#commands) |

For an authorized owner-local code/regression change, follow [Guide.Procedure___ChangeProofAndReview.md](Guide.Procedure___ChangeProofAndReview.md) directly. For an independent coherent freeze or consequential contract/oracle change, use its [Review](Guide.Procedure___ChangeProofAndReview.md#review) section.

## Origin

This repository was formed on 2026-10-24 under owner decisions D34 and D35 ("the new rewrite should not carry over old Mega"). Its source is the manifest-bound, newly designed rebuild set at `D:/MT/mega-window-disclosure212` (612 inputs; manifest sha256 `bcd6be01…`). That set is the rebuild's fresh design, not the old Mega codebase. Nothing was taken from the old checkout, its history, configuration, outputs, corpora or test harness, and no earlier rehearsal body was imported.

| Class | Content | Treatment |
|---|---|---|
| Designed declarations | offered and required interfaces, closed values, component shells, composition (424 sources) | kept; comments brought to the CONVENTIONS rule with their words preserved |
| Structural boilerplate | inert value and observation constructors and getters, composition wiring including its one-clock checks | kept as the skeleton |
| Projects | 130 project files and their references | exact |
| Bodies made owed | the 5 production files whose design-set bodies worked: NativeProcessHost, OwnedProcesses, OwnedProcessRegistry, AuthorityStore, and the four MonotonicCut methods | signatures kept, bodies owed, private representation removed; their owner obligations kept as Constraints |
| Test bodies made owed | the 14 test files that executed cases or arrangements: Timing, the owned-process and authority-store units, their child, oplock and root setups and the process-host substitute | Fact identities and case notes kept; every Fact fails as owed |
| Purpose-built tooling | guard, `build.ps1`, `tools/`, shared targets, `global.json` | reviewed executable inputs; comment-only changes bound separately |
| Test facilities | TimeControl's neutral clock with its calibration, and ProcessControl's owned-Job launcher used by the acceptance runner | executable lines exact; comments follow the rule; executable infrastructure, not product proof |
| Guard specimen | `TestData/IllegalReach.cs`, never compiled | exact |
| Requirements | PRODUCT.md, now [Contract.Behavior___Product.md](Contract.Behavior___Product.md) | exact |
| Guidance | entry pages, conventions, checks, test standards, playbook, command route, two skills; new: this page, `DevelopmentPractice/RESEARCH.md`, `DevelopmentPractice/INITIAL-WORK.md`, `.gitignore` | edited for the clean start |
| Left out | candidate origin and evidence summaries, the old initial-work and regression pages, research snapshots (7 inputs) | research is linked by path and hash in [Research inputs](#research-inputs) below |

Later, [Research inputs](#research-inputs) replaced the research page, the playbook took over the startup and owner-local change guidance, and the independent-review skill stayed.

The design set's 409 owed production bodies became 436. The 27 added are the converted bodies above. The per-file classification, hashes, transformation scripts and comment dispositions are startup evidence kept outside the repository.

### Test-infrastructure provenance and exclusions

The owned-Job launcher was developed for the new verification route during design rehearsals, using standard Windows Job/process/handle mechanisms and lessons from prior launch failures. It is test containment only, with no legacy assembly/runtime dependency, Mega business implementation or old product fixture. Root inspected its code and compared the two legacy donors its earlier header cited (named in immutable design evidence): the largest identical code-line runs were only 3/4 lines of common imports/braces, not shared function bodies. This comparison is a provenance aid, not proof of independent authorship. Its fresh-root calibration remains required; old passes certify nothing here. Historical attribution stays in immutable design evidence.

The earlier design's flat-bin boundary-probe scripts were excluded because they do not match current per-project outputs; originals remain outside as research. Guard source/rules and project references are unchanged. Neutral Facilities comments follow the same grammar as other verification sources, with executable lines unchanged. Git stores exact working-file bytes (`* -text`) so newline conversion cannot silently separate committed and checked identities. Use LF for newly authored text; preserved bytes need no cosmetic rewrite.

### Subsequent naming

The exact-input statements above describe bootstrap commit `bcdd95b8f8b451fd6f9015d5d5e58bbc1bd0c00e`.
The naming revision renamed `guard` to `ArchitectureChecks`, `tools` to `BuildVerification`,
`Support` to `SharedPrimitives`, and `Facilities` to `TestFacilities` (`TimeControl` to
`Controls_TestTime`, `ProcessControl` to `Controls_TestProcesses`). Responsibility paths and their
projects follow the current [rules](Guide.Rules___SourceAndTests.md#files-and-roots); Git retains the original formation inputs.
No production behavior or test oracle was imported or implemented by this naming revision.

Later, each Markdown page was given one job and a `Family.Role___Concept` name, as source files are. The orientation and `DevelopmentPractice/START.md` guidance moved here. `README.md`, `CLAUDE.md` and `AGENTS.md` keep the platform entry names and point here. `PRODUCT.md`, `COMMAND-LINE.md`, `JENKINS-EVIDENCE.md`, `FORMAT-JSON-V2.md` and `SETTINGS-FILE-V1.md` became the five `Contract.*` pages; `CONVENTIONS.md` and `CHECKS.md` became `Guide.Rules___SourceAndTests.md`; `BUILD-PLAYBOOK.md`, `DevelopmentPractice/COMMAND-ROUTE.md` and the review skill became `Guide.Procedure___ChangeProofAndReview.md`. No product promise changed with a name.

### Research inputs

Research informs an owner outside the repository; it is not a second Blueprint, a test selector or a preservation claim, and none of it is copied into the source. These inputs are immutable:

| Research | Location (sha256) | Use |
|---|---|---|
| Source-backed case design, 2026-10-21 | `D:/MT/mega-window-disclosure212/DevelopmentPractice/references/test-case-design-20261021.json` (`de53aee9…`) | requirement and high-risk-clause reasoning, proposed healthy/adverse cases, donor citations, GIGA/kill route distinctions |
| Later case corrections | `D:/MT/mega-window-disclosure212/CASE-DELTAS.md` (`ce97a282…`) | changed case semantics and renamed or split subjects |
| Company-profile evidence, 2026-10-23 | `D:/MT/mega-window-disclosure212/DevelopmentPractice/references/company-profile-evidence-20261023.md` (`21c3ae6a…`) | runner entry and commissioning work only |
| Frozen execution plan | `D:/MT/design-knowledge/subjects/mega/rebuild/EXECUTION-BASELINE-FROZEN-V1-20261024.md` (`73f3a3a0…`) | packages, milestones M0–M8, arrangement groups G1–G11 |
| Startup decisions | `D:/MT/design-knowledge/subjects/mega/DECISIONS.md` (D34, D35) and `.../rebuild/amendments/NO-CARRYOVER-STARTUP-20261024.md` | the clean start and its limits |
| Earlier rehearsal bodies and tests | the design set above and the rehearsal roots it cites | causal conditions and expectations only |
| Legacy Mega checkout | preserved read-only by the lead (Mega-legacy) | past faults and their causal conditions |

Use the case design's `families` to find relevant observations and their `donor`/`unadjudicated_sources`. Its historical UNBOUND label does not mean a file has no proposed owner. Current source declarations settle renamed or split subjects, and CASE-DELTAS records later corrections. Do not update the snapshot's old role vocabulary to make it look current.

The research holds 314 unique legacy references across 24 groups that are not yet fully adjudicated; it does not prove exhaustive preservation. The donors stay read-only and available until their cases are adjudicated in the new owner. If a cited donor is unavailable, report the missing evidence before accepting that owner's preservation claim. [Guide.Procedure___ChangeProofAndReview.md](Guide.Procedure___ChangeProofAndReview.md) owns, once, the duties for actually using this material (rebuild rather than import, GIGA/kill-claim composition); it is not restated here.
