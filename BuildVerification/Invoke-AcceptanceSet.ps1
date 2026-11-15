# Named acceptance sets: which tests to run for which change, and the one command that runs them. Holds the membership table
# (below) and turns a set into Invoke-Acceptance.ps1 invocations, run strictly one at a time, each with its own run name,
# receipt, owned Job and fresh TEMP folder. It owns no test logic and no verdict: every verdict is that command's receipt.
#   -Set list                                    each set: what it covers, its measured time, when to run it (no build needed)
#   -BuildName out-X -Set <set> -Plan            every invocation the set would make, from its own listing only; runs nothing.
#                                                For release it also reconciles the whole schedule against the whole listing
#   -BuildName out-X -Set <set> -TempRoot <short existing folder> [-RunPrefix <fresh>] [-Unit Mega.Tests.<path>]
# Exit: 0 every claim of the set stands (or list or a plan printed); 1 a stopped claim, a refusal or a coverage gap;
#       2 release only: the local part stands and the campaign Facts are pending, so release is not green.
# Coordination with other work on the same machine (a shared browser slot, a quiet window) stays with whoever calls this.
param(
  [ValidateSet('list', 'unit', 'managed', 'browser', 'product', 'timing', 'long-capture', 'campaigns', 'release')]
  [string]$Set = 'list',
  [ValidatePattern('^(out-[0-9A-Za-z-]+)?$')][string]$BuildName = '',
  # unit only: the test assembly of the unit you edited, Mega.Tests.<its path>.
  [string]$Unit = '',
  # An existing short folder; each invocation gets a fresh leaf under it as TEMP/TMP. Product cases build their roots under
  # TEMP within fixed path lengths (Arrangement.Setup___ShippingRuntimeCommand.cs), so a long user TEMP does not fit.
  [string]$TempRoot = '',
  [ValidatePattern('^[0-9A-Za-z][0-9A-Za-z_-]*$')]
  [string]$RunPrefix = ('set-' + (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss')),
  [switch]$Plan
)
$ErrorActionPreference = 'Stop'

# ===== Membership table: the single source of which Fact runs where (the guide points here and does not repeat it) =====
# Membership is by assembly and class, never by Fact list, so a Fact added later joins its class's invocation. A row without
# Classes or Fact takes the rest of its assembly (every class no other row names). A test assembly with no such row goes to
# managed whole. ProductGoals has no rest: each of its classes is named below, and an unnamed class stops the complete
# schedule. Timeouts, consoles and alone/parallel are the per-run settings of the b36e90ca estate, and each invocation keeps
# that estate's selection form: a class row becomes exact -Cases from the listing, a rest row -ExcludeClasses, and a row
# marked ByExclusion -ExcludeClasses of its assembly's other classes.
$PG = 'Mega.Tests.ProductGoals'
$Rows = @(
  # VideoProcessingPriorityBoxTest's own Precondition: each case by exact selection in its own test host, because process
  # priority is process-wide and a case observed beside others establishes nothing about its own call. So each Fact runs
  # alone, and the assembly's own run leaves the class out (the estate ran these four Facts there as well: a repeat that
  # proved nothing the alone runs do not).
  @{ Set = 'managed'; Tag = 'prio'; Assembly = 'Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos'
     Classes = @('VideoProcessingPriorityBoxTest'); Each = $true; Timeout = 600; Console = 'asis' }
  # Real pinned Chrome or driver, under console 437 (a .NET Framework child start under 65001 writes a byte-order mark into
  # redirected stdin; see Arrangement.Setup___SlimClient.cs). Observes_FitSharpRunner is NOT here: it starts no browser and its
  # arrangement writes stdin as raw bytes precisely so the caller's console does not matter, so its one run is in managed.
  @{ Set = 'browser'; Tag = 'pagelifecycle'; Assembly = 'Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle'
     Classes = @('ChromeProviderUnitTest', 'HttpStatusCheckProviderTest', 'RequestObservationProviderTest'); ByExclusion = $true; Timeout = 1200; Console = '437' }
  @{ Set = 'browser'; Tag = 'coop'; Assembly = 'Mega.Tests.CooperationGuarantees'
     Classes = @('CapturedFootageLossToPublishedVideoCooperationTest', 'ContainedBrowserRetirementAndLossCooperationTest', 'CastRestartAfterLoadCooperationTest'); Timeout = 900; Console = '437' }
  @{ Set = 'browser'; Tag = 'playwright'; Assembly = 'Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver'; Timeout = 900; Console = '437' }
  # ProductGoals through the shipping entries: one invocation per group, quiet host, own TEMP and timeout, console 437.
  @{ Set = 'product'; Tag = 'P3-sharedstage'; Assembly = $PG; Timeout = 1200; Console = '437'
     Classes = @('FixtureEntryProductTest', 'FixtureRunnerRootProductTest', 'FixtureTableProductTest', 'NextTestReleaseProductTest', 'RescueFreeCohortProgressProductTest', 'RunnerStageIsolationToolTest') }
  @{ Set = 'product'; Tag = 'P1-startup'; Assembly = $PG; Timeout = 900; Console = '437'; Classes = @('RuntimeCommandStartupProductTest') }
  @{ Set = 'product'; Tag = 'P2-offline'; Assembly = $PG; Timeout = 900; Console = '437'
     Classes = @('ReviewTimelineProductTest', 'ShippingRuntimeCommandSetupTest', 'StockRunnerProgressToolTest', 'RecoveryProcessAccountingToolTest', 'JenkinsEvidenceToolProductTest') }
  @{ Set = 'product'; Tag = 'P4a-browser'; Assembly = $PG; Timeout = 1500; Console = '437'
     Classes = @('StockRunnerBrowserSessionProductTest', 'BrowserReadSelectionProductTest', 'ExpectedRequestProductTest', 'HttpStatusCheckProductTest', 'VerificationStillFallbackProductTest') }
  @{ Set = 'product'; Tag = 'P4b-tools'; Assembly = $PG; Timeout = 900; Console = '437'; Classes = @('DriverClockObservationToolTest', 'LiveSuccessorMarkerBarrierToolTest') }
  @{ Set = 'product'; Tag = 'P5a-video'; Assembly = $PG; Timeout = 1200; Console = '437'
     Classes = @('AcceptedVideoWorkerLossProductTest', 'BrowserLossVideoProductTest', 'BoundaryProcessIdentityProductTest', 'FailureVideoTailProductTest', 'TransferAcceptanceTest') }
  @{ Set = 'product'; Tag = 'P6-recover'; Assembly = $PG; Timeout = 1800; Console = '437'; Classes = @('RecoverAcceptedEvidenceProductTest') }
  @{ Set = 'product'; Tag = 'P7-concurrent'; Assembly = $PG; Timeout = 1800; Console = '437'; Classes = @('ConcurrentRunnerIsolationProductTest') }
  @{ Set = 'product'; Tag = 'P8-runnerconsole'; Assembly = $PG; Timeout = 1200; Console = '437'; Classes = @('RunnerConsoleProductTest') }
  # Timing evidence: real encodes beside a successor (P5b); the four-runner Fact apart for its longer estate budget (Q3); the
  # rest of EvidenceCostComparisonProductTest in one invocation (the estate's Q1, Q2 and the Q4 deadline pair; each of those
  # runs had 900 s, their runner time sums to 181.2 s), so a Fact added to the class later joins it. The class's one long
  # Fact is named apart in long-capture.
  @{ Set = 'timing'; Tag = 'P5b-successor'; Assembly = $PG; Timeout = 1500; Console = '437'; Classes = @('LiveSuccessorEncodingCompletionProductTest') }
  @{ Set = 'timing'; Tag = 'Q3-fourrunners'; Assembly = $PG; Timeout = 1800; Console = '437'
     Fact = 'EvidenceCostComparisonProductTest.FourConcurrentRunners_OverTheSameChangingThenStillPage_RecordTheSameCourseUnderContention' }
  @{ Set = 'timing'; Tag = 'cost'; Assembly = $PG; Timeout = 900; Console = '437'; Classes = @('EvidenceCostComparisonProductTest') }
  @{ Set = 'long-capture'; Tag = 'Q7-longcapture'; Assembly = $PG; Timeout = 3600; Console = '437'
     Fact = 'EvidenceCostComparisonProductTest.LongPhysicalCapture_EndsAtTheDefault20MinuteDeadlineAcrossSeparatedContinuedFailureWindows' }
  # Driven by the Jenkins campaign route, not by this script: their Facts stay pending until those receipts exist. Route is
  # printed as is, with {0} the build and {1} the P5b receipt.
  @{ Set = 'campaigns'; Tag = 'jenkins'; Assembly = $PG; Classes = @('JenkinsCourseProductTest'); Print = $true
     Route = 'LocalHttp course, on a stage: Stage-ShippingFolders.ps1 -BuildName {0} -StageRoot <short fresh> -EncoderEvidence {1}, with the unrelated-failure control, which its owner keeps outside this repository' }
  @{ Set = 'campaigns'; Tag = 'giga'; Assembly = $PG; Classes = @('GigaWalkingCourseProductTest'); Print = $true
     Route = 'Giga course, no stage: the verified whole build {0} and the external GIGA checkout at its pinned commit (-GigaRoot)' }
)
$NoRest = @($PG)
# Managed assemblies with no process, console, file, clock or priority use (the estate's parallel-safe list): one invocation
# with -Parallel. Every other managed assembly runs alone, so its owned Job's cleanup stays attributable to it.
# Proven 2026-11-15 on build out-vt1115 (commit 52115bb2): one -Parallel invocation of these 22 passed the same 936 Facts the
# 22 separate estate-b36e90ca receipts did, clean runner exit, confirmed unforced cleanup, wall 55.2 s. Receipt
# runs/vt1115-batch/receipt.json of that build's worktree, SHA-256 f5adc9fb205f1516efbc7ba8e7e51539e53c3bd18daebbd22a30bf3556cd4481.
$Pure = @(
  'Mega.Tests.SharedPrimitives.Calculates_MonotonicCuts', 'Mega.Tests.SharedPrimitives.Computes_ValueDigests',
  'Mega.Tests.SharedPrimitives.Derives_ObservationTiming', 'Mega.Tests.SharedPrimitives.Identifies_ExecutionSources',
  'Mega.Tests.TestExecution.Keeps_ExecutionFacts', 'Mega.Tests.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome',
  'Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts',
  'Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle', 'Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines',
  'Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork', 'Mega.Tests.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease',
  'Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter',
  'Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows',
  'Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes', 'Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation',
  'Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_JpegFraming', 'Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings',
  'Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile',
  'Mega.Tests.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness', 'Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices',
  'Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames', 'Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests')
# Managed runs alone take 600 s; the pure batch keeps the same budget, which also covers its listing (one host per assembly).
$ManagedTimeout = 600
$ManagedLonger = @{ 'Mega.Tests.ProviderAssumptions.Observes_FitSharpRunner' = 900 }
# Listed but in no invocation, each with its reason. The complete schedule refuses one that is no longer owed.
$NotRun = @(
  @{ Assembly = $PG; Fact = 'NextTestReleaseProductTest.NextTestRelease_LatchesChannelLossAndKeepsGateClosed_WhenRunnerChannelLostWhileStoreCallHoldsLifecycleSlot'
     Reason = 'owed: its body is still the NotImplementedException sentinel, as the build''s owed.json TestFacts shows' })
$Order = @('managed', 'browser', 'product', 'timing', 'long-capture', 'campaigns')
# Measured times, the one source for them: a baseline from receipts of estate-b36e90ca and staged-gates-b36e90ca on the old
# build out-w3c-b36e90ca (2026-11-15), old binding cost included (each invocation then re-hashed the whole build twice). Wall
# and runner (vstest) seconds are each receipt's own. Replace them from the next candidate's receipts.
$Basis = 'baseline from receipts of the old build out-w3c-b36e90ca, 2026-11-15, old binding cost included; to be replaced from the next candidate''s receipts'
$SetInfo = [ordered]@{
  'unit'         = @{ Covers = 'the test assembly you name (-Unit Mega.Tests.<path of the edited unit>), split and set up as in the full schedule'
                      Measured = 'one assembly alone: wall 66.9 to 95.1 s, of it runner 1.2 to 29.1 s (28 receipts)'
                      When = 'every edit: once for each unit whose source or tests you changed' }
  'managed'      = @{ Covers = 'every test assembly but ProductGoals and the browser rows: the pure ones in one -Parallel invocation, every other one alone, each video-priority Fact alone'
                      Measured = 'baseline of the old build: 54 receipts, wall 4331.4 s summed, runner 211.8 s; then the pure ones ran as 22 invocations three wide (span 51.0 min); the single pure batch: wall 55.2 s on build out-vt1115'
                      When = 'a change that spans units or touches SharedPrimitives, TestFacilities, a box offered surface or Data, or the pinned FitSharp runner; or when you cannot tell what a change reaches' }
  'browser'      = @{ Covers = 'real pinned Chrome and driver: the page-lifecycle provider classes, the two contained-browser Cooperation classes, Observes_PlaywrightDriver; console 437'
                      Measured = '3 receipts: wall 387.2 s, runner 183.6 s (page lifecycle 232.8 s, a kept FAIL; cooperation 79.6 s; Playwright 74.8 s)'
                      When = 'BrowserAutomation (Chrome provider, cast, HTTP status check, request observation), contained-browser retirement or loss, the browser-loss path to a published video, or a pinned Chrome or Playwright version' }
  'product'      = @{ Covers = 'the ProductGoals groups P3, P1, P2, P4a, P4b, P5a, P6, P7, P8 through the shipping entries, one invocation each, console 437'
                      Measured = '9 receipts: wall 1654.8 s, runner 1051.2 s; longest P3 475.0 s (its longest Facts are fixture-entry cases through a real live host)'
                      When = 'a shipping entry or what crosses units through it: runtime commands, fixture entry and table rows, runner integration, next-test release, recovery, Review reads, evidence obligations and footage, Invoke-JenkinsEvidence.ps1' }
  'timing'       = @{ Covers = 'P5b (real encodes beside a successor execution), the four-runner Fact, and the other cost and deadline Facts of EvidenceCostComparisonProductTest but Q7 together; each invocation alone after a 15 s machine sample; quiet machine'
                      Measured = 'P5b 436.2 s (runner 369.5 s); the cost and deadline Facts 568.0 s in 4 receipts (runner 300.0 s), now 2 invocations: the four-runner Fact 185.9 s, the rest not yet measured together'
                      When = 'encoding, encode admission or priority, Record hand-over to a successor, capture and frame buffering cost, execution deadlines, concurrent runners' }
  'long-capture' = @{ Covers = 'Q7, the one long physical capture Fact, alone with a 15 s machine sample; quiet machine'
                      Measured = 'one receipt: wall 1302.0 s, runner 1234.6 s; its subject is a capture of that length'
                      When = 'the frame buffer, eviction or spool, the capture lifecycle, Record growth over a long execution; and every release' }
  'campaigns'    = @{ Covers = 'JenkinsCourseProductTest (LocalHttp course on a stage, with the unrelated-failure control) and GigaWalkingCourseProductTest (Giga course on the verified whole build and the external GIGA checkout); not run here: it names their pending Facts and each route'
                      Measured = 'stage write 14.8 s, verify 3.2 s, prove 2.9 s; controllers LocalHttp 390.7 s, control 156.9 s, GIGA 366.2 s, each configured with ServeSeconds 120 (staged-gates-b36e90ca logs)'
                      When = 'the Jenkins scripts, Stage-ShippingFolders.ps1, Initialize-GigaJenkinsDemo.ps1, the shipping layout or the GIGA course; and every release' }
  'release'      = @{ Covers = 'all of the above in this order, after reconciling the whole listing; never green on its own: it ends naming the campaign Facts still pending (exit 2)'
                      Measured = 'the sum of the sets above'
                      When = 'a release candidate only' }
}
# ===== End of table =====

$root = Split-Path $PSScriptRoot -Parent
$ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$acceptance = Join-Path $PSScriptRoot 'Invoke-Acceptance.ps1'
. (Join-Path $PSScriptRoot 'Compare-CaseIdentity.ps1')
# Assembly, class and Fact identities are ordinal, as authored C# and Compare-CaseIdentity.ps1 have them: every map keyed by
# one is an ordinal dictionary and every comparison of one is case-sensitive (-ceq, -ccontains), in a plan and a run alike.
# Set names, tags and run names are labels and stay as PowerShell compares them.
function OrdinalMap { return ,(New-Object 'System.Collections.Generic.Dictionary[string,object]' ([StringComparer]::Ordinal)) }
$script:Listing = OrdinalMap
$script:ExitOf = @{}

# Refusals go to the host, not the output stream, so they show even from inside a function whose output is collected.
function Stop-Set([string]$Message) { Write-Host "REFUSED $Message"; exit 1 }
function ClassOf([string]$Assembly, [string]$FactId) { $c = $FactId.Substring(0, $FactId.LastIndexOf('.')); $c.Substring($Assembly.Length + 1) }
function RowsOf([string]$Assembly) { @($Rows | Where-Object { $_.Assembly -ceq $Assembly }) }
function NamedClasses([string]$Assembly) { @(RowsOf $Assembly | ForEach-Object { @($_.Classes) } | Where-Object { $_ }) }
function CarvedFacts([string]$Assembly) {
  @(@(RowsOf $Assembly | Where-Object { $_.Fact }) + @($NotRun | Where-Object { $_.Assembly -ceq $Assembly }) | ForEach-Object { "$Assembly.$($_.Fact)" })
}
# The row that takes the rest of an assembly: its own explicit one, else managed whole; none for ProductGoals.
function RestRow([string]$Assembly) {
  $own = @(RowsOf $Assembly | Where-Object { -not $_.Classes -and -not $_.Fact })
  if ($own.Count) { return $own[0] }
  if ($NoRest -ccontains $Assembly) { return $null }
  $t = if ($ManagedLonger.ContainsKey($Assembly)) { $ManagedLonger[$Assembly] } else { $ManagedTimeout }
  return @{ Set = 'managed'; Assembly = $Assembly; Timeout = $t; Console = 'asis'; Implicit = $true }
}

# Static checks of the table itself, before anything is read from a build.
$tags = @{}
foreach ($r in $Rows) {
  if ($Order -notcontains $r.Set) { Stop-Set "table row $($r.Tag) names an unknown set $($r.Set)" }
  if ($tags.ContainsKey($r.Tag)) { Stop-Set "table tag $($r.Tag) is used twice" }
  $tags[$r.Tag] = 1
}
foreach ($a in @($Rows | ForEach-Object { $_.Assembly } | Sort-Object -Unique -CaseSensitive)) {
  if (@(RowsOf $a | Where-Object { -not $_.Classes -and -not $_.Fact }).Count -gt 1) { Stop-Set "$a has two rest rows" }
  foreach ($f in @(CarvedFacts $a)) { if ((NamedClasses $a) -cnotcontains (ClassOf $a $f)) { Stop-Set "$f is carved out of a class no row names" } }
}

if ($Set -eq 'list') {
  foreach ($name in $SetInfo.Keys) {
    $i = $SetInfo[$name]
    Write-Output $name
    Write-Output "  covers:   $($i.Covers)"
    Write-Output "  measured: $($i.Measured)"
    Write-Output "  run when: $($i.When)"
  }
  Write-Output "measured times: $Basis."
  foreach ($n in $NotRun) { Write-Output "not run: $($n.Assembly).$($n.Fact) ($($n.Reason))" }
  Write-Output 'plan first: -BuildName out-X -Set <set> -Plan prints every invocation of that set and runs nothing.'
  exit 0
}

if (-not $BuildName) { Stop-Set "-BuildName is required for -Set $Set" }
$out = Join-Path $root $BuildName
$bin = [IO.Path]::GetFullPath((Join-Path $out 'bin')) + '\'
if (-not (Test-Path -LiteralPath (Join-Path $out 'inventory.json'))) { Stop-Set "no build inventory in $out" }
$TestAssemblies = @((Get-Content -LiteralPath (Join-Path $out 'inventory.json') -Raw -Encoding UTF8 | ConvertFrom-Json).Projects |
  Where-Object { $_.Role -like 'Test.*' } | ForEach-Object { $_.Assembly } | Sort-Object -Unique -CaseSensitive)
# The exact output each compiled assembly's manifest names, as Invoke-Acceptance.ps1 resolves it.
$OutputOf = @{}
foreach ($m in @(Get-ChildItem (Join-Path $out 'manifest') -Filter '*.txt')) {
  $lines = Get-Content $m.FullName -Encoding UTF8
  $n = @($lines | Where-Object { $_ -like 'assembly=*' } | ForEach-Object { $_.Substring(9) })[0]
  $o = @($lines | Where-Object { $_ -like 'output=*' } | ForEach-Object { $_.Substring(7) })[0]
  if ($n -and $o) { if ($OutputOf.ContainsKey($n)) { Stop-Set "duplicate assembly manifest: $n" }; $OutputOf[$n] = [IO.Path]::GetFullPath($o) }
}

# The build's own listing, as Invoke-Acceptance.ps1 takes it: List-Facts.ps1 on the manifest's output inside this build's bin,
# one owned Job per assembly with a short timeout, raw output kept under runs\<prefix>-listing. Any failure stops the set.
# Only the assemblies a set needs are listed; release lists them all.
function FactsOf([string]$Assembly) {
  if ($script:Listing.ContainsKey($Assembly)) { return $script:Listing[$Assembly] }
  if (-not $OutputOf.ContainsKey($Assembly) -or -not $OutputOf[$Assembly].StartsWith($bin, [StringComparison]::OrdinalIgnoreCase)) {
    Stop-Set "$Assembly has no manifest output inside $bin"
  }
  if (-not $script:ListDir) {
    $script:ListDir = Join-Path $root "runs\$RunPrefix-listing"
    if (Test-Path -LiteralPath $script:ListDir) { Stop-Set "listing folder $($script:ListDir) is not fresh" }
    New-Item -ItemType Directory $script:ListDir | Out-Null
    Add-Type -Path (Join-Path $root 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs')
  }
  $stem = Join-Path $script:ListDir ('{0:000}' -f ($script:Listing.Count + 1))
  $command = '"' + $ps + '" -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $PSScriptRoot 'List-Facts.ps1') + '" -Paths "' + $OutputOf[$Assembly] + '"'
  [IO.File]::WriteAllText("$stem.command.txt", $command)
  try { $run = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::Run($command, $root, "$stem.json", "$stem.stderr.txt", 120000, [IntPtr]::Zero) }
  catch { Stop-Set "listing of $Assembly did not launch: $($_.Exception.Message)" }
  if (-not $run.NormalCompletion) { Stop-Set "listing of $Assembly did not complete normally (owned Job contained): $($run.Describe())" }
  if ($run.ExitCode -ne 0 -or -not (Test-Path -LiteralPath "$stem.stderr.txt") -or (Get-Item -LiteralPath "$stem.stderr.txt").Length -ne 0) {
    Stop-Set "listing of $Assembly failed (exit $($run.ExitCode)); see $stem.stderr.txt"
  }
  try { $l = Get-Content -LiteralPath "$stem.json" -Raw | ConvertFrom-Json } catch { Stop-Set "listing of $Assembly is not JSON: $stem.json" }
  if ($null -eq $l -or $l.facts -isnot [array] -or $l.theories -isnot [array]) { Stop-Set "listing of $Assembly is not a facts and theories object: $stem.json" }
  if ($l.theories.Count) { Stop-Set "theories are not supported by Invoke-Acceptance.ps1: $($l.theories -join ', ')" }
  $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
  foreach ($f in $l.facts) {
    if ($f -isnot [string] -or -not $f.StartsWith("$Assembly.", [StringComparison]::Ordinal)) { Stop-Set "listed Fact is outside ${Assembly}: $f" }
    if (-not $seen.Add($f)) { Stop-Set "listed Fact twice: $f" }
  }
  $script:Listing[$Assembly] = @($l.facts)
  return $script:Listing[$Assembly]
}

# Facts is the exact planned identity list when the listing is at hand, else null.
function NewInvocation($Row, [string]$Tag, [string[]]$Assemblies) {
  [ordered]@{ Set = $Row.Set; Run = "$RunPrefix-$Tag"; Assemblies = $Assemblies; ExcludeClasses = @(); Cases = @(); Parallel = $false
              Timeout = $Row.Timeout; Console = $Row.Console; Sample = ($Row.Set -eq 'timing' -or $Row.Set -eq 'long-capture')
              Print = [bool]$Row.Print; Route = $Row.Route; Facts = $null }
}
function Expand($Row, [string]$Tag) {
  $a = $Row.Assembly
  if ($Row.Fact) { $i = NewInvocation $Row $Tag @($a); $i.Cases = @("$a.$($Row.Fact)"); $i.Facts = $i.Cases; return $i }
  if (-not $Row.Classes) {
    $i = NewInvocation $Row $Tag @($a)
    $i.ExcludeClasses = @(NamedClasses $a | ForEach-Object { "$a.$_" })
    if ($script:Listing.ContainsKey($a)) { $i.Facts = @(FactsOf $a | Where-Object { $i.ExcludeClasses -cnotcontains ("$a." + (ClassOf $a $_)) }) }
    return $i
  }
  $all = @(FactsOf $a); $carved = @(CarvedFacts $a)
  $inClasses = @($all | Where-Object { $Row.Classes -ccontains (ClassOf $a $_) })
  foreach ($c in $Row.Classes) {
    if (-not @($inClasses | Where-Object { (ClassOf $a $_) -ceq $c }).Count) { Stop-Set "row $($Row.Tag) names $a.$c, which this build does not list" }
  }
  $mine = @($inClasses | Where-Object { $carved -cnotcontains $_ })
  if ($Row.Each) {
    $k = 0
    foreach ($f in @($mine | Sort-Object -CaseSensitive)) { $k++; $i = NewInvocation $Row "$Tag$k" @($a); $i.Cases = @($f); $i.Facts = @($f); $i }
    return
  }
  $i = NewInvocation $Row $Tag @($a); $i.Facts = $mine
  if ($Row.ByExclusion -and $mine.Count -eq $inClasses.Count) {
    $i.ExcludeClasses = @($all | ForEach-Object { ClassOf $a $_ } | Sort-Object -Unique -CaseSensitive | Where-Object { $Row.Classes -cnotcontains $_ } | ForEach-Object { "$a.$_" })
  } else { $i.Cases = $mine }
  return $i
}

function Invocations([string]$Name) {
  if ($Name -eq 'managed') {
    $alone = @(); $batch = @()
    foreach ($a in $TestAssemblies) {
      $rest = RestRow $a
      if (-not $rest -or $rest.Set -ne 'managed') { continue }
      if ($Pure -ccontains $a -and -not @(NamedClasses $a).Count) { $batch += $a } else { $alone += $a }
    }
    if ($batch.Count) {
      $i = NewInvocation @{ Set = 'managed'; Timeout = $ManagedTimeout; Console = 'asis' } 'pure' $batch; $i.Parallel = $true
      if (-not @($batch | Where-Object { -not $script:Listing.ContainsKey($_) }).Count) { $i.Facts = @($batch | ForEach-Object { FactsOf $_ }) }
      $i
    }
    $k = 0
    foreach ($a in $alone) {
      $k++; $short = ($a -split '\.')[-1]; if ($short.Length -gt 24) { $short = $short.Substring(0, 24) }
      Expand (RestRow $a) ('m{0:00}-{1}' -f $k, $short)
    }
  }
  foreach ($r in @($Rows | Where-Object { $_.Set -eq $Name })) { Expand $r $r.Tag }
}

# Planned coverage of the complete schedule, from the invocations themselves: every listed Fact is expected by exactly one of
# them or is on the not-run list; a Fact in none, or in two, is named.
function Test-Coverage($All) {
  $bad = New-Object System.Collections.Generic.List[string]
  $by = OrdinalMap
  foreach ($i in $All) { foreach ($f in @($i.Facts)) { if (-not $by.ContainsKey($f)) { $by[$f] = @() }; $by[$f] += $i.Run } }
  foreach ($n in $NotRun) { $f = "$($n.Assembly).$($n.Fact)"; if (-not $by.ContainsKey($f)) { $by[$f] = @() }; $by[$f] += 'not-run' }
  $listed = OrdinalMap; $total = 0
  foreach ($a in $TestAssemblies) { foreach ($f in @(FactsOf $a)) { $listed[$f] = 1; $total++ } }
  foreach ($f in @($listed.Keys | Sort-Object -CaseSensitive)) {
    if (-not $by.ContainsKey($f)) { $bad.Add("unassigned: $f") }
    elseif ($by[$f].Count -gt 1) { $bad.Add("assigned twice ($($by[$f] -join ', ')): $f") }
  }
  foreach ($f in @($by.Keys | Sort-Object -CaseSensitive)) { if (-not $listed.ContainsKey($f)) { $bad.Add("named by $($by[$f] -join ', ') but not listed by this build: $f") } }
  foreach ($r in $Rows) { if ($TestAssemblies -cnotcontains $r.Assembly) { $bad.Add("row $($r.Tag) names $($r.Assembly), which this build does not list") } }
  $owed = @((Get-Content -LiteralPath (Join-Path $out 'owed.json') -Raw -Encoding UTF8 | ConvertFrom-Json).TestFacts | ForEach-Object { [string]$_.owed })
  foreach ($n in $NotRun) {
    $f = "$($n.Assembly).$($n.Fact)"
    if (-not @($owed | Where-Object { $_.StartsWith("$f(", [StringComparison]::Ordinal) }).Count) { $bad.Add("not-run $f is no longer owed in owed.json: give it a set") }
  }
  return [pscustomobject]@{ Total = $total; Listed = $listed; Problems = $bad.ToArray() }
}

function Format-Invocation($i) {
  $text = "-BuildName $BuildName -Assemblies '$($i.Assemblies -join ',')' -RunName $($i.Run) -TimeoutSeconds $($i.Timeout)"
  if ($i.ExcludeClasses.Count) { $text += " -ExcludeClasses '$($i.ExcludeClasses -join ',')'" }
  if ($i.Cases.Count) { $text += " -Cases '$($i.Cases -join ',')'" }
  if ($i.Parallel) { $text += ' -Parallel' }
  return $text
}

# The campaign Facts are pending, never passed, until their own campaign receipts exist. Each row's course is named; the
# procedure is documented once, in the guide's Jenkins section.
function Write-Pending($Printed, [string]$EncoderReceipt) {
  if (-not $EncoderReceipt) { $EncoderReceipt = '<the receipt of timing''s P5b run>' }
  Write-Output 'campaigns: not run by this script. Pending until their own campaign receipts exist:'
  foreach ($i in $Printed) {
    foreach ($f in @($i.Facts)) { Write-Output "  PENDING $f" }
    Write-Output ('    by the ' + ($i.Route -f $BuildName, $EncoderReceipt))
  }
  Write-Output "  route: Guide.Procedure___ChangeProofAndReview.md, 'Jenkins course: LocalHttp vs Giga': New-JenkinsCampaignConfig.ps1"
  Write-Output '  -Course LocalHttp or Giga, then Invoke-JenkinsCampaignController.ps1; needs Java, the pinned Jenkins war and port 127.0.0.1:4179.'
}

# Custody, not a gate: timing and long-capture receipts are the timing evidence, so whoever reads their numbers needs the
# machine's state just before. Fifteen seconds of every process's CPU time go beside the receipt; nothing waits on the
# reading or refuses for it.
function Measure-Machine {
  $cores = [Environment]::ProcessorCount; $before = @{}
  foreach ($p in Get-Process) { try { $before[$p.Id] = $p.TotalProcessorTime.TotalSeconds } catch { } }
  $clock = [Diagnostics.Stopwatch]::StartNew(); Start-Sleep -Seconds 15; $s = $clock.Elapsed.TotalSeconds
  $used = foreach ($p in Get-Process) {
    try { $b = if ($before.ContainsKey($p.Id)) { $before[$p.Id] } else { 0 }; [pscustomobject]@{ n = $p.ProcessName; d = $p.TotalProcessorTime.TotalSeconds - $b } } catch { }
  }
  $top = @($used | Group-Object n | ForEach-Object { [pscustomobject]@{ n = $_.Name; d = ($_.Group | Measure-Object d -Sum).Sum } } | Sort-Object d -Descending | Select-Object -First 6)
  'machine sample over {0:N1} s, {1} logical processors: total {2:N1} %; top {3}' -f $s, $cores, (100 * ($used | Measure-Object d -Sum).Sum / ($s * $cores)),
    (($top | ForEach-Object { '{0}={1:N1}%' -f $_.n, (100 * $_.d / ($s * $cores)) }) -join ' ')
}

# One invocation in its own child Windows PowerShell sharing this console, as the lane scripts ran it. Console 437 is set on
# the shared console for the child and put back afterwards; the child's exit code is taken before that restore, which runs
# native chcp and would overwrite it. The note beside the receipt records what the child started under and how it exited.
function Invoke-One($i) {
  $side = Join-Path $root "runs\$($i.Run).set.txt"
  $temp = Join-Path $TempRoot ('s' + [guid]::NewGuid().ToString('N').Substring(0, 6))
  New-Item -ItemType Directory $temp | Out-Null
  $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $acceptance, '-BuildName', $BuildName, '-Assemblies', ($i.Assemblies -join ','),
         '-RunName', $i.Run, '-TimeoutSeconds', [string]$i.Timeout)
  if ($i.ExcludeClasses.Count) { $a += @('-ExcludeClasses', ($i.ExcludeClasses -join ',')) }
  if ($i.Cases.Count) { $a += @('-Cases', ($i.Cases -join ',')) }
  if ($i.Parallel) { $a += '-Parallel' }
  $note = New-Object System.Collections.Generic.List[string]
  $note.Add("set $($i.Set), run $($i.Run), launched $((Get-Date).ToUniversalTime().ToString('o'))")
  $note.Add("TEMP and TMP: $temp")
  $note.Add("command: & ./BuildVerification/Invoke-Acceptance.ps1 $(Format-Invocation $i)")
  $savedTemp = $env:TEMP; $savedTmp = $env:TMP; $inEnc = [Console]::InputEncoding; $outEnc = [Console]::OutputEncoding
  $code = $null
  try {
    if ($i.Console -eq '437') {
      chcp.com 437 | Out-Null; [Console]::InputEncoding = [Text.Encoding]::GetEncoding(437); [Console]::OutputEncoding = [Text.Encoding]::GetEncoding(437)
    }
    $note.Add("console code pages at launch: input $([Console]::InputEncoding.CodePage), output $([Console]::OutputEncoding.CodePage)")
    if ($i.Sample) { $m = Measure-Machine; $note.Add($m); Write-Output "  $m" }
    [IO.File]::WriteAllLines($side, [string[]]$note.ToArray())
    $env:TEMP = $temp; $env:TMP = $temp
    & $ps @a
    $code = $LASTEXITCODE
  } finally {
    $env:TEMP = $savedTemp; $env:TMP = $savedTmp
    if ($i.Console -eq '437') { chcp.com $outEnc.CodePage | Out-Null; [Console]::InputEncoding = $inEnc; [Console]::OutputEncoding = $outEnc }
    $script:ExitOf[$i.Run] = $code
    [IO.File]::AppendAllText($side, "acceptance process exit: $code`r`n")
  }
}

# ---- Main ----
$cover = $null
if ($Set -eq 'release') {
  # The complete schedule is reconciled once, from the whole listing; every other set reads only the listings it needs.
  foreach ($a in $TestAssemblies) { [void](FactsOf $a) }
  $schedule = @(foreach ($s in $Order) { Invocations $s })
  $cover = Test-Coverage $schedule
} elseif ($Set -eq 'unit') {
  if (-not $Unit) { Stop-Set '-Unit Mega.Tests.<path of the edited unit> is required for -Set unit' }
  if ($TestAssemblies -cnotcontains $Unit) { Stop-Set "$Unit is not a test assembly of $BuildName" }
  if ($NoRest -ccontains $Unit) { Stop-Set "$Unit is not a unit: use -Set product, timing, long-capture or campaigns" }
  # Every invocation the full schedule makes for this one assembly; a pure assembly runs alone instead of in the batch.
  $rest = RestRow $Unit
  $schedule = @(
    if ($rest.Implicit) { Expand $rest 'unit' }
    foreach ($r in @(RowsOf $Unit)) { Expand $r "unit-$($r.Tag)" })
} else { $schedule = @(Invocations $Set) }

$runs = @($schedule | Where-Object { -not $_.Print })
$printed = @($schedule | Where-Object { $_.Print })
$names = @{}
foreach ($i in $runs) { if ($names.ContainsKey($i.Run)) { Stop-Set "run name $($i.Run) twice" }; $names[$i.Run] = 1 }
$p5b = @($runs | Where-Object { $_.Run -eq "$RunPrefix-P5b-successor" } | ForEach-Object { Join-Path $root "runs\$($_.Run)\receipt.json" })[0]

if ($Plan) {
  foreach ($i in $runs) {
    $exp = if ($null -ne $i.Facts) { "$(@($i.Facts).Count) Facts" } else { 'Facts from its own listing' }
    $mode = if ($i.Parallel) { 'parallel' } else { 'alone' }
    Write-Output "[$($i.Set)] $($i.Run): $exp, console $($i.Console), $mode, timeout $($i.Timeout) s$(if ($i.Sample) { ', machine sample first' })"
    Write-Output "    & ./BuildVerification/Invoke-Acceptance.ps1 $(Format-Invocation $i)"
  }
}
if ($cover) {
  Write-Output "planned coverage of the complete schedule on ${BuildName}: $($cover.Total) listed Facts in $($TestAssemblies.Count) assemblies; $($NotRun.Count) on the not-run list; $($cover.Problems.Count) problems"
  foreach ($s in $Order) { Write-Output ("  {0}: {1} Facts in {2} invocations" -f $s, @($schedule | Where-Object { $_.Set -eq $s } | ForEach-Object { @($_.Facts) }).Count, @($schedule | Where-Object { $_.Set -eq $s }).Count) }
  foreach ($n in $NotRun) { Write-Output "  not run: $($n.Assembly).$($n.Fact) ($($n.Reason))" }
  foreach ($p in $cover.Problems) { Write-Output "  $p" }
  if ($cover.Problems.Count) { Stop-Set 'the complete schedule does not cover every listed Fact exactly once' }
}
if ($Plan -or -not $runs.Count) { if ($printed.Count) { Write-Pending $printed $p5b }; exit 0 }

if (-not $TempRoot -or -not (Test-Path -LiteralPath $TempRoot -PathType Container)) { Stop-Set '-TempRoot must name an existing short folder' }
$TempRoot = (Resolve-Path -LiteralPath $TempRoot).ProviderPath
foreach ($i in $runs) {
  if ((Test-Path -LiteralPath (Join-Path $root "runs\$($i.Run)")) -or (Test-Path -LiteralPath (Join-Path $root "runs\$($i.Run).set.txt"))) { Stop-Set "run name $($i.Run) is not fresh" }
}
New-Item -ItemType Directory -Force (Join-Path $root 'runs') | Out-Null
foreach ($i in $runs) { Write-Output "[$($i.Set)] $($i.Run)"; Invoke-One $i }

# Each claim stands only on its own receipt, whose verdict Invoke-Acceptance.ps1 alone decides: PASS, its process exit 0, and
# its expected identities equal to the planned ones. Every time printed here is the receipt's own.
$stopped = 0
$byExpected = OrdinalMap; $byExecuted = OrdinalMap
foreach ($i in $runs) {
  $f = Join-Path $root "runs\$($i.Run)\receipt.json"
  if (-not (Test-Path -LiteralPath $f)) { $stopped++; Write-Output "STOPPED $($i.Run): no receipt (process exit $($script:ExitOf[$i.Run]))"; continue }
  $r = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json
  $why = @()
  if ($r.verdict -ne 'PASS') { $why += "verdict $($r.verdict)" }
  if ($script:ExitOf[$i.Run] -ne 0) { $why += "process exit $($script:ExitOf[$i.Run])" }
  if ($null -ne $i.Facts) { $why += @(Compare-MegaCaseIdentity $i.Facts $r.expected 'planned Fact') }
  foreach ($x in @($r.expected)) { $byExpected[[string]$x] = 1 + [int]$byExpected[[string]$x] }
  foreach ($x in @($r.executed)) { $byExecuted[[string]$x] = 1 + [int]$byExecuted[[string]$x] }
  $c = if ($r.runner) { "cleanupConfirmed=$($r.runner.cleanupConfirmed) forcedCleanup=$($r.runner.forcedCleanup)" } else { 'no runner' }
  $state = if ($why.Count) { $stopped++; 'STOPPED' } else { 'PASS' }
  Write-Output ('{0} {1} expected={2} executed={3} notPassed={4} wall={5}s {6} {7}' -f $state, $i.Run, @($r.expected).Count, @($r.executed).Count, @($r.notPassed).Count, $r.wallSeconds, $c, $f)
  foreach ($w in $why) { Write-Output "  $w" }
  # A batch that timed out leaves later assemblies without a result: run those as their own unit invocations, beside it.
  if ($i.Parallel -and $r.runner -and $r.runner.timedOut) { Write-Output '  the pure batch timed out: run its unexecuted assemblies with -Set unit, kept beside this failure' }
}
if ($Set -eq 'release') {
  # Coverage from the receipts themselves, not only from the plan: each listed Fact outside the not-run list and the campaigns
  # is expected and executed by exactly one receipt.
  $offRun = OrdinalMap
  foreach ($n in $NotRun) { $offRun["$($n.Assembly).$($n.Fact)"] = 1 }
  foreach ($i in $printed) { foreach ($f in @($i.Facts)) { $offRun[$f] = 1 } }
  $gaps = @(foreach ($f in @($cover.Listed.Keys | Sort-Object -CaseSensitive)) {
    $want = if ($offRun.ContainsKey($f)) { 0 } else { 1 }
    if ([int]$byExpected[$f] -ne $want -or [int]$byExecuted[$f] -ne $want) { "receipts expected $([int]$byExpected[$f]) and executed $([int]$byExecuted[$f]) times, planned ${want}: $f" }
  }) + @(foreach ($f in @(@($byExpected.Keys) + @($byExecuted.Keys) | Sort-Object -Unique -CaseSensitive)) {
    if (-not $cover.Listed.ContainsKey($f)) { "in a receipt but not listed by this build: $f" }
  })
  Write-Output "receipt coverage: $($cover.Total) listed Facts; $(@($byExecuted.Keys).Count) executed in $($runs.Count) receipts; $($gaps.Count) gaps"
  foreach ($g in $gaps) { Write-Output "  $g" }
  if ($stopped -or $gaps.Count) { Write-Output "release NOT MET: $stopped of $($runs.Count) claims stopped, $($gaps.Count) coverage gaps"; Write-Pending $printed $p5b; exit 1 }
  Write-Output "local part of release: all $($runs.Count) claims stand. Release is PENDING, not green:"
  Write-Pending $printed $p5b
  exit 2
}
if ($printed.Count) { Write-Pending $printed $p5b }
if ($stopped) { Write-Output "$stopped of $($runs.Count) claims stopped"; exit 1 }
Write-Output "all $($runs.Count) claims stand"
exit 0
