# Small scratch-route binding helpers; source/evaluated compile facts are generated, never a maintained test map.
$ErrorActionPreference = 'Stop'
function Get-MegaHash([string]$Path, [Collections.Generic.Dictionary[string,string]]$Hashes) {
  $file = [IO.Path]::GetFullPath($Path)
  [string]$digest = ''
  if ($null -ne $Hashes -and $Hashes.TryGetValue($file, [ref]$digest)) { return $digest }
  $stream = [IO.File]::OpenRead($file)
  try {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
  }
  finally { $stream.Dispose() }
  if ($null -ne $Hashes) { $Hashes.Add($file, $digest) }
  return $digest
}
# Portable laptop bootstrap: the standard process-local DOTNET_ROOT, when set, is the one tool root every provenance
# helper below reads; unset, the route is unchanged (the existing user-profile install).
function Get-MegaDotnetRoot() { if ($env:DOTNET_ROOT) { $env:DOTNET_ROOT } else { Join-Path $env:USERPROFILE '.dotnet' } }
function Get-MegaSdkRoot() {
  $version = (Get-Content -LiteralPath (Join-Path (Split-Path $PSScriptRoot -Parent) 'global.json') -Raw | ConvertFrom-Json).sdk.version
  Join-Path (Get-MegaDotnetRoot) "sdk/$version"
}
function Get-MegaWorkspaceSnapshot([string]$Root, [Collections.Generic.Dictionary[string,string]]$Hashes) {
  $paths = @(Get-ChildItem -LiteralPath $Root -File | Where-Object { $_.Extension -in '.ps1','.psm1','.proj','.props','.targets','.json','.config' })
  foreach ($folder in 'ProductionRealization','VerificationClaims','ArchitectureChecks','BuildVerification') {
    $paths += @(Get-ChildItem -LiteralPath (Join-Path $Root $folder) -Recurse -File | Where-Object { $_.Extension -in '.cs','.csproj','.props','.targets','.json','.config','.ps1','.psm1' })
  }
  # Runtime settings and the viewer assets are read directly during acceptance.
  foreach ($relative in @(
    'BuildVerification\evidence.settings.default',
    'BuildVerification\mega-viewer.css',
    'BuildVerification\mega-offline-player.js',
    'ProductionRealization\TestExecutionEvidence\Resolves_EvidenceSettings\Validates_DeployedSettingsFile\Contract.Format___EvidenceSettingsFile.md'
  )) {
    $inputPath = Join-Path $Root $relative
    if (-not (Test-Path -LiteralPath $inputPath -PathType Leaf)) { throw "Verified route input is missing: $inputPath" }
    $paths += Get-Item -LiteralPath $inputPath
  }
  $map = [ordered]@{}
  foreach ($path in @($paths | Sort-Object FullName -Unique)) { $map[$path.FullName] = Get-MegaHash $path.FullName $Hashes }
  return $map
}
# Source identity has no output path or parent-provenance hash, so exports can carry it without a hash cycle.
function Get-MegaSourceVersion([string]$Root, [Collections.IDictionary]$Snapshot) {
  $prefix = [IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
  [string[]]$lines = @(foreach ($path in $Snapshot.Keys) {
    if (-not $path.StartsWith($prefix, 'OrdinalIgnoreCase')) { throw 'source snapshot contains an external path' }
    $relative = $path.Substring($prefix.Length).Replace('\', '/')
    $relative.Length.ToString([Globalization.CultureInfo]::InvariantCulture) + ':' + $relative + '=' + $Snapshot[$path]
  })
  [Array]::Sort($lines, [StringComparer]::Ordinal)
  $sha = [Security.Cryptography.SHA256]::Create()
  try { [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n")))).Replace('-', '').ToLowerInvariant() }
  finally { $sha.Dispose() }
}
function Get-MegaRunArtifacts([string]$Root, [string]$Out, [Collections.Generic.Dictionary[string,string]]$Hashes) {
  $map = [ordered]@{}
  foreach ($folder in 'bin','ArchitectureChecks','manifest') {
    foreach ($path in @(Get-ChildItem -LiteralPath (Join-Path $Out $folder) -Recurse -File | Sort-Object FullName)) { $map[$path.FullName] = Get-MegaHash $path.FullName $Hashes }
  }
  foreach ($name in 'inventory.json','links.json','edges.json','owed.json','test-definitions.xml') { $path=Join-Path $Out $name; $map[$path]=Get-MegaHash $path $Hashes }
  # These are the actual pinned route's executable roots, not permissions for arbitrary third-party code.
  $dotnet = Get-MegaDotnetRoot
  $map[(Join-Path $dotnet 'dotnet.exe')] = Get-MegaHash (Join-Path $dotnet 'dotnet.exe') $Hashes
  $sdk = Get-MegaSdkRoot
  foreach ($path in @(Get-ChildItem -LiteralPath $sdk -File | Where-Object { $_.Name -like '*test*' -or $_.Name -like 'Microsoft.TestPlatform*' })) { $map[$path.FullName]=Get-MegaHash $path.FullName $Hashes }
  # SDK route: the pinned SDK's own MSBuild and compiler, whose Roslyn the guard is compiled against and loads into.
  foreach ($name in 'MSBuild.dll','Roslyn\bincore\csc.dll','Roslyn\bincore\Microsoft.CodeAnalysis.dll','Roslyn\bincore\Microsoft.CodeAnalysis.CSharp.dll','Sdks\Microsoft.NET.Sdk\tools\net472\NuGet.Versioning.dll') { $path=Join-Path $sdk $name; $map[$path]=Get-MegaHash $path $Hashes }
  foreach ($folder in @((Join-Path $sdk 'TestHostNetFramework'),(Join-Path $env:USERPROFILE '.nuget\packages\xunit.runner.visualstudio\2.8.2\build\net462'))) {
    foreach ($path in @(Get-ChildItem -LiteralPath $folder -Recurse -File)) { $map[$path.FullName]=Get-MegaHash $path.FullName $Hashes }
  }
  return $map
}
function Compare-MegaSnapshot($Expected,$Actual,[string]$Kind) {
  if($null -eq $Expected -or $null -eq $Actual) { return "$Kind snapshot is missing" }

  # Read each entry once. The ordinal keys detect case-only renames and insertion order keeps the diagnostic order.
  $ordinalEntries = {
    param($snapshot)
    $map = [Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
    if($snapshot -is [System.Collections.IDictionary]) {
      foreach($entry in $snapshot.GetEnumerator()) { $map.Add([string]$entry.Key,[string]$entry.Value) }
    } else {
      foreach($property in $snapshot.PSObject.Properties) { $map.Add($property.Name,[string]$property.Value) }
    }
    return ,$map
  }
  $expectedMap = & $ordinalEntries $Expected
  $actualMap = & $ordinalEntries $Actual

  $bad = [Collections.Generic.List[string]]::new()
  foreach($path in $expectedMap.Keys) {
    if(-not $actualMap.Contains($path) -or $expectedMap[$path] -ne $actualMap[$path]) {
      $bad.Add("$Kind changed or missing: $path")
    }
  }
  foreach($path in $actualMap.Keys) {
    if(-not $expectedMap.Contains($path)) { $bad.Add("$Kind added: $path") }
  }
  return $bad.ToArray()
}
function Test-MegaCompileFacts([string]$Out, [Collections.Generic.Dictionary[string,string]]$Hashes) {
  $bad=New-Object System.Collections.Generic.List[string]
  # Share only one observation of each exact path. The before and after passes use different maps.
  if ($null -eq $Hashes) { $Hashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal) }
  $facts=@(Get-ChildItem -LiteralPath (Join-Path $Out 'manifest') -Filter '*.inputs')
  $projects=@(Get-ChildItem -LiteralPath (Join-Path $Out 'manifest') -Filter '*.txt')
  if($facts.Count -ne $projects.Count -or -not $facts.Count) { $bad.Add('missing compiler-input provenance'); return $bad.ToArray() }
  foreach($fact in $facts) {
    foreach($line in @(Get-Content -LiteralPath $fact.FullName -Encoding UTF8 | Where-Object {$_})) {
      $parts=$line -split '\|',2
      if($parts.Count -ne 2 -or -not $parts[0]){$bad.Add("compile input missing: $($parts[0])");continue}
      $path = [IO.Path]::GetFullPath($parts[0])
      [string]$digest = ''
      if (-not $Hashes.TryGetValue($path, [ref]$digest)) {
        if(-not(Test-Path -LiteralPath $path)){$bad.Add("compile input missing: $($parts[0])");continue}
        $digest = Get-MegaHash $path $Hashes
      }
      if($digest -ne $parts[1].ToLowerInvariant()) { $bad.Add("compile input no longer matches its build: $($parts[0])") }
    }
  }
  foreach($project in $projects) {
    try { $null=Get-MegaPackageContext $project.FullName -Hashes $Hashes }
    catch { $bad.Add("package provenance: $($_.Exception.Message)") }
  }
  return $bad.ToArray()
}

# Admission follows the SDK's selected restore target and resolved items, not the cache directory or assembly name.
# The shared compile-only reference profile remains hash-pinned at its defining shared targets; ordinary package
# references instead require an explicit evaluated pin and the actual restored compile/runtime asset provenance.
# Package bytes are recorded at compilation and rechecked here for build consistency; that is not authenticity or proof
# of a third-party package's effects. Dependency adoption, runtime loading and shipping remain owed by their owners.
function Get-MegaPackageContext([string]$Manifest, [Nullable[datetime]]$Started=$null, [Collections.Generic.Dictionary[string,string]]$Hashes) {
  $fields = [Collections.Generic.Dictionary[string,Collections.Generic.List[string]]]::new([StringComparer]::Ordinal)
  foreach ($line in [IO.File]::ReadLines($Manifest, [Text.Encoding]::UTF8)) {
    $separator = $line.IndexOf('=')
    if ($separator -lt 1) { continue }
    $key = $line.Substring(0, $separator)
    if (-not $fields.ContainsKey($key)) { $fields[$key] = [Collections.Generic.List[string]]::new() }
    $fields[$key].Add($line.Substring($separator + 1))
  }
  $values = { param($key) if ($fields.ContainsKey($key)) { $fields[$key] } }
  $single={param($key) $found=@(& $values $key); if($found.Count -ne 1){throw "missing or repeated $key in $Manifest"}; $found[0]}
  $project=& $single 'project'
  $output=& $single 'output'
  $assets=& $single 'assets'
  $framework=& $single 'targetframework'
  $rid=& $single 'runtimeidentifier'
  $packageRoot=& $single 'packageroot'
  $out=Split-Path (Split-Path $Manifest -Parent) -Parent
  $root=Split-Path $out -Parent
  $expectedAssets=Join-Path $out ('obj/'+[IO.Path]::GetFileNameWithoutExtension($project)+'/project.assets.json')
  if([IO.Path]::GetFullPath($assets) -ne [IO.Path]::GetFullPath($expectedAssets)){throw "$project has a foreign assets path: $assets"}
  if(-not(Test-Path -LiteralPath $assets)){throw "$project has no restore assets"}
  if($null -ne $Started -and (Get-Item -LiteralPath $assets).LastWriteTimeUtc -lt $Started){throw "$project has stale restore assets"}
  $inputHashes=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
  foreach($line in @(Get-Content -LiteralPath ([IO.Path]::ChangeExtension($Manifest,'.inputs')) -Encoding UTF8)) {
    $parts=$line -split '\|',2
    if($parts.Count -ne 2){throw "malformed compiler input in $Manifest"}
    $path=[IO.Path]::GetFullPath($parts[0])
    if($inputHashes.ContainsKey($path) -and $inputHashes[$path] -ne $parts[1]){throw "conflicting compiler input $path"}
    $inputHashes[$path]=$parts[1].ToLowerInvariant()
  }
  $bound={param($path)
    $full=[IO.Path]::GetFullPath($path)
    if(-not $inputHashes.ContainsKey($full) -or -not(Test-Path -LiteralPath $full) -or $inputHashes[$full] -ne (Get-MegaHash $full $Hashes)){throw "restore/package input not bound to compilation: $full"}
    $inputHashes[$full]
  }
  $null=& $bound $project
  $null=& $bound $assets
  $doc=Get-Content -LiteralPath $assets -Raw -Encoding UTF8 | ConvertFrom-Json
  if($doc.project.restore.projectPath -ne $project -or $doc.project.restore.projectUniqueName -ne $project -or $doc.project.restore.projectStyle -ne 'PackageReference'){throw "$project has a mismatched restore project"}
  if([IO.Path]::GetFullPath($doc.project.restore.outputPath).TrimEnd('\') -ne [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($assets))){throw "$project has a mismatched restore output"}
  # The same single-folder policy the shared targets enforced before restore, rechecked from the bound assets against the
  # global package folder derived from the user profile, not from the restore's own settings.
  $globalPackages=[IO.Path]::GetFullPath((Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget\packages')).TrimEnd('\')
  $isGlobal={param($path) try{[IO.Path]::GetFullPath($path).TrimEnd('\') -eq $globalPackages}catch{$false}}
  $folders=@($doc.packageFolders.PSObject.Properties | ForEach-Object {$_.Name})
  if($folders.Count -ne 1 -or -not(& $isGlobal $folders[0])){throw "$project restored package folders other than the single global folder: $($folders -join '; ')"}
  $sources=@($doc.project.restore.sources.PSObject.Properties | ForEach-Object {$_.Name})
  if($sources.Count -ne 1 -or -not(& $isGlobal $sources[0])){throw "$project restored from sources other than the single global folder: $($sources -join '; ')"}
  $fallback=$doc.project.restore.PSObject.Properties['fallbackFolders']
  if($null -ne $fallback -and @($fallback.Value | Where-Object {$_}).Count){throw "$project restored with fallback folders: $(@($fallback.Value) -join '; ')"}
  if($doc.project.restore.restoreAuditProperties.enableAudit -ne 'false'){throw "$project restored with audit enabled"}
  if(-not(& $isGlobal $doc.project.restore.packagesPath) -or -not(& $isGlobal $packageRoot)){throw "$project has a package root other than the single global folder: $($doc.project.restore.packagesPath) / $packageRoot"}
  $restoredFramework=$doc.project.frameworks.PSObject.Properties[$framework]
  $restoreFramework=$doc.project.restore.frameworks.PSObject.Properties[$framework]
  if($null -eq $restoredFramework -or $null -eq $restoreFramework -or $restoredFramework.Value.targetAlias -ne $framework){throw "$project has a mismatched restore framework"}
  $declaredProjects=@(& $values 'projectreference' | ForEach-Object {[IO.Path]::GetFullPath($_)})
  $restoredProjects=@($restoreFramework.Value.projectReferences.PSObject.Properties | ForEach-Object {[IO.Path]::GetFullPath($_.Name)})
  if(@($declaredProjects | Where-Object {$_ -notin $restoredProjects}).Count -or @($restoredProjects | Where-Object {$_ -notin $declaredProjects}).Count){throw "$project has mismatched restored project references"}
  $target=$framework
  if($rid){$target+='/'+$rid}
  $selected=$doc.targets.PSObject.Properties[$target]
  if($null -eq $selected){throw "$project has no selected restore target $target"}
  $versioning=Join-Path (Get-MegaSdkRoot) 'Sdks/Microsoft.NET.Sdk/tools/net472/NuGet.Versioning.dll'
  if(-not('NuGet.Versioning.NuGetVersion' -as [type])){Add-Type -Path $versioning}
  if([IO.Path]::GetFullPath([NuGet.Versioning.NuGetVersion].Assembly.Location) -ne [IO.Path]::GetFullPath($versioning)){throw 'NuGet version parser is not the pinned SDK tool'}
  $libraries=@{}
  foreach($library in $selected.Value.PSObject.Properties) {
    if($library.Value.type -ne 'package'){continue}
    $separator=$library.Name.LastIndexOf('/')
    if($separator -le 0){throw "malformed selected package $($library.Name)"}
    $id=$library.Name.Substring(0,$separator)
    $version=[NuGet.Versioning.NuGetVersion]::Parse($library.Name.Substring($separator+1)).ToNormalizedString()
    $record=$doc.libraries.PSObject.Properties[$library.Name]
    if($null -eq $record -or $record.Value.type -ne 'package' -or $libraries.ContainsKey($id)){throw "inconsistent selected package $($library.Name)"}
    $libraries[$id]=[pscustomobject]@{Version=$version;Assets=$library.Value;Record=$record.Value}
  }
  $pins=@{}
  foreach($declaration in @(& $values 'package')) {
    $parts=$declaration -split '\|',4
    if($parts.Count -ne 4 -or -not $parts[0]){throw "malformed evaluated package declaration in $project"}
    $null=& $bound $parts[3]
    $pin=if($parts[2]){$parts[2]}else{$parts[1]}
    if($pin.StartsWith('[')) {
      $range=[NuGet.Versioning.VersionRange]::Parse($pin)
      if(-not $range.IsMinInclusive -or -not $range.IsMaxInclusive -or $null -eq $range.MinVersion -or -not $range.MinVersion.Equals($range.MaxVersion)){throw "package declaration is not pinned: $($parts[0]) $pin"}
      $version=$range.MinVersion.ToNormalizedString()
    }else{$version=[NuGet.Versioning.NuGetVersion]::Parse($pin).ToNormalizedString()}
    if($pins.ContainsKey($parts[0])){throw "duplicate package declaration $($parts[0])"}
    $pins[$parts[0]]=$version
    $dependency=$restoredFramework.Value.dependencies.PSObject.Properties[$parts[0]]
    if($null -eq $dependency -or $dependency.Value.target -ne 'Package'){throw "package pin missing from restore: $($parts[0])"}
    $range=[NuGet.Versioning.VersionRange]::Parse($dependency.Value.version)
    if($null -eq $range.MinVersion -or $range.MinVersion.ToNormalizedString() -ne $version -or -not $range.IsMinInclusive -or ($null -ne $range.MaxVersion -and (-not $range.IsMaxInclusive -or $range.MaxVersion.ToNormalizedString() -ne $version))){throw "package pin differs from restore: $($parts[0])"}
    if(-not $libraries.ContainsKey($parts[0]) -or $libraries[$parts[0]].Version -ne $version){throw "selected package does not equal declared pin: $($parts[0]) $version"}
  }
  if(@($restoredFramework.Value.dependencies.PSObject.Properties | Where-Object {$_}).Count -ne $pins.Count){throw "$project has undeclared restore dependencies"}
  # Check reachability of NuGet's already selected graph; no version is chosen or dependency resolved here.
  $nodes=@{}
  $pending=New-Object System.Collections.Generic.List[string]
  foreach($id in $pins.Keys){$pending.Add($id)}
  $projectRoots=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
  foreach($node in $selected.Value.PSObject.Properties) {
    $id=$node.Name.Substring(0,$node.Name.LastIndexOf('/'))
    if($nodes.ContainsKey($id)){throw "duplicate selected dependency $id"}
    $nodes[$id]=$node.Value
    if($node.Value.type -eq 'project') {
      $record=$doc.libraries.PSObject.Properties[$node.Name]
      if($null -eq $record -or -not $record.Value.msbuildProject){throw "missing selected project identity $id"}
      $path=[IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetDirectoryName($project)) $record.Value.msbuildProject))
      if($path -in $declaredProjects){$pending.Add($id); [void]$projectRoots.Add($path)}
    }
  }
  if($projectRoots.Count -ne $declaredProjects.Count){throw "$project has an unresolved declared project root"}
  $reachable=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
  for($at=0;$at -lt $pending.Count;$at++) {
    $id=$pending[$at]
    if(-not $reachable.Add($id)){continue}
    if(-not $nodes.ContainsKey($id)){throw "missing selected dependency $id"}
    foreach($dependency in @($nodes[$id].dependencies.PSObject.Properties | Where-Object {$_})){$pending.Add($dependency.Name)}
  }
  foreach($id in $libraries.Keys){if(-not $reachable.Contains($id)){throw "package is unreachable from declared restore roots: $id"}}
  $compile=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
  foreach($reference in @(& $values 'pinnedreference')) {
    $parts=$reference -split '\|',3
    if($parts.Count -ne 3 -or [IO.Path]::GetFullPath($parts[2]) -ne (Join-Path $root 'Mega.Skeleton.targets')){throw "pinned reference is not from the shared baseline: $reference"}
    $null=& $bound $parts[2]
    $hash=& $bound $parts[0]
    if($hash -ne $parts[1].ToLowerInvariant()){throw "shared baseline reference differs from its pinned hash: $($parts[0])"}
    $compile[[IO.Path]::GetFullPath($parts[0])]=$hash
  }
  $asset={param($path,$id,$version,$relative,$kind)
    if(-not $libraries.ContainsKey($id) -or $libraries[$id].Version -ne [NuGet.Versioning.NuGetVersion]::Parse($version).ToNormalizedString()){throw "package item not in selected restore target: $id $version"}
    $library=$libraries[$id]
    $relative=$relative.Replace('\','/')
    $assetsOfKind=$library.Assets.PSObject.Properties[$kind]
    $selectedAsset=$null -ne $assetsOfKind -and $null -ne $assetsOfKind.Value.PSObject.Properties[$relative]
    if(-not $selectedAsset -or $relative -cnotin @($library.Record.files)){throw "wrong $kind asset for $id : $relative"}
    $full=[IO.Path]::GetFullPath($path)
    $located=@($doc.packageFolders.PSObject.Properties | ForEach-Object {
      $folder=[IO.Path]::GetFullPath($_.Name)
      $candidate=[IO.Path]::GetFullPath((Join-Path (Join-Path $folder $library.Record.path) $relative))
      if($candidate.StartsWith($folder.TrimEnd('\')+'\','OrdinalIgnoreCase') -and $candidate -eq $full){$candidate}
    })
    if($located.Count -ne 1){throw "package item has a foreign or wrong asset path: $full"}
    & $bound $full
  }
  foreach($reference in @(& $values 'packagecompile')) {
    $parts=$reference -split '\|',4
    if($parts.Count -ne 4){throw "malformed compile package item in $project"}
    $compile[[IO.Path]::GetFullPath($parts[0])]=& $asset $parts[0] $parts[1] $parts[2] $parts[3] 'compile'
  }
  foreach($copy in @(& $values 'packagecopy')) {
    $parts=$copy -split '\|',7
    if($parts.Count -ne 7){throw "malformed runtime package item in $project"}
    $kind=if($parts[4] -eq 'resources'){'resource'}else{$parts[4]}
    if($kind -notin 'runtime','native','resource'){throw "unestablished package copy kind $kind in $project"}
    $hash=& $asset $parts[0] $parts[1] $parts[2] $parts[3] $kind
    $relative=if($parts[5]){$parts[5]}else{$parts[6]+[IO.Path]::GetFileName($parts[0])}
    $directory=[IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($output))
    $destination=[IO.Path]::GetFullPath((Join-Path $directory $relative))
    if(-not $destination.StartsWith($directory+'\','OrdinalIgnoreCase') -or -not(Test-Path -LiteralPath $destination) -or (Get-MegaHash $destination $Hashes) -ne $hash){throw "package runtime copy differs from its selected source: $destination"}
  }
  return [pscustomobject]@{Compile=$compile}
}
