# A bounded neutral Jenkins command/archive control. This does not run Mega or certify its console profile.
param(
  [ValidateSet('Build','Child')][string]$Mode = 'Build',
  [ValidateSet(0,23)][int]$ExpectedExit = 0,
  [string]$Workspace = $env:WORKSPACE,
  [string]$BuildNumber = $env:BUILD_NUMBER,
  [string]$BuildUrl = $env:BUILD_URL,
  [string]$OwnedRoot = 'C:\MW\t\j28',
  [string]$RunnerId = 'route-probe',
  [string]$Occurrence = ''
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($Mode -eq 'Child') {
  [Console]::Out.WriteLine('neutral Jenkins route child; occurrence=' + $Occurrence)
  [Console]::Out.WriteLine('literal text 500 is not an HTTP observation')
  [Console]::Error.WriteLine('known child stderr; requested exit=' + $ExpectedExit)
  exit $ExpectedExit
}
function Inside([string]$Candidate, [string]$Parent) {
  $full = [IO.Path]::GetFullPath($Candidate).TrimEnd('\')
  $prefix = [IO.Path]::GetFullPath($Parent).TrimEnd('\') + '\'
  if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'path outside owned portable root' }
  return $full
}
function WriteNew([string]$Path, [string]$Text) {
  $bytes = (New-Object Text.UTF8Encoding($false)).GetBytes($Text)
  $stream = New-Object IO.FileStream($Path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::Read)
  try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
}
function Hash([string]$Path) { return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
function NameKey([string]$Text) {
  $sha = [Security.Cryptography.SHA256]::Create()
  try { return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text)))).Replace('-','').ToLowerInvariant() }
  finally { $sha.Dispose() }
}
function Html([object]$Value) { return [Net.WebUtility]::HtmlEncode([string]$Value) }
function Completion($Launch) {
  return [ordered]@{
    normalCompletion = $Launch.NormalCompletion; rootExitEstablished = $Launch.RootExitEstablished
    exitCode = $(if ($Launch.RootExitEstablished) { $Launch.ExitCode } else { $null })
    timedOut = $Launch.TimedOut; launcherConsoleAttached = $Launch.LauncherConsoleAttached
    rootPid = $Launch.ChildPid
    rootCreatedUtc = $(if ($null -ne $Launch.ChildCreatedUtc) { $Launch.ChildCreatedUtc.ToString('o') } else { $null })
    rootExitedUtc = $(if ($Launch.RootExitEstablished) { $Launch.ChildExitedUtc.ToString('o') } else { $null })
    totalProcesses = $Launch.TotalProcesses; accountedActive = $Launch.AccountedActive
    liveMembers = $Launch.LiveMembers; membershipChanged = $Launch.MembershipChanged
    members = @($Launch.Members | ForEach-Object { $_.Describe() })
    unestablished = $Launch.Unestablished; forcedCleanup = $Launch.ForcedCleanup
    cleanupConfirmed = $Launch.CleanupConfirmed; elapsedMs = $Launch.ElapsedMs
  }
}
if ($BuildNumber -notmatch '^[1-9][0-9]{0,8}$') { throw 'an immutable numeric Jenkins build number is required' }
if ($RunnerId -notmatch '^[a-zA-Z0-9-]{1,40}$') { throw 'bounded runner identity is required' }
if (-not $Workspace) { throw 'Jenkins workspace is required' }
$workspacePath = Inside $Workspace $OwnedRoot
$uri = New-Object Uri($BuildUrl)
if ($uri.Scheme -ne 'http' -or $uri.Host -ne '127.0.0.1' -or $uri.Port -ne 4179 -or $uri.Query -or $uri.Fragment -or $uri.UserInfo -or
    -not $uri.AbsolutePath.EndsWith('/' + $BuildNumber + '/')) { throw 'expected exact immutable loopback Jenkins build URL' }
