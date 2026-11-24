# Runs the actual controller and staging preflights in a fresh, owned scratch repository under Windows PowerShell 5.
# Synthetic prerequisites stop clean cases at a later sentinel; no Java, Jenkins, product, build or stage is launched.
# Dirty and corrupt-index cases must refuse for their own reason. Only this scratch index is changed and restored.
param([Parameter(Mandatory = $true)][string]$OwnedRoot, [string]$EvidencePath = '')
$ErrorActionPreference = 'Stop'
$source = Split-Path $PSScriptRoot -Parent
$git = (Get-Command git.exe -CommandType Application | Select-Object -First 1).Source
$node = (Get-Command node.exe -CommandType Application | Select-Object -First 1).Source
$ps = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
if (Test-Path -LiteralPath $OwnedRoot) { throw 'fresh owned control root required' }
$repo = Join-Path $OwnedRoot 'r'; $prep = Join-Path $OwnedRoot 'p'
foreach ($directory in 'BuildVerification', 'ProductionRealization', 'VerificationClaims', 'ArchitectureChecks', 'out-probe/manifest', 'out-probe/bin') {
  [void][IO.Directory]::CreateDirectory((Join-Path $repo $directory))
}
[void][IO.Directory]::CreateDirectory($prep)
$scripts = @('Invoke-JenkinsCampaignController.ps1', 'Stage-ShippingFolders.ps1', 'Build-Provenance.ps1')
$hashes = @{}
foreach ($leaf in $scripts) {
  $inputPath = Join-Path $PSScriptRoot $leaf
  [IO.File]::Copy($inputPath, (Join-Path $repo ('BuildVerification/' + $leaf)), $false)
  $hashes[$leaf] = (Get-FileHash -LiteralPath $inputPath).Hash.ToLowerInvariant()
}
[IO.File]::WriteAllText((Join-Path $repo '.gitignore'), "out-*`n")
foreach ($leaf in 'provenance.json', 'inventory.json') {
  [IO.File]::WriteAllText((Join-Path $repo ('out-probe/' + $leaf)), '{}')
}
& $git -C $repo init --quiet
if ($LASTEXITCODE -ne 0) { throw 'scratch init failed' }
& $git -C $repo add .
if ($LASTEXITCODE -ne 0) { throw 'scratch add failed' }
& $git -C $repo -c user.name='MEGA control' -c user.email='local@invalid' -c commit.gpgSign=false commit --quiet -m 'Source preflight controls'
if ($LASTEXITCODE -ne 0) { throw 'scratch commit failed' }
$head = (& $git -C $repo rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'scratch HEAD failed' }
$index = Join-Path $repo '.git/index'; $originalIndex = [IO.File]::ReadAllBytes($index)
foreach ($leaf in 'controller-config.xml', 'api-token-config.xml', 'startup.groovy', 'job-config.xml') {
  [IO.File]::WriteAllText((Join-Path $prep $leaf), 'nonmatching preflight sentinel; never executed')
}
@{ sourceRoot = $repo; sourceCommit = $head; home = (Join-Path $OwnedRoot 'never-home'); controllerConfigSha256 = ('0' * 64);
   apiTokenConfigSha256 = ('0' * 64); startupSha256 = ('0' * 64); jobConfigSha256 = ('0' * 64) } |
  ConvertTo-Json | Set-Content -LiteralPath (Join-Path $prep 'prepared.json') -Encoding utf8
