# Runs the actual Test-ReviewBasis.ps1 as a child process over a throwaway repository under -Folder: legitimate records, then one negative per hold, each of which must hold for its own reason and no other. Git config is local only.
param([Parameter(Mandatory = $true)][string]$Folder)
$ErrorActionPreference = 'Stop'
$check = Join-Path $PSScriptRoot 'Test-ReviewBasis.ps1'
$work = Join-Path $Folder ('controls-' + [DateTime]::UtcNow.ToString('yyyyMMddHHmmssfff'))
$repo = Join-Path $work 'repo'
$null = New-Item -ItemType Directory -Path $repo
$defaultCheck = Join-Path $repo 'BuildVerification/Test-ReviewBasis.ps1'
$null = New-Item -ItemType Directory -Path (Split-Path $defaultCheck -Parent)
Copy-Item -LiteralPath $check -Destination $defaultCheck
function Invoke-Tool([string]$File, [string]$Arguments, [string]$WorkingDirectory = $repo) {
  $start = New-Object Diagnostics.ProcessStartInfo $File, $Arguments
  $start.WorkingDirectory = $WorkingDirectory; $start.UseShellExecute = $false; $start.CreateNoWindow = $true; $start.RedirectStandardOutput = $true; $start.RedirectStandardError = $true
  $process = [Diagnostics.Process]::Start($start)
  $null = $process.StandardError.ReadToEndAsync()
  $output = $process.StandardOutput.ReadToEnd()
  $process.WaitForExit()
  return [pscustomobject]@{ Exit = $process.ExitCode; Output = $output.Trim() }
}
function Git([string]$Arguments) {
  $result = Invoke-Tool 'git' $Arguments
  if ($result.Exit -ne 0) { throw "fixture git $Arguments exited $($result.Exit)" }
  return $result.Output
}
# cmd's redirect keeps git's raw bytes, a route separate from the check's own stream hashing.
function DiffSha([string]$From, [string]$To, [string]$Form = '--full-index --no-renames') {
  $file = Join-Path $work 'diff.bin'
  $null = Invoke-Tool 'cmd.exe' "/c git diff $Form $From $To > `"$file`""
  return (Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant()
}
function Commit([string]$Text) {
  [IO.File]::WriteAllText((Join-Path $repo 'a.txt'), $Text)
  $null = Git 'add a.txt'; $null = Git "commit -q -m $Text"
  return Git 'rev-parse HEAD'
}
$null = Git 'init -q'
foreach ($setting in 'user.name control', 'user.email control@example.invalid', 'core.autocrlf false', 'commit.gpgsign false') { $null = Git "config --local $setting" }
$base = Commit 'base'; $reviewed = Commit 'reviewed'; $followUp = Commit 'followup'
$side = Git "commit-tree ${base}^{tree} -p $base -m side"
$other = 'ab' * 32
function New-Artifact([string]$Text) {
  $path = Join-Path $work ([Guid]::NewGuid().ToString('N') + '.md')
  [IO.File]::WriteAllText($path, $Text)
  return [pscustomobject]@{ Path = $path; Sha = (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant() }
}
$artifact = New-Artifact "Reviewed $($reviewed.Substring(0, 12))."
$unrelated = New-Artifact 'A review of some other source.'
function Use-Delta($Entry) { $Entry.source = $followUp; $Entry.review_basis.inspected_delta = @{ diff_sha256 = (DiffSha $reviewed $followUp); basis = 'comment-only'; inspector = 'lead' } }
$script:wrong = 0
function Case([string]$Name, [int]$Expected, [string]$Reason, [scriptblock]$Mutate = {}, [string]$Candidate = '', [bool]$DefaultRepository = $false) {
  $entry = @{ name = 'unit'; source = $reviewed; base = $base; review_basis = @{ reviewed_source = $reviewed; reviewed_diff_sha256 = (DiffSha $base $reviewed); review_path = $artifact.Path; review_sha256 = $artifact.Sha; verdict = 'READY'; reviewer = 'nonbuilder'; author = 'builder'; open_items = @(); unproved_joins = @('disclosed join'); unresolved = @() } }
  $record = @{ inputs = @($entry) }
  & $Mutate $entry $entry.review_basis $record
  $recordPath = Join-Path $work 'record.json'
  [IO.File]::WriteAllText($recordPath, ($record | ConvertTo-Json -Depth 8))
  $candidateArgument = if ($Candidate -ceq 'absent') { '' } elseif ($Candidate) { " -Candidate $Candidate" } else { " -Candidate $($entry.source)" }
  $scriptPath = if ($DefaultRepository) { $defaultCheck } else { $check }
  $repositoryArgument = if ($DefaultRepository) { '' } else { " -Repository `"$repo`"" }
  $workingDirectory = if ($DefaultRepository) { $work } else { $repo }
  $run = Invoke-Tool 'powershell.exe' "-NoProfile -ExecutionPolicy Bypass -File `"$scriptPath`" -Record `"$recordPath`"$candidateArgument$repositoryArgument" $workingDirectory
  $lines = @($run.Output -split '\r?\n'); $holds = @($lines | Where-Object { $_ -clike 'HOLD *' })
  $reasonOk = if ($Expected) { $holds.Count -eq 1 -and $holds[0] -cmatch "^HOLD [^:]+: $Reason" } else { -not $holds.Count -and $lines[-1] -cmatch $Reason }
  $good = $run.Exit -eq $Expected -and $reasonOk
  if (-not $good) { $script:wrong++ }
  Write-Output ('{0,-3} | {1,-30} | expected={2} actual={3} | reason={4} | {5}' -f $(if ($good) { 'OK' } else { 'BAD' }), $Name, $Expected, $run.Exit, $(if ($reasonOk) { 'match' } else { 'WRONG' }), $lines[-1])
}
$pass = '^PASS review basis: 1 inputs, candidate [0-9a-f]{40}$'
Case 'legit.canonical-hash' 0 $pass
Case 'legit.default-repository' 0 $pass -DefaultRepository $true
Case 'legit.plain-hash' 0 $pass { param($e, $b) $b.reviewed_diff_sha256 = (DiffSha $base $reviewed '--no-renames') }
Case 'legit.exact-delta' 0 $pass { param($e, $b) Use-Delta $e }
Case 'missing.inputs' 1 'missing: inputs' { param($e, $b, $r) $r.inputs = @() } $reviewed
Case 'missing.field' 1 'missing: reviewer' { param($e, $b) $b.Remove('reviewer') }
Case 'missing.not-an-array' 1 'missing: open_items' { param($e, $b) $b.open_items = 'text' }
Case 'missing.delta-inspector' 1 'missing: inspector' { param($e, $b) Use-Delta $e; $b.inspected_delta.inspector = '' }
Case 'unknown.commit' 1 'unknown source' { param($e, $b) $e.base = 'de' * 20 }
Case 'stale.diff-hash' 1 'stale source: reviewed_diff_sha256' { param($e, $b) $b.reviewed_diff_sha256 = $other }
Case 'stale.moved-without-delta' 1 'stale source: reviewed_source differs' { param($e, $b) $e.source = $followUp }
Case 'stale.delta-hash' 1 'stale source: inspected_delta' { param($e, $b) Use-Delta $e; $b.inspected_delta.diff_sha256 = $other }
Case 'stale.delta-not-ancestor' 1 'stale source: reviewed_source is not an ancestor' { param($e, $b) Use-Delta $e; $e.source = $side; $b.inspected_delta.diff_sha256 = (DiffSha $reviewed $side) }
Case 'artifact.absent' 1 'review artifact: .* is absent' { param($e, $b) $b.review_path = 'no-such-review.md' }
Case 'artifact.hash' 1 'review artifact: its sha256' { param($e, $b) $b.review_sha256 = $other }
Case 'artifact.names-neither' 1 'review artifact: it names neither' { param($e, $b) $b.review_path = $unrelated.Path; $b.review_sha256 = $unrelated.Sha }
Case 'self-review' 1 'self-review' { param($e, $b) $b.reviewer = 'BUILDER' }
Case 'unresolved.verdict' 1 'unresolved: verdict' { param($e, $b) $b.verdict = 'NOT READY' }
Case 'unresolved.items' 1 'unresolved: 1' { param($e, $b) $b.unresolved = @('open question') }
Case 'candidate.moved-past-record' 1 "candidate $followUp is not the source" {} $followUp
Case 'candidate.absent' 1 'candidate <absent> is not the source' {} 'absent'
Write-Output "controls: $script:wrong wrong; fixture $work"
if ($script:wrong) { exit 1 }
exit 0
