# Stages the two shipping folders of ONE fresh verified build, whole, into a fresh owned short root, and writes the
# dependency inventory and transfer instructions that tie the stage to its exact source commit. Three modes (a failed stage run leaves its half-written StageRoot behind, which has no manifest and which -Verify refuses; a stage is never reused):
#   stage (default): -BuildName out-X -StageRoot C:\short\new-path [-EvidenceDir ...] [-RunnerPackage ...] [-ChromeImage ...]
#   -Prove: run the staged Entry from the stage, each child in its own owned kill-on-close Job with an exactly given environment, through its refusal cases (runs from the source tree: it uses the Job facility there)
#   -Verify: re-hash a (transferred) stage against its stage-manifest.json, hidden files included; needs nothing but the stage itself. Pass -ExpectedManifestSha256 (carried apart from the stage) to bind the manifest too, and it prints this host's Chrome and Media Foundation facts for the receiving side to record
# The shipped set is the whole resolved output folder of each Role=Entry project in the build's inventory.json (no file
# list), plus the whole stock FitSharp runner variant folder. Nothing is installed; no machine or user environment, registry,
# PATH or policy is changed; the package cache and every other tree are only read. Writes go under StageRoot (and
# EvidenceDir), with one deliberate exception: stage mode also writes, OUTSIDE StageRoot, the one active
# <StageRoot>.evidence.settings sibling file StartupPaths.AdmitOwnStageSettings derives - copied from the shipped
# default INSIDE the stage, and only when that sibling is absent; existing bytes there are never touched.
param(
  [string]$BuildName = '',
  [string]$StageRoot = '',
  [string]$EvidenceDir = '',
  [string]$RunnerPackage = '',
  [string]$RunnerVariant = 'net462',
  [string]$ChromeImage = 'C:\Program Files\Google\Chrome\Application\chrome.exe',
  [string]$EncoderEvidence = '',
  # The shipping Product Fact observes natural encoding during the same runner's next execution.
  [string[]]$EncoderEvidenceCases = @(
    'Mega.Tests.ProductGoals.LiveSuccessorEncodingCompletionProductTest.AcceptedVideoCompletes_WhileTheSuccessorExecutionsOwnAuthoredCommandIsOutstanding_ThenThatCommandPassesAndReleases'),
  [string]$ExpectedManifestSha256 = '',
  [switch]$Prove,
  [switch]$Verify
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$ManifestName = 'stage-manifest.json'
$TransferName = 'TRANSFER.md'
$ScriptName = 'Stage-ShippingFolders.ps1'
# ".evidence.settings" literally, matching RuntimeDeployment.EvidenceSettingsSuffix verbatim (not imported;
# that constant lives in production source this script does not reference as code).
$EvidenceSettingsSuffix = '.evidence.settings'
$EvidenceSettingsDefaultName = 'evidence.settings.default'
$MaxStageRootLength = 40
$HashModuleManifest = Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Utility\Microsoft.PowerShell.Utility.psd1'
Import-Module -Name $HashModuleManifest -ErrorAction Stop

function Get-Sha([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
# A named setting starts a block; adjacent comments with at least five whitespace characters after the U+25C6
# specification marker continue it. Another line or unknown setting ends the block. Sentence punctuation does not end a
# continuation.
function Get-FixtureSettings([string[]]$Lines, [hashtable]$Names) {
  $fixtureSettings = @()
  $current = $null
  foreach ($l in $Lines) {
    if ($l -match '^\s*//\u25C6\s+(MEGA_\w+): (.*)$') {
      $current = $null
      if ($Names.ContainsKey($matches[1])) {
        $current = [pscustomobject]@{ setting = $matches[1]; meaning = $matches[2].Trim() }
        $fixtureSettings += $current
      }
    }
    elseif ($l -match '^\s*//\u25C6\s{5,}(\S.*)$' -and $null -ne $current) { $current.meaning = $current.meaning + ' ' + $matches[1].Trim() }
    else { $current = $null }
  }
  return $fixtureSettings
}
function Fail([string]$Text) { Write-Output ('FAIL ' + $Text); exit 1 }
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
# Copies Source to Destination only when Destination is absent, returning whether it copied. File.Copy's own
# overwrite:$false is the actual no-overwrite primitive (atomic fail-if-exists at the OS level) rather than a
# separate Test-Path then Copy-Item, which is a race a concurrent or repeated attempt at the same Destination
# could win and silently overwrite - Copy-Item itself would overwrite an existing file even without -Force.
# Destination already existing (any bytes) is the one outcome this swallows; any other failure - including
# Destination still missing afterwards, which means the IOException was not actually about it existing -
# rethrows, so the caller fails honestly rather than mistaking a real problem for "already there".
function Copy-SettingsIfAbsent([string]$Source, [string]$Destination) {
  try { [IO.File]::Copy($Source, $Destination, $false); return $true }
  catch [IO.IOException] {
    if (Test-Path -LiteralPath $Destination -PathType Leaf) { return $false }
    throw
  }
}

# Observations of THIS host, read only; a Media Foundation DLL's presence is not an encoder outcome.
function Get-HostEvidence([string]$Chrome) {
  $c = [ordered]@{ path = $Chrome; present = (Test-Path -LiteralPath $Chrome -PathType Leaf) }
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
  $selHit = @($inputs.Keys | Where-Object { $_ -like 'selected:*' -and (Split-Path $_ -Leaf) -eq (Split-Path $built -Leaf) })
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

# The -Prove configuration. This is configuration completeness only: it says each arrangement holds the keys the source
# requires, not that any startup, owner profile or runtime qualifies.
# A case's mode follows its first argument as the Entry's own Mode does. Nothing here launches anything.
function Get-ProveMode([object[]]$Arguments) {
  if (-not @($Arguments).Count) { return $null }
  $first = [string]$Arguments[0]
  if ($first -ceq '--mega-shared-worker') { return 'SharedWorker' }
  if ($first -ceq '--mega-recover') { return 'Recovery' }
  if ($first -ceq '--mega-review') { return 'Review' }
  if ($first -ceq '--mega-final-wait') { return 'FinalWait' }
  if ($first.StartsWith('--mega-', [StringComparison]::Ordinal)) { return $null }
  return 'Live'
}
# The publication-root character budget the producing-mode cases must stay inside: the Entry's own producing limit
# (RuntimeDeployment.MaximumProducingPublicationRootLength), above which it refuses at startup. The sibling data root
# is one character longer, far inside its own 118-character limit.
$PublicationRootMaximum = 44
# Each case declares its own exit and output. A startup refusal requires its exact single stderr line and empty
# stdout. A successful case checks its declared report file or stdout. 'all' omits every setting on purpose.
function Get-ProveCases([string]$Exe, [string]$Data, [string]$Pub, [string]$Scratch, [string]$Report) {
  $liveEnv = [ordered]@{ MEGA_DATA_ROOT = $Data; MEGA_PUBLICATION_ROOT = $Pub; MEGA_BROWSER_EXECUTABLE = $Exe }
  $readEnv = [ordered]@{ MEGA_DATA_ROOT = $Data; MEGA_PUBLICATION_ROOT = $Pub }
  $finalEnv = [ordered]@{ MEGA_DATA_ROOT = $Data; MEGA_PUBLICATION_ROOT = $Pub }
  $missingPub = [ordered]@{ MEGA_DATA_ROOT = $Data; MEGA_PUBLICATION_ROOT = (Join-Path $Scratch 'no-such-pub') }
  # The 4 live positions are shape-valid only (nonempty endpoint, positive PID, nonnegative ticks, 64 lower-hex
  # digest): this is not a credential or OS-authority claim, just enough shape to pass RuntimeArguments.ParseLive
  # so the case actually reaches ReadDeployment instead of failing Parse for the wrong reason.
  $liveShapeValid = @('mega-prove-endpoint', '1', '0', ('0' * 64))
  return @(
    @('no arguments', @(), @{}, @(2), 'invalid invocation: no runtime mode was selected'),
    @('unknown mode', @('--mega-bogus'), @{}, @(2), 'invalid invocation: unknown reserved mode'),
    @('live without deployment', $liveShapeValid, @{}, @(2), 'deployment refused: MEGA_DATA_ROOT is missing', $null, 'all'),
    @('worker without deployment', @('--mega-shared-worker', 'ROOT', 'EXECUTION', 'ACTIVATION', '0'), @{}, @(2), 'deployment refused: MEGA_DATA_ROOT is missing', $null, 'all'),
    @('recovery without deployment', @('--mega-recover', 'e1', 'a1'), @{}, @(2), 'deployment refused: MEGA_DATA_ROOT is missing', $null, 'all'),
    @('review without deployment', @('--mega-review', 'overview', '--execution', 'e1', '--activation', 'a1'), @{}, @(2), 'deployment refused: MEGA_DATA_ROOT is missing', $null, 'all'),
    @('final wait without deployment', @('--mega-final-wait', '--empty', '--report-file', $Report), @{}, @(2), 'deployment refused: MEGA_DATA_ROOT is missing', $null, 'all'),
    @('review of an empty data root with an absent publication root', @('--mega-review', 'locate', '--max-items', '1', '--max-bytes', '65536'), $missingPub, @(0), @('traversalComplete: true', 'items: 0')),
    @('live with the wrong argument count (a parser refusal, not a path check)', @('x'), $liveEnv, @(2), 'invalid invocation: the private live host requires exactly 4 positional arguments'),
    @('review of an empty data root', @('--mega-review', 'locate', '--max-items', '1', '--max-bytes', '65536'), $readEnv, @(0), @('traversalComplete: true', 'items: 0')),
    @('final wait over an empty selection', @('--mega-final-wait', '--empty', '--report-file', (Join-Path $Scratch 'final-wait-ran.txt')), $finalEnv, @(0), @('Ready (0)', 'selected: 0'), (Join-Path $Scratch 'final-wait-ran.txt'))
  )
}
# Every arrangement against the source-derived rows: a case that refuses before any read holds no setting; a case that
# omits everything holds none, and refuses on its mode's first Required read; any other case holds every Required key.
# A producing mode's publication root also stays within the budget above.
function Assert-ProveArrangement([object[]]$Cases, [object[]]$Rows, [int]$PublicationMaximum) {
  $read = @($Rows | ForEach-Object { $_.setting })
  foreach ($case in $Cases) {
    foreach ($key in $case[2].Keys) { if ($read -cnotcontains $key) { throw "-Prove case '$($case[0])' holds $key, which no Entry row reads" } }
    $mode = Get-ProveMode $case[1]
    $held = $case[2]
    if (-not $mode) {
      if ($held.Count) { throw "-Prove case '$($case[0])' refuses before any read but holds settings" }
      continue
    }
    $required = @($Rows | Where-Object { $_.$mode -ceq 'Required' } | ForEach-Object { $_.setting })
    if (-not $required.Count) { throw "-Prove case '$($case[0])' has no Required row for $mode" }
    if ($case[6] -ceq 'all') {
      if ($held.Count) { throw "-Prove case '$($case[0])' names every setting omitted but holds $($held.Count)" }
      if ($case[4] -cne "deployment refused: $($required[0]) is missing") { throw "-Prove case '$($case[0])' omits everything, so it refuses on $($required[0])" }
      continue
    }
    $absent = @($required | Where-Object { -not $held.Contains($_) })
    if ($absent.Count) { throw "-Prove case '$($case[0])' lacks $($absent -join ', ') for $mode" }
    if ('Live', 'SharedWorker', 'Recovery' -ccontains $mode -and ([string]$held['MEGA_PUBLICATION_ROOT']).Length -gt $PublicationMaximum) { throw "-Prove case '$($case[0])' has a publication root over the budget of $PublicationMaximum characters (it lies under EvidenceDir)" }
  }
}

# Verify both the selected outcome and the output channel on the normally retired child.
function Test-CaseOutcome([object[]]$Case, $Job, [string]$StandardOutput, [string]$StandardError) {
  if (-not (Job-Ended $Job) -or -not $Job.SingleProcess -or $Case[3] -notcontains $Job.ExitCode) { return $false }
  if ($Job.ExitCode -eq 2) {
    return $StandardOutput -ceq '' -and $StandardError -ceq ([string]$Case[4] + [Environment]::NewLine)
  }
  if ($Case[5]) {
    if (-not (Test-Path -LiteralPath $Case[5] -PathType Leaf)) { return $false }
    $StandardOutput = [IO.File]::ReadAllText($Case[5])
  }
  return @($Case[4] | Where-Object { $_ -ne '' -and -not $StandardOutput.Contains($_) }).Count -eq 0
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
  $m = Get-Content -LiteralPath (Join-Path $StageRoot $ManifestName) -Raw | ConvertFrom-Json
  # The stage must be exactly what its manifest records before anything is run from it.
  if ($ExpectedManifestSha256 -and $ExpectedManifestSha256.ToLowerInvariant() -ne (Get-Sha (Join-Path $StageRoot $ManifestName))) { Fail "-Prove: $ManifestName does not hash to the expected $ExpectedManifestSha256; nothing was run" }
  $stageProblems = @(Test-Stage $StageRoot $m)
  if ($stageProblems.Count) { $stageProblems | ForEach-Object { Write-Output $_ }; Fail "-Prove: stage $StageRoot does not match $ManifestName; nothing was run" }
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
  $configurationProblem = $null
  try {
    $cases = @(Get-ProveCases $exe $data $pub $scratch $report)
    Assert-ProveArrangement $cases @($m.settings.entry) $PublicationRootMaximum
  }
  catch { $configurationProblem = $_.Exception.Message }
  $facility = Join-Path (Split-Path $PSScriptRoot -Parent) 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs'
  if (-not (Test-Path -LiteralPath $facility)) { Fail "-Prove runs each child in the owned Job facility of the source tree; no $facility" }
  Add-Type -Path $facility
  $results = @()
  $json = Join-Path $EvidenceDir 'refusal-runs.json'
  $record = [ordered]@{
    stage = $StageRoot; verifiedBeforeRun = $true; manifestSha256 = (Get-Sha (Join-Path $StageRoot $ManifestName)); executable = $exe; executableSha256 = (Get-Sha $exe); commit = $m.source.commit; utc = (Get-Date).ToUniversalTime().ToString('o')
    # The program under test is identified above (commit, executableSha256, manifestSha256) from the already-staged
    # build; this harness identity is the separate claim of which prover script and owned-Job facility ran it, so a
    # harness-only (oracle) change is never mistaken for a re-stage or a recompile of the staged program.
    harnessIdentity = [ordered]@{ proverScript = $PSCommandPath; proverScriptSha256 = (Get-Sha $PSCommandPath); ownedJobFacility = $facility; ownedJobFacilitySha256 = (Get-Sha $facility) }
    configurationComplete = ($null -eq $configurationProblem); configurationProblem = $configurationProblem
    note = 'Each run: the staged Entry from the stage folder, created in its own kill-on-close Job (JobLaunch.RunWithEnvironment, 30 s bound) with exactly SystemRoot, windir, TEMP, TMP and a system32-only PATH plus the case''s named MEGA_* values, which are only ever the three external deployment inputs (nothing of the launcher''s environment, and no budget or capacity, because none is an input); no developer root, SDK, package cache or output folder is named. job = the actual returned Job accounting of that run. Refusal and read cases only: no live start, no Chrome, no encode. Any unexpected result stops before another child.'
    cases = @()
  }
  if ($null -ne $configurationProblem) { Save-JobEvidence $json $record; Fail ('-Prove: ' + $configurationProblem + '; nothing was run') }
  $caseNumber = 0
  foreach ($case in $cases) {
    $caseNumber++
    $env_ = New-Object 'System.Collections.Generic.Dictionary[string,string]'
    foreach ($k in $baseEnv.Keys) { $env_[$k] = [string]$baseEnv[$k] }
    foreach ($k in $case[2].Keys) { $env_[$k] = [string]$case[2][$k] }
    $quoted = @('"' + $exe + '"'); foreach ($a in $case[1]) { $quoted += ('"' + $a + '"') }
    $stdout = Join-Path $scratch ('case-{0:00}.stdout.txt' -f $caseNumber); $stderr = Join-Path $scratch ('case-{0:00}.stderr.txt' -f $caseNumber)
    # The first missing setting is also checked against the source-derived read order.
    $refusal = $case[3] -contains 2
    $caseRecord = [pscustomobject]@{
      name = $case[0]; arguments = @($case[1]); environmentNames = @($env_.Keys); command = ($quoted -join ' '); exitCode = $null
      acceptedExit = @($case[3]); outputCheckRequired = $true
      requiredOutputSource = $(if ($refusal) { 'stderr' } elseif ($case[5]) { $case[5] } else { 'stdout' })
      requiredOutputText = @($case[4])
      firstMissingSettingSourceExpectation = $(if ($case[6] -ceq 'all') { $case[4] } else { $null })
      mustExist = $case[5]; ok = $false; error = $null; job = $null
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
      $standardOutput = if (Test-Path -LiteralPath $stdout) { [IO.File]::ReadAllText($stdout) } else { '' }
      $standardError = if (Test-Path -LiteralPath $stderr) { [IO.File]::ReadAllText($stderr) } else { '' }
      $caseRecord.output = ($standardOutput + $standardError).Trim()
      $caseRecord.ok = Test-CaseOutcome $case $job $standardOutput $standardError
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
$branch = ((@(& $git -C $root branch --show-current)) -join '').Trim()
if ($LASTEXITCODE -ne 0) { Fail 'could not read the source branch' }
$sourceCheckout = if ($branch) { "branch ``$branch``" } else { 'detached HEAD' }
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
$runnerArchiveBytes = [IO.File]::ReadAllBytes($nupkgEarly)
$sha512 = [Security.Cryptography.SHA512]::Create()
try { $haveSha512 = [Convert]::ToBase64String($sha512.ComputeHash($runnerArchiveBytes)) }
finally { $sha512.Dispose() }
if ($wantSha512 -cne $haveSha512) { Fail "$nupkgEarly does not hash to the SHA-512 its own .sha512 records; nothing was staged" }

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
# Bind the bytes actually copied to the same package snapshot whose SHA-512 was checked above.
Add-Type -AssemblyName System.IO.Compression
$prefix = "lib/$RunnerVariant/"
$packageFiles = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
$packageStream = [IO.MemoryStream]::new($runnerArchiveBytes, $false)
$sha256 = [Security.Cryptography.SHA256]::Create()
try {
  $runnerArchiveSha256 = [BitConverter]::ToString($sha256.ComputeHash($runnerArchiveBytes)).Replace('-', '').ToLowerInvariant()
  $archive = [IO.Compression.ZipArchive]::new($packageStream)
  try {
    foreach ($entry in $archive.Entries) {
      if (-not $entry.Name -or -not $entry.FullName.StartsWith($prefix, [StringComparison]::Ordinal)) { continue }
      $relative = $entry.FullName.Substring($prefix.Length)
      if ($packageFiles.ContainsKey($relative)) { Fail "duplicate FitSharp package entry: $($entry.FullName)" }
      $member = $entry.Open()
      try { $packageFiles.Add($relative, [BitConverter]::ToString($sha256.ComputeHash($member)).Replace('-', '').ToLowerInvariant()) }
      finally { $member.Dispose() }
    }
  } finally { $archive.Dispose() }
} finally { $sha256.Dispose(); $packageStream.Dispose() }
if ($runnerCopied.Count -ne $packageFiles.Count) { Fail "staged FitSharp $RunnerVariant members differ from the package" }
foreach ($file in $runnerCopied) {
  $relative = $file.Path.Replace('\', '/')
  if (-not $packageFiles.ContainsKey($relative) -or $file.Sha256 -cne $packageFiles[$relative]) {
    Fail "staged FitSharp file does not match the package: $relative"
  }
}
$runner = [pscustomobject]@{
  name = 'runner'; stageName = 'runner'; package = 'fitsharp'; version = $runnerVersionEarly; variant = $RunnerVariant; sourceFolder = $runnerLib
  nupkgSha512 = $wantSha512
  nupkgSha256 = $runnerArchiveSha256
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
$dotnet = Get-MegaDotnetRoot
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
# Sources are UTF-8 (BOM-less); Windows PowerShell would otherwise decode them with the ANSI code page.
function Read-Source([string]$Relative) { Get-Content -Encoding UTF8 -LiteralPath (Join-Path $root $Relative) }
function Eval-Need([string]$Expression, $Vars) {
  $pattern = 'Need\.\w+|RuntimeMode\.\w+|\w+|\|\||==|\?|:|\(|\)'
  if (([regex]::Replace($Expression, $pattern, '')).Trim()) { throw "unsupported condition: $Expression" }
  $tokens = @([regex]::Matches($Expression, $pattern) | ForEach-Object { $_.Value })
  $script:pos = 0
  function Peek { if ($script:pos -lt $tokens.Count) { $tokens[$script:pos] } else { '' } }
  function Primary {
    $t = $tokens[$script:pos]; $script:pos++
    if ($t -eq '(') { $v = Ternary; $script:pos++; return $v }
    if ($t.StartsWith('Need.')) { return $t.Substring(5) }
    if ($t -ceq 'true') { return $true }
    if ($t -ceq 'false') { return $false }
    if ($t -ceq 'mode') {
      if ($tokens[$script:pos] -cne '==' -or $tokens[$script:pos + 1] -cnotmatch '^RuntimeMode\.(\w+)$') { throw "unsupported condition: $Expression" }
      $script:pos += 2
      return $Vars['mode'] -ceq $matches[1]
    }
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
  if ($script:pos -ne $tokens.Count) { throw "unsupported condition: $Expression" }
  if ($v -eq $true) { return 'Required' } elseif ($v -eq $false) { return 'Ignored' } else { return [string]$v }
}
# Derive settings only from the Entry reader's approved statements and actual mode declarations.
# Skip only literal approved derivations. Refuse unrecognized shapes, missing or duplicate settings, and detected reads elsewhere.
# Helper bodies, earlier Run flow, and indirect or spaced reader calls are outside this scan.
function Get-RuntimeModes([string[]]$DeployLines) {
  $declared = @($DeployLines | Where-Object { $_ -cmatch '^\s*internal enum RuntimeMode \{ \w+(, \w+)* \}\s*$' })
  if ($declared.Count -ne 1) { throw 'RuntimeDeployment does not declare RuntimeMode in its one-line form; the settings generator needs review' }
  return @(($declared[0] -replace '^.*\{ | \}\s*$', '') -split ', ')
}
function Get-MethodStatements([string[]]$Lines, [string]$Signature) {
  $starts = @(0..($Lines.Count - 1) | Where-Object { $Lines[$_] -cmatch ('^\s*private static ' + $Signature) })
  if ($starts.Count -ne 1) { throw "RuntimeCommandEntry does not declare one $Signature; the settings generator needs review" }
  $null = $Lines[$starts[0]] -match '^(\s*)'
  $close = $matches[1] + '}'
  $end = $starts[0] + 1
  while ($end -lt $Lines.Count -and $Lines[$end] -cne $close) { $end++ }
  if ($end -ge $Lines.Count) { throw "RuntimeCommandEntry has no end of $Signature; the settings generator needs review" }
  $body = @($Lines[($starts[0] + 1)..($end - 1)] | Where-Object { $_ -notmatch '^\s*//' })
  $text = ((($body -join ' ') -replace '\s+', ' ').Trim()) -replace '^\{ ?', ''
  return [pscustomobject]@{ first = $starts[0]; last = $end; statements = @($text -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
}
function Get-ReadRow([string]$Call, [hashtable]$Scope, [string[]]$Modes, [hashtable]$Names) {
  # The Entry reads PATHS only now: the three external deployment inputs and the standard process TEMP. The two
  # derived locations are not reads at all and are recognised as derivations below, and no numeric reader exists
  # any more, so a reintroduced numeric setting cannot pass as a known shape - it refuses here by name.
  if ($Call -cmatch '^RequirePath\(paths, RuntimeDeployment\.(\w+Setting), (?:true|false), (.+)\)$') { $kind = 'Path'; $const = $matches[1]; $expr = $matches[2] }
  elseif ($Call -cmatch '^RequireOwnImage\(paths, (.+)\)$') { return $null }
  elseif ($Call -cmatch '^RequireOwnStageSettings\(paths, (.+)\)$') { return $null }
  else { throw "unrecognised setting read: $Call" }
  # TEMP (OperatorStageRootSetting) is the standard process TEMP, not a Mega setting (RuntimeDeployment's own comment);
  # read like any other path but excluded from the Deployment settings table and from the Names closure check below.
  if ($const -ceq 'OperatorStageRootSetting') { return $null }
  if (-not $Names.ContainsKey($const)) { throw "RuntimeCommandEntry reads $const, which RuntimeDeployment does not name" }
  $row = [ordered]@{ setting = $Names[$const]; kind = $kind }
  foreach ($mode in $Modes) { $row[$mode] = if ((Eval-Need $expr $Scope[$mode]) -ceq 'Required') { 'Required' } else { 'Optional' } }
  if ($kind -eq 'Path') { $row['note'] = 'existing local physical path' }
  elseif ($kind -eq 'Count') { $row['note'] = 'positive decimal' }
  elseif ($kind -eq 'Bytes') { $row['note'] = 'positive decimal bytes' }
  else { $row['note'] = 'positive decimal milliseconds' }
  return [pscustomobject]$row
}
function Get-MethodRows([string[]]$Statements, [string[]]$Modes, [hashtable]$Names) {
  $reads = 'RuntimeDeployment\.\w+Setting'
  $lastRead = -1
  for ($i = 0; $i -lt $Statements.Count; $i++) { if ($Statements[$i] -cmatch $reads) { $lastRead = $i } }
  $scope = @{}
  foreach ($mode in $Modes) { $scope[$mode] = @{ mode = $mode } }
  $rows = @()
  $noOp = @(
    'StorageRoot dataRoot = new StorageRoot\(dataRootPath\)',
    'if \(producing && publicationRoot != null && string\.Equals\(publicationRoot, dataRootPath, StringComparison\.OrdinalIgnoreCase\)\) throw new ArgumentException\(RuntimeDeployment\.PublicationRootSetting \+ " must be distinct from " \+ RuntimeDeployment\.DataRootSetting\)',
    'if \(producing\) RequireProducingLength\(RuntimeDeployment\.DataRootSetting, dataRootPath, RuntimeDeployment\.MaximumProducingDataRootLength, "local video work"\)',
    'if \(producing\) RequireProducingLength\(RuntimeDeployment\.PublicationRootSetting, publicationRoot, RuntimeDeployment\.MaximumProducingPublicationRootLength, "staged video publication"\)',
    'string workerExclusionDirectory = dataRootPath \+ "\\\\" \+ RuntimeDeployment\.WorkerExclusionFolderName',
    'string encoderExclusionDirectory = producing \? RequireCommonApplicationData\(paths\) \+ "\\\\" \+ RuntimeDeployment\.EncoderExclusionFolderName : null'
  )
  for ($i = 0; $i -le $lastRead; $i++) {
    $s = $Statements[$i]
    if ($s -cmatch '^bool (.+)$') {
      foreach ($declarator in ($matches[1] -split ', ')) {
        if ($declarator -cnotmatch '^(\w+) = (.+)$') { throw "unsupported condition: $declarator" }
        $name = $matches[1]; $expr = $matches[2]
        foreach ($mode in $Modes) { $scope[$mode][$name] = (Eval-Need $expr $scope[$mode]) -eq 'Required' }
      }
    }
    elseif (@($noOp | Where-Object { $s -cmatch ('^' + $_ + '$') }).Count) { continue }
    elseif ($s -cmatch '^(?:string|int|long|TimeSpan) \w+ = (\w+\(.*\))$') { $rows += @(Get-ReadRow $matches[1] $scope $Modes $Names) }
    else { throw "unrecognised statement among setting reads: $s" }
  }
  return @($rows | Where-Object { $_ })
}
function Get-EntrySettings([string[]]$EntryLines, [hashtable]$Names, [string[]]$Modes) {
  if (@($Names.Values | Sort-Object -Unique).Count -ne $Names.Count) { throw 'RuntimeDeployment names one setting under two constants' }
  # The readers that may exist, and no others: one path reader for the three external inputs plus TEMP, and the
  # two derivations. The four numeric readers are gone with the 24 internal values, so this list is also a bar:
  # a numeric reader reappearing is a reintroduced operator setting and must be reviewed, not generated.
  foreach ($helper in 'RequirePath\(IStartupPaths paths, string settingName, bool directory, bool required\)',
    'RequireCommonApplicationData\(IStartupPaths paths\)',
    'RequireOwnImage\(IStartupPaths paths, bool required\)',
    'RequireOwnStageSettings\(IStartupPaths paths, bool required\)') {
    if (@($EntryLines | Where-Object { $_ -cmatch ('^\s*private static \w+ ' + $helper + '\s*$') }).Count -ne 1) { throw "RuntimeCommandEntry no longer declares $helper; the settings generator needs review" }
  }
  foreach ($retired in 'RequirePositive', 'RequirePositiveInt32', 'ReadOptionalPositive', 'RequireMilliseconds') {
    if (@($EntryLines | Where-Object { $_ -cmatch ('^\s*private static \w+ ' + $retired + '\(') }).Count) { throw "RuntimeCommandEntry declares $retired again, so a numeric operator setting has returned; the settings generator needs review" }
  }
  $deployment = Get-MethodStatements $EntryLines 'RuntimeDeployment ReadDeployment\(RuntimeMode mode,'
  if (@($EntryLines | Where-Object { $_ -cmatch '\bReadDeployment\(' }).Count -ne 2 -or @($EntryLines | Where-Object { $_ -cmatch '^\s*try \{ deployment = ReadDeployment\(invocation\.Mode, paths\); \}\s*$' }).Count -ne 1) {
    throw 'RuntimeCommandEntry no longer has its one ReadDeployment(invocation.Mode, paths) call in the expected form; the settings generator needs review'
  }
  # Exactly ONE environment read remains in the whole Entry: RequirePath's. The second one belonged to the
  # retired numeric reader, so two reads now means a reader came back or a direct read was added.
  $active = @($EntryLines | Where-Object { $_ -notmatch '^\s*//' })
  $environment = @($active | Where-Object { $_ -cmatch 'EnvironmentVariable' })
  if ($environment.Count -ne 1 -or @($environment | Where-Object { $_ -cnotmatch '^\s*string raw = Environment\.GetEnvironmentVariable\(settingName\);\s*$' }).Count) {
    throw 'RuntimeCommandEntry reads the environment other than through its one path reader; the settings generator needs review'
  }
  for ($i = 0; $i -lt $EntryLines.Count; $i++) {
    $line = $EntryLines[$i]
    if ($line -match '^\s*//') { continue }
    $inside = ($i -ge $deployment.first -and $i -le $deployment.last)
    if (-not $inside -and $line -cmatch '\bRuntimeDeployment\.\w+Setting\b') { throw "a setting is read outside ReadDeployment: $($line.Trim())" }
  }
  $rows = @(Get-MethodRows $deployment.statements $Modes $Names)
  $repeated = @($rows | Group-Object setting | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
  if ($repeated.Count) { throw ('RuntimeCommandEntry reads more than once: ' + ($repeated -join ', ')) }
  if ($rows.Count -ne $Names.Count) { throw ("generated $($rows.Count) Entry settings but RuntimeDeployment names $($Names.Count)") }
  return $rows
}
# SHIPPING-SPECIFIC BINDING, deliberately separate from the generic grammar above. Get-EntrySettings parses whatever
# names it is given, which is what lets its own controls exercise the grammar with synthetic ones; this is the only
# place that asserts WHICH names the shipping Entry may actually read. By name and not by count: a fourth input, a
# rename or a missing one is drift even when the counts still agree with each other.
function Assert-ShippingSurface([object[]]$Rows) {
  $expected = 'MEGA_BROWSER_EXECUTABLE', 'MEGA_DATA_ROOT', 'MEGA_PUBLICATION_ROOT'
  $actual = @($Rows | ForEach-Object { $_.setting } | Sort-Object)
  if (($actual -join ' ') -cne ($expected -join ' ')) { throw ('the Entry reads ' + ($actual -join ' ') + ' but the agreed external surface is ' + ($expected -join ' ')) }
}
# The fixture entry's own shipping binding: it reads NO setting at all. Counting its rows against its own names would
# agree at zero forever, so these are the positive bars instead.
function Assert-ShippingFixtureSurface([string[]]$Lines) {
  $named = @{}
  foreach ($l in $Lines) { if ($l -match 'const string (\w+) = "(MEGA_\w+)"') { $named[$matches[2]] = $matches[1] } }
  if ($named.Count) { throw ('the fixture entry names ' + (($named.Keys | Sort-Object) -join ', ') + ' again, so a runner-side operator setting has returned') }
  $active = @($Lines | Where-Object { $_ -notmatch '^\s*//' })
  if (@($active | Where-Object { $_ -cmatch 'Environment\.GetEnvironmentVariable' }).Count) { throw 'the fixture entry reads the process environment again; the settings generator needs review' }
  if (-not @($active | Where-Object { $_ -cmatch 'ChannelFraming\.MaximumFrameBytes' }).Count) { throw 'the fixture entry no longer takes its frame bound from the channel box; the settings generator needs review' }
}
# The other sources of the Entry's folder, its partial-class parts among them, neither read the environment, nor call a
# reader or ReadDeployment. A reader call is recognised, qualified or not, only in the direct form Name(, so a spaced
# call, a method group or a literal/comment holding a matching substring is not seen.
function Assert-NoSettingRead([string]$File, [string[]]$Lines) {
  $text = @($Lines | Where-Object { $_ -notmatch '^\s*//' }) -join ' '
  if ($text -cmatch 'EnvironmentVariable|\b(RequirePath|RequireCommonApplicationData|RequirePositive|RequirePositiveInt32|ReadOptionalPositive|RequireMilliseconds)\(|\bReadDeployment\(') { throw "$File reads a setting outside ReadDeployment: $($matches[0])" }
}
$deploySource = Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Value.Data___RuntimeDeployment.cs'
$entrySource = Read-Source 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Entry___RuntimeCommandEntry.cs'
$fixtureSource = Read-Source 'ProductionRealization\TestRunnerIntegration\Exposes_FitSharpFixture\Component.Entry___FitSharpFixture.cs'
$names = @{}
foreach ($l in $deploySource) { if ($l -match 'const string (\w+Setting) = "(MEGA_\w+)"') { $names[$matches[1]] = $matches[2] } }
$modes = @()
$settings = @()
try {
  $modes = @(Get-RuntimeModes $deploySource)
  $settings = @(Get-EntrySettings $entrySource $names $modes)
  Assert-ShippingSurface $settings
  foreach ($part in @(Get-ChildItem -LiteralPath (Join-Path $root 'ProductionRealization\TestExecution\Runs_RuntimeCommands') -Filter '*.cs' -File)) {
    if ($part.Name -cne 'Component.Entry___RuntimeCommandEntry.cs') { Assert-NoSettingRead $part.Name (Read-Source ('ProductionRealization\TestExecution\Runs_RuntimeCommands\' + $part.Name)) }
  }
}
catch { Fail $_.Exception.Message }
# Derive the fixture's environment rows from its own source. They are empty because the fixture reads no
# environment settings. Assert-ShippingFixtureSurface also checks the shared wire bound.
try { Assert-ShippingFixtureSurface $fixtureSource } catch { Fail $_.Exception.Message }
$fixtureNames = @{}
foreach ($l in $fixtureSource) { if ($l -match 'const string (\w+) = "(MEGA_\w+)"') { $fixtureNames[$matches[2]] = $matches[1] } }
$fixtureSettings = @(Get-FixtureSettings $fixtureSource $fixtureNames)
# The internal profile the 24 retired settings became. It does NOT all live in one owner, and an earlier
# version of this check assumed it did: it read RuntimeDeployment alone, found 18 and refused the stage as
# incomplete. The real disposition is 18 here, the 5 fixture transport budgets at the fixture entry, and the
# one wire bound at the channel box = 24, each at the owner that actually selects it. So each owner is read
# for its own values and none is compared against the whole increment's total.
# They are checked as VALUES, not restated as a list: every one must be a positive finite invariant decimal
# in the one grammar source uses for them, no declared value may be unused, and the one relation the review
# read depends on must hold. A value that disappears, turns non-positive, becomes unreadable to this gate,
# goes unused or breaks that relation is real drift and stops the stage.
function Get-ProfileValues([string[]]$Lines, [string]$Owner, [hashtable]$Known) {
  $found = [ordered]@{}
  foreach ($l in $Lines) {
    if ($l -match '^\s*internal (?:const|static readonly) \S+ (Profile\w+)\s*=\s*([^;]+);') {
      $found[$matches[1]] = $matches[2].Trim()
    }
  }
  if (-not $found.Count) { throw "$Owner declares no Profile value at all; the internal profile is incomplete" }
  $numbers = [ordered]@{}
  foreach ($k in $found.Keys) {
    $raw = $found[$k]
    $number = [long]0
    #   The three forms source actually uses, and no others: a decimal literal, a whole-millisecond TimeSpan,
    #   and one profile value named as another's definition. Anything else is unreadable rather than guessed.
    if ($raw -match '^\d+$') { $number = [long]$raw }
    elseif ($raw -match '^TimeSpan\.FromMilliseconds\((\d+)\)$') { $number = [long]$matches[1] }
    elseif ($numbers.Contains($raw)) { $number = $numbers[$raw] }
    elseif ($Known.ContainsKey($raw)) { $number = $Known[$raw] }
    else { throw "$Owner's $k is '$raw', which is not a positive finite invariant decimal this gate can read" }
    if ($number -le 0) { throw "$Owner's $k is $number, which is not positive" }
    $numbers[$k] = $number
  }
  return $numbers
}
#   A declared value nobody carries or constructs from is dead configuration, which this refuses rather than
#   printing into the receiving operator's table as if it shipped.
function Assert-ProfileValuesUsed([string[]]$Lines, [object]$Numbers, [string]$Owner) {
  $body = @($Lines | Where-Object { $_ -notmatch '^\s*//' -and $_ -notmatch '^\s*internal (?:const|static readonly) \S+ Profile\w+\s*=' }) -join ' '
  foreach ($k in $Numbers.Keys) {
    if ($body -notmatch ('\b' + [regex]::Escape($k) + '\b')) { throw "$Owner declares $k but nothing uses it" }
  }
}
$profileNumbers = @{}
try {
  $profileNumbers = Get-ProfileValues $deploySource 'RuntimeDeployment' @{}
  Assert-ProfileValuesUsed $deploySource $profileNumbers 'RuntimeDeployment'
  $fixtureProfile = Get-ProfileValues $fixtureSource 'the fixture entry' @{}
  Assert-ProfileValuesUsed $fixtureSource $fixtureProfile 'the fixture entry'
}
catch { Fail $_.Exception.Message }
# A review source page that cannot hold one stored row stops with Capacity and is never retried wider, so any
# row the Record legally admits must fit one source page. Source expresses this as a dependency; this is the
# independent check that it still holds whatever the two values become.
if ($profileNumbers['ProfileReviewSourcePageBytes'] -lt $profileNumbers['ProfileMaximumRowBytes']) {
  Fail "the review source page ($($profileNumbers['ProfileReviewSourcePageBytes'])) is below the accepted record row maximum ($($profileNumbers['ProfileMaximumRowBytes'])), so a legally written row would be unreadable"
}
# The supported wire bound is published once, by the channel box, and both entries take it from there.
$framingFile = Join-Path $root 'ProductionRealization\TestRunnerIntegration\Connects_FitSharpToRuntime\Value.Data___ScriptExecution.cs'
$framingSource = Get-Content -Encoding UTF8 -LiteralPath $framingFile
$framing = @($framingSource | Where-Object { $_ -cmatch '^\s*public const int MaximumFrameBytes = (\d+);\s*$' })
if ($framing.Count -ne 1) { Fail 'the channel box no longer publishes exactly one MaximumFrameBytes; the settings generator needs review' }
$null = $framing[0] -match '(\d+)'
$wireBound = [long]$matches[1]
if ($wireBound -ne 65536) { Fail "the supported wire bound is $wireBound, not the agreed 65536" }

# Private owner layout is not a shipping contract; source hashes bind the reached implementation.
$startupPathsFile = Join-Path $root 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Mechanism___StartupPaths.cs'
if (-not (Test-Path -LiteralPath $startupPathsFile)) { Fail 'StartupPaths source is missing; the generator needs review' }
$startupPathsSha256 = Get-Sha $startupPathsFile

# The one shipped evidence-settings default: staged INSIDE this stage (hashed below like every other loose
# file; a tampered copy fails -Verify through that same standard check, with no special-case exclusion), and
# the source the active sibling below is populated from. Exact bytes of the documented settings contract's
# Example - an initial supported desktop profile, not a measured guarantee for any particular host.
$evidenceDefaultSource = Join-Path $PSScriptRoot $EvidenceSettingsDefaultName
if (-not (Test-Path -LiteralPath $evidenceDefaultSource -PathType Leaf)) { Fail "no $EvidenceSettingsDefaultName beside $ScriptName; the shipped evidence-settings default is missing" }
$evidenceDefaultStaged = Join-Path $StageRoot $EvidenceSettingsDefaultName
Copy-Item -LiteralPath $evidenceDefaultSource -Destination $evidenceDefaultStaged
$evidenceDefaultSha256 = Get-Sha $evidenceDefaultStaged

# The active policy file, OUTSIDE this stage: this stage's own path plus the fixed suffix, exactly the
# arithmetic StartupPaths.AdmitOwnStageSettings uses (this stage's own full path IS the package's parent in
# the staged layout), so it sits beside the immutable stage and is never one of its hashed files. Copied from
# the default ONLY when absent, with File.Copy's own atomic fail-if-exists semantics - not a separate
# Test-Path then Copy-Item, which is a race a concurrent or repeated stage attempt at the same path could win
# and silently overwrite. Existing bytes, however they got there, are never touched; any other copy failure
# stops the stage rather than leaving a half-written active file (no backup, lock or deployment framework).
$activeSettingsPath = $StageRoot + $EvidenceSettingsSuffix
$activeSettingsCopied = $false
try { $activeSettingsCopied = Copy-SettingsIfAbsent $evidenceDefaultStaged $activeSettingsPath }
catch { Fail "could not create the active evidence-settings file at ${activeSettingsPath}: $($_.Exception.Message)" }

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
$entryRid = (($manifests | Where-Object { $_.Assembly -like '*Runs_RuntimeCommands.Entry' } | Select-Object -First 1).Lines | Where-Object { $_ -like 'runtimeidentifier=*' } | Select-Object -First 1) -replace 'runtimeidentifier=', ''
$perFolder = @{}
foreach ($pk in $packages.Values) { if ($pk.use -eq 'runtime copy') { if (-not $perFolder.ContainsKey($pk.id)) { $perFolder[$pk.id] = @{} }; $perFolder[$pk.id][$pk.folder] = $pk.version } }
$differing = @($perFolder.Keys | Sort-Object | Where-Object { @($perFolder[$_].Values | Select-Object -Unique).Count -gt 1 } | ForEach-Object { $id = $_; $id + ' (' + ((@($perFolder[$id].Keys | Sort-Object) | ForEach-Object { $_ + ' ' + $perFolder[$id][$_] }) -join ', ') + ')' })
$md = New-Object System.Text.StringBuilder
function Line([string]$t) { [void]$md.AppendLine($t) }
Line "# Mega shipping stage: transfer instructions"
Line ""
Line "- Source: commit ``$commit`` ($sourceCheckout, repository ``$($remote -join '')``), clean tree. Build: ``$BuildName`` built $($provenance.builtUtc), workspace identical to this commit."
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
Line ("- ``StartupPaths`` (source sha256 ``$startupPathsSha256``) admits only the already-configured roots themselves: an absolute, local, existing directory or file, never created, repaired or installed. Read the source at that hash for its exact admission/refusal shape; this stage does not restate it as a contract.")
Line "- Any further per-mode layout under ``MEGA_DATA_ROOT`` (frame/record/exclusion folders and similar) is private: created and used by its own reached production owner at runtime, never a transfer contract, and not read or staged by this tool. The staged root and this build's own source hash (section 1) are the authority for what actually shipped, not a hand-maintained directory list here."
Line "- ``MEGA_DATA_ROOT`` and ``MEGA_PUBLICATION_ROOT`` are separate existing physical directories on a fixed, removable or RAM drive, canonical text, no reparse ancestor, no substitution."
Line ""
Line "- ``TEMP`` is required in every mode: an existing physical local directory for operator staging and browser profiles, supplied by the process launcher."
Line "## 4. Settings of the Entry executable (generated from RuntimeCommandEntry.ReadDeployment)"
Line ""
Line "Read once from the PROCESS environment only, and these are ALL of them. R = required; O = not required in that mode. An invalid optional path yields null. ``TEMP`` is also required in every mode as the standard process value the launcher supplies; it is a normal Windows value, not a Mega setting."
Line ""
Line ("| setting | " + ($modes -join ' | ') + " | value |")
Line ("|---|" + (($modes | ForEach-Object { '---' }) -join '|') + "|---|")
function Short([string]$v) { if ($v -eq 'Required') { 'R' } elseif ($v -eq 'Optional') { 'O' } else { '-' } }
foreach ($s in $settings) { Line ("| ``$($s.setting)`` | " + (($modes | ForEach-Object { Short $s.$_ }) -join ' | ') + " | $($s.note) |") }
Line ""
Line "Two locations are DERIVED from this stage's own layout and named by no value, so none can point at another stage's build: the image a worker runs (this program's own file in its own package) and the one active evidence policy, ``<stage>.evidence.settings`` beside this immutable stage. The Entry never creates the policy file, never repairs it and never falls back; in Live an absent file refuses exactly as a missing configured file did."
Line ""
Line ("- This stage ships one immutable default for that active file, inside the stage and hash-verified like every other staged file: ``$EvidenceSettingsDefaultName`` (sha256 ``$evidenceDefaultSha256``), the exact bytes of the Example in ``Contract.Format___EvidenceSettingsFile.md`` - an initial supported desktop profile, not a measured guarantee for this or any particular host. Staging copies it to the active sibling path, ``$activeSettingsPath``, ONLY when that file is absent, and never overwrites bytes already there. Edit the active file freely between executions (close it before the next run starts); a run reads whatever is there at the time, an ongoing or recovered execution keeps the policy its own activation already froze, and this default is never a runtime fallback.")
Line "- Edit ``frame-cadence-ms`` for capture frequency and ``video-fps`` for playback rate. To request 1.5 seconds of footage after a qualifying failure, add ``failure-tail-ms=1500`` before ``end``. Use 0 or omit the line to turn the tail off. A normal End can wait for the remaining tail. The run deadline or an urgent stop can end it sooner."
Line "- For resource tracing, add ``sample-cadence-ms`` before ``end``. It defaults to 1000 milliseconds. Use ``admission-worker-idle-bound-ms`` to tune how long a quiet worker lingers."
Line ("- This run: " + $(if ($activeSettingsCopied) { "the active file did not exist and was created from the shipped default." } else { "the active file already existed and was left untouched." }))
Line ""
Line "The runtime and transport constants below are internal. The editable fixture file is described in section 5. These values are read from the owners that ship them:"
Line ""
Line "| owner | internal value | setting |"
Line "|---|---|---|"
foreach ($k in $profileNumbers.Keys) { Line ("| RuntimeDeployment | ``$k`` | $($profileNumbers[$k]) |") }
foreach ($k in $fixtureProfile.Keys) { Line ("| FitSharp fixture entry | ``$k`` | $($fixtureProfile[$k]) |") }
Line ("| Connects_FitSharpToRuntime | ``ChannelFraming.MaximumFrameBytes`` | $wireBound |")
Line ""
Line "That is $($profileNumbers.Count) + $($fixtureProfile.Count) + 1 = $($profileNumbers.Count + $fixtureProfile.Count + 1) internal values, each at the owner that selects it. The count is a consequence of the disposition, not a promise this tool enforces; what it enforces is that every declared value is a positive finite invariant decimal, is actually used, and satisfies the source-page relation."
Line ""
Line "The 24 retired names, together with the already retired ``MEGA_WORKER_WAITER_TIMEOUT_MS``, are read by no mode. An external environment may still set any of them; every one is ignored, never aliased, translated or repurposed, and there is no legacy override, hidden profile menu, expert route or compatibility alias by which one can reach a reader again."
Line ""
Line "## 5. Settings of the FitSharp fixture (generated from Exposes_FitSharpFixture)"
Line ""
Line "The fixture reads no environment settings. It reads one optional file, ``<stage>.fixture.settings``, beside the evidence settings file. Edit it before the next test. The fixture reads it once at Begin, before launching the runtime."
Line ""
Line '    MEGA-FIXTURE-SETTINGS-V1'
Line '    release-timeout-ms=60000'
Line '    end'
Line ""
Line "The release timeout bounds End and AwaitRelease together. It defaults to 60000 milliseconds and accepts 5000 to 600000 milliseconds. Use the default when comparing the Chrome shutdown fix. An unreadable or invalid file refuses Begin before launch. If reusing a file from an older stage, remove the retired login-step-timeout-ms line or remove the file when it has no release override."
Line ""
Line "Cross-side agreement (the two sides are deployed separately): the private host image is configured on neither side, so no value can name another stage's build, and the supported $wireBound-byte wire bound is published once by ``Connects_FitSharpToRuntime`` (``ChannelFraming.MaximumFrameBytes``) and taken from there by both entries, so the runner side and the host side can no longer be configured apart. The fixture starts the Entry image of the package staged beside its own, and Entry live and recovery run the Entry's own image in its own package; keep this stage's folders together and side by side, because that layout is what both sides name."
Line ""
Line "## 6. Host evidence"
Line ""
Line "Recorded on the STAGING host ($($host_.machine)). Nothing here is a fact about the receiving host."
Line ("- Chrome image (staging host): " + $(if ($chrome.present) { "``$($chrome.path)``, file version $($chrome.fileVersion), product version $($chrome.productVersion), $($chrome.size) bytes, sha256 ``$($chrome.sha256)``." } else { "NOT FOUND at ``$ChromeImage``." }) + " Chrome is a host prerequisite, not part of the stage.")
Line ("- Media Foundation (staging host): " + $(if ($mfInfo.present) { "``mfreadwrite.dll`` $($mfInfo.fileVersion) present (presence only)." } else { "``mfreadwrite.dll`` NOT present." }))
Line ("- Real encoder outcome: " + $(if ($encoder.recorded) { "receipt ``$($encoder.path)`` (run ``$($encoder.run)``, build ``$($encoder.build)``), sha256 ``$($encoder.sha256)``, naming $(@($encoder.cases).Count) passing case(s) (Facts of ``$($encoder.testAssembly)`` in this build; test assembly bytes identical to the run's: $($encoder.testAssemblySameAsRan)) and hashing the staged encoder assemblies ($(@($encoder.boundEncoderFiles).Count) files) as run: $(@($encoder.cases) -join '; '). Caveat: " + $encoder.meaning + "." } else { "NOT RECORDED. $($encoder.meaning)." + $(if ($encoder.rejected) { " A supplied receipt was rejected: $($encoder.rejected)." } else { '' }) }))
Line "- Staging host: $($os.Caption) $($os.Version) $($os.OSArchitecture), .NET Framework release $release."
Line "- Receiving host: run ``-Verify`` there (it prints and, with ``-EvidenceDir``, writes ``receiving-host-evidence.json``: Chrome path, version and sha256, Media Foundation presence, OS and Framework release). Record the receiving host's encoder outcome as its own acceptance receipt; the stage cannot produce it."
Line ""
Line "## 7. Rebuild inputs (not needed to run the stage)"
Line ""
Line "- SDK ``$($global.sdk.version)`` (rollForward ``$($global.sdk.rollForward)``) at ``$dotnet``; the 4.7.2 targeting pack at ``C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2`` ($($targeting.Count) referenced files hashed); restore source: the single global package folder ``$packageRoot`` (no other source); packages ($($packages.Count) asset uses) with versions and hashes are listed in ``$ManifestName`` under ``inputs.packages``. A rebuild on another host needs exactly these; the rebuilt output must match the manifest's file hashes only if the same inputs are present."
Line ""
Line "## 8. Closure, and what staging does not show"
Line ""
foreach ($c in $closure) { Line "- Closure of ``$($c.folder)``: $($c.assemblies) assemblies, 0 unresolved references." }
Line ("- Package runtime copies whose version differs between the two folders: " + $(if ($differing.Count) { $differing -join '; ' } else { 'none' }) + ". The runner process loads the fixture folder beside its own AppDomain; whether the differing copies conflict there is for the real-path run (the runner ``.config`` and redirects belong to its owned test copy).")
Line ("- Not shown by staging: a live start through the real path, the FitSharp runner loading the staged fixture (the runner ``.config`` and Unsafe redirect belong to the real-path author's owned test copy), " + $(if ($encoder.recorded) { "an encoder outcome of THIS host (the recorded acceptance run's claim about the staged encoder code, section 6)" } else { "a real encoder outcome (section 6: NOT RECORDED)" }) + ", the portable review of a copied bundle, and the company-laptop commissioning items (company login scenarios authored with Mega rows, Jenkins, five-runner isolation, REQ-046 measurements).")
Line "- Vocabulary limits to disclose with the transfer: ``FitSharpVocabulary`` is provisional development vocabulary; TAB-delimited fields cannot carry a literal TAB; non-empty ``meaningFingerprint`` and similar fields are refused before launch."
$transferText = $md.ToString()
$transferPath = Join-Path $StageRoot $TransferName
[IO.File]::WriteAllText($transferPath, $transferText, (New-Object System.Text.UTF8Encoding($false)))
Copy-Item -LiteralPath $PSCommandPath -Destination (Join-Path $StageRoot $ScriptName)

$loose = @(
  [pscustomobject]@{ path = $TransferName; sha256 = (Get-Sha $transferPath) },
  [pscustomobject]@{ path = $ScriptName; sha256 = (Get-Sha (Join-Path $StageRoot $ScriptName)) },
  [pscustomobject]@{ path = $EvidenceSettingsDefaultName; sha256 = $evidenceDefaultSha256 }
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
  settings = [ordered]@{ entry = $settings; fixture = $fixtureSettings }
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
# One-time action receipt for the active sibling file, outside the stage and outside the manifest by
# construction (loose[]'s evidence.settings.default entry above already hashes the shipped source).
Write-Output $(if ($activeSettingsCopied) { "PASS active evidence-settings file created at $activeSettingsPath from the shipped default (sha256 $evidenceDefaultSha256)" } else { "NOTE active evidence-settings file already existed at $activeSettingsPath; left untouched (never overwritten)" })
exit 0