$war = Join-Path $OwnedRoot 'never-executed.war'; [IO.File]::WriteAllText($war, 'file-existence prerequisite only')
Add-Type -Path (Join-Path $source 'VerificationClaims/TestFacilities/Controls_TestProcesses/Arrangement.Setup___OwnedJob.cs')
$childEnv = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
foreach ($entry in [Environment]::GetEnvironmentVariables().GetEnumerator()) {
  $name = [string]$entry.Key; $value = [string]$entry.Value
  if ($name -and $name.IndexOf('=') -lt 0 -and $name.IndexOf([char]0) -lt 0 -and $value.IndexOf([char]0) -lt 0) { $childEnv[$name] = $value }
}
$childEnv['TEMP'] = $OwnedRoot; $childEnv['TMP'] = $OwnedRoot
$childEnv['PATH'] = (Split-Path $git) + ';' + (Split-Path $node) + ';' + $childEnv['PATH']
# A native Job launch does not adapt a PowerShell 7 parent's module path for its Windows PowerShell 5 child.
$childEnv['PSModulePath'] = (Join-Path (Split-Path $ps -Parent) 'Modules') + ';' + $childEnv['PSModulePath']
$rows = @()
try {
  foreach ($state in 'clean-without-origin', 'clean', 'dirty', 'broken-index') {
    if ($state -eq 'clean') {
      & $git -C $repo remote add origin (Join-Path $OwnedRoot 'never-contacted-origin')
      if ($LASTEXITCODE -ne 0) { throw 'scratch origin failed' }
    }
    [IO.File]::WriteAllBytes($index, $originalIndex)
    $controller = Join-Path $repo 'BuildVerification/Invoke-JenkinsCampaignController.ps1'
    [IO.File]::Copy((Join-Path $PSScriptRoot 'Invoke-JenkinsCampaignController.ps1'), $controller, $true)
    if ($state -eq 'dirty') { [IO.File]::AppendAllText($controller, "`r`n# owned dirty specimen`r`n") }
    if ($state -eq 'broken-index') { [IO.File]::WriteAllBytes($index, [byte[]]@(1, 2, 3)) }
    $routes = if ($state -eq 'clean-without-origin') { 'stage' } else { 'controller', 'stage' }
    foreach ($route in $routes) {
      if ($route -eq 'controller') {
        $cmd = '"' + $ps + '" -NoProfile -ExecutionPolicy Bypass -File "' + $controller + '" -PreparedDirectory "' + $prep + '" -JavaExecutable "' + $ps + '" -JenkinsWar "' + $war + '" -EvidenceDirectory "' + (Join-Path $OwnedRoot ('never-' + $state)) + '"'
      } else {
        $cmd = '"' + $ps + '" -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $repo 'BuildVerification/Stage-ShippingFolders.ps1') + '" -BuildName out-probe -StageRoot "' + (Join-Path $OwnedRoot ('stage-' + $state)) + '"'
      }
      $stem = Join-Path $OwnedRoot ($route + '-' + $state)
      $job = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::RunWithEnvironment($cmd, $repo, $childEnv, ($stem + '.out'), ($stem + '.err'), 15000)
      if (-not $job.NormalCompletion -or -not $job.CleanupConfirmed -or $job.ForcedCleanup -or $job.LiveMembers -ne 0) { throw ('control did not drain normally: ' + $job.Describe()) }
      $output = [IO.File]::ReadAllText($stem + '.out'); $errorText = [IO.File]::ReadAllText($stem + '.err')
      $text = $output + $errorText
      $expected = if ($state -eq 'broken-index') { 'could not establish source cleanliness: git status exited 128' }
        elseif ($state -eq 'dirty') { if ($route -eq 'controller') { 'prepared source checkout is dirty' } else { 'the source tree is not clean; a stage names one exact commit' } }
        elseif ($route -eq 'controller') { 'prepared input changed: ' } else { 'Verified route input is missing: ' }
      $pass = $job.ExitCode -ne 0 -and $text.Contains($expected)
      if ($state -eq 'broken-index' -and ($text.Contains('prepared input changed: ') -or $text.Contains('Verified route input is missing: '))) { $pass = $false }
      $rows += [pscustomobject]@{ route = $route; state = $state; pass = $pass; expected = $expected; exit = $job.ExitCode;
        stdout = $output; stderr = $errorText; normalCompletion = $job.NormalCompletion; forcedCleanup = $job.ForcedCleanup;
        cleanupConfirmed = $job.CleanupConfirmed; liveMembers = $job.LiveMembers }
      Write-Output ('{0} {1}/{2}: {3}' -f $(if ($pass) { 'PASS' } else { 'FAIL' }), $route, $state, $expected)
    }
  }
} finally { [IO.File]::WriteAllBytes($index, $originalIndex) }
$wrong = @($rows | Where-Object { -not $_.pass }).Count
$result = [ordered]@{ scope = 'Actual copied preflights; later-sentinel admission controls, no runtime or stage'; scripts = $hashes;
  ownedRoot = $OwnedRoot; cases = $rows.Count; failed = $wrong; rows = $rows }
if ($EvidencePath) { $result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $EvidencePath -Encoding utf8 }
Write-Output ("$($rows.Count) cases, $wrong failed")
if ($wrong) { exit 1 }
exit 0
