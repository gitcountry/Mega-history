# Exact compiler/test identity comparison; C# member names are case-sensitive. No case ledger or test selection policy.
function Compare-MegaCaseIdentity($Expected, $Actual, [string]$Kind) {
  $bad = New-Object System.Collections.Generic.List[string]
  $wanted = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
  $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
  foreach($name in @($Expected)) { if(-not $wanted.Add([string]$name)) { $bad.Add("duplicate expected ${Kind}: $name") } }
  foreach($name in @($Actual)) { if(-not $seen.Add([string]$name)) { $bad.Add("duplicate actual ${Kind}: $name") } }
  foreach($name in $wanted) { if(-not $seen.Contains($name)) { $bad.Add("missing ${Kind}: $name") } }
  foreach($name in $seen) { if(-not $wanted.Contains($name)) { $bad.Add("unexpected ${Kind}: $name") } }
  return $bad.ToArray()
}
