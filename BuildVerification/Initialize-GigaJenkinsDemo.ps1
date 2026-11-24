# Normal-user recipe: prepare standard dependencies (only with -PrepareDependencies), run the existing
# offline guarded build, prepare a finite GIGA controller (-Course Giga, unchanged, -GigaRepeats forwarded)
# and launch the existing owned Jenkins controller launcher. Thin wrapper only: no new tool manager, no
# production edits. Without -PrepareDependencies this only uses already-cached tools under
# -ToolsRoot/explicit params and refuses on anything missing; it never downloads/installs by itself. Every
# $env:/PATH write below is this one process only -- no permanent/system/user environment change.
param(
 [Parameter(Mandatory=$true)][string]$GigaRoot,
 [switch]$PrepareDependencies,
 [switch]$CheckOnly,
 [string]$ToolsRoot,
 [string]$DotnetRoot,
 [string]$JavaExecutable,
 [string]$JenkinsWar,
 [string]$OwnedRoot,
 [string]$BuildName=('out-giga-'+(Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss')),
 [string]$EvidenceDirectory,
 [ValidateRange(30,7200)][int]$ServeSeconds=3600,
 #◇ A small honest regression showcase: this many real green+soft pairs, each its own fresh run/
 #◇  workspace/stock-runner process, forwarded unchanged to New-JenkinsCampaignConfig.ps1's own
 #◇  -GigaRepeats.
 [ValidateRange(1,5)][int]$GigaRepeats=3
)
$ErrorActionPreference='Stop'; Set-StrictMode -Version Latest
# Resolve the checkout-relative default after parameter binding.
if(-not $ToolsRoot){$ToolsRoot=Join-Path (Split-Path $PSScriptRoot -Parent) '.tools'}
$root=Split-Path $PSScriptRoot -Parent
$globalSdk=(Get-Content -LiteralPath (Join-Path $root 'global.json') -Raw|ConvertFrom-Json).sdk
$SdkVersion=$globalSdk.version; $SdkChannel=($SdkVersion -split '\.')[0..1] -join '.'
# Root's own C:\MW is not a normal laptop path. A short, fresh-per-invocation lane on the actual TEMP
# drive keeps New-JenkinsCampaignConfig.ps1's fixed short-owned-root budget satisfied without hardcoding
# anyone's machine layout; it is not literally inside %TEMP% because that budget has no room for it.
if(-not $OwnedRoot){
 $tempDrive=[IO.Path]::GetPathRoot([IO.Path]::GetTempPath()).TrimEnd('\')
 $OwnedRoot=Join-Path $tempDrive ('t\gj'+[Guid]::NewGuid().ToString('N').Substring(0,6))
}
if(-not $EvidenceDirectory){$EvidenceDirectory=Join-Path $OwnedRoot ('evidence-'+(Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss'))}
$allowedHosts=@('builds.dotnet.microsoft.com','get.jenkins.io','github.com','cdn.playwright.dev')
function Stage([string]$s){Write-Output ('== '+$s+' ==')}
function Sha([string]$p,[string]$algo='SHA256'){(Get-FileHash -LiteralPath $p -Algorithm $algo).Hash.ToLowerInvariant()}
# Fresh-cache-only: an existing file must already match; a hash mismatch always refuses, never a silent overwrite.
function Fetch([string]$url,[string]$dest,[string]$expectedHex,[string]$algo){
 $u=[Uri]$url; if($u.Scheme -cne 'https' -or ($allowedHosts -notcontains $u.Host)){throw ('refusing non-official host: '+$u.Host)}
 if(Test-Path -LiteralPath $dest){ if((Sha $dest $algo) -ne $expectedHex.ToLowerInvariant()){throw ('cached file hash mismatch, refusing overwrite: '+$dest)}; return }
 if(-not $PrepareDependencies){throw ('missing tool and -PrepareDependencies not set: '+$dest)}
 [IO.Directory]::CreateDirectory((Split-Path $dest -Parent))|Out-Null
 try {
  Invoke-WebRequest -Uri $url -OutFile $dest -UseBasicParsing
  if((Sha $dest $algo) -ne $expectedHex.ToLowerInvariant()){throw ('downloaded file hash mismatch: '+$url)}
 } catch {
  if(Test-Path -LiteralPath $dest -PathType Leaf){Remove-Item -LiteralPath $dest -Force}
  throw
 }
}
function Install-PinnedSdk([string]$cand){
 # Every caller already refuses to reach here when dotnet.exe is present at $cand (Resolve-DotnetRoot's own
 # short-circuit), but that alone does not guarantee $cand is absent: a prior interrupted extraction could
 # leave other files there without dotnet.exe. Refuse any existing $cand outright here, first, before any
 # metadata fetch/Fetch/extract.
 if(Test-Path -LiteralPath $cand){throw ('SDK candidate already exists but is not ready; refusing to extract into it: '+$cand)}
 # The official release catalog is mutable and is needed only once, directly, while the pinned SDK is
 # genuinely missing; it is never cached to disk, so a stale, malformed or fake file left at an old on-disk
 # location can never be read or steer this call, and a failed or malformed fetch leaves no file behind by
 # construction.
 $u=[Uri]('https://builds.dotnet.microsoft.com/dotnet/release-metadata/'+$SdkChannel+'/releases.json')
 if($allowedHosts -notcontains $u.Host){throw 'refusing non-official metadata host'}
 $meta=(Invoke-WebRequest -Uri $u -UseBasicParsing).Content|ConvertFrom-Json
 $release=$meta.releases|Where-Object{$_.sdk.version -eq $SdkVersion}|Select-Object -First 1
 if(-not $release){throw ('SDK '+$SdkVersion+' not present in the official release metadata')}
 $file=$release.sdk.files|Where-Object{$_.rid -eq 'win-x64' -and $_.name -like '*.zip'}|Select-Object -First 1
 if(-not $file){throw ('no win-x64 zip listed for SDK '+$SdkVersion)}
 $zip=Join-Path $ToolsRoot ('dotnet-sdk-'+$SdkVersion+'-win-x64.zip')
 Fetch $file.url $zip $file.hash 'SHA512'
 $candParent=Split-Path $cand -Parent
 [IO.Directory]::CreateDirectory($candParent)|Out-Null
 $candParentFull=(Resolve-Path -LiteralPath $candParent).Path.TrimEnd('\')
 $candFull=[IO.Path]::GetFullPath($cand)
 # A fresh, exclusively-owned private stage beside $cand (same volume): extraction and a cheap completed-
 # layout check happen here, never directly at the final candidate, so a failed/partial extract can never be
 # mistaken for a ready SDK.
 $stage=Join-Path $candParent ('.stage-sdk-'+[Guid]::NewGuid().ToString('N'))
 if(Test-Path -LiteralPath $stage){throw 'owned SDK stage path already exists; refusing to reuse'}
 [IO.Directory]::CreateDirectory($stage)|Out-Null
 try{
  Expand-Archive -LiteralPath $zip -DestinationPath $stage -Force
  if(-not(Test-Path -LiteralPath (Join-Path $stage 'dotnet.exe') -PathType Leaf) -or -not(Test-Path -LiteralPath (Join-Path $stage ('sdk\'+$SdkVersion)) -PathType Container)){throw 'extracted SDK does not have the expected dotnet.exe/sdk layout; no waiver'}
  if(-not $candFull.StartsWith($candParentFull+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'resolved SDK publish target escapes its own owned parent; refusing'}
  [IO.Directory]::Move([IO.Path]::GetFullPath($stage),$candFull)
 } finally {
  # Cleanup is scoped to this one owned stage only, and only when its resolved absolute path is confirmed to
  # be a strict CHILD of $cand's own parent (never the parent itself, never the final target) -- never a
  # composed deletion string, never the final candidate, never an existing/other tool location.
  if(Test-Path -LiteralPath $stage){
   $stageFull=[IO.Path]::GetFullPath($stage)
   if($stageFull.StartsWith($candParentFull+'\',[StringComparison]::OrdinalIgnoreCase) -and $stageFull -ne $candParentFull -and $stageFull -ne $candFull){Remove-Item -LiteralPath $stageFull -Recurse -Force}
  }
 }
}
function Resolve-DotnetRoot(){
 if($DotnetRoot){
  if(Test-Path -LiteralPath (Join-Path $DotnetRoot 'dotnet.exe')){return $DotnetRoot}
  if(-not $PrepareDependencies){throw ('explicit DotnetRoot has no dotnet.exe and -PrepareDependencies not set: '+$DotnetRoot)}
  Install-PinnedSdk $DotnetRoot; return $DotnetRoot
 }
 $cand=Join-Path $ToolsRoot 'dotnet-sdk'
 if(Test-Path -LiteralPath (Join-Path $cand 'dotnet.exe')){return $cand}
 $default=Join-Path $env:USERPROFILE '.dotnet'
 if(Test-Path -LiteralPath (Join-Path $default ('sdk\'+$SdkVersion)) -PathType Container){return $default}
 if(-not $PrepareDependencies){throw ('pinned SDK '+$SdkVersion+' absent at the default install/ToolsRoot; -PrepareDependencies not set')}
 Install-PinnedSdk $cand; return $cand
}
function Get-JavaMajorVersion([string]$exe){
 $prior=$ErrorActionPreference; $ErrorActionPreference='Continue'
 $v=(& $exe -version 2>&1) -join ' '; $ErrorActionPreference=$prior
 if($v -match 'version "(\d+)'){return [int]$Matches[1]}; return 0
}
function Resolve-Java(){
 if($JavaExecutable){
  if(-not(Test-Path -LiteralPath $JavaExecutable -PathType Leaf)){throw 'explicit JavaExecutable absent'}
  if((Get-JavaMajorVersion $JavaExecutable) -lt 21){throw 'explicit JavaExecutable is not Java>=21'}
  return $JavaExecutable
 }
 $cached=Join-Path $ToolsRoot 'jdk\bin\java.exe'
 if(Test-Path -LiteralPath $cached){ if((Get-JavaMajorVersion $cached) -lt 21){throw 'cached jdk\bin\java.exe is not Java>=21'}; return $cached }
 $onPath=Get-Command java.exe -CommandType Application -ErrorAction SilentlyContinue
 if($onPath -and (Get-JavaMajorVersion $onPath.Source) -ge 21){return $onPath.Source}
 if(-not $PrepareDependencies){throw 'no Java>=21 (explicit -JavaExecutable/PATH/cached); -PrepareDependencies not set'}
 $zip=Join-Path $ToolsRoot 'temurin-21-jre-win-x64.zip'
 Fetch 'https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.12.1+1/OpenJDK21U-jre_x64_windows_hotspot_21.0.12.1_1.zip' $zip 'd35f31e712f0fcf6ac5a093edc90204fbff22f720ba3950bd09d331d5e621636' 'SHA256'
 $extract=Join-Path $ToolsRoot 'jdk-extract'; Expand-Archive -LiteralPath $zip -DestinationPath $extract -Force
 $found=Get-ChildItem -LiteralPath $extract -Recurse -Filter 'java.exe'|Where-Object{$_.DirectoryName -like '*\bin'}|Select-Object -First 1
 if(-not $found){throw 'Temurin archive had no bin\java.exe'}
 Copy-Item -LiteralPath $found.Directory.Parent.FullName -Destination (Join-Path $ToolsRoot 'jdk') -Recurse -Force
 return (Join-Path $ToolsRoot 'jdk\bin\java.exe')
}
function Resolve-JenkinsWar(){
 $cand=if($JenkinsWar){$JenkinsWar}else{Join-Path $ToolsRoot 'jenkins\jenkins-2.580.1.war'}
 Fetch 'https://get.jenkins.io/war-stable/2.580.1/jenkins.war' $cand '393bf2476352dd726519fd1f92ce66eac7d23c0936e6967420b717060c4c40d0' 'SHA256'
 return $cand
}
function Resolve-GigaRoot(){
 $launcher=Join-Path $GigaRoot 'scripts\giga-fitnesse-vs1.ps1'
 $pinnedCommit='9213177f4e096bd604d2dab1864c7af5d51f0516'
 if(-not(Test-Path -LiteralPath $launcher -PathType Leaf)){
  if(-not $PrepareDependencies){throw 'GigaRoot has no scripts\giga-fitnesse-vs1.ps1; -PrepareDependencies not set'}
  if(Test-Path -LiteralPath $GigaRoot){throw 'GigaRoot exists but is not a usable GIGA checkout; refusing to reuse'}
  git clone https://github.com/gitcountry/GIGA $GigaRoot; if($LASTEXITCODE -ne 0){throw 'git clone of the GIGA repository failed'}
  git -C $GigaRoot checkout $pinnedCommit; if($LASTEXITCODE -ne 0){throw 'checkout of the pinned GIGA commit failed'}
 }
 # A supplied checkout reaches the same pin check as a newly prepared one.
 $head=git --no-replace-objects -C $GigaRoot rev-parse --verify 'HEAD^{commit}'
 if($LASTEXITCODE -ne 0 -or [string]$head -cne $pinnedCommit -or -not(Test-Path -LiteralPath $launcher -PathType Leaf)){throw 'GigaRoot HEAD/launcher does not match the pinned GIGA checkout'}
 return (Resolve-Path -LiteralPath $GigaRoot).Path
}
# Use the one Playwright version declared by the actual projects. Missing or conflicting pins refuse.
function Resolve-PlaywrightPackageRoot(){
 $versions=@(Resolve-DeclaredPackages $root | Where-Object{$_.Id -eq 'Microsoft.Playwright'} | Select-Object -ExpandProperty Version -Unique)
 if($versions.Count -eq 0){throw 'Microsoft.Playwright is not declared by any real project; refusing to guess a version'}
 if($versions.Count -gt 1){throw ('Microsoft.Playwright is declared at more than one distinct version: '+($versions -join ', '))}
 $playwrightVersion=$versions[0]
 $pw=Join-Path $env:USERPROFILE ('.nuget\packages\microsoft.playwright\'+$playwrightVersion+'\.playwright')
 if(-not(Test-Path -LiteralPath $pw -PathType Container)){throw ('Microsoft.Playwright '+$playwrightVersion+' package absent from the NuGet cache; restore with -PrepareDependencies first')}
 return $pw
}
function Resolve-Browsers([string]$browsersPath){
 $env:PLAYWRIGHT_BROWSERS_PATH=$browsersPath
 $pin='b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1'
 $chrome=Join-Path $browsersPath 'chromium-1228\chrome-win64\chrome.exe'
 if(Test-Path -LiteralPath $chrome -PathType Leaf){ if((Sha $chrome) -ne $pin){throw 'cached chromium does not match the pinned image hash; no waiver'}; return }
 if(-not $PrepareDependencies){throw 'pinned chromium-1228 not cached; -PrepareDependencies not set'}
 $targetDir=Join-Path $browsersPath 'chromium-1228'
 # An existing but invalid/partial chromium-1228 (anything short of the exact valid chrome.exe matched above)
 # is refused here, before any Fetch/extract, so a prior interrupted publish is never quietly reused or raced.
 if(Test-Path -LiteralPath $targetDir){throw 'chromium-1228 target already exists; refusing to overwrite'}
 # The browser artifact is pinned independently of the runtime SDK: a generic SDK-bundled installer would fetch
 # whatever Chromium revision that SDK's own Playwright package declares, not this fixed Chrome for Testing
 # build. Fetch verifies this exact archive's hash before anything below is extracted.
 $zip=Join-Path $ToolsRoot 'chrome-win64-149.0.7827.55.zip'
 Fetch 'https://cdn.playwright.dev/builds/cft/149.0.7827.55/win64/chrome-win64.zip' $zip 'ebc0c2b75e2ea98151a7f18ff47037bfcbab44a8660e79b9ffa6520f9b7607ab' 'SHA256'
 [IO.Directory]::CreateDirectory($browsersPath)|Out-Null
 $ownedRoot=(Resolve-Path -LiteralPath $browsersPath).Path.TrimEnd('\')
 # A fresh, exclusively-owned private stage under the owned browsers root: a full GUID name, and an existing
 # path at that name is refused rather than reused, so ownership of what gets deleted/moved below stays
 # truthful without any lock/registry/retry mechanism.
 $stage=Join-Path $browsersPath ('.stage-1228-'+[Guid]::NewGuid().ToString('N'))
 if(Test-Path -LiteralPath $stage){throw 'owned stage path already exists; refusing to reuse'}
 [IO.Directory]::CreateDirectory($stage)|Out-Null
 try{
  Expand-Archive -LiteralPath $zip -DestinationPath $stage -Force
  $stagedChrome=Join-Path $stage 'chrome-win64\chrome.exe'
  if(-not(Test-Path -LiteralPath $stagedChrome -PathType Leaf) -or (Sha $stagedChrome) -ne $pin){throw 'extracted chromium does not match the pinned image hash; no waiver'}
  # Publish is one same-volume rename of the WHOLE validated stage directly onto the absent target -- never a
  # pre-created target directory with only the child moved into it, which would leave a partial/empty
  # published chromium-1228 behind on any mid-move failure.
  $targetFull=[IO.Path]::GetFullPath($targetDir)
  if(-not $targetFull.StartsWith($ownedRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'resolved chromium publish target escapes the owned browsers root; refusing'}
  [IO.Directory]::Move([IO.Path]::GetFullPath($stage),$targetFull)
 } finally {
  # Cleanup is scoped to this one owned stage only, and only when its resolved absolute path is confirmed to
  # be a strict CHILD of the owned browsers root (never equal to that root itself) -- never a composed
  # deletion string, never the publish target, never an existing/other browser location.
  if(Test-Path -LiteralPath $stage){
   $stageFull=[IO.Path]::GetFullPath($stage)
   if($stageFull.StartsWith($ownedRoot+'\',[StringComparison]::OrdinalIgnoreCase)){Remove-Item -LiteralPath $stageFull -Recurse -Force}
  }
 }
 if(-not(Test-Path -LiteralPath $chrome -PathType Leaf) -or (Sha $chrome) -ne $pin){throw 'published chromium does not match the pinned image hash; no waiver'}
}
# Read project and shared test PackageReferences directly. Keep distinct explicit pins and refuse unresolved shapes.
function Resolve-DeclaredPackages([string]$repoRoot){
 $pairs=New-Object System.Collections.Generic.List[object]
 $refused=New-Object System.Collections.Generic.List[string]
 function Collect([string]$file){
  [xml]$doc=Get-Content -LiteralPath $file -Raw
  foreach($node in $doc.GetElementsByTagName('PackageReference')){
   $id=$node.GetAttribute('Include'); $version=$node.GetAttribute('Version')
   if($version -match '^\[([^\[\](),*]+)\]\z'){$version=$Matches[1]}
   if(-not $id -or $node.GetAttribute('Update') -or $node.GetAttribute('VersionOverride') -or
      $version -notmatch '^[0-9]+(?:\.[0-9]+){1,3}(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?\z'){
    $refused.Add("${file}: $(if($id){$id}else{'(no Include)'})"); continue
   }
   $pairs.Add([pscustomobject]@{Id=$id;Version=$version})
  }
 }
 foreach($dir in 'ProductionRealization','VerificationClaims'){foreach($f in Get-ChildItem (Join-Path $repoRoot $dir) -Recurse -Filter '*.csproj'){Collect $f.FullName}}
 Collect (Join-Path $repoRoot 'Mega.Skeleton.targets')
 if($refused.Count){throw ('unresolved PackageReference pin shape(s), refusing to guess: ' + ($refused -join '; '))}
 return @($pairs | Sort-Object Id, Version -Unique)
}
function Require-DeclaredPackages([object[]]$declared,[string]$packageRoot){
 $missing=@(foreach($pin in $declared){
  $id=$pin.Id.ToLowerInvariant(); $version=$pin.Version.ToLowerInvariant()
  if(-not(Test-Path -LiteralPath (Join-Path $packageRoot "$id\$version\$id.$version.nupkg") -PathType Leaf)){
   "$($pin.Id) $($pin.Version)"
  }
 })
 if($missing.Count){throw ('NuGet cache is missing '+($missing -join ', ')+'. Run with -PrepareDependencies on an approved network or populate the offline package cache, then retry.')}
}
function Prepare-Restore([string]$dotnetExe,[object[]]$declared,[string]$packageRoot){
 $prepDir=Join-Path $ToolsRoot 'restore-prep'
 [IO.Directory]::CreateDirectory($prepDir)|Out-Null
 # Invocation-local fallback clear for this preparation step too: the same real NuGet.Config element
 # build.ps1's own guarded offline restore uses, so a laptop's inherited VS/machine fallback folder cannot
 # leak a package in from there either. No global, user-wide or machine-wide file is touched.
 $restoreConfig=Join-Path $prepDir 'NuGet.Config'
 @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
</configuration>
'@ | Set-Content -LiteralPath $restoreConfig -Encoding utf8
 $restoreConfigArg="/p:RestoreConfigFile=$restoreConfig"
 $byId=$declared | Group-Object Id
 # The combined scratch project: the two tool packages (fitsharp, xunit.runner.visualstudio) this repository
 # never declares itself, plus every id that has exactly one distinct explicit version among real owners.
 $combined=New-Object System.Collections.Generic.List[string]
 $combined.Add('    <PackageReference Include="fitsharp" Version="2022.11.13" />')
 $combined.Add('    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />')
 $extra=New-Object System.Collections.Generic.List[object]
 foreach($g in $byId){ if(@($g.Group.Version | Sort-Object -Unique).Count -eq 1){$combined.Add("    <PackageReference Include=`"$($g.Name)`" Version=`"[$($g.Group[0].Version)]`" />")} else {foreach($p in $g.Group){$extra.Add($p)}} }
 function Invoke-ScratchRestore([string]$name,[string[]]$references){
  $csproj=Join-Path $prepDir ($name+'.csproj')
  $body="<Project Sdk=`"Microsoft.NET.Sdk`"><PropertyGroup><TargetFramework>net472</TargetFramework><AutomaticallyUseReferenceAssemblyPackages>false</AutomaticallyUseReferenceAssemblyPackages></PropertyGroup>`r`n  <ItemGroup>`r`n$($references -join [Environment]::NewLine)`r`n  </ItemGroup>`r`n</Project>`r`n"
  [IO.File]::WriteAllText($csproj,$body)
  # This scratch project never imports Mega.Skeleton.targets, so MegaRestorePolicy does not evaluate it: an
  # explicit online source here is this preparation step's own ordinary restore, never a governed Mega
  # restore with an online-source override, and the guarded offline restore/build below stays unchanged.
  & $dotnetExe restore $csproj --packages $packageRoot /p:RestoreSources=https://api.nuget.org/v3/index.json $restoreConfigArg
  if($LASTEXITCODE -ne 0){throw "scratch restore of $name failed at the command above; not waived"}
 }
 Invoke-ScratchRestore 'RestorePrep' $combined
 # One id/version pair at a time: a same id genuinely pinned to two different explicit versions by different
 # owners cannot both sit in one project's ItemGroup, so each pair this repository actually needs gets its
 # own minimal scratch project instead of a silent dedupe to the higher one.
 $index=0
 foreach($p in $extra){$index++; Invoke-ScratchRestore ('RestorePrepExtra'+$index) @("    <PackageReference Include=`"$($p.Id)`" Version=`"[$($p.Version)]`" />")}
}
if(-not $CheckOnly){
 if(-not(Get-Command git.exe -CommandType Application -ErrorAction SilentlyContinue)){throw 'git.exe must already resolve on PATH for the controller'}
 $errorPreference=$ErrorActionPreference
 try {
  $ErrorActionPreference='Continue'
  $importRoot=& git -C $root rev-parse --show-toplevel 2>$null
  $importExit=$LASTEXITCODE
  $commit=& git -C $root rev-parse --verify HEAD 2>$null
  $commitExit=$LASTEXITCODE
 } finally {$ErrorActionPreference=$errorPreference}
 if($importExit -ne 0 -or -not $importRoot -or [IO.Path]::GetFullPath($importRoot) -ine $root){
  throw 'The Jenkins course needs a Git checkout at this source root. Import an extracted GitHub ZIP into a fresh local Git repository and commit its exact files before running the course.'
 }
 if($commitExit -ne 0 -or -not $commit){throw 'Commit the imported source files before running the Jenkins course.'}
}
Stage 'resolve tools'
[IO.Directory]::CreateDirectory($ToolsRoot)|Out-Null
$dotnetHome=Resolve-DotnetRoot; $env:DOTNET_ROOT=$dotnetHome; $dotnetExe=Join-Path $dotnetHome 'dotnet.exe'
$javaExe=Resolve-Java; $war=Resolve-JenkinsWar; $gigaRoot=Resolve-GigaRoot
$packageRoot=Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget\packages'
$declaredPackages=@(Resolve-DeclaredPackages $root)
if($PrepareDependencies){Prepare-Restore $dotnetExe $declaredPackages $packageRoot}
Require-DeclaredPackages $declaredPackages $packageRoot
$browsersPath=Join-Path $ToolsRoot 'browsers'; Resolve-Browsers $browsersPath
# The existing Controller's own Get-Command node.exe needs the declared Microsoft.Playwright package's
# bundled node on PATH; prepend it here (this process only).
$nodeExe=Join-Path (Resolve-PlaywrightPackageRoot) 'node\win32_x64\node.exe'
if(-not(Test-Path -LiteralPath $nodeExe -PathType Leaf)){throw 'the declared Microsoft.Playwright package''s bundled node.exe is absent from the NuGet cache'}
$env:PATH=(Split-Path $nodeExe)+';'+$env:PATH
if(-not(Get-Command git.exe -CommandType Application -ErrorAction SilentlyContinue)){throw 'git.exe must already resolve on PATH for the controller'}
Write-Output ('TOOLS dotnet='+$dotnetExe+' java='+$javaExe+' war='+$war+' giga='+$gigaRoot+' browsers='+$browsersPath+' node='+$nodeExe)
if($CheckOnly){Write-Output 'CHECK_ONLY tools resolved; no build/controller started'; exit 0}
Stage 'guarded build'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Invoke-VerifiedBuild.ps1') -OutName $BuildName
if($LASTEXITCODE -ne 0){Write-Output 'STAGE_FAILED guarded build'; exit $LASTEXITCODE}
Stage 'prepare GIGA controller'
[IO.Directory]::CreateDirectory($OwnedRoot)|Out-Null
$prepared=Join-Path $OwnedRoot ('prep-'+$BuildName)
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'New-JenkinsCampaignConfig.ps1') -OutputDirectory $prepared -BuildName $BuildName -Course Giga -GigaRoot $gigaRoot -SourceCommit $commit -OwnedRoot $OwnedRoot -ServeSeconds $ServeSeconds -GigaRepeats $GigaRepeats
if($LASTEXITCODE -ne 0){Write-Output 'STAGE_FAILED prepare controller'; exit $LASTEXITCODE}
Stage 'invoke owned controller'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Invoke-JenkinsCampaignController.ps1') -PreparedDirectory $prepared -JavaExecutable $javaExe -JenkinsWar $war -EvidenceDirectory $EvidenceDirectory
$controllerExit=$LASTEXITCODE
Write-Output ('RESULT controllerExit='+$controllerExit+' prepared='+$prepared+' evidence='+$EvidenceDirectory)
exit $controllerExit
