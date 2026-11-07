# Mega

> Development integration candidate. Focused desktop proofs exist; final release and laptop acceptance are still open.

Mega is a Windows browser automation and evidence system for supported Chrome test instructions. [PRODUCT.md](PRODUCT.md) is the approved behavior.

The implementation includes browser automation, process ownership and recovery, background video encoding, structured execution evidence and public review reads. Selected desktop courses exercise real process loss, merged footage and GIGA business flows. This does not establish that every declared test passes, that all runtime profiles fit, or that the receiving laptop is accepted. [ORIGIN.md](ORIGIN.md) records historical provenance.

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

If an operator clears a known obstruction after the worker has drained, use the configured runtime with `--mega-recover EXECUTION ACTIVATION` for the exact binding. Use [final wait](ProductionRealization/TestExecution/Runs_RuntimeCommands/COMMAND-LINE.md#modes) on that same binding to check readiness. A successful kick establishes that a worker was admitted or was already active. A generic `FinalizeOwed` result does not identify an obstruction.

Final unchanged-candidate reviews, the combined media/process/performance and 18-invocation/three-runner courses, and actual laptop receiving remain separate acceptance gates. The small showcase does not replace them.

Start at [DevelopmentPractice/START.md](DevelopmentPractice/START.md). The task in hand supplies the authorization, writable root and exact freeze; nothing in this repository starts implementation by itself.
