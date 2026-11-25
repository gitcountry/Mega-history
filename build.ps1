# Isolated guarded build of responsibility projects. Behavior runs separately.
# One project per skeleton node: SharedPrimitives, each box's API (its Surface.Offered___ and Value.Data___ files) and Composition (its Wiring.Composition___
# files), each unit, and the two entries. The project files under ProductionRealization are the dependency truth: this script holds no list. It builds
# into a fresh out-<stamp> folder (an existing one is refused) with warnings as errors, the boundary guard running inside every compilation, then checks what
# the compiler actually received. Any failure exits non-zero. Restore uses only the existing local package cache; no network.
# SDK route: the pinned .NET SDK named by this root's global.json (dotnet msbuild, its own MSBuild and csc), never a Visual
# Studio installation. -Project takes one or more comma-separated projects; their ProjectReference closures are built and checked together.
# Portable laptop bootstrap: the standard process-local DOTNET_ROOT, when set, names the one tool root this default reads;
# it is never silently replaced by another default (a laptop's own installed SDK), so an invalid explicit root refuses below
# instead of falling through. Unset, the route is unchanged: the existing user-profile install.
param([string]$Dotnet = $(if ($env:DOTNET_ROOT) { Join-Path $env:DOTNET_ROOT 'dotnet.exe' } else { Join-Path $env:USERPROFILE '.dotnet\dotnet.exe' }), [string]$Sdk = $((Get-Content -LiteralPath (Join-Path $PSScriptRoot 'global.json') -Raw | ConvertFrom-Json).sdk.version), [string]$OutName = ('out-' + (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss')), [string]$Project = '')
$ErrorActionPreference = 'Stop'
if (-not $PSBoundParameters.ContainsKey('Dotnet') -and $env:DOTNET_ROOT -and -not (Test-Path -LiteralPath $Dotnet)) { Write-Output "FAIL explicit DOTNET_ROOT $env:DOTNET_ROOT has no dotnet.exe at $Dotnet; refused, no fallback to another SDK"; exit 1 }
$root = $PSScriptRoot
. (Join-Path $root 'BuildVerification\Build-Provenance.ps1')
$src = Join-Path $root 'ProductionRealization'
$vc = Join-Path $root 'VerificationClaims'
$out = Join-Path $root $OutName
$fail = New-Object System.Collections.Generic.List[string]
$selectedProjects=@()
foreach($p in @($Project -split ',' | Where-Object { $_ })){
  $full=if([IO.Path]::IsPathRooted($p)){[IO.Path]::GetFullPath($p)}else{[IO.Path]::GetFullPath((Join-Path $root $p))}
  if(-not(Test-Path -LiteralPath $full) -or [IO.Path]::GetExtension($full) -ne '.csproj' -or (-not $full.StartsWith($src+'\','OrdinalIgnoreCase') -and -not $full.StartsWith($vc+'\','OrdinalIgnoreCase'))){throw 'Selected project must be an existing source/test project inside this root'}
  $selectedProjects+=$full
}
$selectedProject=$selectedProjects -join ','

# Fresh output: a new folder per build; an existing folder is refused, never cleaned recursively.
if ($OutName -notmatch '^out-[0-9A-Za-z-]+$') { Write-Output "FAIL output folder name must be out-<stamp>: $OutName"; exit 1 }
if (Test-Path $out) { Write-Output "FAIL output folder already exists: $out"; exit 1 }
# The SDK the muxer resolves from this root (global.json) must be exactly the pinned one; nothing is rolled forward.
Push-Location $root
# The muxer's own refusal text is evidence, not a script error: read it without letting stderr become a terminating error.
$previous = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
try { $resolved = ((& $Dotnet --version 2>&1 | ForEach-Object { "$_" }) -join ' ').Trim() } finally { $ErrorActionPreference = $previous; Pop-Location }
if ($resolved -ne $Sdk) { Write-Output "FAIL pinned SDK $Sdk not resolved from $root (got: $resolved)"; exit 1 }
New-Item -ItemType Directory $out | Out-Null
# A per-build, invocation-local restore config: an explicit clear is the real NuGet.Config element (never a
# fallback folder literally named "clear") that wipes any fallback package folder a laptop's own installed
# Visual Studio or other machine-wide NuGet.Config declares, so that inheritance can never reintroduce one
# under this fresh output. RestoreConfigFile is the supported MSBuild/NuGet property that applies it; nothing
# global, user-wide or machine-wide is touched, and the single approved package source stays exactly the
# RestoreSources/RestorePackagesPath properties the shared targets already set below.
$restoreConfig = Join-Path $out 'NuGet.Config'
@'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
</configuration>
'@ | Set-Content -LiteralPath $restoreConfig -Encoding utf8
$restoreConfigArg = "/p:RestoreConfigFile=$restoreConfig"
$megaOut = "/p:MegaOut=$out\"
$started = (Get-Date).ToUniversalTime()
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'; $env:MSBUILDDISABLENODEREUSE = '1'; $env:DOTNET_CLI_UI_LANGUAGE = 'en'
function Invoke-MegaMSBuild([string[]]$MSBuildArgs) {
  Push-Location $root
  try { & $Dotnet msbuild @MSBuildArgs | Out-Null; return $LASTEXITCODE } finally { Pop-Location }
}

$code = Invoke-MegaMSBuild @((Join-Path $root 'ArchitectureChecks\ArchitectureChecks.csproj'), '-restore', '-nologo', '-v:m', '-nodeReuse:false', '-warnaserror', $megaOut, $restoreConfigArg, "-flp:logfile=$(Join-Path $out 'guard.log');verbosity=minimal")
if ($code -ne 0) { Write-Output "FAIL boundary guard build (exit $code); see out\guard.log"; exit 1 }
# The comment grammar over the sources no skeleton compilation carries: the guard's own (compiled once more under the guard just built,
# output thrown away) and every test-data specimen (read, never compiled). Runs in every build, selected projects included.
$selfCheckOut = Join-Path $out 'guard-selfcheck'
$selfCheckLog = Join-Path $out 'guard-selfcheck.log'
$code = Invoke-MegaMSBuild @((Join-Path $root 'ArchitectureChecks\ArchitectureChecks.csproj'), '-restore', '-nologo', '-v:m', '-nodeReuse:false', '-warnaserror', "/p:MegaOut=$selfCheckOut\", "/p:MegaGuardSelfCheck=$([IO.Path]::GetFullPath((Join-Path $out 'ArchitectureChecks\Mega.ArchitectureChecks.dll')))", $restoreConfigArg, "-flp:logfile=$selfCheckLog;verbosity=minimal")
if ($code -ne 0) {
  Write-Output "FAIL guard self-check (exit $code); see out\guard-selfcheck.log"
  Get-Content $selfCheckLog | Where-Object { $_ -match ': (error|warning) ' } | Sort-Object -Unique | ForEach-Object { Write-Output "     $_" }
  exit 1
}
if ((Get-FileHash -LiteralPath (Join-Path $out 'ArchitectureChecks\Mega.ArchitectureChecks.dll')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $selfCheckOut 'ArchitectureChecks\Mega.ArchitectureChecks.dll')).Hash) { Write-Output 'FAIL guard self-check: the guard and its self-check did not compile to the same bytes, so the guard and its self-check compiled different sources'; exit 1 }
$selfCheckSarif = Join-Path $selfCheckOut 'obj\Mega.ArchitectureChecks\selfcheck.sarif'
if (-not (Test-Path $selfCheckSarif) -or (Get-Item $selfCheckSarif).LastWriteTimeUtc -lt $started) { Write-Output 'FAIL guard self-check: no fresh compiler error log'; exit 1 }
if (Select-String -Path $selfCheckSarif -Pattern '"ruleId": "(MEGA\d+|AD0001)"' -Quiet) { Write-Output 'FAIL guard self-check: a guard result is in its error log although the compilation succeeded (suppressed in source)'; exit 1 }
if (@((Get-Content $selfCheckSarif -Raw | ConvertFrom-Json).runs | ForEach-Object { $_.tool.driver.rules } | ForEach-Object { $_.id }) -notcontains 'MEGA017') { Write-Output 'FAIL guard self-check: the guard ran without MEGA017'; exit 1 }
# Every C# source in this repository belongs to a category the comment grammar reaches: the two governed roots or the guard's own folder.
$covered = @($src, $vc, (Join-Path $root 'ArchitectureChecks')) | ForEach-Object { $_ + '\' }
$repositorySources = @(Get-ChildItem $root | Where-Object { $_.Name -notmatch '^(out-.*|runs|\.git|\.claude)$' } | ForEach-Object { if ($_.PSIsContainer) { Get-ChildItem $_.FullName -Recurse -Filter '*.cs' -File } elseif ($_.Extension -eq '.cs') { $_ } })
$escaped = @($repositorySources | Where-Object { $path = $_.FullName; -not @($covered | Where-Object { $path.StartsWith($_, 'OrdinalIgnoreCase') }).Count })
if ($escaped.Count) { $escaped | ForEach-Object { Write-Output "FAIL C# source outside every comment-covered category: $($_.FullName)" }; exit 1 }
# Every SDK-evaluated project restores into this build's fresh obj folder from the global package folder as the only source (the shared
# targets set it). No network source exists, so nothing is downloaded. A selected project's restore covers its ProjectReference closure.
$restoreTargets = if ($selectedProjects.Count) { $selectedProjects } else { @(Join-Path $root 'Mega.Skeleton.proj') }
foreach ($rt in $restoreTargets) {
  $code = Invoke-MegaMSBuild @($rt, '-t:Restore', '-nologo', '-v:m', '-nodeReuse:false', $megaOut, $restoreConfigArg, "-flp:logfile=$(Join-Path $out ('restore-' + [IO.Path]::GetFileNameWithoutExtension($rt) + '.log'));verbosity=minimal")
  if ($code -ne 0) { Write-Output "FAIL restore of $rt (exit $code)"; exit 1 }
}
$buildTargets = if ($selectedProjects.Count) { $selectedProjects } else { @(Join-Path $root 'Mega.Skeleton.proj') }
$code = 0
foreach ($bt in $buildTargets) {
  $code = Invoke-MegaMSBuild @($bt, '-nologo', '-v:m', '-m', '-nodeReuse:false', '-warnaserror', $megaOut, "-flp:logfile=$(Join-Path $out ('build-' + [IO.Path]::GetFileNameWithoutExtension($bt) + '.log'));verbosity=minimal")
  if ($code -ne 0) { break }
}
if ($code -ne 0) {
  Write-Output "FAIL skeleton build (exit $code)"
  Get-ChildItem $out -Filter 'build-*.log' | ForEach-Object { Get-Content $_.FullName } | Where-Object { $_ -match ': (error|warning) ' } | Sort-Object -Unique | ForEach-Object { Write-Output "     $_" }
  exit 1
}

# What each compilation received (written by Mega.Skeleton.targets after CoreCompile).
$guard = [IO.Path]::GetFullPath((Join-Path $out 'ArchitectureChecks\Mega.ArchitectureChecks.dll'))
$obj = [IO.Path]::GetFullPath((Join-Path $out 'obj')) + '\'
$srcFull = [IO.Path]::GetFullPath($src) + '\'
$vcFull = [IO.Path]::GetFullPath($vc) + '\'
function RoleOf([string]$a, [string]$project) {
  if ($project.StartsWith($vcFull, 'OrdinalIgnoreCase')) {
    $t = $project.Substring($vcFull.Length).Split('\')
    if ($t[0] -in 'SharedPrimitives', 'CooperationGuarantees', 'ProductGoals', 'ProviderAssumptions', 'TestFacilities') { return "Test.$($t[0])" }
    return $(if ($t.Length -eq 4) { 'Test.Unit' } else { 'Test.Box' })
  }
  $rel = $project.Substring($srcFull.Length).Split('\')
  if ($a -eq 'Mega.SharedPrimitives') { return 'SharedPrimitives' }
  if ($a -eq 'Mega.Automation.RunnerIntegration' -or $a.EndsWith('.Entry')) { return 'Entry' }
  if ($rel.Length -eq 4) { return 'Unit' }
  if ($a.EndsWith('.Composition')) { return 'Composition' }
  return 'Api'
}
$projects = @(Get-ChildItem $src, $vc -Recurse -Filter '*.csproj' | ForEach-Object { $_.FullName })
$entries = @{}
# Every rule both analyzers declare (BoundaryGuard and ComponentGuard); each compilation's log must list them all, so an analyzer
# dropped from the guard assembly fails the build instead of silently checking less.
$requiredRules = @(1..17 | ForEach-Object { 'MEGA{0:D3}' -f $_ }) + 'EDGE001', 'LINK001', 'OWED001'
foreach ($m in @(Get-ChildItem (Join-Path $out 'manifest') -Filter '*.txt' -ErrorAction SilentlyContinue)) {
  $lines = Get-Content $m.FullName -Encoding UTF8
  $value = { param($key) @($lines | Where-Object { $_.StartsWith("$key=") } | ForEach-Object { $_.Substring($key.Length + 1) }) }
  $e = [pscustomobject]@{ Project = @(& $value 'project')[0]; Assembly = @(& $value 'assembly')[0]; Output = @(& $value 'output')[0]; RefOutput = @(& $value 'refoutput'); Sources = @(& $value 'source'); References = @(& $value 'reference'); Analyzers = @(& $value 'analyzer'); AnalyzerConfigs = @(& $value 'analyzerconfig'); Skip = (@(& $value 'skipAnalyzers') + 'missing')[0]; ErrorLog = @(& $value 'errorlog')[0] }
  if ($entries.ContainsKey($e.Project)) { $fail.Add("two manifests for $($e.Project)") }
  $entries[$e.Project] = $e
}
if($selectedProject){
  foreach($sp in $selectedProjects){if(-not $entries.ContainsKey($sp)){$fail.Add("selected project compiled no manifest: $sp")}}
  foreach($e in $entries.Values){if($projects -notcontains $e.Project){$fail.Add("compiled project outside the source/test project inventory: $($e.Project)")}}
  # MSBuild builds the actual ProjectReference closure; fresh producer binding below verifies the consumed images.
  $projects=@($entries.Values | ForEach-Object {$_.Project})
}
foreach ($p in $projects) { if (-not $entries.ContainsKey($p)) { $fail.Add("project compiled no manifest (not built, or not importing Mega.Skeleton.targets): $p") } }
foreach ($e in $entries.Values) {
  if ($projects -notcontains $e.Project) { $fail.Add("manifest for a project outside ProductionRealization and VerificationClaims: $($e.Project)") }
  # What the compiler actually produced and received, not what the project file claims. Compiling as the guard reaches its tooling placement, where
  # no boundary rule runs, and a root altered, hidden or overridden changes what the guard governs.
  $outputIdentity = try { [Reflection.AssemblyName]::GetAssemblyName($e.Output).Name } catch { '(unreadable)' }
  if ($outputIdentity -ne $e.Assembly -or $outputIdentity -eq 'Mega.ArchitectureChecks') { $fail.Add("$($e.Project): output $($e.Output) has PE identity $outputIdentity; a skeleton project compiles as its own assembly, never as the guard's") }
  $ownConfig = Join-Path $obj ('{0}\{0}.GeneratedMSBuildEditorConfig.editorconfig' -f [IO.Path]::GetFileNameWithoutExtension($e.Project))
  $receivedRoots = @(foreach ($config in @($e.AnalyzerConfigs | Where-Object { Test-Path -LiteralPath $_ })) { foreach ($hit in @(Select-String -LiteralPath $config -Pattern '^\s*build_property\.Mega')) { [IO.Path]::GetFullPath($config) + '|' + $hit.Line.Trim() } })
  if (Compare-Object $receivedRoots @("$ownConfig|build_property.MegaSourceRoot = $src\", "$ownConfig|build_property.MegaTestRoot = $vc\")) { $fail.Add("$($e.Project): the compiler did not receive exactly the two governed roots in its own generated config: $($receivedRoots -join '; ')") }
  if (-not (Test-Path $e.Output) -or (Get-Item $e.Output).LastWriteTimeUtc -lt $started) { $fail.Add("$($e.Assembly): output missing or older than this build") }
  if (@($e.Analyzers).Count -ne 1 -or @($e.Analyzers | Where-Object { [IO.Path]::GetFullPath($_) -eq $guard }).Count -ne 1) { $fail.Add("$($e.Assembly): evaluated analyzer set is not exactly the reviewed guard") }
  if ($e.Skip -ne '') { $fail.Add("$($e.Assembly): compiled with analyzers skipped ($($e.Skip))") }
  if (-not $e.ErrorLog -or -not (Test-Path $e.ErrorLog) -or (Get-Item $e.ErrorLog).LastWriteTimeUtc -lt $started) { $fail.Add("$($e.Assembly): no fresh compiler error log") }
  elseif (Select-String -Path $e.ErrorLog -Pattern '"ruleId": "(MEGA\d+|AD0001)"' -Quiet) { $fail.Add("$($e.Assembly): a boundary guard result is in its error log although the compilation succeeded (suppressed in source)") }
  else {
    $declared = @((Get-Content $e.ErrorLog -Raw | ConvertFrom-Json).runs | ForEach-Object { $_.tool.driver.rules } | ForEach-Object { $_.id })
    $absent = @($requiredRules | Where-Object { $declared -notcontains $_ })
    if ($absent.Count) { $fail.Add("$($e.Assembly): the guard ran without rules $($absent -join ', ') (an analyzer is missing from the guard assembly)") }
  }
  # The only sources outside the tree: this project's own two generated attribute fragments, at their exact paths.
  $own = Join-Path $obj ([IO.Path]::GetFileNameWithoutExtension($e.Project))
  $fragments = @((Join-Path $own 'MegaUnitFriend.g.cs'), (Join-Path $own '.NETFramework,Version=v4.7.2.AssemblyAttributes.cs'))
  foreach ($s in $e.Sources) {
    $full = [IO.Path]::GetFullPath($s)
    if (-not $full.StartsWith($srcFull, 'OrdinalIgnoreCase') -and -not $full.StartsWith($vcFull, 'OrdinalIgnoreCase') -and $fragments -notcontains $full) { $fail.Add("$($e.Assembly): source outside the skeleton tree and the test tree: $full") }
  }
}

# Membership: every authored source and test source compiles exactly once; test data under TestData/ compiles never.
$count = @{}
foreach ($e in $entries.Values) { foreach ($s in $e.Sources) { $full = [IO.Path]::GetFullPath($s); if ($full.StartsWith($srcFull, 'OrdinalIgnoreCase') -or $full.StartsWith($vcFull, 'OrdinalIgnoreCase')) { $count[$full] = 1 + [int]$count[$full] } } }
$isData = { param($f) $f.Substring($vcFull.Length).Split('\') -contains 'TestData' }
if($selectedProject){
  # Membership follows the existing source grammar within reached owners, never a manually maintained test list.
  $owned=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
  $data=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
  foreach($e in $entries.Values){
    $role=RoleOf $e.Assembly $e.Project
    $dir=Split-Path $e.Project -Parent
    $files=if($role -in 'SharedPrimitives','Unit' -or $role.StartsWith('Test.') -and $role -ne 'Test.Box'){@(Get-ChildItem -LiteralPath $dir -Recurse -Filter '*.cs' -File | Where-Object {-not($_.FullName.StartsWith($vcFull,'OrdinalIgnoreCase') -and (& $isData $_.FullName))})}else{@(Get-ChildItem -LiteralPath $dir -Filter '*.cs' -File)}
    if($role -in 'Api','Composition'){
      foreach($f in $files){
        if(-not($f.Name.StartsWith('Surface.Offered___') -or $f.Name.StartsWith('Value.Data___') -or $f.Name.StartsWith('Wiring.Composition___'))){$fail.Add("box-level source has no legal owner role: $($f.FullName)")}
      }
    }
    if($role -eq 'Api'){$files=@($files | Where-Object {$_.Name.StartsWith('Surface.Offered___') -or $_.Name.StartsWith('Value.Data___')})}
    if($role -eq 'Composition'){$files=@($files | Where-Object {$_.Name.StartsWith('Wiring.Composition___')})}
    foreach($f in $files){[void]$owned.Add($f.FullName)}
    if($e.Project.StartsWith($vcFull,'OrdinalIgnoreCase')){foreach($f in @(Get-ChildItem -LiteralPath $dir -Recurse -Filter '*.cs' -File | Where-Object {& $isData $_.FullName})){[void]$data.Add($f.FullName)}}
  }
  $authored=@($owned | Where-Object {$_.StartsWith($srcFull,'OrdinalIgnoreCase')})
  $testSources=@($owned | Where-Object {$_.StartsWith($vcFull,'OrdinalIgnoreCase')})
  $specimens=@($data)
}else{
  $authored = @(Get-ChildItem $src -Recurse -Filter '*.cs' | ForEach-Object { $_.FullName })
  $testSources = @(Get-ChildItem $vc -Recurse -Filter '*.cs' | ForEach-Object { $_.FullName } | Where-Object { -not (& $isData $_) })
  $specimens = @(Get-ChildItem $vc -Recurse -Filter '*.cs' | ForEach-Object { $_.FullName } | Where-Object { & $isData $_ })
}
foreach ($s in $authored + $testSources) { if ([int]$count[$s] -ne 1) { $fail.Add("source compiled $([int]$count[$s]) times: $s") } }
foreach ($s in $specimens) { if ([int]$count[$s] -ne 0) { $fail.Add("test-data specimen compiled: $s") } }

# Reference closure: the framework, shared hash-pinned baseline, declared resolved package assets, or this build's
# exact fresh producers. Package provenance checks the selected restore context and the normal runtime copies.
# The assembly graph still comes from the fresh producer bindings, never from file names.
. (Join-Path $root 'BuildVerification\Build-Provenance.ps1')
$frameworkDir = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2\'
$producerOf = @{}
foreach ($e in $entries.Values) { foreach ($p in @($e.Output) + @($e.RefOutput)) { if ($p) { $producerOf[[IO.Path]::GetFullPath($p).ToLowerInvariant()] = $e } } }
$bindings = @{}
foreach ($e in $entries.Values) {
  $bound = New-Object System.Collections.Generic.List[string]
  $packageContext=$null
  try { $packageContext=Get-MegaPackageContext (Join-Path $out ('manifest/'+$e.Assembly+'.txt')) $started }
  catch { $fail.Add("$($e.Assembly): package provenance: $($_.Exception.Message)") }
  foreach ($r in $e.References) {
    $full = [IO.Path]::GetFullPath($r)
    if ($full.StartsWith($frameworkDir, 'OrdinalIgnoreCase') -or ($null -ne $packageContext -and $packageContext.Compile.ContainsKey($full))) { continue }
    $identity = try { [Reflection.AssemblyName]::GetAssemblyName($full).Name } catch { '(unreadable)' }
    $producer = $producerOf[$full.ToLowerInvariant()]
    if (-not $producer) { $fail.Add("$($e.Assembly): reference not produced by this build nor an admitted framework or package file: $full (PE identity $identity)"); continue }
    if ($identity -ne $producer.Assembly) { $fail.Add("$($e.Assembly): reference $full has PE identity $identity, not its producer's $($producer.Assembly)"); continue }
    if ((Get-Item $full).LastWriteTimeUtc -lt $started) { $fail.Add("$($e.Assembly): reference $full is older than this build"); continue }
    $bound.Add($producer.Assembly)
  }
  $bindings[$e.Assembly] = @($bound | Sort-Object -Unique)
}

# Outputs: each project writes its own bin and obj folder, and no two compilations share an output file. A file
# in any project's folder that carries another producer's output file name is a copy of what that project runs or passes on: it must be
# byte-identical to the producer's fresh output. The longest generated path stays inside the Windows MAX_PATH budget (no long-path OS policy is assumed).
$outputOwner = @{}
foreach ($e in $entries.Values) {
  $folder = [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($e.Output)).ToLowerInvariant()
  if ($outputOwner.ContainsKey($folder)) { $fail.Add("output folder shared by $($outputOwner[$folder]) and $($e.Assembly): $folder") } else { $outputOwner[$folder] = $e.Assembly }
}
$producerFile = @{}
foreach ($e in $entries.Values) { $producerFile[[IO.Path]::GetFileName($e.Output).ToLowerInvariant()] = $e }
$copiesChecked = 0
foreach ($e in $entries.Values) {
  foreach ($f in @(Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($e.Output)) -File)) {
    $producer = $producerFile[$f.Name.ToLowerInvariant()]
    if (-not $producer -or [IO.Path]::GetFullPath($producer.Output) -eq $f.FullName) { continue }
    $copiesChecked++
    if ((Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $producer.Output -Algorithm SHA256).Hash) { $fail.Add("$($e.Assembly): copy $($f.FullName) differs from its producer's fresh output $($producer.Output)") }
  }
}
$longest = @(Get-ChildItem -LiteralPath $out -Recurse -File | Sort-Object { $_.FullName.Length } -Descending | Select-Object -First 1)
$longestPath = if ($longest.Count) { $longest[0].FullName } else { '' }
if ($longestPath.Length -ge 260) { $fail.Add("generated path of $($longestPath.Length) characters exceeds MAX_PATH: $longestPath") }

# Graph: assembly edges from the references the compiler received; the box projection must be acyclic as well.
function BoxOf([string]$a) {
  if ($a -eq 'Mega.SharedPrimitives' -or $a.StartsWith('Mega.Tests.')) { return $null }
  $p = $a.Split('.')
  if ($a -eq 'Mega.Automation.RunnerIntegration' -or $p[-1] -eq 'Entry') { return $a }
  return ($p[0..2] -join '.')
}
$edges = New-Object System.Collections.Generic.List[object]
$boxEdges = @{}
$inventory = foreach ($e in ($entries.Values | Sort-Object Assembly)) {
  $refs = @($bindings[$e.Assembly])
  foreach ($r in $refs) {
    $edges.Add([pscustomobject]@{ From = $e.Assembly; To = $r })
    $fb = BoxOf $e.Assembly; $tb = BoxOf $r
    if ($fb -and $tb -and $fb -ne $tb) { if (-not $boxEdges.ContainsKey($fb)) { $boxEdges[$fb] = New-Object System.Collections.Generic.HashSet[string] }; [void]$boxEdges[$fb].Add($tb) }
  }
  [pscustomobject]@{
    Assembly = $e.Assembly; Role = (RoleOf $e.Assembly $e.Project); Project = $e.Project.Substring($root.Length + 1)
    Sources = @($e.Sources | ForEach-Object { [IO.Path]::GetFullPath($_) } | Where-Object { $_.StartsWith($srcFull, 'OrdinalIgnoreCase') -or $_.StartsWith($vcFull, 'OrdinalIgnoreCase') } | ForEach-Object { $_.Substring($root.Length + 1) } | Sort-Object)
    References = $refs
  }
}
$state = @{}
function Visit([string]$n, [System.Collections.Generic.List[string]]$path) {
  if ($state[$n] -eq 2) { return }
  if ($state[$n] -eq 1) { $fail.Add("box-level cycle: $(($path + $n) -join ' -> ')"); return }
  $state[$n] = 1; $path.Add($n)
  if ($boxEdges.ContainsKey($n)) { foreach ($t in $boxEdges[$n]) { Visit $t $path } }
  $path.RemoveAt($path.Count - 1); $state[$n] = 2
}
foreach ($n in @($boxEdges.Keys)) { Visit $n (New-Object System.Collections.Generic.List[string]) }

# Derived facts (guard Info results in each compilation's SARIF log): LINK001 per test method and production symbol it names,
# EDGE001 per Contract a unit's construction signature receives or offers. Nothing is listed by hand; nothing is executed.
function Fields([string]$text) { $h = [ordered]@{}; foreach ($kv in $text.Split('|')) { $i = $kv.IndexOf('='); if ($i -gt 0) { $h[$kv.Substring(0, $i)] = $kv.Substring($i + 1) } }; [pscustomobject]$h }
$links = New-Object System.Collections.Generic.List[object]
$definitions = New-Object System.Collections.Generic.List[object]
$unitEdges = New-Object System.Collections.Generic.List[object]
$owed = New-Object System.Collections.Generic.List[object]
foreach ($e in $entries.Values) {
  if (-not $e.ErrorLog -or -not (Test-Path $e.ErrorLog)) { continue }
  $sarif = Get-Content $e.ErrorLog -Raw | ConvertFrom-Json
  foreach ($run in @($sarif.runs)) {
    foreach ($r in @($run.results)) {
      if ($r.ruleId -eq 'LINK001') {
        $link = Fields $r.message.text
        if ($link.contribution -eq 'definition') { $definitions.Add($link) }
        else { $links.Add($link) }
      }
      elseif ($r.ruleId -eq 'EDGE001') { $unitEdges.Add((Fields $r.message.text)) }
      elseif ($r.ruleId -eq 'OWED001') { $owed.Add((Fields $r.message.text)) }
    }
  }
}
$assertionLinks = @($links | Where-Object { $_.contribution -eq 'assertion' })
$artifactLinks = @($links | Where-Object { $_.contribution -ne 'assertion' })
$testMethods = @($assertionLinks | ForEach-Object { "$($_.test)|$($_.method)" } | Sort-Object -Unique)
# Pair: an Assertion.Pair___<Provider> in box B is valid only if a unit of B receives a Contract of the provider box (a designed
# collaboration; a Data-only project reference yields no edge). Received foreign Contracts without an Assertion.Pair are planned subjects only.
$received = @($unitEdges | Where-Object { $_.kind -eq 'receives' -and $_.scope -eq 'foreign-box' })
$pairFiles = if($selectedProject){@($testSources | Where-Object {[IO.Path]::GetFileName($_) -like 'Assertion.Pair___*.cs'} | ForEach-Object {Get-Item -LiteralPath $_})}else{@(Get-ChildItem $vc -Recurse -Filter 'Assertion.Pair___*.cs' | Where-Object { -not (& $isData $_.FullName) })}
$pairs = foreach ($p in $pairFiles) {
  $box = ($p.Directory.FullName.Substring($vcFull.Length) -replace '\\', '/')
  $provider = $p.BaseName.Substring('Assertion.Pair___'.Length)
  $edge = @($received | Where-Object { $_.box -eq $box -and $_.ownerBox.EndsWith("/$provider") })
  if (-not $edge.Count) { $fail.Add("PairTest without a used edge: $box -> $provider has no received Contract of $provider in any unit of $box") }
  [pscustomobject]@{ Caller = $box; Provider = $provider; File = $p.FullName.Substring($root.Length + 1); ReceivedContracts = @($edge | ForEach-Object { "$($_.unit) receives $($_.contract)" } | Sort-Object -Unique) }
}
$linkArray = $links.ToArray()
$bySymbol = @($linkArray | Where-Object { $_.strength -ne 'unbound' } | Group-Object { "$($_.owner)|$($_.symbolId)" } | Sort-Object Name | ForEach-Object { [pscustomobject]@{ Symbol = $_.Group[0].symbol; SymbolId = $_.Group[0].symbolId; Owner = $_.Group[0].owner; Tests = @($_.Group | Where-Object {$_.contribution -eq 'assertion'} | ForEach-Object { "$($_.test) $($_.method) [$($_.strength)]" } | Sort-Object -Unique); Artifacts = @($_.Group | Where-Object {$_.contribution -ne 'assertion'} | ForEach-Object { "$($_.file) $($_.method) [$($_.strength)]" } | Sort-Object -Unique) } })
$strengths = @($linkArray | Group-Object strength | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Count)" })
$unbound = @($linkArray | Where-Object { $_.strength -eq 'unbound' } | ForEach-Object { "$($_.test) $($_.method)" } | Sort-Object)
$linkDoc = New-Object PSObject
$linkDoc | Add-Member NoteProperty Note 'Derived from LINK001 facts. declared = a nameof or typeof operand (an intended subject); static-use = another resolved use in the method body; unbound = the method names no Mega production symbol (external, facility or tool subject). None of these is execution or coverage.'
$linkDoc | Add-Member NoteProperty Methods $testMethods.Count
$linkDoc | Add-Member NoteProperty FactCount $linkArray.Count
$linkDoc | Add-Member NoteProperty Strengths $strengths
$linkDoc | Add-Member NoteProperty Unbound $unbound
$linkDoc | Add-Member NoteProperty BySymbol $bySymbol
$linkDoc | Add-Member NoteProperty Facts $linkArray
[IO.File]::WriteAllText((Join-Path $out 'links.json'), (ConvertTo-Json -Depth 5 $linkDoc))
$edgeArray = $unitEdges.ToArray()
$pairArray = @($pairs)
$designed = @($received | Group-Object { "$($_.box) -> $($_.ownerBox)" } | Sort-Object Name | ForEach-Object {
  $edgeName = $_.Name
  [pscustomobject]@{ Edge = $edgeName; Contracts = @($_.Group | ForEach-Object { $_.contract } | Sort-Object -Unique); PairTest = [bool](@($pairArray | Where-Object { $edgeName.StartsWith("$($_.Caller) -> ") -and $edgeName.EndsWith("/$($_.Provider)") }).Count) }
})
$edgeDoc = New-Object PSObject
$edgeDoc | Add-Member NoteProperty Note 'Derived from EDGE001 facts. receives/offers from UnitFactory signatures; a received foreign-box interface is a designed collaboration, not an executed call. Data-only project references produce no edge. Designed edges without a PairTest are planned subjects only.'
$edgeDoc | Add-Member NoteProperty Pairs $pairArray
$edgeDoc | Add-Member NoteProperty DesignedForeignEdges $designed
$edgeDoc | Add-Member NoteProperty Facts $edgeArray
[IO.File]::WriteAllText((Join-Path $out 'edges.json'), (ConvertTo-Json -Depth 5 $edgeDoc))
# Owed bodies (OWED001): a production member whose whole body is the no-argument owed sentinel (scope=Production,
# unchanged meaning/Count/ByKind/Facts), and separately a declared [Fact]/[Theory] test method whose whole body is
# the same sentinel, bare or with its one prescribed string message (scope=Test, kind=TestFact); neither is passed.
# Every OWED001 fact must resolve to exactly one of those two scopes; an unrecognized or missing scope is a guard/
# build mismatch and fails closed rather than being silently dropped from both counts.
$unscopedOwed = @($owed | Where-Object { $_.scope -ne 'Production' -and $_.scope -ne 'Test' })
if ($unscopedOwed.Count) { $fail.Add("OWED001 fact(s) with unrecognized or missing scope: $(($unscopedOwed | ForEach-Object { "$($_.owed) scope=$($_.scope)" }) -join '; ')") }
$productionOwed = @($owed | Where-Object { $_.scope -eq 'Production' })
$testOwed = @($owed | Where-Object { $_.scope -eq 'Test' })
# Compact declarations for the catalogue's definitions input. No executed outcomes are asserted here. Each source
# span includes its leading comments, and the exact bytes read here are bound again by the verified-build snapshot.
$definitionSettings = New-Object Xml.XmlWriterSettings
$definitionSettings.Indent = $true
$definitionWriter = [Xml.XmlWriter]::Create((Join-Path $out 'test-definitions.xml'), $definitionSettings)
$definitionHashes = @{}
try {
  $definitionWriter.WriteStartDocument()
  $definitionWriter.WriteStartElement('testsuites')
  $definitionWriter.WriteAttributeString('scope', $(if ($selectedProjects.Count) { 'project-closure' } else { 'whole-root' }))
  $definitionWriter.WriteAttributeString('selectedProjects', (($selectedProjects | ForEach-Object { $_.Substring($root.Length + 1).Replace('\', '/') }) -join ';'))
  $definitionWriter.WriteAttributeString('sourceVersion', (Get-MegaSourceVersion $root (Get-MegaWorkspaceSnapshot $root)))
  foreach ($suite in @($definitions | Group-Object test | Sort-Object Name)) {
    $definitionWriter.WriteStartElement('testsuite')
    $definitionWriter.WriteAttributeString('name', $suite.Name)
    foreach ($definition in @($suite.Group | Sort-Object identity)) {
      $source = 'VerificationClaims/' + $definition.file
      if (-not $definitionHashes.ContainsKey($source)) {
        $definitionHashes[$source] = (Get-FileHash -LiteralPath (Join-Path $root $source) -Algorithm SHA256).Hash.ToLowerInvariant()
      }
      $definitionWriter.WriteStartElement('testcase')
      foreach ($attribute in @('name','classname','file','line','declarationLine','endLine','kind','skeleton','sourceSha256')) {
        $value = switch ($attribute) {
          'name' { $definition.method }
          'classname' { $definition.class }
          'file' { $source }
          'line' { $definition.startLine }
          'declarationLine' { $definition.declarationLine }
          'endLine' { $definition.endLine }
          'kind' { $definition.kind }
          'skeleton' { if (@($testOwed | Where-Object { $_.owed -eq $definition.declaration }).Count) { 'true' } else { 'false' } }
          'sourceSha256' { $definitionHashes[$source] }
        }
        $definitionWriter.WriteAttributeString($attribute, [string]$value)
      }
      $definitionWriter.WriteEndElement()
    }
    $definitionWriter.WriteEndElement()
  }
  $definitionWriter.WriteEndElement()
  $definitionWriter.WriteEndDocument()
} finally { $definitionWriter.Dispose() }
$owedByKind = @($productionOwed | Group-Object kind | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Count)" })
[IO.File]::WriteAllText((Join-Path $out 'owed.json'), (ConvertTo-Json -Depth 4 ([pscustomobject]@{
  Note = 'Derived from OWED001 facts: a member whose whole body is throw new System.NotImplementedException(). Owed, not implemented and not passing. Count/ByKind/Facts are production members only (scope=Production, no constructor argument), unchanged in meaning from before test scoping existed. TestCount/TestFacts are declared [Fact]/[Theory] test methods with the same whole-body sentinel, bare or with its one prescribed string message argument resolved to the exact NotImplementedException(string) constructor (scope=Test, kind=TestFact; always that one kind, so no separate ByKind breakdown); a private helper, substitute, non-Fact or lookalike-exception throw is never counted here. An OWED001 fact outside both scopes fails the build (see Failures).'
  Count = $productionOwed.Count; ByKind = $owedByKind; Facts = $productionOwed
  TestCount = $testOwed.Count; TestFacts = $testOwed
})))

$roles = $inventory | Group-Object Role | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Count)" }
$summary = [pscustomobject]@{
  BuiltUtc = $started.ToString('yyyy-MM-ddTHH:mm:ssZ'); Scope = $(if($selectedProject){'ProjectReference closure'}else{'Whole root'}); SelectedProject = $selectedProject; Projects = $projects.Count; Assemblies = @($inventory).Count; Roles = $roles
  Sdk = $resolved; CopiesChecked = $copiesChecked; LongestPath = $longestPath; LongestPathLength = $longestPath.Length
  AuthoredSources = $authored.Count; AssemblyEdges = $edges.Count; BoxEdges = ($boxEdges.Values | ForEach-Object { $_.Count } | Measure-Object -Sum).Sum
  Failures = @($fail)
}
[IO.File]::WriteAllText((Join-Path $out 'inventory.json'), (ConvertTo-Json -Depth 5 ([pscustomobject]@{ Summary = $summary; Projects = @($inventory); BoxEdges = @($boxEdges.Keys | Sort-Object | ForEach-Object { [pscustomobject]@{ From = $_; To = @($boxEdges[$_] | Sort-Object) } }) })))

Write-Output ("BUILD SCOPE: {0} {1}" -f $summary.Scope,$summary.SelectedProject)
foreach ($i in $inventory) { Write-Output ("OK   {0} [{1}] ({2} files, {3} references)" -f $i.Assembly, $i.Role, @($i.Sources).Count, @($i.References).Count) }
Write-Output ("{0} projects, {1} assemblies ({2}); {3} authored and {4} test sources each compiled once, {5} test-data specimen(s) never; {6} assembly edges; {7} box edges (production only)" -f $summary.Projects, $summary.Assemblies, ($roles -join ', '), $summary.AuthoredSources, $testSources.Count, $specimens.Count, $summary.AssemblyEdges, $summary.BoxEdges)
Write-Output ("facts: {0} test methods, link facts {1}; {2} unit construction edges, {3} received foreign-box Contracts over {4} designed box edges; {5} PairTest(s) validated; {6} production owed bodies ({7}); {8} test-owed [Fact]/[Theory] method(s); nothing executed" -f $testMethods.Count, ($strengths -join ', '), $edgeArray.Count, $received.Count, $designed.Count, $pairArray.Count, $productionOwed.Count, ($owedByKind -join ', '), $testOwed.Count)
Write-Output ("route: SDK {0}; one output folder per project; {1} output-folder copies identical to their producers; longest generated path {2} characters" -f $resolved, $copiesChecked, $longestPath.Length)
if ($fail.Count) { foreach ($f in $fail) { Write-Output "FAIL $f" }; exit 1 }
Write-Output 'PASS clean build, guard supplied to and not skipped in every compilation with all its rules, membership exact, graphs acyclic'
