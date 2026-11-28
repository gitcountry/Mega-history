# Proves the course-root length guards and the LocalHttp manifest-digest syntax in both course scripts.
# Extracts the real guard lines by literal anchor and exercises them against synthetic inputs in-process.
# No directory, controller, browser or course is created or started.
#   [-EvidencePath <json>]
param([string]$EvidencePath = '')
$ErrorActionPreference = 'Stop'; Set-StrictMode -Version Latest

function Extract([string]$Script, [string[]]$Anchors) {
  $lines = Get-Content -LiteralPath (Join-Path $PSScriptRoot $Script)
  $picked = foreach ($anchor in $Anchors) {
    $hits = @($lines | Where-Object { $_.StartsWith($anchor, [StringComparison]::Ordinal) })
    if ($hits.Count -ne 1) { throw ('expected exactly one line starting with ' + $anchor + ' in ' + $Script) }
    $hits[0]
  }
  [scriptblock]::Create($picked -join "`r`n")
}
$configGuard = Extract 'New-JenkinsCampaignConfig.ps1' @('if($owned.Length+')
$campaignGuard = Extract 'Invoke-JenkinsCampaign.ps1' @(
  '$temp=Join-Path $owned (''c''+[Guid]::NewGuid().ToString(''N'').Substring(0,8))', 'if($temp.Length+')
$configRefusal = 'owned root cannot fit the runtime producing root limits (publication 44, data 118) of its course TEMP'
$campaignRefusal = 'course TEMP cannot fit the runtime producing root limits (publication 44, data 118)'

# Runs one extracted guard in this function's own scope with the given owned root and course; answers the refusal
# text, or '' when the guard admits.
function Run([scriptblock]$Guard, [string]$owned, [string]$Course) {
  try { . $Guard; return '' } catch { return $_.Exception.Message }
}
function OwnedOfLength([int]$Length) {
  $drive = [IO.Path]::GetPathRoot([IO.Path]::GetTempPath())
  $drive + ('o' * ($Length - $drive.Length))
}

$rows = New-Object System.Collections.Generic.List[object]
function Case([string]$Name, [string]$Actual, [string]$Expected) {
  $rows.Add([pscustomobject]@{ name = $Name; expected = $Expected; actual = $Actual; pass = ($Actual -ceq $Expected) })
  Write-Output ('{0,-3} | {1}' -f $(if ($Actual -ceq $Expected) { 'OK' } else { 'BAD' }), $Name)
}
# The publication parent binds: course TEMP is owned+10 and the parent TEMP+9, so owned may be 25 and TEMP 35.
foreach ($course in @('LocalHttp', 'Giga')) {
  Case "config $course admits a 25-character owned root" (Run $configGuard (OwnedOfLength 25) $course) ''
  Case "config $course refuses a 26-character owned root" (Run $configGuard (OwnedOfLength 26) $course) $configRefusal
  Case "campaign $course admits a 25-character owned root (35-character TEMP)" (
    Run $campaignGuard (OwnedOfLength 25) $course) ''
  Case "campaign $course refuses a 26-character owned root (36-character TEMP)" (
    Run $campaignGuard (OwnedOfLength 26) $course) $campaignRefusal
}
Case 'config admits a short owned root' (Run $configGuard (OwnedOfLength 12) 'LocalHttp') ''

function ManifestDigestResult([scriptblock]$Guard, [string]$StageManifestSha256) {
  try { . $Guard; return $StageManifestSha256 } catch { return $_.Exception.Message }
}
$mixedDigest='aB12' * 16
$lowerDigest=$mixedDigest.ToLowerInvariant()
$validDigests=[ordered]@{ lower=$lowerDigest; upper=$mixedDigest.ToUpperInvariant(); mixed=$mixedDigest }
$invalidDigests=[ordered]@{
  short=$lowerDigest.Substring(1); long=($lowerDigest+'0'); letter=('g'+$lowerDigest.Substring(1))
  leadingSpace=(' '+$lowerDigest); trailingLineFeed=($lowerDigest+[char]10)
}
foreach($script in 'New-JenkinsCampaignConfig.ps1','Invoke-JenkinsCampaign.ps1') {
  $guard=Extract $script @(' if($StageManifestSha256 -cnotmatch', ' $StageManifestSha256=$StageManifestSha256.ToLowerInvariant()')
  foreach($form in $validDigests.Keys) {
    Case "$script normalizes $form manifest digest" (ManifestDigestResult $guard $validDigests[$form]) $lowerDigest
  }
  foreach($form in $invalidDigests.Keys) {
    Case "$script refuses $form manifest digest" (ManifestDigestResult $guard $invalidDigests[$form]) 'stage manifest SHA-256 must be exactly 64 hexadecimal digits'
  }
}

$failed = @($rows | Where-Object { -not $_.pass }).Count
$verdict = if ($failed -eq 0) { 'PASS' } else { 'FAIL' }
if ($EvidencePath) {
  [IO.File]::WriteAllText($EvidencePath, ([pscustomobject]@{ verdict = $verdict; expected = $rows.Count;
    executed = $rows.Count; failed = $failed; rows = $rows } | ConvertTo-Json -Depth 4), [Text.UTF8Encoding]::new($false))
}
Write-Output ('{0} jenkins-course-input-guards expected={1} executed={1} failed={2}' -f $verdict, $rows.Count, $failed)
if ($failed -ne 0) { exit 1 }
