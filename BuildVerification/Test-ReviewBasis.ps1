# Holds any input whose review basis is missing, stale or unresolved, before integration or adoption; never gates builds or test runs.
# Limits: it checks metadata against Git and file hashes only, and looks in the artifact only for the source and diff-hash prefixes; not review quality or whether a delta is narrow. It does not read the artifact's verdict, so a record can claim a verdict its artifact doesn't say; a person reads the artifact.
# Ids and base are self-declared: base is pinned only if the artifact names the diff hash, and inspector is not compared with author. Nothing forces it to be run, so adoption stays a manual step that must cite its pass line. -Candidate must equal some input's source; that does not prove the inputs cover its whole delta, because a formation can merge lanes, so the integrator lists them.
# New reviews quote the hash of git diff --full-index --no-renames <a> <b>. A plain git diff --no-renames hash recomputed in this repository also passes, so older reviews stay valid; a plain hash from another repository can hold.
# Record form, stated only here; a relative review_path resolves from the record's folder, and inspected_delta is needed only when reviewed_source differs from source:
# { "inputs": [ { "name": "...", "source": "<40hex commit admitted>", "base": "<40hex>",
#   "review_basis": { "reviewed_source": "<40hex>", "reviewed_diff_sha256": "<64hex>",
#     "review_path": "...", "review_sha256": "<64hex>", "verdict": "READY|READY-WITH-NOTES|PASS", "reviewer": "...", "author": "...",
#     "inspected_delta": { "diff_sha256": "<64hex>", "basis": "...", "inspector": "..." },
#     "open_items": [], "unproved_joins": [], "unresolved": [] } } ] }
param([Parameter(Mandatory = $true)][string]$Record, [string]$Candidate = '', [string]$Repository = '')
$ErrorActionPreference = 'Stop'
if (-not $PSBoundParameters.ContainsKey('Repository')) { $Repository = Split-Path $PSScriptRoot -Parent }
$hex40 = '\A[0-9a-f]{40}\z'; $hex64 = '\A[0-9a-f]{64}\z'
$sha = [Security.Cryptography.SHA256]::Create()
$repositoryPath = (Resolve-Path -LiteralPath $Repository).ProviderPath
$recordFolder = Split-Path (Resolve-Path -LiteralPath $Record).ProviderPath -Parent
$basisFields = @{ reviewed_source = $hex40; reviewed_diff_sha256 = $hex64; review_path = '\S'; review_sha256 = $hex64; reviewer = '\S'; author = '\S'; open_items = 'array'; unproved_joins = 'array'; unresolved = 'array' }
function Get-Hex([byte[]]$Bytes) { return [BitConverter]::ToString($Bytes).Replace('-', '').ToLowerInvariant() }
# Hashes git's raw stdout bytes; a PowerShell pipe would decode them.
function Invoke-Git([string]$Arguments) {
  $start = New-Object Diagnostics.ProcessStartInfo 'git', $Arguments
  $start.WorkingDirectory = $repositoryPath; $start.UseShellExecute = $false; $start.CreateNoWindow = $true; $start.RedirectStandardOutput = $true; $start.RedirectStandardError = $true
  $process = [Diagnostics.Process]::Start($start)
  $null = $process.StandardError.ReadToEndAsync()
  $hash = Get-Hex $sha.ComputeHash($process.StandardOutput.BaseStream)
  $process.WaitForExit()
  return [pscustomobject]@{ Exit = $process.ExitCode; Sha256 = $hash }
}
function Test-Diff([string]$From, [string]$To, [string]$Recorded) {
  foreach ($form in '--full-index --no-renames', '--no-renames') {
    $diff = Invoke-Git "diff --no-ext-diff --no-textconv --no-color $form $From $To --"
    if ($diff.Exit -ne 0) { throw "git diff $From $To exited $($diff.Exit)" }
    if ($diff.Sha256 -ceq $Recorded) { return $true }
  }
  return $false
}
function Hold([string]$Reason) { Write-Output "HOLD ${name}: $Reason"; $script:held = $true; $script:entryHeld = $true }
function Test-Fields($Object, [hashtable]$Fields) {
  foreach ($key in $Fields.Keys) {
    $good = if ($Fields[$key] -ceq 'array') { $Object.$key -is [array] } else { $Object.$key -is [string] -and $Object.$key -cmatch $Fields[$key] }
    if (-not $good) { Hold "missing: $key is absent or not well-formed" }
  }
}

