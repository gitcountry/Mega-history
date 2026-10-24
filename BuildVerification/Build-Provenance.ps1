# Small scratch-route binding helpers; source/evaluated compile facts are generated, never a maintained test map.
$ErrorActionPreference = 'Stop'
function Get-MegaHash([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
function Get-MegaWorkspaceSnapshot([string]$Root) {
  $paths = @(Get-ChildItem -LiteralPath $Root -File | Where-Object { $_.Extension -in '.ps1','.psm1','.proj','.props','.targets','.json','.config' })
  foreach ($folder in 'ProductionRealization','VerificationClaims','ArchitectureChecks','BuildVerification') {
    $paths += @(Get-ChildItem -LiteralPath (Join-Path $Root $folder) -Recurse -File | Where-Object { $_.Extension -in '.cs','.csproj','.props','.targets','.json','.config','.ps1','.psm1' })
  }
  $map = [ordered]@{}
  foreach ($path in @($paths | Sort-Object FullName -Unique)) { $map[$path.FullName] = Get-MegaHash $path.FullName }
  return $map
}
function Get-MegaRunArtifacts([string]$Root,[string]$Out) {
  $map = [ordered]@{}
  foreach ($folder in 'bin','ArchitectureChecks','manifest') {
    foreach ($path in @(Get-ChildItem -LiteralPath (Join-Path $Out $folder) -Recurse -File | Sort-Object FullName)) { $map[$path.FullName] = Get-MegaHash $path.FullName }
  }
  foreach ($name in 'inventory.json','links.json','edges.json','owed.json') { $path=Join-Path $Out $name; $map[$path]=Get-MegaHash $path }
  # These are the actual pinned route's executable roots, not permissions for arbitrary third-party code.
  $dotnet = Join-Path $env:USERPROFILE '.dotnet'
  $map[(Join-Path $dotnet 'dotnet.exe')] = Get-MegaHash (Join-Path $dotnet 'dotnet.exe')
  $sdk = Join-Path $dotnet 'sdk\10.0.302'
  foreach ($path in @(Get-ChildItem -LiteralPath $sdk -File | Where-Object { $_.Name -like '*test*' -or $_.Name -like 'Microsoft.TestPlatform*' })) { $map[$path.FullName]=Get-MegaHash $path.FullName }
  # SDK route (round 97): the pinned SDK's own MSBuild and compiler, whose Roslyn the guard is compiled against and loads into.
  foreach ($name in 'MSBuild.dll','Roslyn\bincore\csc.dll','Roslyn\bincore\Microsoft.CodeAnalysis.dll','Roslyn\bincore\Microsoft.CodeAnalysis.CSharp.dll') { $path=Join-Path $sdk $name; $map[$path]=Get-MegaHash $path }
  foreach ($folder in @((Join-Path $sdk 'TestHostNetFramework'),(Join-Path $env:USERPROFILE '.nuget\packages\xunit.runner.visualstudio\2.8.2\build\net462'))) {
    foreach ($path in @(Get-ChildItem -LiteralPath $folder -Recurse -File)) { $map[$path.FullName]=Get-MegaHash $path.FullName }
  }
  return $map
}
function Compare-MegaSnapshot($Expected,$Actual,[string]$Kind) {
  $bad = New-Object System.Collections.Generic.List[string]
  $wanted = if($Expected -is [System.Collections.IDictionary]) { @($Expected.Keys) } else { @($Expected.PSObject.Properties.Name) }
  $seen = if($Actual -is [System.Collections.IDictionary]) { @($Actual.Keys) } else { @($Actual.PSObject.Properties.Name) }
  # Exact path identity catches case-only renames too; set membership is linear overall rather than repeated PS array scans.
  $expectedMap=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
  $actualMap=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
  foreach($path in $wanted){$expectedMap.Add($path,[string]$Expected.$path)}
  foreach($path in $seen){$actualMap.Add($path,[string]$Actual.$path)}
  foreach($path in $wanted) { if(-not $actualMap.ContainsKey($path) -or $expectedMap[$path] -ne $actualMap[$path]) { $bad.Add("$Kind changed or missing: $path") } }
  foreach($path in $seen) { if(-not $expectedMap.ContainsKey($path)) { $bad.Add("$Kind added: $path") } }
  return $bad.ToArray()
}
function Test-MegaCompileFacts([string]$Out) {
  $bad=New-Object System.Collections.Generic.List[string]
  # A fresh cache per invocation; never reuse across build/run boundaries or skip the post-run observation.
  $hashes=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
  $facts=@(Get-ChildItem -LiteralPath (Join-Path $Out 'manifest') -Filter '*.inputs')
  $projects=@(Get-ChildItem -LiteralPath (Join-Path $Out 'manifest') -Filter '*.txt')
  if($facts.Count -ne $projects.Count -or -not $facts.Count) { $bad.Add('missing compiler-input provenance'); return $bad.ToArray() }
  foreach($fact in $facts) {
    foreach($line in @(Get-Content -LiteralPath $fact.FullName | Where-Object {$_})) {
      $parts=$line -split '\|',2
      if($parts.Count -ne 2 -or -not(Test-Path -LiteralPath $parts[0])){$bad.Add("compile input missing: $($parts[0])");continue}
      if(-not $hashes.ContainsKey($parts[0])){$hashes.Add($parts[0],(Get-MegaHash $parts[0]))}
      if($hashes[$parts[0]] -ne $parts[1].ToLowerInvariant()) { $bad.Add("compile input no longer matches its build: $($parts[0])") }
    }
  }
  return $bad.ToArray()
}
