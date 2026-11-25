# Mega

Mega runs Windows Chrome automation through FitSharp and keeps execution evidence for human and machine review. It also offers authenticated HTTP steps, controlled response profiles, catalogue reads and bounded offline investigation. [Product requirements](Contract.Behavior___Product.md) define its guarantees. Acceptance is tied to the exact verified build, selected tests and receiving environment.

## Run the GIGA/Jenkins showcase

From a short Windows parent directory of your choice, clone both repositories using your normal Git authentication:

```powershell
git clone https://github.com/gitcountry/Mega Mega
git clone https://github.com/gitcountry/GIGA GIGA
git -C GIGA checkout --detach 9213177f4e096bd604d2dab1864c7af5d51f0516
Set-Location Mega
powershell -NoProfile -File .\BuildVerification\Initialize-GigaJenkinsDemo.ps1 -GigaRoot ..\GIGA -PrepareDependencies
```

For existing checkouts, use the published Mega default branch and the pinned GIGA commit. Git and the .NET Framework 4.7.2 targeting pack must already be available. `-PrepareDependencies` downloads missing pinned portable tools and fills the package cache. It installs no service and makes no global environment change. On an offline host, provide those exact tools and packages first.

For a GitHub Download ZIP, extract into a fresh short folder and run these commands from the extracted folder before building or staging:

```powershell
git init -q
git -c core.autocrlf=false add --all
git -c user.name='MEGA ZIP import' -c user.email='mega-zip-import@local.invalid' commit -qm 'Import MEGA source archive'
git rev-parse 'HEAD^{tree}'
```

Compare the tree hash with the published tree and retain the original published commit. The local import has its own commit ID and needs no Git remote. Use a fresh build and stage directory for the imported version.

On a managed host, use the approved script and package route. If Windows PowerShell refuses to run, collect the effective policy (`Get-ExecutionPolicy -List`) and the actual error. [PowerShell execution policies](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_execution_policies?view=powershell-5.1)

The showcase defaults to three sequential repetitions of a passing and deliberately failing GIGA scenario. `-GigaRepeats 1` runs one pair. Each invocation has separate runner identities, workspaces and evidence. A missing prerequisite fails the course independently of the expected business failure.

Open the printed Jenkins URL during the finite serving window (one hour by default, configurable with `-ServeSeconds`). The failure console line beginning `MEGA_GIGA_HUMAN` links to its evidence. Open the `giga-index.html` filename in the archive, or open the archived viewer offline with its sibling files. Use the reported invocation directory to retain evidence. The showcase proves these selected scenarios and does not qualify concurrency or the receiving environment.

If processing remains owed after an obstruction is cleared, use the matching deployment and `--mega-recover EXECUTION ACTIVATION` on the retained roots. Then [check final readiness](ProductionRealization/TestExecution/Runs_RuntimeCommands/Contract.Interface___RuntimeCommandLine.md#final-waiting) for that binding. Release, artifact readiness and observed process drain are separate facts.

## Tune a staged run

Keep editable settings beside the immutable stage. For a folder named `stage`, use `stage.evidence.settings` and, optionally, `stage.fixture.settings`. The next execution freezes its settings.

- The [evidence settings contract](ProductionRealization/TestExecutionEvidence/Resolves_EvidenceSettings/Validates_DeployedSettingsFile/Contract.Format___EvidenceSettingsFile.md) defines capture cadence, playback FPS, obligations, resource thresholds and bounds. Add `failure-tail-ms=1500` before `end` to request 1.5 seconds of post-failure footage. Omit it or set 0 for no tail. A normal End may wait for the remaining tail; a deadline or urgent stop can shorten it.
- The fixture settings file permits `release-timeout-ms` (5000–600000, default 60000). End and AwaitRelease share this budget. An absent file uses the default. A malformed or unsupported key refuses Begin before host launch.

```text
MEGA-FIXTURE-SETTINGS-V1
release-timeout-ms=60000
end
```

An ending reports the established outcome and release separately. If a released ending is the only reported failure, End fails the member or cell; earlier failing rows already make the page red. Chrome can still be draining after release. Inspect the owned temporary profile root when needed, because profile removal is not given a public Review standing.

For settings, deployment-root requirements and selecting exact review results, see the [runtime command contract](ProductionRealization/TestExecution/Runs_RuntimeCommands/Contract.Interface___RuntimeCommandLine.md).

## Catalogue and controlled responses

Use `--mega-review catalogue --homes ABSOLUTE-HOMES-FILE` with the [homes format](ProductionRealization/TestExecutionReview/Serves_ReviewReads/Reads_TestCatalogue/Contract.Format___CatalogueInputs.md) to read selected MEGA, FitNesse and JUnit inputs. Inventory and authoring findings remain distinct from execution results. An invalid selected home or rules file refuses the read; `--home NAME` selects an unaffected home.

For controlled HTTP replies, select a named profile in the third `EstablishSession` cell. Place the profile and its body files in `<stage>.response-profiles/`. The execution freezes the selection and captured bytes. The [response-profile contract](ProductionRealization/BrowserAutomation/Operates_BrowserSessions/Conducts_PageLifecycle/Contract.Format___ResponseProfiles.md) defines unmatched-request refusal, live-host grants and provenance. Unprofiled scripts need no profile file. Application-specific endpoints, rules and setup belong to the consuming repository.

## Develop Mega

The assignment establishes authorization, workspace and starting source. The source program is the Blueprint: ownership paths, names, types, offered/required surfaces, composition and project references. Source comments carry irreducible specification and rationale; tests prove selected behavior.

| Need | Source |
| --- | --- |
| Product guarantees | [Product contract](Contract.Behavior___Product.md) and reached source contracts |
| Placement, roles and comments | [Source and test rules](Guide.Rules___SourceAndTests.md), actual ownership paths and project references |
| Test design and affected proof | [Change, proof and review procedure](Guide.Procedure___ChangeProofAndReview.md#test-design-standards) |
| Build and acceptance commands | [Commands](Guide.Procedure___ChangeProofAndReview.md#commands) |
| Review and necessary design decisions | [Review](Guide.Procedure___ChangeProofAndReview.md#review), including [owner-specific considerations](Guide.Procedure___ChangeProofAndReview.md#owner-specific-review-considerations) |

Follow the change procedure for the assigned scope. Review a consequential contract or ownership change before dependent implementation relies on it.
