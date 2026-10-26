# Stages the two shipping folders of ONE fresh verified build, whole, into a fresh owned short root, and writes the
# dependency inventory and transfer instructions that tie the stage to its exact source commit. Three modes:
#   stage (default): -BuildName out-X -StageRoot C:\short\new-path [-EvidenceDir ...] [-RunnerPackage ...] [-ChromeImage ...]
#   -Prove: run the staged Entry from the stage, each child in its own owned kill-on-close Job with an exactly given environment, through its refusal cases (runs from the source tree: it uses the Job facility there)
#   -Verify: re-hash a (transferred) stage against its stage-manifest.json; needs nothing but the stage itself
# The shipped set is the whole resolved output folder of each Role=Entry project in the build's inventory.json (no file
# list), plus the whole stock FitSharp runner variant folder. Nothing is installed; no machine or user environment, registry,
# PATH or policy is changed; the package cache and every other tree are only read. Writes go under StageRoot (and EvidenceDir).
param(
  [string]$BuildName = '',
  [string]$StageRoot = '',
  [string]$EvidenceDir = '',
  [string]$RunnerPackage = '',
  [string]$RunnerVariant = 'net462',
  [string]$ChromeImage = 'C:\Program Files\Google\Chrome\Application\chrome.exe',
  [string]$EncoderEvidence = '',
  [switch]$Prove,
  [switch]$Verify
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$ManifestName = 'stage-manifest.json'
$TransferName = 'TRANSFER.md'
$ScriptName = 'Stage-ShippingFolders.ps1'
$MaxStageRootLength = 40

function Get-Sha([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
function Fail([string]$Text) { Write-Output ('FAIL ' + $Text); exit 1 }
function Under([string]$Path, [string]$Folder) {
  $p = [IO.Path]::GetFullPath($Path).TrimEnd('\') + '\'
  $f = [IO.Path]::GetFullPath($Folder).TrimEnd('\') + '\'
  return $p.StartsWith($f, [StringComparison]::OrdinalIgnoreCase)
}
function Files-Of([string]$Folder) {
  $base = [IO.Path]::GetFullPath($Folder).TrimEnd('\') + '\'
  $list = @()
  foreach ($f in @(Get-ChildItem -LiteralPath $Folder -Recurse -File | Sort-Object FullName)) {
    $list += [pscustomobject]@{ Path = $f.FullName.Substring($base.Length); Full = $f.FullName; Size = $f.Length; Sha256 = (Get-Sha $f.FullName) }
  }
  return $list
}
function Copy-Whole([string]$From, [string]$To) {
  New-Item -ItemType Directory -Path $To | Out-Null
  Copy-Item -Path (Join-Path $From '*') -Destination $To -Recurse
  $a = Files-Of $From; $b = Files-Of $To
  if ($a.Count -ne $b.Count) { Fail ("copy of $From has $($b.Count) files, source $($a.Count)") }
  for ($i = 0; $i -lt $a.Count; $i++) {
    if ($a[$i].Path -ne $b[$i].Path -or $a[$i].Sha256 -ne $b[$i].Sha256) { Fail ("copy of $From differs at " + $a[$i].Path) }
  }
  return $b
}

# ---------------------------------------------------------------------------------------------------------------- Verify
if ($Verify) {
  if (-not $StageRoot) { Fail '-Verify needs -StageRoot' }
  $manifestPath = Join-Path $StageRoot $ManifestName
  if (-not (Test-Path -LiteralPath $manifestPath)) { Fail "no $ManifestName in $StageRoot" }
  $m = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
  $bad = @()
  $expected = @{}
  foreach ($folder in @($m.folders) + @($m.runner)) {
    foreach ($f in @($folder.files)) { $expected[(Join-Path $folder.stageName $f.path)] = $f.sha256 }
  }
  foreach ($f in @($m.loose)) { $expected[$f.path] = $f.sha256 }
  foreach ($key in $expected.Keys) {
    $p = Join-Path $StageRoot $key
    if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { $bad += "missing: $key"; continue }
    if ((Get-Sha $p) -ne $expected[$key]) { $bad += "changed: $key" }
  }
  $base = [IO.Path]::GetFullPath($StageRoot).TrimEnd('\') + '\'
  foreach ($f in @(Get-ChildItem -LiteralPath $StageRoot -Recurse -File)) {
    $rel = $f.FullName.Substring($base.Length)
    if ($rel -ne $ManifestName -and -not $expected.ContainsKey($rel)) { $bad += "extra: $rel" }
  }
  if ($bad.Count) { $bad | ForEach-Object { Write-Output $_ }; Fail "stage $StageRoot does not match $ManifestName (commit $($m.source.commit))" }
  Write-Output ("PASS stage $StageRoot matches ${ManifestName}: " + $expected.Count + " files, commit " + $m.source.commit)
  exit 0
}

# ----------------------------------------------------------------------------------------------------------------- Prove
if ($Prove) {
  if (-not $StageRoot -or -not $EvidenceDir) { Fail '-Prove needs -StageRoot and -EvidenceDir' }
  $m = Get-Content -LiteralPath (Join-Path $StageRoot $ManifestName) -Raw | ConvertFrom-Json
  $entry = @($m.folders | Where-Object { $_.assembly -like '*Runs_RuntimeCommands.Entry' })
  if ($entry.Count -ne 1) { Fail 'the stage names no single Runs_RuntimeCommands.Entry folder' }
  $exe = Join-Path (Join-Path $StageRoot $entry[0].stageName) ($entry[0].assembly + '.exe')
  if (-not (Test-Path -LiteralPath $exe)) { Fail "no $exe" }
  if (Under $EvidenceDir $StageRoot) { Fail 'EvidenceDir must be outside the stage' }
  New-Item -ItemType Directory -Force -Path $EvidenceDir | Out-Null
  $scratch = Join-Path $EvidenceDir 'prove-scratch'
  if (Test-Path -LiteralPath $scratch) { Fail "$scratch already exists; use a fresh EvidenceDir" }
  $data = Join-Path $scratch 'data'; $pub = Join-Path $scratch 'pub'; $tmp = Join-Path $scratch 'tmp'
  foreach ($d in $data, $pub, $tmp) { New-Item -ItemType Directory -Force -Path $d | Out-Null }
  $report = Join-Path $scratch 'final-wait-report.txt'
  $system = $env:SystemRoot
  $baseEnv = [ordered]@{ SystemRoot = $system; windir = $system; TEMP = $tmp; TMP = $tmp; PATH = (Join-Path $system 'system32') }
  $settingsFile = Join-Path $scratch 'evidence-settings.json'
  $liveEnv = [ordered]@{
    MEGA_DATA_ROOT = $data; MEGA_PUBLICATION_ROOT = $pub; MEGA_RUNTIME_EXECUTABLE = $exe; MEGA_BROWSER_EXECUTABLE = $exe
    MEGA_BROWSER_VIEWPORT_WIDTH = '1280'; MEGA_BROWSER_VIEWPORT_HEIGHT = '720'; MEGA_EVIDENCE_SETTINGS = $settingsFile
    MEGA_CHANNEL_MAX_FRAME_BYTES = '65536'; MEGA_EXCHANGE_TIMEOUT_MS = '5000'; MEGA_WORKER_LAUNCH_TIMEOUT_MS = '5000'
    MEGA_RETIRE_ATTEMPT_TIMEOUT_MS = '5000'
  }
  $readEnv = [ordered]@{ MEGA_DATA_ROOT = $data; MEGA_PUBLICATION_ROOT = $pub; MEGA_OPERATOR_READ_TIMEOUT_MS = '5000' }
  $finalEnv = [ordered]@{ MEGA_DATA_ROOT = $data; MEGA_PUBLICATION_ROOT = $pub; MEGA_OPERATOR_READ_TIMEOUT_MS = '5000'; MEGA_RETIRE_ATTEMPT_TIMEOUT_MS = '5000'; MEGA_REPORT_WRITE_TIMEOUT_MS = '5000' }
  $missingPub = [ordered]@{ MEGA_DATA_ROOT = $data; MEGA_PUBLICATION_ROOT = (Join-Path $scratch 'no-such-pub'); MEGA_OPERATOR_READ_TIMEOUT_MS = '5000' }
  # name, arguments, extra environment, accepted exit codes, text the output must hold
  $cases = @(
    @('no arguments', @(), @{}, @(2), 'no arguments'),
    @('unknown mode', @('--mega-bogus'), @{}, @(2), 'unknown mode'),
    @('live without deployment', @('x'), @{}, @(2), 'MEGA_DATA_ROOT is missing'),
    @('worker without deployment', @('--mega-shared-worker'), @{}, @(2), 'MEGA_DATA_ROOT is missing'),
    @('recovery without deployment', @('--mega-recover', 'e1', 'a1'), @{}, @(2), 'MEGA_DATA_ROOT is missing'),
    @('review without deployment', @('--mega-review', 'overview', '--execution', 'e1', 'a1'), @{}, @(2), 'MEGA_DATA_ROOT is missing'),
    @('final wait without deployment', @('--mega-final-wait', '--empty', '--report-file', $report), @{}, @(2), 'MEGA_DATA_ROOT is missing'),
    @('review with an absent publication root', @('--mega-review', 'overview', '--execution', 'e1', 'a1'), $missingPub, @(2), 'MEGA_PUBLICATION_ROOT'),
    @('live without the data root .frames', @('x'), $liveEnv, @(2), '.frames'),
    @('live past the path checks, wrong arguments', @('x'), $liveEnv, @(2), 'live startup takes exactly'),
    @('review of an empty data root', @('--mega-review', 'locate', '--max-items', '1', '--max-bytes', '65536'), $readEnv, @(0, 1), ''),
    @('final wait over an empty selection', @('--mega-final-wait', '--empty', '--report-file', (Join-Path $scratch 'final-wait-ran.txt')), $finalEnv, @(0, 1), '')
  )
  $facility = Join-Path (Split-Path $PSScriptRoot -Parent) 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs'
  if (-not (Test-Path -LiteralPath $facility)) { Fail "-Prove runs each child in the owned Job facility of the source tree; no $facility" }
  Add-Type -Path $facility
  $results = @(); $failed = 0
  $caseNumber = 0
  foreach ($case in $cases) {
    $caseNumber++
    if ($case[0] -eq 'live past the path checks, wrong arguments') { New-Item -ItemType Directory -Force -Path (Join-Path $data '.frames') | Out-Null }
    $env_ = New-Object 'System.Collections.Generic.Dictionary[string,string]'
    foreach ($k in $baseEnv.Keys) { $env_[$k] = [string]$baseEnv[$k] }
    foreach ($k in $case[2].Keys) { $env_[$k] = [string]$case[2][$k] }
    $quoted = @('"' + $exe + '"'); foreach ($a in $case[1]) { $quoted += ('"' + $a + '"') }
    $stdout = Join-Path $scratch ('case-{0:00}.stdout.txt' -f $caseNumber); $stderr = Join-Path $scratch ('case-{0:00}.stderr.txt' -f $caseNumber)
    # The child is created inside a fresh kill-on-close Job and gets exactly this environment, nothing of this process's own.
    $job = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::RunWithEnvironment(($quoted -join ' '), (Split-Path -Parent $exe), $env_, $stdout, $stderr, 30000)
    $text = ''; foreach ($p in $stdout, $stderr) { if (Test-Path -LiteralPath $p) { $text += [IO.File]::ReadAllText($p) } }
    $ok = $job.NormalCompletion -and $job.SingleProcess -and ($case[3] -contains $job.ExitCode) -and ($case[4] -eq '' -or $text.Contains($case[4]))
    if (-not $ok) { $failed++ }
    $results += [pscustomobject]@{
      name = $case[0]; arguments = @($case[1]); environmentNames = @($env_.Keys); exitCode = $job.ExitCode
      acceptedExit = @($case[3]); mustContain = $case[4]; ok = $ok
      job = [ordered]@{ normalCompletion = $job.NormalCompletion; rootExitEstablished = $job.RootExitEstablished; timedOut = $job.TimedOut; childPid = $job.ChildPid
        totalProcesses = $job.TotalProcesses; accountedActive = $job.AccountedActive; liveMembers = $job.LiveMembers; forcedCleanup = $job.ForcedCleanup
        cleanupConfirmed = $job.CleanupConfirmed; membershipChanged = $job.MembershipChanged; unestablished = $job.Unestablished; elapsedMs = $job.ElapsedMs
        launcherConsoleAttached = $job.LauncherConsoleAttached }
      stdoutFile = $stdout; stderrFile = $stderr; output = $text.Trim()
    }
  }
  $record = [ordered]@{
    stage = $StageRoot; executable = $exe; executableSha256 = (Get-Sha $exe); commit = $m.source.commit; utc = (Get-Date).ToUniversalTime().ToString('o')
    note = 'Each run: the staged Entry from the stage folder, created in its own kill-on-close Job (JobLaunch.RunWithEnvironment, 30 s bound) with exactly SystemRoot, windir, TEMP, TMP and a system32-only PATH plus the named MEGA_* values (nothing of the launcher''s environment); no developer root, SDK, package cache or output folder is named. job = the raw Job accounting of that run. Refusal and read cases only: no live start, no Chrome, no encode.'
    cases = $results
  }
  $json = Join-Path $EvidenceDir 'refusal-runs.json'
  ($record | ConvertTo-Json -Depth 6) | Set-Content -LiteralPath ($json + '.tmp') -Encoding UTF8
  Move-Item -LiteralPath ($json + '.tmp') -Destination $json
  foreach ($r in $results) { Write-Output (('{0,-4} exit={1} {2}' -f $(if ($r.ok) { 'ok' } else { 'RED' }), $r.exitCode, $r.name)) }
  if ($failed) { Fail "$failed of $($results.Count) staged-run cases did not give their expected result; see $json" }
  Write-Output "PASS $($results.Count) staged-run cases; $json"
  exit 0
}

# ------------------------------------------------------------------------------------------------------------------ Stage
$root = Split-Path $PSScriptRoot -Parent
if (-not $BuildName -or -not $StageRoot) { Fail 'stage mode needs -BuildName and -StageRoot' }
if (-not [IO.Path]::IsPathRooted($StageRoot)) { Fail 'StageRoot must be absolute' }
$StageRoot = [IO.Path]::GetFullPath($StageRoot).TrimEnd('\')
if ($StageRoot.Length -gt $MaxStageRootLength) { Fail "StageRoot is $($StageRoot.Length) characters; a short root of at most $MaxStageRootLength is required" }
if (Test-Path -LiteralPath $StageRoot) { Fail "$StageRoot already exists; a stage is always fresh" }
if (Under $StageRoot $root) { Fail 'StageRoot must be outside the source root' }
$out = Join-Path $root $BuildName
foreach ($need in 'provenance.json', 'inventory.json', 'manifest', 'bin') { if (-not (Test-Path -LiteralPath (Join-Path $out $need))) { Fail "no $need in $out" } }
if (-not $RunnerPackage) { $RunnerPackage = Join-Path $env:USERPROFILE '.nuget\packages\fitsharp\2022.11.13' }

. (Join-Path $PSScriptRoot 'Build-Provenance.ps1')
$git = (Get-Command git -ErrorAction Stop).Source
$dirty = @(& $git -C $root status --porcelain)
if ($dirty.Count) { Fail 'the source tree is not clean; a stage names one exact commit' }
$commit = (& $git -C $root rev-parse HEAD).Trim()
$branch = (& $git -C $root branch --show-current).Trim()
$remote = @(& $git -C $root remote get-url origin 2>$null)
$provenance = Get-Content -LiteralPath (Join-Path $out 'provenance.json') -Raw | ConvertFrom-Json
$drift = @(Compare-MegaSnapshot $provenance.workspace (Get-MegaWorkspaceSnapshot $root) 'workspace since the build')
if ($drift.Count) { $drift | Select-Object -First 5 | ForEach-Object { Write-Output $_ }; Fail "$BuildName is not a build of this tree" }
$inventory = Get-Content -LiteralPath (Join-Path $out 'inventory.json') -Raw | ConvertFrom-Json
$entries = @($inventory.Projects | Where-Object { $_.Role -eq 'Entry' })
if ($entries.Count -eq 0) { Fail 'the build inventory names no Role=Entry project' }

New-Item -ItemType Directory -Path $StageRoot | Out-Null
$provArtifacts = @{}; foreach ($p in $provenance.artifacts.PSObject.Properties) { $provArtifacts[$p.Name] = $p.Value }
$folders = @(); $manifests = @()
foreach ($e in $entries) {
  $name = [IO.Path]::GetFileNameWithoutExtension($e.Project)
  $src = Join-Path (Join-Path $out 'bin') $name
  if (-not (Test-Path -LiteralPath $src)) { Fail "no output folder $src" }
  $copied = Copy-Whole $src (Join-Path $StageRoot $name)
  foreach ($f in $copied) {
    $key = Join-Path $src $f.Path
    if (-not $provArtifacts.ContainsKey($key) -or $provArtifacts[$key] -ne $f.Sha256) { Fail "staged $name\$($f.Path) is not the file the build provenance hashed" }
  }
  $mpath = Join-Path (Join-Path $out 'manifest') ($e.Assembly + '.txt')
  $manifests += [pscustomobject]@{ Name = $name; Assembly = $e.Assembly; Lines = @(Get-Content -LiteralPath $mpath); Path = $mpath }
  $folders += [pscustomobject]@{ name = $name; stageName = $name; assembly = $e.Assembly; project = $e.Project; buildOutput = $src; files = $copied }
}

# the stock runner: the whole variant folder of the pinned package
$runnerLib = Join-Path $RunnerPackage ('lib\' + $RunnerVariant)
if (-not (Test-Path -LiteralPath (Join-Path $runnerLib 'Runner.exe'))) { Fail "no Runner.exe in $runnerLib" }
$runnerCopied = Copy-Whole $runnerLib (Join-Path $StageRoot 'runner')
$runnerVersion = Split-Path $RunnerPackage -Leaf
$runner = [pscustomobject]@{
  name = 'runner'; stageName = 'runner'; package = 'fitsharp'; version = $runnerVersion; variant = $RunnerVariant; sourceFolder = $runnerLib
  nupkgSha512 = (Get-Content -LiteralPath (Join-Path $RunnerPackage "fitsharp.$runnerVersion.nupkg.sha512") -Raw).Trim()
  nupkgSha256 = (Get-Sha (Join-Path $RunnerPackage "fitsharp.$runnerVersion.nupkg"))
  files = $runnerCopied
}
# dependency inventory from the build's own manifests
$packages = @{}; $targeting = @{}; $packageRoot = $null
foreach ($m in $manifests) {
  foreach ($line in $m.Lines) {
    if ($line.StartsWith('packageroot=')) { $packageRoot = $line.Substring(12) }
    elseif ($line.StartsWith('packagecopy=')) {
      $f = $line.Substring(12).Split('|')
      $key = $m.Name + '|copy|' + $f[1] + '|' + $f[2] + '|' + $f[3]
      $packages[$key] = [pscustomobject]@{ folder = $m.Name; use = 'runtime copy'; id = $f[1]; version = $f[2]; asset = $f[3]; cachePath = $f[0]; stagedAs = $f[5]; sha256 = (Get-Sha $f[0]) }
    }
    elseif ($line.StartsWith('packagecompile=')) {
      $f = $line.Substring(15).Split('|')
      $key = $m.Name + '|compile|' + $f[1] + '|' + $f[2] + '|' + $f[3]
      $packages[$key] = [pscustomobject]@{ folder = $m.Name; use = 'compile reference'; id = $f[1]; version = $f[2]; asset = $f[3]; cachePath = $f[0]; stagedAs = ''; sha256 = (Get-Sha $f[0]) }
    }
    elseif ($line.StartsWith('reference=') -and $line -like '*\Reference Assemblies\Microsoft\Framework\.NETFramework\*') {
      $p = $line.Substring(10); if (-not $targeting.ContainsKey($p)) { $targeting[$p] = Get-Sha $p }
    }
  }
}
foreach ($pk in $packages.Values) {
  if ($pk.use -ne 'runtime copy') { continue }
  $f = $folders | Where-Object { $_.name -eq $pk.folder }
  $hit = @($f.files | Where-Object { $_.Path -eq $pk.stagedAs })
  if ($hit.Count -ne 1 -or $hit[0].Sha256 -ne $pk.sha256) { Fail "staged $($pk.folder)\$($pk.stagedAs) is not the $($pk.id) $($pk.version) asset $($pk.asset)" }
}
$dotnet = Join-Path $env:USERPROFILE '.dotnet'
$sdkFiles = @()
foreach ($p in $provArtifacts.Keys) {
  if ($p.StartsWith($dotnet, [StringComparison]::OrdinalIgnoreCase) -and ($p -like '*\dotnet.exe' -or $p -like '*\MSBuild.dll' -or $p -like '*\csc.dll' -or $p -like '*\Microsoft.CodeAnalysis*.dll' -or $p -like '*NuGet.Versioning.dll')) {
    $sdkFiles += [pscustomobject]@{ path = $p; sha256 = $provArtifacts[$p] }
  }
}
$global = Get-Content -LiteralPath (Join-Path $root 'global.json') -Raw | ConvertFrom-Json

# closure check: every assembly reference of every staged assembly resolves to a staged file or a .NET Framework 4 file
$fw = Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'
$gacs = @((Join-Path $env:windir 'Microsoft.NET\assembly\GAC_MSIL'), (Join-Path $env:windir 'Microsoft.NET\assembly\GAC_32'), (Join-Path $env:windir 'assembly\GAC_MSIL'), (Join-Path $env:windir 'assembly\GAC_32'))
$closure = @()
foreach ($folder in $folders) {
  $code = @'
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$folder = '%FOLDER%'; $fw = '%FW%'; $gacs = %GACS%
$have = @{}
foreach ($f in Get-ChildItem -LiteralPath $folder -File | Where-Object { $_.Extension -in '.dll', '.exe' }) { $have[[IO.Path]::GetFileNameWithoutExtension($f.Name)] = $f.FullName }
$missing = @{}
foreach ($path in $have.Values) {
  $a = [Reflection.Assembly]::ReflectionOnlyLoadFrom($path)
  foreach ($r in $a.GetReferencedAssemblies()) {
    $n = $r.Name
    if ($have.ContainsKey($n) -or (Test-Path -LiteralPath (Join-Path $fw ($n + '.dll')))) { continue }
    $found = $false
    foreach ($g in $gacs) { if (Test-Path -LiteralPath (Join-Path $g $n)) { $found = $true } }
    if (-not $found) { $missing[$n] = $a.GetName().Name }
  }
}
Write-Output ('assemblies=' + $have.Count)
foreach ($k in $missing.Keys) { Write-Output ('unresolved=' + $k + ' (referenced by ' + $missing[$k] + ')') }
'@
  $code = $code.Replace('%FOLDER%', (Join-Path $StageRoot $folder.stageName)).Replace('%FW%', $fw).Replace('%GACS%', ('@(' + (($gacs | ForEach-Object { "'" + $_ + "'" }) -join ',') + ')'))
  $enc = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($code))
  $lines = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -EncodedCommand $enc)
  if ($LASTEXITCODE -ne 0) { Fail "closure check of $($folder.name) failed: $($lines -join '; ')" }
  $unresolved = @($lines | Where-Object { $_ -like 'unresolved=*' } | ForEach-Object { $_.Substring(11) })
  $closure += [pscustomobject]@{ folder = $folder.name; assemblies = [int](($lines | Where-Object { $_ -like 'assemblies=*' }) -replace 'assemblies=', ''); unresolved = $unresolved }
  if ($unresolved.Count) { Fail ("closure of $($folder.name) leaves unresolved references: " + ($unresolved -join '; ')) }
}

# settings, generated from the shipping sources
function Read-Source([string]$Relative) { Get-Content -LiteralPath (Join-Path $root $Relative) }
function Eval-Need([string]$Expression, $Vars) {
  $tokens = @([regex]::Matches($Expression, 'Need\.\w+|\w+|\|\||\?|:|\(|\)') | ForEach-Object { $_.Value })
  $script:pos = 0
  function Peek { if ($script:pos -lt $tokens.Count) { $tokens[$script:pos] } else { '' } }
  function Primary {
    $t = $tokens[$script:pos]; $script:pos++
    if ($t -eq '(') { $v = Ternary; $script:pos++; return $v }
    if ($t.StartsWith('Need.')) { return $t.Substring(5) }
    if ($Vars.ContainsKey($t)) { return [bool]$Vars[$t] }
    throw "unknown token $t in $Expression"
  }
  function ParseOr { $v = Primary; while ((Peek) -eq '||') { $script:pos++; $r = Primary; $v = ($v -eq $true) -or ($r -eq $true) }; return $v }
  function Ternary {
    $c = ParseOr
    if ((Peek) -ne '?') { return $c }
    $script:pos++; $a = Ternary; $script:pos++; $b = Ternary
    if ($c -eq $true) { return $a } else { return $b }
  }
  $v = Ternary
  if ($v -eq $true) { return 'Required' } elseif ($v -eq $false) { return 'Ignored' } else { return [string]$v }
}
$deploySource = Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Value.Data___RuntimeDeployment.cs'
$entrySource = Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Entry___RuntimeCommandEntry.cs'
$fixtureSource = Read-Source 'ProductionRealization\TestRunnerIntegration\Exposes_FitSharpFixture\Component.Entry___FitSharpFixture.cs'
$names = @{}
foreach ($l in $deploySource) { if ($l -match 'const string (\w+Setting) = "(MEGA_\w+)"') { $names[$matches[1]] = $matches[2] } }
if (-not ($entrySource -match 'kicks = live \|\| recovery')) { Fail 'RuntimeCommandEntry no longer defines kicks as live || recovery; the settings generator needs review' }
$modes = [ordered]@{ Live = 'live'; SharedWorker = 'worker'; Recovery = 'recovery'; Review = 'review'; FinalWait = 'wait' }
$settings = @()
foreach ($l in $entrySource) {
  $max = $null
  if ($l -match '=\s*(Text|Budget)\(RuntimeDeployment\.(\w+Setting),\s*(.+),\s*ref refusal\)') { $kind = $matches[1]; $const = $matches[2]; $expr = $matches[3] }
  elseif ($l -match '=\s*Count\(RuntimeDeployment\.(\w+Setting),\s*(\w+),\s*(\w+(?:\.\w+)?),\s*ref refusal\)') { $kind = 'Count'; $const = $matches[1]; $expr = $matches[2] + ' ? Need.Required : Need.Ignored'; $max = $matches[3] }
  else { continue }
  $row = [ordered]@{ setting = $names[$const]; kind = $kind }
  foreach ($mode in $modes.Keys) {
    $vars = @{ live = ($mode -eq 'Live'); worker = ($mode -eq 'SharedWorker'); recovery = ($mode -eq 'Recovery'); review = ($mode -eq 'Review'); wait = ($mode -eq 'FinalWait') }
    $vars['kicks'] = $vars['live'] -or $vars['recovery']
    $row[$mode] = Eval-Need $expr $vars
  }
  if ($kind -eq 'Count' -and $max -eq '65536') { $row['note'] = 'positive decimal at most 65536' } elseif ($kind -eq 'Count') { $row['note'] = 'positive decimal' }
  elseif ($kind -eq 'Budget') { $row['note'] = 'positive decimal milliseconds' } else { $row['note'] = 'text' }
  $settings += [pscustomobject]$row
}
if ($settings.Count -ne $names.Count) { Fail ("generated $($settings.Count) Entry settings but RuntimeDeployment names $($names.Count)") }
$fixtureSettings = @()
$fixtureNames = @{}
foreach ($l in $fixtureSource) { if ($l -match 'const string (\w+) = "(MEGA_\w+)"') { $fixtureNames[$matches[2]] = $matches[1] } }
foreach ($l in $fixtureSource) {
  if ($l -match '^\s*//\s+(MEGA_\w+): (.*)$' -and $fixtureNames.ContainsKey($matches[1])) { $fixtureSettings += [pscustomobject]@{ setting = $matches[1]; meaning = $matches[2].Trim() } }
  elseif ($l -match '^\s*//\s{5,}(\S.*)$' -and $fixtureSettings.Count -gt 0 -and $fixtureSettings[-1].meaning -notmatch '\.$') { $fixtureSettings[-1].meaning = $fixtureSettings[-1].meaning + ' ' + $matches[1].Trim() }
}
if ($fixtureSettings.Count -ne $fixtureNames.Count) { Fail ("generated $($fixtureSettings.Count) fixture settings but the fixture names $($fixtureNames.Count)") }
$layout = @()
foreach ($l in (Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Computation___DataRootLayout.cs')) { if ($l -match 'const string (\w+Child) = "([^"]+)"') { $layout += $matches[2] } }
$startupConstraint = @()
$collect = $false
foreach ($l in (Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Mechanism___StartupPaths.cs')) {
  if ($l -match '^\s*// \[Constraint\] Which paths each mode admits') { $collect = $true }
  if ($collect) { if ($l -match '^\s*//') { $startupConstraint += ($l -replace '^\s*//\s?', '') } else { break } }
}
if ($startupConstraint.Count -eq 0) { Fail 'StartupPaths lost its path Constraint; the generator needs review' }

# host evidence slots (read-only observations of this machine; not a capability proof)
$chrome = [ordered]@{ path = $ChromeImage; present = (Test-Path -LiteralPath $ChromeImage -PathType Leaf) }
if ($chrome.present) { $vi = (Get-Item -LiteralPath $ChromeImage).VersionInfo; $chrome['fileVersion'] = $vi.FileVersion; $chrome['productVersion'] = $vi.ProductVersion; $chrome['sha256'] = (Get-Sha $ChromeImage); $chrome['size'] = (Get-Item -LiteralPath $ChromeImage).Length }
$mf = Join-Path $env:windir 'System32\mfreadwrite.dll'
$mfInfo = [ordered]@{ path = $mf; present = (Test-Path -LiteralPath $mf); meaning = 'presence only; a Media Foundation DLL is not an encoder outcome' }
if ($mfInfo.present) { $mfInfo['fileVersion'] = (Get-Item -LiteralPath $mf).VersionInfo.FileVersion; $mfInfo['sha256'] = (Get-Sha $mf) }
$encoder = [ordered]@{ recorded = $false; meaning = 'real encoder outcome evidence is owed: a Media Foundation encode/qualification receipt (Root R4) is not yet supplied' }
if ($EncoderEvidence) {
  if (-not (Test-Path -LiteralPath $EncoderEvidence -PathType Leaf)) { Fail "no encoder evidence file $EncoderEvidence" }
  $encoder = [ordered]@{ recorded = $true; path = $EncoderEvidence; sha256 = (Get-Sha $EncoderEvidence); meaning = 'receipt supplied by the caller; its content is the encoding owner''s claim' }
}
$os = Get-CimInstance Win32_OperatingSystem
$release = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full').Release
$host_ = [ordered]@{ os = $os.Caption; osVersion = $os.Version; osArchitecture = $os.OSArchitecture; dotNetFrameworkRelease = $release; chrome = $chrome; mediaFoundation = $mfInfo; encoderOutcome = $encoder }

# TRANSFER.md
$entryRid = (($manifests | Where-Object { $_.Assembly -like '*Runs_RuntimeCommands.Entry' } | Select-Object -First 1).Lines | Where-Object { $_ -like 'runtimeidentifier=*' } | Select-Object -First 1) -replace 'runtimeidentifier=', ''
$perFolder = @{}
foreach ($pk in $packages.Values) { if ($pk.use -eq 'runtime copy') { if (-not $perFolder.ContainsKey($pk.id)) { $perFolder[$pk.id] = @{} }; $perFolder[$pk.id][$pk.folder] = $pk.version } }
$differing = @($perFolder.Keys | Sort-Object | Where-Object { @($perFolder[$_].Values | Select-Object -Unique).Count -gt 1 } | ForEach-Object { $id = $_; $id + ' (' + ((@($perFolder[$id].Keys | Sort-Object) | ForEach-Object { $_ + ' ' + $perFolder[$id][$_] }) -join ', ') + ')' })
$md = New-Object System.Text.StringBuilder
function Line([string]$t) { [void]$md.AppendLine($t) }
Line "# Mega shipping stage: transfer instructions"
Line ""
Line "- Source: commit ``$commit`` (branch ``$branch``, repository ``$($remote -join '')``), clean tree. Build: ``$BuildName`` built $($provenance.builtUtc), workspace identical to this commit."
Line "- Staged by ``BuildVerification\$ScriptName`` into a fresh short root; folders are the WHOLE resolved output of each Role=Entry project plus the whole stock FitSharp ``$RunnerVariant`` folder. Contents and hashes: ``$ManifestName``."
foreach ($f in $folders) { Line "  - ``$($f.stageName)\``: $($f.files.Count) files ($($f.assembly))." }
Line "  - ``runner\``: $($runnerCopied.Count) files, FitSharp $($runner.version) $RunnerVariant (stock; unmodified; no Runner.exe.config staged)."
Line ""
Line "## 1. Verify the copy after transfer"
Line ""
Line "``powershell -NoProfile -ExecutionPolicy Bypass -File <stage>\$ScriptName -Verify -StageRoot <stage>`` re-hashes every file against ``$ManifestName`` and names missing, changed and extra files. Keep the stage root short (this one is $($StageRoot.Length) characters; the longest staged path must stay under 260)."
Line ""
Line "## 2. What the staged product needs, and what it does not"
Line ""
Line "- Runtime prerequisites on the receiving host, reported, not installed: Windows 10 or Server 2016 or later (creation-time job containment; unsupported hosts refuse), .NET Framework 4.7.2 or later (the Entry builds for ``$entryRid``), Chrome for the live mode (``MEGA_BROWSER_EXECUTABLE``), the OS Media Foundation H.264 encoder for video jobs. Starting the program is not proof that video encoding works."
Line "- Not needed to run the staged copy: the .NET SDK, the 4.7.2 targeting pack, the NuGet package cache, this source tree or any ``out-*`` folder. They are needed only to REBUILD from source; their exact inputs are in ``$ManifestName`` (``inputs``) and below."
Line "- Every assembly reference of every staged assembly resolves to a staged file or a .NET Framework 4 file on the staging host (closure check, section 8); the receiving host must provide the same Framework files."
Line ""
Line "- The tables below follow the source at the commit above and are regenerated with it; a requirement the owners later change (for example a mode's read budget) changes the table, not this prose."
Line ""
Line "## 3. Provisioning duties (nothing creates these for you)"
Line ""
Line "Source: ``StartupPaths`` Constraint, quoted verbatim:"
Line ""
foreach ($c in $startupConstraint) { Line ("> " + $c) }
Line ""
Line ("- Fixed children of ``MEGA_DATA_ROOT``: " + (($layout | ForEach-Object { '`' + $_ + '`' }) -join ', ') + ". Only ``.frames`` must EXIST before a Live or SharedWorker start (the capture owner never creates it; a missing one refuses: ``startup path Invalid for MEGA_DATA_ROOT\.frames``). The other children are named by their owners (source shows CreateDirectory in the Chrome provider, both exclusions and the Media Foundation encoder scratch); that is read from source, not yet proved by a live run. No root is discovered, repaired or silently created.")
Line "- ``MEGA_DATA_ROOT`` and ``MEGA_PUBLICATION_ROOT`` are separate existing physical directories on a fixed, removable or RAM drive, canonical text, no reparse ancestor, no substitution."
Line ""
Line "## 4. Settings of the Entry executable (generated from RuntimeCommandEntry.ReadDeployment)"
Line ""
Line "Read once from the PROCESS environment only (never a file, registry, PATH or command line). R = required, O = optional, - = ignored in that mode. All budgets are positive decimal milliseconds; there is no default."
Line ""
Line "| setting | Live | SharedWorker | Recovery | Review | FinalWait | value |"
Line "|---|---|---|---|---|---|---|"
function Short([string]$v) { if ($v -eq 'Required') { 'R' } elseif ($v -eq 'Optional') { 'O' } else { '-' } }
foreach ($s in $settings) { Line ("| ``$($s.setting)`` | " + (($modes.Keys | ForEach-Object { Short $s.$_ }) -join ' | ') + " | $($s.note) |") }
Line ""
Line "## 5. Settings of the FitSharp fixture (generated from Exposes_FitSharpFixture)"
Line ""
Line "All are required, read once from the runner process environment, refused when missing, malformed or out of range; none has a default."
Line ""
Line "| setting | meaning |"
Line "|---|---|"
foreach ($s in $fixtureSettings) { Line ("| ``$($s.setting)`` | $($s.meaning) |") }
Line ""
Line "Cross-side agreement (the two sides are configured separately): ``MEGA_RUNTIME_EXECUTABLE`` must name the same installed Entry image on both sides (the fixture starts it; Entry live and recovery read the same name; the child inherits the unchanged environment), and ``MEGA_CHANNEL_MAX_FRAME_BYTES`` must have the SAME value in the runner process and in the Entry environment (1 to 65536)."
Line ""
Line "## 6. Host evidence"
Line ""
Line ("- Chrome image: " + $(if ($chrome.present) { "``$($chrome.path)``, file version $($chrome.fileVersion), product version $($chrome.productVersion), $($chrome.size) bytes, sha256 ``$($chrome.sha256)``." } else { "NOT FOUND at ``$ChromeImage``; record the image path, version and sha256 on the receiving host." }) + " Chrome is a host prerequisite, not part of the stage.")
Line ("- Media Foundation: " + $(if ($mfInfo.present) { "``mfreadwrite.dll`` $($mfInfo.fileVersion) present (presence only)." } else { "``mfreadwrite.dll`` NOT present." }))
Line ("- Real encoder outcome: " + $(if ($encoder.recorded) { "evidence ``$($encoder.path)`` sha256 ``$($encoder.sha256)``." } else { "NOT RECORDED. $($encoder.meaning)." }))
Line "- Staging host: $($os.Caption) $($os.Version) $($os.OSArchitecture), .NET Framework release $release."
Line ""
Line "## 7. Rebuild inputs (not needed to run the stage)"
Line ""
Line "- SDK ``$($global.sdk.version)`` (rollForward ``$($global.sdk.rollForward)``) at ``%USERPROFILE%\.dotnet``; the 4.7.2 targeting pack at ``C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2`` ($($targeting.Count) referenced files hashed); restore source: the single global package folder ``$packageRoot`` (no other source); packages ($($packages.Count) asset uses) with versions and hashes are listed in ``$ManifestName`` under ``inputs.packages``. A rebuild on another host needs exactly these; the rebuilt output must match the manifest's file hashes only if the same inputs are present."
Line ""
Line "## 8. Closure, and what staging does not show"
Line ""
foreach ($c in $closure) { Line "- Closure of ``$($c.folder)``: $($c.assemblies) assemblies, 0 unresolved references." }
Line ("- Package runtime copies whose version differs between the two folders: " + $(if ($differing.Count) { $differing -join '; ' } else { 'none' }) + ". The runner process loads the fixture folder beside its own AppDomain; whether the differing copies conflict there is for the real-path run (the runner ``.config`` and redirects belong to its owned test copy).")
Line "- Not shown by staging: a live start through the real path, the FitSharp runner loading the staged fixture (the runner ``.config`` and Unsafe redirect belong to the real-path author's owned test copy), a real encoder outcome, the portable review of a copied bundle, and the company-laptop commissioning items (company endpoint inventory and parity, company login mapping, Jenkins, five-runner isolation, REQ-046 measurements)."
Line "- Vocabulary limits to disclose with the transfer: ``FitSharpVocabulary`` is provisional development vocabulary; TAB-delimited fields cannot carry a literal TAB; ``FinalizationIdentity`` is refused visibly (UnsupportedFinalization); non-empty ``meaningFingerprint`` and similar fields are refused before launch."
$transferText = $md.ToString()
$transferPath = Join-Path $StageRoot $TransferName
[IO.File]::WriteAllText($transferPath, $transferText, (New-Object System.Text.UTF8Encoding($false)))
Copy-Item -LiteralPath $PSCommandPath -Destination (Join-Path $StageRoot $ScriptName)
$provCopy = $null

$loose = @(
  [pscustomobject]@{ path = $TransferName; sha256 = (Get-Sha $transferPath) },
  [pscustomobject]@{ path = $ScriptName; sha256 = (Get-Sha (Join-Path $StageRoot $ScriptName)) }
)
$manifest = [ordered]@{
  schema = 1
  stagedUtc = (Get-Date).ToUniversalTime().ToString('o')
  source = [ordered]@{ commit = $commit; branch = $branch; remote = ($remote -join ''); treeClean = $true; buildName = $BuildName; builtUtc = $provenance.builtUtc; workspaceFilesChecked = @($provenance.workspace.PSObject.Properties).Count; workspaceMatchesBuild = $true }
  folders = @($folders | ForEach-Object { [ordered]@{ name = $_.name; stageName = $_.stageName; assembly = $_.assembly; project = $_.project; fileCount = $_.files.Count; files = @($_.files | ForEach-Object { [ordered]@{ path = $_.Path; size = $_.Size; sha256 = $_.Sha256 } }) } })
  runner = [ordered]@{ name = 'runner'; stageName = 'runner'; package = $runner.package; version = $runner.version; variant = $runner.variant; sourceFolder = $runner.sourceFolder; nupkgSha256 = $runner.nupkgSha256; nupkgSha512 = $runner.nupkgSha512; fileCount = $runnerCopied.Count; files = @($runnerCopied | ForEach-Object { [ordered]@{ path = $_.Path; size = $_.Size; sha256 = $_.Sha256 } }) }
  loose = $loose
  inputs = [ordered]@{
    sdk = [ordered]@{ globalJson = $global.sdk; files = @($sdkFiles | Sort-Object path) }
    targetingPack = [ordered]@{ folder = 'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2'; files = @($targeting.Keys | Sort-Object | ForEach-Object { [ordered]@{ path = $_; sha256 = $targeting[$_] } }) }
    packageRoot = $packageRoot
    restoreSource = 'the single global package folder (package-sources check 6eec7cc refuses any other source)'
    packages = @($packages.Values | Sort-Object folder, use, id, version, asset)
  }
  closure = $closure
  settings = [ordered]@{ entry = $settings; fixture = $fixtureSettings; dataRootChildren = $layout }
  host = $host_
}
$manifestPath = Join-Path $StageRoot $ManifestName
($manifest | ConvertTo-Json -Depth 8) | Set-Content -LiteralPath ($manifestPath + '.tmp') -Encoding UTF8
Move-Item -LiteralPath ($manifestPath + '.tmp') -Destination $manifestPath
if ($EvidenceDir) {
  New-Item -ItemType Directory -Force -Path $EvidenceDir | Out-Null
  Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $EvidenceDir $ManifestName)
  Copy-Item -LiteralPath $transferPath -Destination (Join-Path $EvidenceDir $TransferName)
}
$total = ($folders | ForEach-Object { $_.files.Count } | Measure-Object -Sum).Sum + $runnerCopied.Count
Write-Output ("PASS staged $total product files in " + $folders.Count + " folders plus the runner into $StageRoot for commit $commit; $ManifestName and $TransferName written")
exit 0
