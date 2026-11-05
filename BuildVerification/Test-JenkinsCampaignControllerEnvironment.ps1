# Proves Invoke-JenkinsCampaignController.ps1's childEnv construction preserves the real inherited
# environment, with only its named run-owned overrides replacing those exact names, and that two runs stay
# independent. The real construction lines are extracted from the actual script by literal anchor and run
# in-process against synthetic env values (never a real or default host value); no child process, Jenkins,
# browser or media course is started.
$ErrorActionPreference = 'Stop'
$real = Join-Path $PSScriptRoot 'Invoke-JenkinsCampaignController.ps1'
$lines = Get-Content -LiteralPath $real
$start = ($lines | Select-String -SimpleMatch '$childEnv=New-Object' -List).LineNumber
$stop = ($lines | Select-String -SimpleMatch "JENKINS_HOME']=`$homeRoot" -List).LineNumber
if (-not $start -or -not $stop -or $stop -lt $start) { throw 'could not locate the real childEnv construction block in Invoke-JenkinsCampaignController.ps1' }
$block = [scriptblock]::Create(($lines[($start - 1)..($stop - 1)] -join "`r`n"))

# Runs the real extracted block in this function's own scope with the given run-local inputs, so each
# call returns its own independent Dictionary; the block's $childEnv never escapes to a shared scope.
function Build-ChildEnv([string]$Evidence, [string]$HomeRoot, [string]$NodeSource, [string]$GitSource) {
  $evidence = $Evidence; $homeRoot = $HomeRoot
  $node = [pscustomobject]@{ Source = $NodeSource }; $git = [pscustomobject]@{ Source = $GitSource }
  . $block
  return $childEnv
}

$probeName = 'MEGA_TEST_PROBE_' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$saved = @{
  probe            = [Environment]::GetEnvironmentVariable($probeName, 'Process')
  allUsersProfile  = [Environment]::GetEnvironmentVariable('ALLUSERSPROFILE', 'Process')
  temp             = [Environment]::GetEnvironmentVariable('TEMP', 'Process')
}
try {
  # Positively arrange every input this test discriminates: a synthetic ALLUSERSPROFILE (never relying on
  # whatever the host happens to already have), an arbitrary ordinary name no fixed allowlist ever named,
  # and a synthetic inherited TEMP distinct from the run-owned override it must lose to.
  [Environment]::SetEnvironmentVariable($probeName, 'probe-value', 'Process')
  [Environment]::SetEnvironmentVariable('ALLUSERSPROFILE', 'C:\mega-test-allusersprofile', 'Process')
  [Environment]::SetEnvironmentVariable('TEMP', 'C:\mega-test-inherited-temp', 'Process')
  $inheritedPath = $env:PATH

  $first = Build-ChildEnv 'C:\mega-run1\evidence' 'C:\mega-run1\home' 'C:\fake1\node\node.exe' 'C:\fake1\git\git.exe'
  $second = Build-ChildEnv 'C:\mega-run2\evidence' 'C:\mega-run2\home' 'C:\fake2\node\node.exe' 'C:\fake2\git\git.exe'
  $first['TEMP'] = 'mutated-by-test-on-first-only'

  $script:wrong = 0
  function Case([string]$Name, [bool]$Pass) {
    if (-not $Pass) { $script:wrong++ }
    Write-Output ('{0,-3} | {1}' -f $(if ($Pass) { 'OK' } else { 'BAD' }), $Name)
  }
  Case 'an arbitrary inherited name survives (no fixed allowlist drop)' ($first[$probeName] -eq 'probe-value')
  Case 'a positively-arranged ALLUSERSPROFILE survives' ($first['ALLUSERSPROFILE'] -eq 'C:\mega-test-allusersprofile')
  Case 'PATH prepends the pinned node/git directories without discarding the inherited PATH' (
    $first['PATH'] -eq ('C:\fake1\node;C:\fake1\git;' + $inheritedPath))
  Case 'the run-owned TEMP override replaces the inherited TEMP (collision override, no throw)' (
    $first['TEMP'] -eq 'mutated-by-test-on-first-only')
  Case 'TEMP before mutation was the override, not the inherited value' (
    (Build-ChildEnv 'C:\mega-run1\evidence' 'C:\mega-run1\home' 'C:\fake1\node\node.exe' 'C:\fake1\git\git.exe')['TEMP'] -eq 'C:\mega-run1\evidence/temp')
  Case 'run-owned JENKINS_HOME is set from this run''s own input' ($second['JENKINS_HOME'] -eq 'C:\mega-run2\home')
  Case 'two runs keep distinct owned overrides' ($second['JENKINS_HOME'] -ne 'C:\mega-run1\home')
  Case 'mutating one run''s dictionary leaves the other run''s dictionary unaffected (no shared mutable state)' (
    $second['TEMP'] -eq 'C:\mega-run2\evidence/temp')
  $logged = Get-Content -LiteralPath $real -Raw
  Case 'the launch record logs only environment names, never values' (
    ($logged -match 'environmentNames=@\(\$childEnv\.Keys\)') -and ($logged -notmatch 'environmentValues'))
  if ($script:wrong -ne 0) { throw "$script:wrong case(s) failed" }
  Write-Output 'ALL OK'
}
finally {
  [Environment]::SetEnvironmentVariable($probeName, $saved.probe, 'Process')
  [Environment]::SetEnvironmentVariable('ALLUSERSPROFILE', $saved.allUsersProfile, 'Process')
  [Environment]::SetEnvironmentVariable('TEMP', $saved.temp, 'Process')
}