$entries = (Get-Content -Raw -LiteralPath $Record -Encoding UTF8 | ConvertFrom-Json).inputs
if ($entries -isnot [array] -or -not $entries.Count) { Write-Output 'HOLD record: missing: inputs is absent or empty'; exit 1 }
$held = $false
foreach ($entry in $entries) {
  $name = if ($entry.name -is [string] -and $entry.name) { $entry.name } else { '<unnamed>' }
  $entryHeld = $false
  $basis = $entry.review_basis; $delta = $basis.inspected_delta
  Test-Fields $entry @{ name = '\S'; source = $hex40; base = $hex40 }
  Test-Fields $basis $basisFields
  if ($null -ne $delta) { Test-Fields $delta @{ diff_sha256 = $hex64; basis = '\S'; inspector = '\S' } }
  if ($entryHeld) { continue }
  if ($basis.verdict -cnotin 'READY', 'READY-WITH-NOTES', 'PASS') { Hold "unresolved: verdict is '$($basis.verdict)'" }
  if ($basis.unresolved.Count) { Hold "unresolved: $($basis.unresolved.Count) unresolved item(s)" }
  if ($basis.reviewer -ieq $basis.author) { Hold "self-review: reviewer and author are both $($basis.reviewer)" }
  $known = $true
  foreach ($commit in $entry.source, $entry.base, $basis.reviewed_source) { if ((Invoke-Git "cat-file -e ${commit}^{commit}").Exit -ne 0) { Hold "unknown source: $commit is not a commit in the repository"; $known = $false } }
  if ($known) {
    if (-not (Test-Diff $entry.base $basis.reviewed_source $basis.reviewed_diff_sha256)) { Hold 'stale source: reviewed_diff_sha256 differs from the recomputed diff of base to reviewed_source' }
    if ($null -ne $delta) {
      $ancestor = (Invoke-Git "merge-base --is-ancestor $($basis.reviewed_source) $($entry.source)").Exit
      if ($ancestor -gt 1) { throw "git merge-base exited $ancestor" }
      if ($ancestor -eq 1) { Hold 'stale source: reviewed_source is not an ancestor of source' }
      if (-not (Test-Diff $basis.reviewed_source $entry.source $delta.diff_sha256)) { Hold 'stale source: inspected_delta diff_sha256 differs from the recomputed diff of reviewed_source to source' }
    } elseif ($basis.reviewed_source -cne $entry.source) { Hold 'stale source: reviewed_source differs from source without an inspected_delta' }
  }
  $path = [IO.Path]::Combine($recordFolder, $basis.review_path)
  if (-not [IO.File]::Exists($path)) { Hold "review artifact: $($basis.review_path) is absent"; continue }
  $bytes = [IO.File]::ReadAllBytes($path)
  if ((Get-Hex $sha.ComputeHash($bytes)) -cne $basis.review_sha256) { Hold 'review artifact: its sha256 differs from review_sha256' }
  $text = [Text.Encoding]::UTF8.GetString($bytes)
  if ($text.IndexOf($basis.reviewed_source.Substring(0, 12), [StringComparison]::OrdinalIgnoreCase) -lt 0 -and $text.IndexOf($basis.reviewed_diff_sha256.Substring(0, 12), [StringComparison]::OrdinalIgnoreCase) -lt 0) { Hold 'review artifact: it names neither reviewed_source nor reviewed_diff_sha256 (first 12 hex)' }
}
if (-not @($entries | Where-Object { $_.source -is [string] -and $_.source -ceq $Candidate }).Count) { Write-Output "HOLD record: candidate $(if ($Candidate) { $Candidate } else { '<absent>' }) is not the source of any input"; $held = $true }
if ($held) { exit 1 }
foreach ($entry in $entries) { foreach ($list in 'open_items', 'unproved_joins') { foreach ($item in $entry.review_basis.$list) { Write-Output "DISCLOSE $($entry.name) ${list}: $($item | ConvertTo-Json -Compress -Depth 8)" } } }
Write-Output "PASS review basis: $($entries.Count) inputs, candidate $Candidate"
exit 0