$artifactBase = $uri.AbsoluteUri + 'artifact/run/' + $BuildNumber + '/'
$run = Inside (Join-Path $workspacePath ('run\' + $BuildNumber)) $OwnedRoot
if (Test-Path -LiteralPath $run) { throw 'run directory already exists; refusing overwrite' }
[IO.Directory]::CreateDirectory($run) | Out-Null
$temp = Inside (Join-Path $OwnedRoot ('temp\route-probe-' + $BuildNumber + '-' + $RunnerId)) $OwnedRoot
if (Test-Path -LiteralPath $temp) { throw 'probe temp directory already exists; refusing identity reuse' }
[IO.Directory]::CreateDirectory($temp) | Out-Null
$env:TEMP = $temp
$env:TMP = $temp
$source = Split-Path $PSScriptRoot -Parent
$launcherFile = Join-Path $source 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs'
Add-Type -Path $launcherFile
$powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$environment = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
$environment['SystemRoot'] = $env:SystemRoot
$environment['windir'] = $env:windir
$environment['TEMP'] = $temp
$environment['TMP'] = $temp
$environment['PATH'] = Join-Path $env:SystemRoot 'System32'
$probeId = [Guid]::NewGuid().ToString('N')
$repeatName = 'RouteProbe.Same/name %? <&> " ' + [char]0x96ea
$names = @(('RouteProbe.KnownExit[' + $ExpectedExit + ']'), $repeatName, $repeatName)
$results = New-Object 'System.Collections.Generic.List[object]'
$overallExit = 0
for ($at = 0; $at -lt $names.Count; $at++) {
  $ordinal = $at + 1
  $occurrenceId = $probeId + '-' + $ordinal
  $stem = 'child-' + $ordinal
  $childExit = if ($at -eq 0) { $ExpectedExit } else { 0 }
  $command = '"' + $powershell + '" -NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '" -Mode Child -ExpectedExit ' + $childExit + ' -Occurrence ' + $occurrenceId
  WriteNew (Join-Path $run ($stem + '.command.txt')) ($command + "`r`n")
  $launched = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::RunWithEnvironment($command, $workspacePath, $environment,
    (Join-Path $run ($stem + '.stdout.txt')), (Join-Path $run ($stem + '.stderr.txt')), 20000)
  $completion = Completion $launched
  $exit = if (-not $launched.NormalCompletion -or -not $launched.RootExitEstablished -or $launched.ExitCode -ne $childExit) { 2 } else { $launched.ExitCode }
  if ($exit -eq 2 -or ($exit -ne 0 -and $overallExit -eq 0)) { $overallExit = $exit }
  $key = NameKey $names[$at]
  $leaf = 'test-' + $key + '-' + $ordinal + '.html'
  $artifacts = @()
  foreach ($suffix in @('stdout.txt','stderr.txt','command.txt')) {
    $relative = $stem + '.' + $suffix
    $file = Join-Path $run $relative
    $present = Test-Path -LiteralPath $file -PathType Leaf
    $artifacts += [ordered]@{ role = $suffix; relativePath = $relative; url = $artifactBase + [Uri]::EscapeDataString($relative)
      state = $(if ($present) { 'present' } else { 'missing' }); missingReason = $(if ($present) { $null } else { 'launcher did not produce the expected control file' })
      bytes = $(if ($present) { (Get-Item -LiteralPath $file).Length } else { $null }); sha256 = $(if ($present) { Hash $file } else { $null }) }
  }
  if ($at -eq 0) {
    $artifacts += [ordered]@{ role = 'missing-image-control'; relativePath = 'absent-control-image.png'; url = $artifactBase + 'absent-control-image.png'
      state = 'missing'; missingReason = 'deliberately absent neutral control; no image was created'; bytes = $null; sha256 = $null }
  }
  $results.Add([ordered]@{ testFullName = $names[$at]; testNameKey = $key; occurrenceId = $occurrenceId; occurrence = $ordinal
    runnerId = $RunnerId; iteration = 1; attempt = 1; megaExecutionId = $null; megaActivationId = $null
    expectedChildExit = $childExit; completion = $completion; observedOutcome = $(if ($exit -eq 0) { 'passed' } else { 'failed' })
    dossierPath = $leaf; dossierUrl = $artifactBase + $leaf; artifacts = $artifacts
    http = [ordered]@{ collection = 'not-collected'; responses = $null; reason = 'neutral process control has no HTTP producer; literal text500 is not telemetry' }
    media = [ordered]@{ state = 'not-applicable'; reason = 'neutral Jenkins control does not run Mega capture' } })
}
$marker = 'unique-build-' + $BuildNumber + '.txt'
WriteNew (Join-Path $run $marker) ('Jenkins build ' + $BuildNumber + '; probe ' + $probeId + "`r`n")
$record = [ordered]@{ schema = 'mega-jenkins-neutral-control/v1'; probeId = $probeId; kind = 'Jenkins route control, not Mega behavior'
  build = [ordered]@{ number = [int]$BuildNumber; url = $uri.AbsoluteUri; artifactBaseUrl = $artifactBase; runnerId = $RunnerId }
  source = [ordered]@{ scriptSha256 = Hash $PSCommandPath; launcherSha256 = Hash $launcherFile }
  controls = [ordered]@{ requestedFirstExit = $ExpectedExit; actualPropagatedExit = $overallExit; consoleProfileCertified = $false }
  uniqueArtifact = [ordered]@{ relativePath = $marker; url = $artifactBase + $marker; bytes = (Get-Item -LiteralPath (Join-Path $run $marker)).Length; sha256 = Hash (Join-Path $run $marker) }
  executions = $results.ToArray() }
WriteNew (Join-Path $run 'facts.json') ($record | ConvertTo-Json -Depth 16)
# All human pages and JSONL are derived by reopening the single generated fact record.
$facts = Get-Content -LiteralPath (Join-Path $run 'facts.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$jsonl = @($facts.executions | ForEach-Object { $_ | ConvertTo-Json -Compress -Depth 16 }) -join "`n"
WriteNew (Join-Path $run 'executions.jsonl') ($jsonl + "`n")
$index = '<!doctype html><html lang="en"><meta charset="utf-8"><title>Jenkins route control ' + (Html $facts.build.number) + '</title><h1>Build ' + (Html $facts.build.number) + ': Jenkins route control</h1><p>' + (Html $facts.kind) + '</p><p><a href="facts.json">Canonical facts JSON</a> | <a href="executions.jsonl">One occurrence per JSONL line</a></p><table><tr><th>Exact full test name</th><th>Runner / iteration / occurrence</th><th>Actual result</th><th>Evidence</th></tr>'
foreach ($item in $facts.executions) {
  $index += '<tr><td>' + (Html $item.testFullName) + '</td><td>' + (Html $item.runnerId) + ' / ' + (Html $item.iteration) + ' / ' + (Html $item.occurrence) + '</td><td>' + (Html $item.observedOutcome) + '; child exit ' + (Html $item.completion.exitCode) + '</td><td><a href="' + (Html $item.dossierUrl) + '">Exact occurrence</a></td></tr>'
  $page = '<!doctype html><html lang="en"><meta charset="utf-8"><title>' + (Html $item.testFullName) + '</title><h1>' + (Html $item.testFullName) + '</h1><p>Build ' + (Html $facts.build.number) + ', runner ' + (Html $item.runnerId) + ', iteration ' + (Html $item.iteration) + ', occurrence ' + (Html $item.occurrence) + ', identity ' + (Html $item.occurrenceId) + '</p><p>Actual child exit: ' + (Html $item.completion.exitCode) + '; normal completion: ' + (Html $item.completion.normalCompletion) + '; cleanup confirmed: ' + (Html $item.completion.cleanupConfirmed) + '; launcher console attached: ' + (Html $item.completion.launcherConsoleAttached) + '. This does not certify the calibrated Mega console composition.</p><ul>'
  foreach ($artifact in $item.artifacts) {
    if ($artifact.state -eq 'present') { $page += '<li><a href="' + (Html $artifact.url) + '">' + (Html $artifact.role) + '</a>; ' + (Html $artifact.bytes) + ' bytes; SHA256 ' + (Html $artifact.sha256) + '</li>' }
    else { $page += '<li>' + (Html $artifact.role) + ': ' + (Html $artifact.missingReason) + '</li>' }
  }
  $page += '</ul><p>HTTP collection: ' + (Html $item.http.collection) + '. ' + (Html $item.http.reason) + '</p><p>Media: ' + (Html $item.media.state) + '. ' + (Html $item.media.reason) + '</p><p><a href="' + (Html ($facts.build.artifactBaseUrl + 'facts.json')) + '">Canonical same-build facts</a></p></html>'
  WriteNew (Join-Path $run $item.dossierPath) $page
}
$index += '</table><p>HTTP500 results are unavailable because this neutral control collects no HTTP response facts.</p></html>'
WriteNew (Join-Path $run 'index.html') $index
$manifest = @(Get-ChildItem -LiteralPath $run -File | Sort-Object Name | ForEach-Object { [ordered]@{ relativePath = $_.Name; bytes = $_.Length; sha256 = Hash $_.FullName } })
WriteNew (Join-Path $run 'artifact-manifest.json') ($manifest | ConvertTo-Json -Depth 5)
Write-Output ('JENKINS_ROUTE_PROBE_INDEX ' + $artifactBase + 'index.html')
Write-Output ('JENKINS_ROUTE_PROBE_FACTS ' + $artifactBase + 'facts.json')
Write-Output ('JENKINS_ROUTE_PROBE_ACTUAL_EXIT ' + $overallExit)
exit $overallExit
