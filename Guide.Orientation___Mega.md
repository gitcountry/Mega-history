# Mega

> Development integration candidate. Focused desktop proofs exist; final release and laptop acceptance are still open.

Mega is a Windows browser automation and evidence system for supported Chrome test instructions. [Contract.Behavior___Product.md](Contract.Behavior___Product.md) is the approved behavior.

The implementation includes browser automation, process ownership and recovery, background video encoding, structured execution evidence and public review reads. Selected desktop courses exercise real process loss, merged footage and GIGA business flows. This does not establish that every declared test passes, that all runtime profiles fit, or that the receiving laptop is accepted.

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

For GitHub's Download ZIP, extract into a fresh short folder. Run the following from the extracted folder before the Jenkins course or shipping stage.

```powershell
git init -q
git -c core.autocrlf=false add --all
git -c user.name='MEGA ZIP import' -c user.email='mega-zip-import@local.invalid' commit -qm 'Import MEGA source archive'
git rev-parse 'HEAD^{tree}'
```

Compare that tree hash with the one supplied with the archive. Keep the archive's original published commit with the receipt. The local import has its own commit ID, which the shipping stage records. A local import can be staged without a Git remote. Run the course with `-PrepareDependencies` on an approved network or populate the exact offline package cache first. Use fresh build and stage directories for this source version.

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

```text
MEGA-FIXTURE-SETTINGS-V1
release-timeout-ms=60000
end
```

Set `release-timeout-ms` to control the fixture budget for End and AwaitRelease together. It accepts 5000–600000 ms and defaults to 60000 ms. Begin freezes the value. The table End row shows the effective budget and its source. Direct End shows it when release is owed or the key is set. A known test outcome and confirmation of release are separate.

If a released ending is the only reported failure, End fails the member or table cell and names the outcome and execution for review. It does not print the cause class, which is not carried by the End answer. Earlier failing rows already make the page red, so their released ending remains a report rather than a second failure.

When reusing a settings file from an earlier stage, remove the retired `login-step-timeout-ms` line. If you only used that key, remove the fixture settings file to use the release default. A malformed file refuses Begin before the host launches, including a file that still carries the retired key.

The owning host attempts to remove its Chrome profile folder under `TEMP` after the browser has fully exited.
Under heavy load, an ended test's host can remain for more than a minute while the next test is already running.
If that process tree ends before cleanup finishes, or removal is refused, the folder can remain. MEGA does not
record that folder cleanup in public Review; inspect the owned `TEMP` root itself when needed.

## Catalogue and controlled responses

Read the generic test catalogue with `--mega-review catalogue --homes ABSOLUTE-HOMES-FILE`. The [homes format](ProductionRealization/TestExecutionReview/Serves_ReviewReads/Reads_TestCatalogue/Contract.Format___CatalogueInputs.md) selects supported MEGA, FitNesse and JUnit inputs. Inventory and authoring findings are distinct from supplied execution results; the static viewer preserves that distinction.

A suite can supply its own authoring rules. A bad selected rules file stops the whole catalogue read. To inspect an unaffected home, select just that home with `--home NAME`.

For controlled HTTP replies, put a named profile and its body files in `<stage>.response-profiles/` and select the profile in the third `EstablishSession` cell. The execution freezes its first selection and captured bytes. See the [response-profile format](ProductionRealization/BrowserAutomation/Operates_BrowserSessions/Conducts_PageLifecycle/Contract.Format___ResponseProfiles.md) for strict unmatched-request refusal, explicit live-host grants and provenance limits. Existing unprofiled scripts need no profile file. Company endpoints, rules and setup belong to the consuming repository.

## Develop Mega

The current task supplies authorization and the exact workspace and starting freeze. Saved instructions and passing checks do not authorize implementation.

**How this repo differs:** the source program is the Blueprint — ownership paths, names and file roles, types, offered/required declarations, composition and project references. Join tests make selected semantic obligations executable; they do not replace the full contract. [Source comments](Guide.Rules___SourceAndTests.md#source-comments-specification-and-rationale) carry the binding rules or nonobvious rationale that the rest of the Blueprint cannot express.

Start here, then read only the relevant authorities:

| Need | Source |
|---|---|
| What Mega must do | [Contract.Behavior___Product.md](Contract.Behavior___Product.md), then the reached operation contracts and their specification in source |
| Where code belongs and what it may use | [Guide.Rules___SourceAndTests.md](Guide.Rules___SourceAndTests.md), source ownership/exclusions and actual project references |
| What a test may claim, share and run | [Test design standards](Guide.Procedure___ChangeProofAndReview.md#test-design-standards), the owed case intent in each test home |
| What a file owns and where to find its rationale | The file's `Scope` header names its responsibility. See [Source comments](Guide.Rules___SourceAndTests.md#source-comments-specification-and-rationale) and [Owner-specific review considerations](Guide.Procedure___ChangeProofAndReview.md#owner-specific-review-considerations) |
| How work advances and is reviewed | [Guide.Procedure___ChangeProofAndReview.md](Guide.Procedure___ChangeProofAndReview.md) |
| Actual local commands and proof limits | [Commands](Guide.Procedure___ChangeProofAndReview.md#commands) |

For an authorized owner-local code/regression change, follow [Guide.Procedure___ChangeProofAndReview.md](Guide.Procedure___ChangeProofAndReview.md) directly. For an independent coherent freeze or consequential contract/oracle change, use its [Review](Guide.Procedure___ChangeProofAndReview.md#review) section.
