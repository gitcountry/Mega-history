# Stages the two shipping folders of ONE fresh verified build, whole, into a fresh owned short root, and writes the
# dependency inventory and transfer instructions that tie the stage to its exact source commit. Three modes (a failed stage run leaves its half-written StageRoot behind, which has no manifest and which -Verify refuses; a stage is never reused):
#   stage (default): -BuildName out-X -StageRoot C:\short\new-path [-EvidenceDir ...] [-RunnerPackage ...] [-ChromeImage ...]
#   -Prove: run the staged Entry from the stage, each child in its own owned kill-on-close Job with an exactly given environment, through its refusal cases (runs from the source tree: it uses the Job facility there)
#   -Verify: re-hash a (transferred) stage against its stage-manifest.json, hidden files included; needs nothing but the stage itself. Pass -ExpectedManifestSha256 (carried apart from the stage) to bind the manifest too, and it prints this host's Chrome and Media Foundation facts for the receiving side to record
# The shipped set is the whole resolved output folder of each Role=Entry project in the build's inventory.json (no file
# list), plus the whole stock FitSharp runner variant folder. Nothing is installed; no machine or user environment, registry,
# PATH or policy is changed; the package cache and every other tree are only read. Writes go under StageRoot (and EvidenceDir).
param(
  [string]$BuildName = '',
  [string]$StageRoot = '',
  [string]$EvidenceDir = '',
  [string]$RunnerPackage = '',
  [string]$RunnerVariant = 'net462',
  # The browser the course drives: the pinned Chromium image, recorded as the course browser (an installed Chrome is not used).
  [string]$ChromeImage = 'C:\MegaTools\ms-playwright\chromium-1228\chrome-win64\chrome.exe',
  [string]$EncoderEvidence = '',
  # The Facts of the queue-join run (receipt qj-991dbd4, PASS) that drive the real Media Foundation encode while the next test runs.
  [string[]]$EncoderEvidenceCases = @(
    'Mega.Tests.CooperationGuarantees.QueuedVideoNextTestCooperationTest.NextTestRelease_ReleasesAndRunsTheNextTest_WhilePredecessorVideoIsQueued_ThenTheWorkerEncodesIt',
    'Mega.Tests.CooperationGuarantees.QueuedVideoNextTestCooperationTest.NextTestRelease_ReleasesAndRunsTheNextTest_WhilePredecessorVideoIsProcessing_ThenTheEncodeCompletes'),
  [string]$ExpectedManifestSha256 = '',
  [string]$LaunchProfile = '',
  [switch]$Prove,
  [switch]$Verify
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$ManifestName = 'stage-manifest.json'
$TransferName = 'TRANSFER.md'
$ScriptName = 'Stage-ShippingFolders.ps1'
$MaxStageRootLength = 40
# The one named launch profile the stage ships; -Prove launches only with it, named explicitly.
$ShippedLaunchProfile = 'receiving-v1'
$ShippedRunnerProfile = 'runner-v1'
$ProfileFolder = 'LaunchProfiles'
$HashModuleManifest = Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Utility\Microsoft.PowerShell.Utility.psd1'
Import-Module -Name $HashModuleManifest -ErrorAction Stop

function Get-Sha([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
# A named setting starts a block; adjacent comments with at least five whitespace characters after // continue it.
# Another line or unknown setting ends the block. Sentence punctuation does not end a continuation.
function Get-FixtureSettings([string[]]$Lines, [hashtable]$Names) {
  $fixtureSettings = @()
  $current = $null
  foreach ($l in $Lines) {
    if ($l -match '^\s*//\s+(MEGA_\w+): (.*)$') {
      $current = $null
      if ($Names.ContainsKey($matches[1])) {
        $current = [pscustomobject]@{ setting = $matches[1]; meaning = $matches[2].Trim() }
        $fixtureSettings += $current
      }
    }
    elseif ($l -match '^\s*//\s{5,}(\S.*)$' -and $null -ne $current) { $current.meaning = $current.meaning + ' ' + $matches[1].Trim() }
    else { $current = $null }
  }
  return $fixtureSettings
}
function Fail([string]$Text) { Write-Output ('FAIL ' + $Text); exit 1 }
# A launch profile is data for the existing ENV boundary: named, versioned, MEGA_* names with positive decimal values.
function Read-LaunchProfile([string]$Path, [string]$Name) {
  if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { Fail "launch profile $Name is absent: no $Path" }
  $p = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
  if ($p.schema -ne 'mega.runtime-launch-profile' -or $p.version -ne 1 -or $p.name -ne $Name -or $null -eq $p.environment) { Fail "$Path is not version 1 of launch profile $Name" }
  $values = [ordered]@{}
  foreach ($e in $p.environment.PSObject.Properties) {
    if ($e.Name -notmatch '^MEGA_[A-Z0-9_]+$' -or -not ($e.Value -is [string]) -or $e.Value -notmatch '^[1-9][0-9]{0,18}$') { Fail "launch profile $Name holds an unsupported entry $($e.Name)" }
    $values[$e.Name] = $e.Value
  }
  if ($values.Count -eq 0) { Fail "launch profile $Name names no settings" }
  return $values
}
function Job-Evidence($Job) {
  if ($null -eq $Job) { return $null }
  return [ordered]@{
    normalCompletion = $Job.NormalCompletion; rootExitEstablished = $Job.RootExitEstablished; exitCode = $Job.ExitCode
    timedOut = $Job.TimedOut; childPid = $Job.ChildPid
    childCreatedUtc = $(if ($null -ne $Job.ChildCreatedUtc) { $Job.ChildCreatedUtc.ToString('o') } else { $null })
    childExitedUtc = $(if ($Job.RootExitEstablished -and $null -ne $Job.ChildExitedUtc) { $Job.ChildExitedUtc.ToString('o') } else { $null })
    totalProcesses = $Job.TotalProcesses; accountedActive = $Job.AccountedActive; liveMembers = $Job.LiveMembers; members = @($Job.Members)
    forcedCleanup = $Job.ForcedCleanup; cleanupConfirmed = $Job.CleanupConfirmed; membershipChanged = $Job.MembershipChanged
    unestablished = $Job.Unestablished; elapsedMs = $Job.ElapsedMs; launcherConsoleAttached = $Job.LauncherConsoleAttached
  }
}
function Job-Ended($Job) {
  return $null -ne $Job -and $Job.NormalCompletion -and $Job.RootExitEstablished -and $Job.LauncherConsoleAttached -and
    $Job.CleanupConfirmed -and -not $Job.TimedOut -and -not $Job.MembershipChanged -and -not $Job.ForcedCleanup -and
    $null -eq $Job.Unestablished -and $Job.LiveMembers -eq 0 -and $Job.AccountedActive -eq 0 -and
    $Job.ChildPid -gt 0 -and $null -ne $Job.ChildCreatedUtc -and $null -ne $Job.ChildExitedUtc
}
function Save-JobEvidence([string]$Path, $Record) {
  $jsonText = $Record | ConvertTo-Json -Depth 12
  try { [IO.File]::WriteAllText($Path, $jsonText, [Text.UTF8Encoding]::new($false)) }
  catch { Write-Output ('Partial actual Job evidence: ' + $jsonText); throw }
}
function Under([string]$Path, [string]$Folder) {
  $p = [IO.Path]::GetFullPath($Path).TrimEnd('\') + '\'
  $f = [IO.Path]::GetFullPath($Folder).TrimEnd('\') + '\'
  return $p.StartsWith($f, [StringComparison]::OrdinalIgnoreCase)
}
function Files-Of([string]$Folder) {
  $base = [IO.Path]::GetFullPath($Folder).TrimEnd('\') + '\'
  $list = @()
  foreach ($f in @(Get-ChildItem -LiteralPath $Folder -Recurse -File -Force | Sort-Object FullName)) {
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

# Observations of THIS host, read only; a Media Foundation DLL's presence is not an encoder outcome.
function Get-HostEvidence([string]$Chrome) {
  $c = [ordered]@{ role = 'course browser image (pinned Chromium)'; path = $Chrome; present = (Test-Path -LiteralPath $Chrome -PathType Leaf) }
  if ($c.present) { $vi = (Get-Item -LiteralPath $Chrome).VersionInfo; $c['fileVersion'] = $vi.FileVersion; $c['productVersion'] = $vi.ProductVersion; $c['sha256'] = (Get-Sha $Chrome); $c['size'] = (Get-Item -LiteralPath $Chrome).Length }
  $mf = Join-Path $env:windir 'System32\mfreadwrite.dll'
  $mi = [ordered]@{ path = $mf; present = (Test-Path -LiteralPath $mf); meaning = 'presence only; a Media Foundation DLL is not an encoder outcome' }
  if ($mi.present) { $mi['fileVersion'] = (Get-Item -LiteralPath $mf).VersionInfo.FileVersion; $mi['sha256'] = (Get-Sha $mf) }
  $os = Get-CimInstance Win32_OperatingSystem
  $release = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full').Release
  $hashCommandModule = (Get-Command Get-FileHash -ErrorAction Stop).Module.Path
  $tool = [ordered]@{ powerShell = $PSVersionTable.PSVersion.ToString(); home = $PSHOME
    hashModuleManifest = $HashModuleManifest; hashModuleManifestSha256 = (Get-Sha $HashModuleManifest)
    hashCommandModule = $hashCommandModule; hashCommandModuleSha256 = (Get-Sha $hashCommandModule) }
  return [ordered]@{ machine = $env:COMPUTERNAME; os = $os.Caption; osVersion = $os.Version; osArchitecture = $os.OSArchitecture; dotNetFrameworkRelease = $release; chrome = $c; mediaFoundation = $mi; tool = $tool }
}

# Decides whether an Invoke-Acceptance receipt may be recorded as encoder evidence FOR THIS STAGE. It must (1) be a PASS receipt whose
# executed cases equal its expected cases, with nothing not passed; (2) name every required case among its expected cases (the caller
# names the exact Fact identities; there is no default); (3) carry, in its inputs, an `output:` hash for each staged
# Encodes_EvidenceVideos assembly equal to the staged file's sha256, so the code it ran is the staged code; and (4) name a test
# assembly that this build contains and that declares every required case as a Fact (read from metadata in an owned Job).
function Test-EncoderReceipt([string]$Receipt, [string[]]$Cases, [string]$Out, $StagedEncoder, [string]$WorkDir) {
  $no = { param($why) [pscustomobject]@{ ok = $false; why = $why } }
  $r = $null
  try { $r = Get-Content -LiteralPath $Receipt -Raw | ConvertFrom-Json } catch { return (& $no 'not JSON') }
  if ($null -eq $r -or $r.verdict -ne 'PASS') { return (& $no "verdict is '$(if ($r) { $r.verdict })', not PASS") }
  if (-not @($r.expected).Count) { return (& $no 'no expected cases') }
  if (@($r.notPassed).Count -or @($r.failures).Count) { return (& $no 'the receipt lists cases not passed or failures') }
  if (@(Compare-Object @($r.expected) @($r.executed)).Count) { return (& $no 'executed cases differ from expected cases') }
  if (-not $Cases -or -not $Cases.Count) { return (& $no 'no required case names were given (-EncoderEvidenceCases)') }
  foreach ($c in $Cases) { if (@($r.expected) -cnotcontains $c) { return (& $no "required case '$c' is not among the receipt's expected cases") } }
  if ($StagedEncoder.Count -eq 0) { return (& $no 'the stage holds no Encodes_EvidenceVideos assembly to bind the receipt to') }
  $inputs = @{}; foreach ($p in $r.inputs.PSObject.Properties) { $inputs[$p.Name] = [string]$p.Value }
  foreach ($leaf in @($StagedEncoder.Keys | Sort-Object)) {
    $hit = @($inputs.Keys | Where-Object { $_ -like 'output:*' -and (Split-Path $_ -Leaf) -eq $leaf })
    if ($hit.Count -ne 1) { return (& $no "the receipt's inputs do not name exactly one output $leaf") }
    if ($inputs[$hit[0]] -ine $StagedEncoder[$leaf]) { return (& $no "the receipt's hash of $leaf is not the staged file's sha256") }
  }
  $asm = @($r.assemblies | Where-Object { $a = [string]$_; -not @($Cases | Where-Object { -not $_.StartsWith($a + '.', [StringComparison]::Ordinal) }).Count })
  if ($asm.Count -ne 1) { return (& $no 'the required cases are not all in one test assembly the receipt names') }
  $built = $null
  foreach ($mf in @(Get-ChildItem -LiteralPath (Join-Path $Out 'manifest') -Filter '*.txt')) {
    $lines = @(Get-Content -LiteralPath $mf.FullName -Encoding UTF8)
    if ($lines -contains ('assembly=' + $asm[0])) { $built = @($lines | Where-Object { $_ -like 'output=*' } | ForEach-Object { $_.Substring(7) })[0] }
  }
  if (-not $built -or -not (Test-Path -LiteralPath $built -PathType Leaf)) { return (& $no "this build holds no test assembly $($asm[0])") }
  New-Item -ItemType Directory -Force -Path $WorkDir | Out-Null
  if (-not ('Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch' -as [type])) { Add-Type -Path (Join-Path (Split-Path $PSScriptRoot -Parent) 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs') }
  $listOut = Join-Path $WorkDir 'listing.json'; $listErr = Join-Path $WorkDir 'listing.stderr.txt'
  $cmd = '"' + (Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe') + '" -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $PSScriptRoot 'List-Facts.ps1') + '" -Paths "' + $built + '"'
  $job = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::Run($cmd, (Split-Path $PSScriptRoot -Parent), $listOut, $listErr, 120000, [IntPtr]::Zero)
  Save-JobEvidence (Join-Path $WorkDir 'metadata-job.json') ([ordered]@{
    command = $cmd; boundMilliseconds = 120000; stdoutFile = $listOut; stderrFile = $listErr
    job = (Job-Evidence $job); description = $job.Describe()
  })
  if (-not (Job-Ended $job)) { throw ('the metadata listing of ' + $asm[0] + ' has unestablished owned completion: ' + $job.Describe()) }
  if ($job.ExitCode -ne 0) { return (& $no ('the metadata listing of ' + $asm[0] + ' exited unsuccessfully: ' + $job.Describe())) }
  $declared = @((Get-Content -LiteralPath $listOut -Raw | ConvertFrom-Json).facts)
  foreach ($c in $Cases) { if ($declared -cnotcontains $c) { return (& $no "required case '$c' is not a Fact of $($asm[0]) in this build") } }
  $selHit = @($inputs.Keys | Where-Object { $_ -like 'selected:*' -and (Split-Path $_ -Leaf) -eq ($asm[0] + '.dll') })
  $same = ($selHit.Count -eq 1) -and ($inputs[$selHit[0]] -ieq (Get-Sha $built))
  return [pscustomobject]@{ ok = $true; why = $null; receipt = $r; cases = @($Cases); assembly = $asm[0]; testAssemblySha256 = (Get-Sha $built); testAssemblySameAsRan = $same; boundEncoderFiles = @($StagedEncoder.Keys | Sort-Object) }
}

# Re-hashes a stage against its stage-manifest.json, hidden files included; returns the problems found (empty when it matches).
function Test-Stage([string]$Stage, $Manifest) {
  $bad = @()
  $expected = @{}
  foreach ($folder in @($Manifest.folders) + @($Manifest.runner)) {
    foreach ($f in @($folder.files)) { $expected[(Join-Path $folder.stageName $f.path)] = $f.sha256 }
  }
  foreach ($f in @($Manifest.loose)) { $expected[$f.path] = $f.sha256 }
  foreach ($key in $expected.Keys) {
    $p = Join-Path $Stage $key
    if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { $bad += "missing: $key"; continue }
    if ((Get-Sha $p) -ne $expected[$key]) { $bad += "changed: $key" }
  }
  $base = [IO.Path]::GetFullPath($Stage).TrimEnd('\') + '\'
  foreach ($f in @(Get-ChildItem -LiteralPath $Stage -Recurse -File -Force)) {
    $rel = $f.FullName.Substring($base.Length)
    if ($rel -ne $ManifestName -and -not $expected.ContainsKey($rel)) { $bad += "extra: $rel" }
  }
  return $bad
}

# ---------------------------------------------------------------------------------------------------------------- Verify
if ($Verify) {
  if (-not $StageRoot) { Fail '-Verify needs -StageRoot' }
  $manifestPath = Join-Path $StageRoot $ManifestName
  if (-not (Test-Path -LiteralPath $manifestPath)) { Fail "no $ManifestName in $StageRoot" }
  $manifestSha = Get-Sha $manifestPath
  if ($ExpectedManifestSha256 -and $ExpectedManifestSha256.ToLowerInvariant() -ne $manifestSha) { Fail "$ManifestName hashes to $manifestSha, not the expected $ExpectedManifestSha256" }
  $m = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
  $bad = @(Test-Stage $StageRoot $m)
  if ($bad.Count) { $bad | ForEach-Object { Write-Output $_ }; Fail "stage $StageRoot does not match $ManifestName (commit $($m.source.commit))" }
  $count = @($m.folders | ForEach-Object { $_.files.Count } | Measure-Object -Sum).Sum + $m.runner.files.Count + @($m.loose).Count
  Write-Output ("PASS stage $StageRoot matches ${ManifestName}: $count files, commit " + $m.source.commit + "; manifest sha256 $manifestSha" + $(if ($ExpectedManifestSha256) { ' (equals the expected hash)' } else { ' (NOT bound to a hash carried apart from the stage)' }))
  # The verdict above stands on its own: a host fact that cannot be read is reported, never turned into a failed verification.
  try {
    $hostNow = Get-HostEvidence $ChromeImage
    Write-Output ('this host: ' + ($hostNow | ConvertTo-Json -Depth 4 -Compress))
    if ($EvidenceDir) {
      New-Item -ItemType Directory -Force -Path $EvidenceDir | Out-Null
      ($hostNow | ConvertTo-Json -Depth 4) | Set-Content -LiteralPath (Join-Path $EvidenceDir 'receiving-host-evidence.json') -Encoding UTF8
    }
  }
  catch { Write-Output ('this host: facts could not be read: ' + $_.Exception.Message) }
  exit 0
}

# ----------------------------------------------------------------------------------------------------------------- Prove
if ($Prove) {
  if (-not $StageRoot -or -not $EvidenceDir) { Fail '-Prove needs -StageRoot and -EvidenceDir' }
  if (-not $LaunchProfile) { Fail "-Prove needs -LaunchProfile naming the launch profile shipped in the stage; nothing was run" }
  $m = Get-Content -LiteralPath (Join-Path $StageRoot $ManifestName) -Raw | ConvertFrom-Json
  # The stage must be exactly what its manifest records before anything is run from it.
  if ($ExpectedManifestSha256 -and $ExpectedManifestSha256.ToLowerInvariant() -ne (Get-Sha (Join-Path $StageRoot $ManifestName))) { Fail "-Prove: $ManifestName does not hash to the expected $ExpectedManifestSha256; nothing was run" }
  $stageProblems = @(Test-Stage $StageRoot $m)
  if ($stageProblems.Count) { $stageProblems | ForEach-Object { Write-Output $_ }; Fail "-Prove: stage $StageRoot does not match $ManifestName; nothing was run" }
  # [Constraint] the profile is the stage's own verified copy, never values written into this script.
  if ($null -eq $m.launchProfile -or $m.launchProfile.name -ne $LaunchProfile) { Fail "-Prove: the stage ships no launch profile named $LaunchProfile; nothing was run" }
  $profilePath = Join-Path $StageRoot $m.launchProfile.path
  $profileValues = Read-LaunchProfile $profilePath $LaunchProfile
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
    MEGA_EVIDENCE_SETTINGS = $settingsFile
  }
  $readEnv = [ordered]@{ MEGA_DATA_ROOT = $data; MEGA_PUBLICATION_ROOT = $pub }
  $finalEnv = [ordered]@{ MEGA_DATA_ROOT = $data; MEGA_PUBLICATION_ROOT = $pub }
  $missingPub = [ordered]@{ MEGA_DATA_ROOT = $data; MEGA_PUBLICATION_ROOT = (Join-Path $scratch 'no-such-pub') }
  # Every deployed case also receives the whole profile; a case value never overrides a profile value.
  foreach ($deployed in $liveEnv, $readEnv, $finalEnv, $missingPub) {
    foreach ($k in $profileValues.Keys) {
      if ($deployed.Contains($k)) { Fail "-Prove: case setting $k is also in launch profile $LaunchProfile; nothing was run" }
      $deployed[$k] = $profileValues[$k]
    }
  }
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
    @('review of an empty data root', @('--mega-review', 'locate', '--max-items', '1', '--max-bytes', '65536'), $readEnv, @(0), @('traversal complete: true', 'items: 0')),
    @('final wait over an empty selection', @('--mega-final-wait', '--empty', '--report-file', (Join-Path $scratch 'final-wait-ran.txt')), $finalEnv, @(0), @('Ready (0)', 'selected: 0'), (Join-Path $scratch 'final-wait-ran.txt'))
  )
  $facility = Join-Path (Split-Path $PSScriptRoot -Parent) 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs'
  if (-not (Test-Path -LiteralPath $facility)) { Fail "-Prove runs each child in the owned Job facility of the source tree; no $facility" }
  Add-Type -Path $facility
  $results = @()
  $json = Join-Path $EvidenceDir 'refusal-runs.json'
  $record = [ordered]@{
    stage = $StageRoot; verifiedBeforeRun = $true; manifestSha256 = (Get-Sha (Join-Path $StageRoot $ManifestName)); executable = $exe; executableSha256 = (Get-Sha $exe); commit = $m.source.commit; utc = (Get-Date).ToUniversalTime().ToString('o')
    launchProfile = [ordered]@{ name = $LaunchProfile; path = $profilePath; sha256 = (Get-Sha $profilePath); values = $profileValues; appliedTo = 'every case that names a deployment (MEGA_DATA_ROOT); the without-deployment cases carry none' }
    note = 'Each run: the staged Entry from the stage folder, created in its own kill-on-close Job (JobLaunch.RunWithEnvironment, 30 s bound) with exactly SystemRoot, windir, TEMP, TMP and a system32-only PATH plus the named MEGA_* values (nothing of the launcher''s environment); no developer root, SDK, package cache or output folder is named. job = the actual returned Job accounting of that run. Refusal and read cases only: no live start, no Chrome, no encode. Any unexpected result stops before another child.'
    cases = @()
  }
  $caseNumber = 0
  foreach ($case in $cases) {
    $caseNumber++
    if ($case[0] -eq 'live past the path checks, wrong arguments') { New-Item -ItemType Directory -Force -Path (Join-Path $data '.frames') | Out-Null }
    $env_ = New-Object 'System.Collections.Generic.Dictionary[string,string]'
    foreach ($k in $baseEnv.Keys) { $env_[$k] = [string]$baseEnv[$k] }
    foreach ($k in $case[2].Keys) { $env_[$k] = [string]$case[2][$k] }
    $quoted = @('"' + $exe + '"'); foreach ($a in $case[1]) { $quoted += ('"' + $a + '"') }
    $stdout = Join-Path $scratch ('case-{0:00}.stdout.txt' -f $caseNumber); $stderr = Join-Path $scratch ('case-{0:00}.stderr.txt' -f $caseNumber)
    $caseRecord = [pscustomobject]@{
      name = $case[0]; arguments = @($case[1]); environmentNames = @($env_.Keys); command = ($quoted -join ' '); exitCode = $null
      acceptedExit = @($case[3]); mustContain = @($case[4]); mustExist = $case[5]; ok = $false; error = $null; job = $null
      stdoutFile = $stdout; stderrFile = $stderr; output = $null
    }
    $results += $caseRecord
    $record.cases = @($results)
    $primary = $null; $saveFailure = $null
    try {
      Save-JobEvidence $json $record
      # The child is created inside a fresh kill-on-close Job and gets exactly this environment.
      $job = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::RunWithEnvironment($caseRecord.command, (Split-Path -Parent $exe), $env_, $stdout, $stderr, 30000)
      $caseRecord.job = Job-Evidence $job
      $caseRecord.exitCode = $job.ExitCode
      Save-JobEvidence $json $record
      $text = ''; foreach ($p in $stdout, $stderr) { if (Test-Path -LiteralPath $p) { $text += [IO.File]::ReadAllText($p) } }
      $caseRecord.output = $text.Trim()
      $caseRecord.ok = (Job-Ended $job) -and $job.SingleProcess -and ($case[3] -contains $job.ExitCode) -and (@($case[4] | Where-Object { $_ -ne '' -and -not $text.Contains($_) }).Count -eq 0) -and (-not $case[5] -or (Test-Path -LiteralPath $case[5] -PathType Leaf))
      if (-not $caseRecord.ok) { throw ("staged-run case '$($case[0])' gave an unexpected result: " + $job.Describe()) }
    }
    catch { $primary = $_.Exception; $caseRecord.error = $primary.ToString() }
    try { Save-JobEvidence $json $record }
    catch { $saveFailure = $_.Exception }
    if ($null -ne $primary -and $null -ne $saveFailure) { throw [AggregateException]::new('staged-run failure and partial evidence write failure', [Exception[]]@($primary, $saveFailure)) }
    if ($null -ne $primary) { throw $primary }
    if ($null -ne $saveFailure) { throw $saveFailure }
  }
  foreach ($r in $results) { Write-Output (('{0,-4} exit={1} {2}' -f $(if ($r.ok) { 'ok' } else { 'RED' }), $r.exitCode, $r.name)) }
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
$provenance = Get-Content -LiteralPath (Join-Path $out 'provenance.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$drift = @(Compare-MegaSnapshot $provenance.workspace (Get-MegaWorkspaceSnapshot $root) 'workspace since the build')
if ($drift.Count) { $drift | Select-Object -First 5 | ForEach-Object { Write-Output $_ }; Fail "$BuildName is not a build of this tree" }
$inventory = Get-Content -LiteralPath (Join-Path $out 'inventory.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$entries = @($inventory.Projects | Where-Object { $_.Role -eq 'Entry' })
if ($entries.Count -eq 0) { Fail 'the build inventory names no Role=Entry project' }

# Preflight, all before the stage root exists: the build output of every staged folder is exactly what the build provenance hashed
# (a file deleted or added since the build is a refusal, not a silent omission), the inventory and manifests read below are the
# hashed ones, and the pinned runner package is the one its own .sha512 names.
$provArtifacts = @{}; foreach ($p in $provenance.artifacts.PSObject.Properties) { $provArtifacts[$p.Name] = $p.Value }
foreach ($e in $entries) {
  $src = Join-Path (Join-Path $out 'bin') ([IO.Path]::GetFileNameWithoutExtension($e.Project))
  if (-not (Test-Path -LiteralPath $src)) { Fail "no output folder $src" }
  $onDisk = @{}; foreach ($f in (Files-Of $src)) { $onDisk[(Join-Path $src $f.Path)] = $f.Sha256 }
  foreach ($k in @($provArtifacts.Keys | Where-Object { $_.StartsWith($src + '\', [StringComparison]::OrdinalIgnoreCase) })) {
    if (-not $onDisk.ContainsKey($k)) { Fail "the build hashed $k but it is gone from the build output (deleted after the build?); nothing was staged" }
    if ($onDisk[$k] -ne $provArtifacts[$k]) { Fail "$k changed since the build hashed it; nothing was staged" }
  }
  foreach ($k in $onDisk.Keys) { if (-not $provArtifacts.ContainsKey($k)) { Fail "$k is in the build output but was never hashed by the build; nothing was staged" } }
  $mpath = Join-Path (Join-Path $out 'manifest') ($e.Assembly + '.txt')
  if (-not $provArtifacts.ContainsKey($mpath) -or $provArtifacts[$mpath] -ne (Get-Sha $mpath)) { Fail "$mpath is not the manifest the build hashed" }
}
$invPath = Join-Path $out 'inventory.json'
if (-not $provArtifacts.ContainsKey($invPath) -or $provArtifacts[$invPath] -ne (Get-Sha $invPath)) { Fail "$invPath is not the inventory the build hashed" }
$runnerVersionEarly = Split-Path $RunnerPackage -Leaf
$nupkgEarly = Join-Path $RunnerPackage "fitsharp.$runnerVersionEarly.nupkg"
if (-not (Test-Path -LiteralPath $nupkgEarly)) { Fail "no $nupkgEarly" }
$wantSha512 = (Get-Content -LiteralPath ($nupkgEarly + '.sha512') -Raw).Trim()
$haveSha512 = [Convert]::ToBase64String([Security.Cryptography.SHA512]::Create().ComputeHash([IO.File]::ReadAllBytes($nupkgEarly)))
if ($wantSha512 -ne $haveSha512) { Fail "$nupkgEarly does not hash to the SHA-512 its own .sha512 records; nothing was staged" }

if ($EncoderEvidence) {
  if (-not (Test-Path -LiteralPath $EncoderEvidence -PathType Leaf)) { Fail "no encoder evidence file $EncoderEvidence" }
  if (-not $EvidenceDir) { Fail '-EncoderEvidence needs -EvidenceDir (the case listing is written there); nothing was staged' }
}
New-Item -ItemType Directory -Path $StageRoot | Out-Null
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
  $manifests += [pscustomobject]@{ Name = $name; Assembly = $e.Assembly; Lines = @(Get-Content -LiteralPath $mpath -Encoding UTF8); Path = $mpath }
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
    $now = if (Test-Path -LiteralPath $p -PathType Leaf) { Get-Sha $p } else { 'missing' }
    if ($now -ne $provArtifacts[$p]) { Fail "SDK file $p is not what the build hashed (now $now)" }
    $sdkFiles += [pscustomobject]@{ path = $p; sha256 = $now }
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
  # [Constraint] fail closed: every non-blank character must belong to a known token and every token must be consumed.
  $tokens = @([regex]::Matches($Expression, 'Need\.\w+|\w+|\|\||\?|:|\(|\)') | ForEach-Object { $_.Value })
  if (($tokens -join '') -cne ($Expression -replace '\s', '')) { throw "unsupported operator in $Expression" }
  $script:pos = 0
  function Peek { if ($script:pos -lt $tokens.Count) { $tokens[$script:pos] } else { '' } }
  function Expect([string]$t) { if ((Peek) -ne $t) { throw "expected $t in $Expression" }; $script:pos++ }
  function Primary {
    if ($script:pos -ge $tokens.Count) { throw "incomplete $Expression" }
    $t = $tokens[$script:pos]; $script:pos++
    if ($t -eq '(') { $v = Ternary; Expect ')'; return $v }
    if ($t.StartsWith('Need.')) { return $t.Substring(5) }
    if ($Vars.ContainsKey($t)) { return [bool]$Vars[$t] }
    throw "unknown token $t in $Expression"
  }
  function ParseOr { $v = Primary; while ((Peek) -eq '||') { $script:pos++; $r = Primary; $v = ($v -eq $true) -or ($r -eq $true) }; return $v }
  function Ternary {
    $c = ParseOr
    if ((Peek) -ne '?') { return $c }
    $script:pos++; $a = Ternary; Expect ':'; $b = Ternary
    if ($c -eq $true) { return $a } else { return $b }
  }
  $v = Ternary
  if ($script:pos -ne $tokens.Count) { throw "unconsumed text in $Expression" }
  if ($v -eq $true) { return 'Required' } elseif ($v -eq $false) { return 'Ignored' } else { return [string]$v }
}
# Controls: a negated, conjoined or compared condition is refused, never read as its operand.
foreach ($control in '!producing ? Need.Required : Need.Ignored', 'producing && review', 'producing == review', '(producing') {
  $refused = $false
  try { [void](Eval-Need $control @{ producing = $true; review = $false }) } catch { $refused = $true }
  if (-not $refused) { Fail "the settings generator accepted the unsupported condition '$control'" }
}
$deploySource = Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Value.Data___RuntimeDeployment.cs'
$entrySource = Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Entry___RuntimeCommandEntry.cs'
$fixtureSource = Read-Source 'ProductionRealization\TestRunnerIntegration\Exposes_FitSharpFixture\Component.Entry___FitSharpFixture.cs'
$names = @{}
foreach ($l in $deploySource) { if ($l -match 'const string (\w+Setting) = "(MEGA_\w+)"') { $names[$matches[1]] = $matches[2] } }
if (-not ($entrySource -match 'kicks = live \|\| recovery')) { Fail 'RuntimeCommandEntry no longer defines kicks as live || recovery; the settings generator needs review' }
# [Constraint] ReadResources names its own producing/review flags; a changed definition stops generation for review.
if (-not ($entrySource -match 'bool producing = mode == RuntimeMode\.Live \|\| mode == RuntimeMode\.SharedWorker \|\| mode == RuntimeMode\.Recovery;') -or
    -not ($entrySource -match 'bool review = mode == RuntimeMode\.Review \|\| mode == RuntimeMode\.FinalWait;')) { Fail 'RuntimeCommandEntry.ReadResources changed its mode flags; the settings generator needs review' }
$modes = [ordered]@{ Live = 'live'; SharedWorker = 'worker'; Recovery = 'recovery'; Review = 'review'; FinalWait = 'wait' }
$settings = @(); $resourceNames = @()
$region = $null; $guard = $null
foreach ($l in $entrySource) {
  if ($l -match 'static RuntimeDeployment ReadDeployment\(') { $region = 'deployment' }
  elseif ($l -match 'static RuntimeResourceProfile ReadResources\(') { $region = 'resources' }
  # A group constructed only under `flag ? new ...( ... ) : null` reads its settings only when flag holds.
  if ($l -match '=\s*(\w+) \? new ') { $guard = $matches[1] }
  if ($l -match '\) : null;') { $guardEnds = $true } else { $guardEnds = $false }
  if (-not ($l -match '(Text|Budget|Count|Bytes)\(RuntimeDeployment\.(\w+Setting),\s*(.+?),\s*ref refusal\)')) { if ($guardEnds) { $guard = $null }; continue }
  $kind = $matches[1]; $const = $matches[2]; $expr = $matches[3].Replace('mode == RuntimeMode.Review', 'reviewOnly'); $max = $null
  if ($kind -eq 'Count') { $cut = $expr.LastIndexOf(','); $max = $expr.Substring($cut + 1).Trim(); $expr = $expr.Substring(0, $cut).Trim() }
  if ($kind -eq 'Count' -or $kind -eq 'Bytes') { $expr = $expr + ' ? Need.Required : Need.Ignored' }
  if ($guard) { $expr = $guard + ' ? (' + $expr + ') : Need.Ignored' }
  if ($guardEnds) { $guard = $null }
  if (-not $region) { Fail "setting $const is read outside ReadDeployment/ReadResources; the settings generator needs review" }
  $row = [ordered]@{ setting = $names[$const]; kind = $kind }
  if ($region -eq 'resources') { $resourceNames += $names[$const] }
  foreach ($mode in $modes.Keys) {
    $vars = @{ true = $true; reviewOnly = ($mode -eq 'Review') }
    if ($region -eq 'deployment') {
      foreach ($k in $modes.Keys) { $vars[$modes[$k]] = ($mode -eq $k) }
      $vars['kicks'] = $vars['live'] -or $vars['recovery']
    }
    else {
      $vars['producing'] = $mode -eq 'Live' -or $mode -eq 'SharedWorker' -or $mode -eq 'Recovery'
      $vars['review'] = $mode -eq 'Review' -or $mode -eq 'FinalWait'
    }
    $row[$mode] = Eval-Need $expr $vars
  }
  if ($kind -eq 'Count' -and $max -eq '65536') { $row['note'] = 'positive decimal at most 65536' } elseif ($kind -eq 'Count') { $row['note'] = 'positive decimal' }
  elseif ($kind -eq 'Bytes') { $row['note'] = 'positive Int64 decimal bytes' }
  elseif ($kind -eq 'Budget') { $row['note'] = 'positive decimal milliseconds' } else { $row['note'] = 'text' }
  $settings += [pscustomobject]$row
}
if (@($settings | ForEach-Object { $_.setting } | Select-Object -Unique).Count -ne $settings.Count -or @($settings | Where-Object { -not $_.setting }).Count) { Fail 'the generated Entry settings repeat or name an unknown RuntimeDeployment constant' }
if ($settings.Count -ne $names.Count) { Fail ("generated $($settings.Count) Entry settings but RuntimeDeployment names $($names.Count)") }
# The shipped profile carries every resource setting, only Entry numeric settings, and no per-launch path or identity.
$profileSource = Join-Path $root ('BuildVerification\' + $ProfileFolder + '\' + $ShippedLaunchProfile + '.json')
$profileValues = Read-LaunchProfile $profileSource $ShippedLaunchProfile
$profileRelative = $ProfileFolder + '\' + $ShippedLaunchProfile + '.json'
$numericNames = @($settings | Where-Object { $_.kind -ne 'Text' } | ForEach-Object { $_.setting })
$profileStray = @($profileValues.Keys | Where-Object { $numericNames -notcontains $_ })
$profileMissing = @($resourceNames | Where-Object { -not $profileValues.Contains($_) })
if ($profileStray.Count -or $profileMissing.Count) { Fail ("launch profile $ShippedLaunchProfile does not match the Entry settings: not numeric Entry settings: " + ($profileStray -join ', ') + '; resource settings missing: ' + ($profileMissing -join ', ')) }
$fixtureNames = @{}
foreach ($l in $fixtureSource) { if ($l -match 'const string (\w+) = "(MEGA_\w+)"') { $fixtureNames[$matches[2]] = $matches[1] } }
$fixtureSettings = @(Get-FixtureSettings $fixtureSource $fixtureNames)
if ($fixtureSettings.Count -ne $fixtureNames.Count) { Fail ("generated $($fixtureSettings.Count) fixture settings but the fixture names $($fixtureNames.Count)") }
# The runner profile carries exactly the fixture's own budgets: no path, no name receiving-v1 already supplies.
$runnerRelative = $ProfileFolder + '\' + $ShippedRunnerProfile + '.json'
$runnerSource = Join-Path $root ('BuildVerification\' + $runnerRelative)
$runnerValues = Read-LaunchProfile $runnerSource $ShippedRunnerProfile
$runnerExpected = @($fixtureNames.Keys | Where-Object { $_ -ne 'MEGA_RUNTIME_EXECUTABLE' -and -not $profileValues.Contains($_) } | Sort-Object)
if ((@($runnerValues.Keys | Sort-Object) -join ',') -cne ($runnerExpected -join ',')) { Fail ("runner profile $ShippedRunnerProfile must name exactly " + ($runnerExpected -join ', ')) }
$layout = @()
foreach ($l in (Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Computation___DataRootLayout.cs')) { if ($l -match 'const string (\w+Child) = "([^"]+)"') { $layout += $matches[2] } }
$startupConstraint = @()
$collect = $false
foreach ($l in (Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Mechanism___StartupPaths.cs')) {
  if ($l -match '^\s*// \[Constraint\] Which paths each mode admits') { $collect = $true }
  if ($collect) { if ($l -match '^\s*//') { $startupConstraint += ($l -replace '^\s*//\s?', '') } else { break } }
}
if ($startupConstraint.Count -eq 0) { Fail 'StartupPaths lost its path Constraint; the generator needs review' }

# host evidence (read-only observations of this machine, recorded as the STAGING host; not a capability proof)
$host_ = Get-HostEvidence $ChromeImage
$chrome = $host_.chrome; $mfInfo = $host_.mediaFoundation
$os = [pscustomobject]@{ Caption = $host_.os; Version = $host_.osVersion; OSArchitecture = $host_.osArchitecture }; $release = $host_.dotNetFrameworkRelease
# Real encoder outcome: recorded only when Test-EncoderReceipt accepts the receipt for this stage (see there); anything else is
# rejected with its reason and the slot stays NOT RECORDED.
$encoder = [ordered]@{ recorded = $false; rejected = $null; meaning = 'real encoder outcome evidence is owed: an accepted receipt naming the required cases, hashing the staged encoder assemblies and declaring those cases in this build is not yet supplied' }
if ($EncoderEvidence) {
  if (-not (Test-Path -LiteralPath $EncoderEvidence -PathType Leaf)) { Fail "no encoder evidence file $EncoderEvidence" }
  if (-not $EvidenceDir) { Fail '-EncoderEvidence needs -EvidenceDir (the case listing is written there)' }
  $stagedEncoder = @{}
  foreach ($fo in $folders) { foreach ($x in $fo.files) { if ($x.Path -like 'Mega.TestExecutionEvidence.Encodes_EvidenceVideos*.dll') { $stagedEncoder[$x.Path] = $x.Sha256 } } }
  $verdict = Test-EncoderReceipt $EncoderEvidence $EncoderEvidenceCases $out $stagedEncoder (Join-Path $EvidenceDir 'encoder-gate')
  if (-not $verdict.ok) { $encoder['rejected'] = "${EncoderEvidence}: $($verdict.why)"; Write-Output "NOTE encoder evidence not recorded: $($verdict.why)" }
  else {
    $encoder = [ordered]@{ recorded = $true; rejected = $null; path = $EncoderEvidence; sha256 = (Get-Sha $EncoderEvidence); run = $verdict.receipt.run; build = $verdict.receipt.build
      cases = @($verdict.cases); testAssembly = $verdict.assembly; testAssemblySha256InThisBuild = $verdict.testAssemblySha256; testAssemblySameAsRan = $verdict.testAssemblySameAsRan; boundEncoderFiles = @($verdict.boundEncoderFiles)
      meaning = 'a passing acceptance receipt whose inputs hash the staged encoder assemblies and whose named required cases are Facts of this build''s test assembly; the receipt is unsigned and its hashes bind code, while an actual encoding claim rests on the required-case semantics and independent review of the recorded run, build and platform, not on staging' }
  }
}
$host_['encoderOutcome'] = $encoder

$longest = 0
foreach ($set in @($folders) + @($runner)) { foreach ($x in $set.files) { $len = ($StageRoot + '\' + $set.stageName + '\' + $x.Path).Length; if ($len -gt $longest) { $longest = $len } } }
if ($longest -ge 260) { Fail "the longest staged path is $longest characters; stage into a shorter root" }
# TRANSFER.md
$entryFolder = @($folders | Where-Object { $_.assembly -like '*Runs_RuntimeCommands.Entry' })[0]; $entryFolderName = $entryFolder.stageName; $entryAssemblyName = $entryFolder.assembly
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
Line "``powershell -NoProfile -ExecutionPolicy Bypass -File <stage>\$ScriptName -Verify -StageRoot <stage> -ExpectedManifestSha256 <hash>`` re-hashes every file (hidden files included) against ``$ManifestName`` and names missing, changed and extra files. The manifest is trusted only as far as the hash you give: carry the manifest's sha256 SEPARATELY from the stage (the staging output prints it and records it as ``stage-manifest.sha256.txt``), and always pass it. Without it, -Verify proves only that the stage matches its own manifest. Keep the stage root short: this one is $($StageRoot.Length) characters and its longest staged path is $longest (limit 260)."
Line ""
Line "## 2. What the staged product needs, and what it does not"
Line ""
Line "- Runtime prerequisites on the receiving host, reported, not installed: Windows 10 or Server 2016 or later (creation-time job containment; unsupported hosts refuse), .NET Framework 4.7.2 or later (the Entry builds for ``$entryRid``), Chrome for the live mode (``MEGA_BROWSER_EXECUTABLE``), the OS Media Foundation H.264 encoder for video jobs. Starting the program is not proof that video encoding works."
Line "- Rebuild-only inputs: the .NET SDK, the 4.7.2 targeting pack and the NuGet package cache are inputs of REBUILDING from source, listed with their hashes in ``$ManifestName`` (``inputs``). No staged assembly references them (closure check, section 8), and the staged-EXE runs that -Prove records (refusal-runs.json in the -Prove evidence folder, outside the stage and not part of its manifest) were made with none of them named in the child's environment, PATH or working directory. Evidence limit: those runs covered refusal and read modes only, on the staging host where the SDK, cache and source tree were present but not reachable from the child's environment. Live, worker and recovery modes, Chrome, the encoder and the Unsafe redirects have not been exercised from the stage."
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
Line "## 4. Settings of the Entry executable (generated from RuntimeCommandEntry.ReadDeployment and ReadResources)"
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
Line "Recorded on the STAGING host ($($host_.machine)). Nothing here is a fact about the receiving host."
Line ("- Course browser image, pinned Chromium (staging host): " + $(if ($chrome.present) { "``$($chrome.path)``, file version $($chrome.fileVersion), product version $($chrome.productVersion), $($chrome.size) bytes, sha256 ``$($chrome.sha256)``." } else { "NOT FOUND at ``$ChromeImage``." }) + " The course drives this pinned image; an installed Chrome is not used and not recorded. It is a host prerequisite, not part of the stage.")
Line ("- Media Foundation (staging host): " + $(if ($mfInfo.present) { "``mfreadwrite.dll`` $($mfInfo.fileVersion) present (presence only)." } else { "``mfreadwrite.dll`` NOT present." }))
Line ("- Real encoder outcome: " + $(if ($encoder.recorded) { "receipt ``$($encoder.path)`` (run ``$($encoder.run)``, build ``$($encoder.build)``), sha256 ``$($encoder.sha256)``, naming $(@($encoder.cases).Count) passing case(s) (Facts of ``$($encoder.testAssembly)`` in this build; test assembly bytes identical to the run's: $($encoder.testAssemblySameAsRan)) and hashing the staged encoder assemblies ($(@($encoder.boundEncoderFiles).Count) files) as run: $(@($encoder.cases) -join '; '). Caveat: " + $encoder.meaning + "." } else { "NOT RECORDED. $($encoder.meaning)." + $(if ($encoder.rejected) { " A supplied receipt was rejected: $($encoder.rejected)." } else { '' }) }))
Line "- Staging host: $($os.Caption) $($os.Version) $($os.OSArchitecture), .NET Framework release $release."
Line "- Receiving host: run ``-Verify`` there (it prints and, with ``-EvidenceDir``, writes ``receiving-host-evidence.json``: the pinned course Chromium path, version and sha256 (pass ``-ChromeImage`` where the course browser lives elsewhere), Media Foundation presence, OS and Framework release). Record the receiving host's encoder outcome as its own acceptance receipt; the stage cannot produce it."
Line ""
Line "## 7. Rebuild inputs (not needed to run the stage)"
Line ""
Line "- SDK ``$($global.sdk.version)`` (rollForward ``$($global.sdk.rollForward)``) at ``%USERPROFILE%\.dotnet``; the 4.7.2 targeting pack at ``C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2`` ($($targeting.Count) referenced files hashed); restore source: the single global package folder ``$packageRoot`` (no other source); packages ($($packages.Count) asset uses) with versions and hashes are listed in ``$ManifestName`` under ``inputs.packages``. A rebuild on another host needs exactly these; the rebuilt output must match the manifest's file hashes only if the same inputs are present."
Line ""
Line "## 8. Closure, and what staging does not show"
Line ""
foreach ($c in $closure) { Line "- Closure of ``$($c.folder)``: $($c.assemblies) assemblies, 0 unresolved references." }
Line ("- Package runtime copies whose version differs between the two folders: " + $(if ($differing.Count) { $differing -join '; ' } else { 'none' }) + ". The runner process loads the fixture folder beside its own AppDomain; whether the differing copies conflict there is for the real-path run (the runner ``.config`` and redirects belong to its owned test copy).")
Line ("- Not shown by staging: a live start through the real path, the FitSharp runner loading the staged fixture (the runner ``.config`` and Unsafe redirect belong to the real-path author's owned test copy), " + $(if ($encoder.recorded) { "an encoder outcome of THIS host (the recorded acceptance run's claim about the staged encoder code, section 6)" } else { "a real encoder outcome (section 6: NOT RECORDED)" }) + ", the portable review of a copied bundle, and the company-laptop commissioning items (company endpoint inventory and parity, company login mapping, Jenkins, five-runner isolation, REQ-046 measurements).")
Line "- Vocabulary limits to disclose with the transfer: ``FitSharpVocabulary`` is provisional development vocabulary; TAB-delimited fields cannot carry a literal TAB; ``FinalizationIdentity`` is refused visibly (UnsupportedFinalization); non-empty ``meaningFingerprint`` and similar fields are refused before launch."
Line ""
Line "## 9. Launch profile"
Line ""
Line ('- Every launch (course, product tests, `-Prove`, receiving) takes its resource settings from the shipped profile `' + $profileRelative + '` (' + $profileValues.Count + ' settings; sha256 recorded in `' + $ManifestName + '` `launchProfile`). Its derivation is `BuildVerification\' + $ProfileFolder + '\profile-derivation.md` at the source commit; values marked PENDING there await measurement. Record the profile name and sha256 with every run.')
Line ('- Prove the stage: `powershell -NoProfile -ExecutionPolicy Bypass -File <source>\BuildVerification\' + $ScriptName + ' -Prove -StageRoot <stage> -EvidenceDir <new folder> -ExpectedManifestSha256 <hash> -LaunchProfile ' + $ShippedLaunchProfile + '`. It refuses without `-LaunchProfile` or when the stage ships no profile of that name, and writes the applied profile values into `refusal-runs.json`.')
Line ('- The runner side reads its own five fixture budgets from the second shipped profile `' + $runnerRelative + '` (' + $runnerValues.Count + ' settings; `runnerProfile` in the manifest). The two profiles share no name and are always applied together.')
Line '- The stock FitSharp runner starts the fixture, and the fixture starts the runtime host, which inherits the runner''s environment and refuses (exit 1) without these settings. So both profiles'' settings must be in the environment of the process that starts the runner:'
Line ('  - Desktop Jenkins course: `Invoke-JenkinsController.ps1 ... -LaunchProfile <stage>\' + $profileRelative + ' -LaunchProfileSha256 <sha256> -RunnerProfile <stage>\' + $runnerRelative + ' -RunnerProfileSha256 <sha256>` (sha256 values from the manifest) puts every setting of both into the controller environment; each build step, runner and host inherits them, and `controller-launch.json` records names, sha256 and values.')
Line '  - Any other launcher (company Jenkins agent, FitNesse, a console): before starting the runner, set each `environment` entry of both profiles as a process environment variable, unchanged and all together, and record both sha256 values with the run. Never set them machine- or user-wide, and never edit single values for one run.'
Line ""
Line "## 10. Review one data root (on the machine that produced it)"
Line ""
Line '```powershell'
Line ('$exe = ''<stage>\' + $entryFolderName + '\' + $entryAssemblyName + '.exe''')
Line ('$p = Get-Content -Raw ''<stage>\' + $profileRelative + ''' | ConvertFrom-Json')
Line 'foreach ($k in $p.environment.PSObject.Properties) { Set-Item ("env:" + $k.Name) $k.Value }'
Line '$env:MEGA_DATA_ROOT = ''<data root>''; $env:MEGA_PUBLICATION_ROOT = ''<publication root>''; $env:TEMP = $env:TMP = ''<fresh empty folder>'''
Line '& $exe --mega-review locate --max-items 10 --max-bytes 65536 --format json'
Line '& $exe --mega-review overview --execution <executionId> <activationId> --format json'
Line '& $exe --mega-review rows --execution <executionId> <activationId> --max-items 16 --format json'
Line '& $exe --mega-review evidence --execution <executionId> <activationId> --item-id <id> --inventory-revision <r> --generation <g> --length <n> --sha256 <sha> --offset 0 --max-bytes <n> --out-file <absolute new file>'
Line '```'
Line ""
Line '- `--max-items` is 1..20; `--max-bytes` is at most 23592960. The `evidence` arguments are copied from an `EvidenceReference` in an `overview` or `rows` answer.'
Line '- An acceptance run lists each test''s roots in `receipt.json` `results[].printedRoots` (the test''s own `MEGA_TEST_ROOT data=` / `publication=` lines) under its `tempRoot`. Managed fixtures keep a root only when the test fails.'
Line ""
Line "## 11. What may leave the run machine"
Line ""
Line '- A raw data root is deliberately NOT portable: its catalog entry binds the absolute root, so a copied root answers history as `Foreign`.'
Line '- Supported route, all on the run machine: (1) write each needed review page with `--format json` to a file and export each needed evidence item with `evidence ... --out-file`; (2) run `Invoke-JenkinsEvidence.ps1 -Mode Report -InputFile <manifest> -OutputDirectory <workspace>` over those exports; (3) copy only those outputs (the exported pages and files, and Report''s `mega-run.json`, `mega-index.html`, `run/<runId>/**`). The Jenkins course exports and reports inside the controller workspace before archiving, and archives only the Report outputs.'
$transferText = $md.ToString()
$transferPath = Join-Path $StageRoot $TransferName
[IO.File]::WriteAllText($transferPath, $transferText, (New-Object System.Text.UTF8Encoding($false)))
Copy-Item -LiteralPath $PSCommandPath -Destination (Join-Path $StageRoot $ScriptName)
New-Item -ItemType Directory -Path (Join-Path $StageRoot $ProfileFolder) | Out-Null
Copy-Item -LiteralPath $profileSource -Destination (Join-Path $StageRoot $profileRelative)
$profileSha = Get-Sha (Join-Path $StageRoot $profileRelative)
if ($profileSha -ne (Get-Sha $profileSource)) { Fail "the staged launch profile does not hash as its source $profileSource" }
Copy-Item -LiteralPath $runnerSource -Destination (Join-Path $StageRoot $runnerRelative)
$runnerSha = Get-Sha (Join-Path $StageRoot $runnerRelative)
if ($runnerSha -ne (Get-Sha $runnerSource)) { Fail "the staged runner profile does not hash as its source $runnerSource" }

$loose = @(
  [pscustomobject]@{ path = $TransferName; sha256 = (Get-Sha $transferPath) },
  [pscustomobject]@{ path = $ScriptName; sha256 = (Get-Sha (Join-Path $StageRoot $ScriptName)) },
  [pscustomobject]@{ path = $profileRelative; sha256 = $profileSha },
  [pscustomobject]@{ path = $runnerRelative; sha256 = $runnerSha }
)
$manifest = [ordered]@{
  schema = 1
  stagedUtc = (Get-Date).ToUniversalTime().ToString('o')
  source = [ordered]@{ commit = $commit; branch = $branch; remote = ($remote -join ''); treeClean = $true; buildName = $BuildName; builtUtc = $provenance.builtUtc; workspaceFilesChecked = @($provenance.workspace.PSObject.Properties).Count; workspaceMatchesBuild = $true }
  folders = @($folders | ForEach-Object { [ordered]@{ name = $_.name; stageName = $_.stageName; assembly = $_.assembly; project = $_.project; fileCount = $_.files.Count; files = @($_.files | ForEach-Object { [ordered]@{ path = $_.Path; size = $_.Size; sha256 = $_.Sha256 } }) } })
  runner = [ordered]@{ name = 'runner'; stageName = 'runner'; package = $runner.package; version = $runner.version; variant = $runner.variant; sourceFolder = $runner.sourceFolder; nupkgSha256 = $runner.nupkgSha256; nupkgSha512 = $runner.nupkgSha512; fileCount = $runnerCopied.Count; files = @($runnerCopied | ForEach-Object { [ordered]@{ path = $_.Path; size = $_.Size; sha256 = $_.Sha256 } }) }
  loose = $loose
  launchProfile = [ordered]@{ name = $ShippedLaunchProfile; path = $profileRelative; sha256 = $profileSha; settingCount = $profileValues.Count }
  runnerProfile = [ordered]@{ name = $ShippedRunnerProfile; path = $runnerRelative; sha256 = $runnerSha; settingCount = $runnerValues.Count }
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
$manifestSha = Get-Sha $manifestPath
if ($EvidenceDir) {
  New-Item -ItemType Directory -Force -Path $EvidenceDir | Out-Null
  Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $EvidenceDir $ManifestName)
  Copy-Item -LiteralPath $transferPath -Destination (Join-Path $EvidenceDir $TransferName)
  [IO.File]::WriteAllText((Join-Path $EvidenceDir 'stage-manifest.sha256.txt'), $manifestSha + "`r`n")
}
$productFiles = ($folders | ForEach-Object { $_.files.Count } | Measure-Object -Sum).Sum
Write-Output ("PASS staged $productFiles product files in " + $folders.Count + " folders plus $($runnerCopied.Count) runner files into $StageRoot for commit $commit; $ManifestName and $TransferName written; longest staged path $longest")
Write-Output "manifest sha256 $manifestSha  (carry this apart from the stage; -Verify -ExpectedManifestSha256 binds the manifest to it)"
exit 0
