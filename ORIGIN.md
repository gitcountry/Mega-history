# Origin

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
| Requirements | PRODUCT.md | exact |
| Guidance | entry pages, conventions, checks, test standards, playbook, command route, two skills; new: this page, `DevelopmentPractice/RESEARCH.md`, `DevelopmentPractice/INITIAL-WORK.md`, `.gitignore` | edited for the clean start |
| Left out | candidate origin and evidence summaries, the old initial-work and regression pages, research snapshots (7 inputs) | research is linked by path and hash in [Research inputs](#research-inputs) below |

The design set's 409 owed production bodies became 436. The 27 added are the converted bodies above. The per-file classification, hashes, transformation scripts and comment dispositions are startup evidence kept outside the repository.

## Test-infrastructure provenance and exclusions

The owned-Job launcher was developed for the new verification route during design rehearsals, using standard Windows Job/process/handle mechanisms and lessons from prior launch failures. It is test containment only, with no legacy assembly/runtime dependency, Mega business implementation or old product fixture. Root inspected its code and compared the two legacy donors its earlier header cited (named in immutable design evidence): the largest identical code-line runs were only 3/4 lines of common imports/braces, not shared function bodies. This comparison is a provenance aid, not proof of independent authorship. Its fresh-root calibration remains required; old passes certify nothing here. Historical attribution stays in immutable design evidence.

The earlier design's flat-bin boundary-probe scripts were excluded because they do not match current per-project outputs; originals remain outside as research. Guard source/rules and project references are unchanged. Neutral Facilities comments follow the same grammar as other verification sources, with executable lines unchanged. Git stores exact working-file bytes (`* -text`) so newline conversion cannot silently separate committed and checked identities. Use LF for newly authored text; preserved bytes need no cosmetic rewrite.

## Subsequent naming

The exact-input statements above describe bootstrap commit `bcdd95b8f8b451fd6f9015d5d5e58bbc1bd0c00e`.
The naming revision renamed `guard` to `ArchitectureChecks`, `tools` to `BuildVerification`,
`Support` to `SharedPrimitives`, and `Facilities` to `TestFacilities` (`TimeControl` to
`Controls_TestTime`, `ProcessControl` to `Controls_TestProcesses`). Responsibility paths and their
projects follow the current [conventions](CONVENTIONS.md); Git retains the original formation inputs.
No production behavior or test oracle was imported or implemented by this naming revision.

## Research inputs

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

The research holds 314 unique legacy references across 24 groups that are not yet fully adjudicated; it does not prove exhaustive preservation. The donors stay read-only and available until their cases are adjudicated in the new owner. If a cited donor is unavailable, report the missing evidence before accepting that owner's preservation claim. [TEST-STANDARDS.md](TEST-STANDARDS.md) and [BUILD-PLAYBOOK.md](BUILD-PLAYBOOK.md) own, once, the duties for actually using this material (rebuild rather than import, GIGA/kill-claim composition); they are not restated here.
