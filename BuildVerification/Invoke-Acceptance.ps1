# Rehearsal 87 acceptance command (scratch tooling, not a product framework). One scoped run over a fresh guarded build:
#  - binds the build (its inventory, guard and every compiled source, output and reference by hash) and refuses stale outputs;
#  - derives the expected Fact identities from the compiled test assemblies (minus the declared exclusions) and refuses an empty scope
#    or any Theory (not supported here);
#  - runs vstest (pinned SDK) inside a kill-on-close Job with output to files, a timeout, and a check that nothing outlived the parent;
#  - passes only when exactly the expected identities executed and all passed; any failure, skip, reached owed throw, missing or extra
#    case, missing or stale result, timeout, forced cleanup, or input change during the run fails it.
# Writes runs\<RunName>\receipt.json and receipt.md; prints PASS or FAIL; exit 0 only for PASS.
param(
  [Parameter(Mandatory = $true)][Alias('Out')][ValidatePattern('^out-[0-9A-Za-z-]+$')][string]$BuildName,
  [Parameter(Mandatory = $true)][string[]]$Assemblies,
  [string[]]$ExcludeClasses = @(),
  [Parameter(Mandatory = $true)][ValidatePattern('^[0-9A-Za-z][0-9A-Za-z_-]*$')][string]$RunName,
  [ValidateRange(1,3600)][int]$TimeoutSeconds = 120,
  [string]$Bin = '',
  # A prior accepted receipt of the same scope: any identity it expected that is no longer expected fails (a removed case is a
  # freeze-review event, never inferred from a smaller green run).
  [ValidatePattern('^[0-9A-Za-z][0-9A-Za-z_-]*$')][string]$Prior = '',
  # vstest's per-assembly parallel test hosts (each assembly in its own process); off by default.
  [switch]$Parallel
)
$ErrorActionPreference = 'Stop'
# Lists may arrive as one comma-separated string (powershell -File); both forms are accepted.
$Assemblies = @($Assemblies | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$ExcludeClasses = @($ExcludeClasses | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root $BuildName
if (-not $Bin) { $Bin = Join-Path $out 'bin' }
$run = Join-Path $root (Join-Path 'runs' $RunName)
if (Test-Path $run) { Write-Output "FAIL run folder already exists: $run"; exit 1 }
New-Item -ItemType Directory $run | Out-Null
$dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
$adapter = Join-Path $env:USERPROFILE '.nuget\packages\xunit.runner.visualstudio\2.8.2\build\net462'
$started = (Get-Date).ToUniversalTime()
$budget = [Diagnostics.Stopwatch]::StartNew()
$failures = New-Object System.Collections.Generic.List[string]
function Hash([string]$p) { (Get-FileHash -Algorithm SHA256 -LiteralPath $p).Hash.ToLowerInvariant() }
. (Join-Path $PSScriptRoot 'Build-Provenance.ps1')
. (Join-Path $PSScriptRoot 'Compare-CaseIdentity.ps1')
function CheckBuildBinding {
  $issues=New-Object System.Collections.Generic.List[string]
  $path=Join-Path $out 'provenance.json'
  if(-not(Test-Path -LiteralPath $path)){ $issues.Add('no verified build provenance; rebuild through Invoke-VerifiedBuild'); return $issues.ToArray() }
  $record=Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
  foreach($issue in @(Compare-MegaSnapshot $record.workspace (Get-MegaWorkspaceSnapshot $root) 'workspace')){$issues.Add($issue)}
  foreach($issue in @(Compare-MegaSnapshot $record.artifacts (Get-MegaRunArtifacts $root $out) 'artifact')){$issues.Add($issue)}
  foreach($issue in @(Test-MegaCompileFacts $out)){$issues.Add($issue)}
  return $issues.ToArray()
}
foreach($issue in @(CheckBuildBinding)){$failures.Add($issue)}
if([IO.Path]::GetFullPath($Bin) -ne [IO.Path]::GetFullPath((Join-Path $out 'bin'))){$failures.Add('alternate run bin is not bound to this build')}
# SDK route (round 97): each project has its own output folder; a selected assembly runs from the exact output its own compilation
# manifest names inside this build's bin, never a file found by name elsewhere.
$assemblyPath=@{}
foreach($m in @(Get-ChildItem (Join-Path $out 'manifest') -Filter '*.txt' -ErrorAction SilentlyContinue)){
  $lines=Get-Content $m.FullName
  $name=@($lines | Where-Object { $_ -like 'assembly=*' } | ForEach-Object { $_.Substring(9) })[0]
  $output=@($lines | Where-Object { $_ -like 'output=*' } | ForEach-Object { $_.Substring(7) })[0]
  if($name -and $output){$assemblyPath[$name]=[IO.Path]::GetFullPath($output)}
}
function SelectedPath([string]$a){ if($assemblyPath.ContainsKey($a) -and $assemblyPath[$a].StartsWith([IO.Path]::GetFullPath($Bin)+'\','OrdinalIgnoreCase')){ return $assemblyPath[$a] }; return (Join-Path $Bin "$a.dll") }

# 1. Build binding and freshness: actual compile-input and output hashes; source mtime is not an identity.
$inventory = Join-Path $out 'inventory.json'
if (-not (Test-Path $inventory)) { $failures.Add("no build inventory at $inventory") }
else { $recorded = (Get-Content $inventory -Raw | ConvertFrom-Json).Summary.Failures; if ($recorded -and @($recorded).Count) { $failures.Add('the build recorded failures') } }
function Inputs {
  $map = [ordered]@{}
  foreach ($m in @(Get-ChildItem (Join-Path $out 'manifest') -Filter '*.txt')) {
    $lines = Get-Content $m.FullName
    $output = @($lines | Where-Object { $_ -like 'output=*' } | ForEach-Object { $_.Substring(7) })[0]
    $map["output:$output"] = Hash $output
    foreach ($s in @($lines | Where-Object { $_ -like 'source=*' } | ForEach-Object { $_.Substring(7) })) { if(-not $map.Contains("source:$s")){$map["source:$s"] = Hash $s} }
    foreach ($r in @($lines | Where-Object { $_ -like 'reference=*' } | ForEach-Object { $_.Substring(10) })) { if(-not $map.Contains("reference:$r")){$map["reference:$r"] = Hash $r} }
  }
  foreach ($a in $Assemblies) { $p = SelectedPath $a; if (Test-Path $p) { $map["selected:$p"] = Hash $p } else { $map["selected:$p"] = 'missing' } }
  $map['ArchitectureChecks'] = Hash (Join-Path $out 'ArchitectureChecks\Mega.ArchitectureChecks.dll')
  $provenance=Join-Path $out 'provenance.json'
  if(Test-Path -LiteralPath $provenance){$map['provenance']=Hash $provenance}
  if($Prior){$map['prior']=Hash (Join-Path $root ('runs/'+$Prior+'/receipt.json'))}
  return $map
}
# The receipt's completion record: raw Job accounting kept apart from the observed members' identity and live/exited state.
function Completion($launched) { [ordered]@{ normalCompletion = $launched.NormalCompletion; rootExitEstablished = $launched.RootExitEstablished; exitCode = $launched.ExitCode; timedOut = $launched.TimedOut; launcherConsoleAttached = $launched.LauncherConsoleAttached; membershipChanged = $launched.MembershipChanged; rootPid = $launched.ChildPid; rootCreatedUtc = $(if ($null -ne $launched.ChildCreatedUtc) { $launched.ChildCreatedUtc.ToString('o') } else { $null }); totalProcesses = $launched.TotalProcesses; accountedActive = $launched.AccountedActive; liveMembers = $launched.LiveMembers; members = @($launched.Members | ForEach-Object { $_.Describe() }); unestablished = $launched.Unestablished; forcedCleanup = $launched.ForcedCleanup; cleanupConfirmed = $launched.CleanupConfirmed; elapsedMs = $launched.ElapsedMs } }
$before = Inputs
foreach ($k in @($before.Keys)) { if ($before[$k] -eq 'missing') { $failures.Add("selected test assembly missing: $k") } }

# 2. Expected identities from the compiled assemblies (separate process: no lock stays on the files).
$expected = @(); $theories = @()
$listingLaunch = $null
if (-not $failures.Count) {
  Add-Type -Path (Join-Path $root 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs')
  $listingCommand='"'+(Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe')+'" -NoProfile -ExecutionPolicy Bypass -File "'+(Join-Path $PSScriptRoot 'List-Facts.ps1')+'" -Paths "'+(($Assemblies | ForEach-Object { SelectedPath $_ }) -join ',')+'"'
  $remaining=[math]::Max(1,$TimeoutSeconds*1000-$budget.ElapsedMilliseconds)
  $listingLaunch=[Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::Run($listingCommand,$root,(Join-Path $run 'listing.json'),(Join-Path $run 'listing.stderr.txt'),[int]$remaining,[IntPtr]::Zero)
  if(-not $listingLaunch.NormalCompletion){$failures.Add('metadata listing did not complete normally (owned Job contained): '+$listingLaunch.Describe())}
  elseif($listingLaunch.ExitCode -ne 0){$failures.Add('metadata listing failed; inspect listing.stderr.txt')}
  if (-not $failures.Count) {
    $listed=Get-Content -LiteralPath (Join-Path $run 'listing.json') -Raw
    $facts = $listed | ConvertFrom-Json
    $theories = @($facts.theories)
    $expected = @($facts.facts | Where-Object { $f = $_; -not @($ExcludeClasses | Where-Object { $f.StartsWith("$_.") }).Count })
    if ($theories.Count) { $failures.Add("theories are not supported by this command: $($theories -join ', ')") }
    if (-not $expected.Count) { $failures.Add('empty scope: no Fact selected') }
    if ($Prior) {
      $priorReceipt = Get-Content (Join-Path $root (Join-Path 'runs' (Join-Path $Prior 'receipt.json'))) -Raw | ConvertFrom-Json
      if($priorReceipt.verdict -ne 'PASS' -or -not @($priorReceipt.expected).Count -or @($priorReceipt.notPassed).Count -or @($priorReceipt.failures).Count){$failures.Add('prior receipt is not accepted passing evidence')}
      foreach($issue in @(Compare-MegaCaseIdentity $Assemblies $priorReceipt.assemblies 'prior assembly scope')){$failures.Add($issue)}
      foreach($issue in @(Compare-MegaCaseIdentity $ExcludeClasses $priorReceipt.excludedClasses 'prior exclusion scope')){$failures.Add($issue)}
      foreach($issue in @(Compare-MegaCaseIdentity $priorReceipt.expected $priorReceipt.executed 'prior executed case')){$failures.Add($issue)}
      $currentSet=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
      foreach($case in $expected){[void]$currentSet.Add($case)}
      foreach($gone in @($priorReceipt.expected)){if(-not $currentSet.Contains($gone)){$failures.Add("removed since prior receipt $Prior (freeze review): $gone")}}
    }
  }
}

# 3. One contained run.
$launch = $null
$trx = Join-Path $run 'results.trx'
if (-not $failures.Count) {
  $dlls = @($Assemblies | ForEach-Object { '"' + (SelectedPath $_) + '"' })
  $filter = if ($ExcludeClasses.Count) { ' "--TestCaseFilter:' + (@($ExcludeClasses | ForEach-Object { "FullyQualifiedName!~$_." }) -join '&') + '"' } else { '' }
  # VSTest's own RunConfiguration.CreateNoNewWindow=false lets its test hosts inherit the console this runner shares with vstest, so no
  # test host brings a further console host into the owned Job. Only with a console to share: otherwise a host would open a visible
  # window, so the default stays and the receipt shows launcherConsoleAttached=false (not the calibrated composition).
  $shareConsole = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::LauncherConsoleAttached()
  $command = '"' + $dotnet + '" vstest ' + ($dlls -join ' ') + ' "--TestAdapterPath:' + $adapter + '" "--logger:trx;LogFileName=' + $trx + '"' + $filter + $(if ($Parallel) { ' --Parallel' } else { '' }) + $(if ($shareConsole) { ' -- RunConfiguration.CreateNoNewWindow=false' } else { '' })
  [IO.File]::WriteAllText((Join-Path $run 'command.txt'), $command)
  $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'; $env:MSBUILDDISABLENODEREUSE = '1'; $env:DOTNET_CLI_UI_LANGUAGE = 'en'
  $remaining=$TimeoutSeconds*1000-$budget.ElapsedMilliseconds
  if($remaining -le 0){$failures.Add('operation budget exhausted before tests started')}
  else {$launch = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::Run($command, $root, (Join-Path $run 'stdout.txt'), (Join-Path $run 'stderr.txt'), [int]$remaining, [IntPtr]::Zero)}
  if($launch){
  if (-not $launch.NormalCompletion) { $failures.Add("test runner did not complete normally within $TimeoutSeconds s (owned Job contained): " + $launch.Describe()) }
  }
}

# 4. The result: exactly the expected identities, all Passed, from this run's own fresh file.
$executed = @(); $notPassed = @()
if ($launch -and -not $launch.TimedOut) {
  if (-not (Test-Path $trx)) { $failures.Add('no result file from this run') }
  elseif ((Get-Item $trx).LastWriteTimeUtc -lt $started) { $failures.Add('result file older than this run') }
  else {
    [xml]$doc = Get-Content $trx -Raw
    $ns = New-Object Xml.XmlNamespaceManager($doc.NameTable); $ns.AddNamespace('t', $doc.DocumentElement.NamespaceURI)
    foreach ($r in $doc.SelectNodes('//t:UnitTestResult', $ns)) {
      $executed += $r.testName
      if ($r.outcome -ne 'Passed') {
        $message = $r.SelectSingleNode('.//t:Message', $ns)
        $text = if ($message) { $message.InnerText } else { '' }
        $kind = if ($text -match 'NotImplementedException|^owed') { 'owed-reached' } elseif ($r.outcome -eq 'NotExecuted') { 'skipped' } else { $r.outcome }
        $notPassed += [pscustomobject]@{ id = $r.testName; kind = $kind; message = ($text -split "`n")[0] }
      }
    }
    # Per-assembly execution windows from the result file (overlap evidence, not a speed claim).
    $windows = @{}
    foreach ($r in $doc.SelectNodes('//t:UnitTestResult', $ns)) {
      $asm = ($Assemblies | Where-Object { $r.testName.StartsWith("$_.") } | Sort-Object Length -Descending | Select-Object -First 1)
      $s = [DateTime]::Parse($r.startTime).ToUniversalTime(); $e = [DateTime]::Parse($r.endTime).ToUniversalTime()
      if (-not $windows.ContainsKey($asm)) { $windows[$asm] = @($s, $e) } else { if ($s -lt $windows[$asm][0]) { $windows[$asm][0] = $s }; if ($e -gt $windows[$asm][1]) { $windows[$asm][1] = $e } }
    }
    foreach ($n in $notPassed) { $failures.Add("$($n.kind): $($n.id): $($n.message)") }
    foreach($issue in @(Compare-MegaCaseIdentity $expected $executed 'executed case')){$failures.Add($issue)}
    if ($launch.ExitCode -ne 0 -and -not $notPassed.Count) { $failures.Add("runner exit $($launch.ExitCode) without a failed case (see stdout.txt)") }
  }
}

# 5. Inputs unchanged during the run.
$after = Inputs
foreach ($k in @($before.Keys)) { if ($after[$k] -ne $before[$k]) { $failures.Add("input changed during the run: $k") } }
foreach($issue in @(CheckBuildBinding)){$failures.Add($issue)}

$finished = (Get-Date).ToUniversalTime()
$verdict = if ($failures.Count) { 'FAIL' } else { 'PASS' }
$receipt = [ordered]@{
  verdict = $verdict; run = $RunName; build = $Out; bin = $Bin; started = $started.ToString('o'); finished = $finished.ToString('o')
  wallSeconds = [math]::Round(($finished - $started).TotalSeconds, 1); assemblies = $Assemblies; excludedClasses = $ExcludeClasses
  expected = $expected; executed = @($executed | Sort-Object); notPassed = $notPassed; failures = @($failures)
  runner = if ($launch) { Completion $launch } else { $null }
  listing = if ($listingLaunch) { Completion $listingLaunch } else { $null }
  inputs = $before
  parallel = [bool]$Parallel
  windows = if ($windows) { @($windows.Keys | Sort-Object | ForEach-Object { [ordered]@{ assembly = $_; start = $windows[$_][0].ToString('o'); end = $windows[$_][1].ToString('o') } }) } else { @() }
}
($receipt | ConvertTo-Json -Depth 5) | Set-Content -Encoding UTF8 (Join-Path $run 'receipt.json')
$md = @("# Acceptance $RunName : $verdict", '', "expected $($expected.Count), executed $($executed.Count), not passed $($notPassed.Count), wall $($receipt.wallSeconds) s") + @($failures | ForEach-Object { "- $_" })
[IO.File]::WriteAllLines((Join-Path $run 'receipt.md'), [string[]]$md)
Write-Output "$verdict $RunName expected=$($expected.Count) executed=$($executed.Count) notPassed=$($notPassed.Count) wall=$($receipt.wallSeconds)s"
foreach ($f in $failures) { Write-Output "  $f" }
if ($verdict -eq 'PASS') { exit 0 } else { exit 1 }
