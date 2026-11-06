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
 #◇  -GigaRepeats. 3 gives six distinctly labeled executions without a new scenario/test framework.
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
$allowedHosts=@('builds.dotnet.microsoft.com','get.jenkins.io','github.com')
function Stage([string]$s){Write-Output ('== '+$s+' ==')}
function Sha([string]$p,[string]$algo='SHA256'){(Get-FileHash -LiteralPath $p -Algorithm $algo).Hash.ToLowerInvariant()}
# Fresh-cache-only: an existing file must already match; a hash mismatch always refuses, never a silent overwrite.
function Fetch([string]$url,[string]$dest,[string]$expectedHex,[string]$algo){
 $u=[Uri]$url; if($u.Scheme -cne 'https' -or ($allowedHosts -notcontains $u.Host)){throw ('refusing non-official host: '+$u.Host)}
 if(Test-Path -LiteralPath $dest){ if((Sha $dest $algo) -ne $expectedHex.ToLowerInvariant()){throw ('cached file hash mismatch, refusing overwrite: '+$dest)}; return }
 if(-not $PrepareDependencies){throw ('missing tool and -PrepareDependencies not set: '+$dest)}
 [IO.Directory]::CreateDirectory((Split-Path $dest -Parent))|Out-Null
 Invoke-WebRequest -Uri $url -OutFile $dest -UseBasicParsing
 if((Sha $dest $algo) -ne $expectedHex.ToLowerInvariant()){Remove-Item -LiteralPath $dest -Force; throw ('downloaded file hash mismatch: '+$url)}
}
function Install-PinnedSdk([string]$cand){
 $metaPath=Join-Path $ToolsRoot ('dotnet-releases-'+$SdkChannel+'.json')
 if(-not(Test-Path -LiteralPath $metaPath)){
  $u=[Uri]('https://builds.dotnet.microsoft.com/dotnet/release-metadata/'+$SdkChannel+'/releases.json')
  if($allowedHosts -notcontains $u.Host){throw 'refusing non-official metadata host'}
  [IO.Directory]::CreateDirectory($ToolsRoot)|Out-Null; Invoke-WebRequest -Uri $u -OutFile $metaPath -UseBasicParsing
 }
 $meta=Get-Content -LiteralPath $metaPath -Raw|ConvertFrom-Json
 $release=$meta.releases|Where-Object{$_.sdk.version -eq $SdkVersion}|Select-Object -First 1
 if(-not $release){throw ('SDK '+$SdkVersion+' not present in the official release metadata')}
 $file=$release.sdk.files|Where-Object{$_.rid -eq 'win-x64' -and $_.name -like '*.zip'}|Select-Object -First 1
 if(-not $file){throw ('no win-x64 zip listed for SDK '+$SdkVersion)}
 $zip=Join-Path $ToolsRoot ('dotnet-sdk-'+$SdkVersion+'-win-x64.zip')
 Fetch $file.url $zip $file.hash 'SHA512'
 [IO.Directory]::CreateDirectory($cand)|Out-Null; Expand-Archive -LiteralPath $zip -DestinationPath $cand -Force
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
 if(Test-Path -LiteralPath $launcher -PathType Leaf){return (Resolve-Path -LiteralPath $GigaRoot).Path}
 if(-not $PrepareDependencies){throw 'GigaRoot has no scripts\giga-fitnesse-vs1.ps1; -PrepareDependencies not set'}
 if(Test-Path -LiteralPath $GigaRoot){throw 'GigaRoot exists but is not a usable GIGA checkout; refusing to reuse'}
 $pinnedCommit='9213177f4e096bd604d2dab1864c7af5d51f0516'
 git clone https://github.com/gitcountry/GIGA $GigaRoot; if($LASTEXITCODE -ne 0){throw 'git clone of the GIGA repository failed'}
 git -C $GigaRoot checkout $pinnedCommit; if($LASTEXITCODE -ne 0){throw 'checkout of the pinned GIGA commit failed'}
 if((git -C $GigaRoot rev-parse HEAD).Trim() -cne $pinnedCommit -or -not(Test-Path -LiteralPath $launcher -PathType Leaf)){throw 'cloned GIGA HEAD/launcher does not match the pinned checkout'}
 return (Resolve-Path -LiteralPath $GigaRoot).Path
}
function Resolve-PlaywrightPackageRoot(){
 $pw=Join-Path $env:USERPROFILE '.nuget\packages\microsoft.playwright\1.61.0\.playwright'
 if(-not(Test-Path -LiteralPath $pw -PathType Container)){throw 'Microsoft.Playwright 1.61.0 package absent from the NuGet cache; restore with -PrepareDependencies first'}
 return $pw
}
function Resolve-Browsers([string]$browsersPath){
 $env:PLAYWRIGHT_BROWSERS_PATH=$browsersPath
 $pin='b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1'
 $chrome=Join-Path $browsersPath 'chromium-1228\chrome-win64\chrome.exe'
 if(Test-Path -LiteralPath $chrome -PathType Leaf){ if((Sha $chrome) -ne $pin){throw 'cached chromium does not match the pinned image hash; no waiver'}; return }
 if(-not $PrepareDependencies){throw 'pinned chromium-1228 not cached; -PrepareDependencies not set'}
 $pw=Resolve-PlaywrightPackageRoot
 $node=Join-Path $pw 'node\win32_x64\node.exe'; $cli=Join-Path $pw 'package\cli.js'
 if(-not(Test-Path -LiteralPath $node) -or -not(Test-Path -LiteralPath $cli)){throw 'Microsoft.Playwright 1.61.0 bundled node/cli absent from the NuGet cache'}
 # --use-system-ca is a real flag of this pinned bundled node (confirmed read-only via its own --help and
 # process.allowedNodeEnvironmentFlags before this was adopted), so it is passed as a literal argument to this
 # one downloader child process only: no NODE_OPTIONS, no process-env mutation to restore, no global flag, cert/
 # TLS bypass, truststore or account change. It makes the OS trust store available to this one install alongside
 # node's bundled CA set; whether that is what lets it succeed on an actual corporate network remains unproven
 # here and is not claimed.
 & $node --use-system-ca $cli install chromium --no-shell; if($LASTEXITCODE -ne 0){throw 'playwright chromium install failed'}
 if(-not(Test-Path -LiteralPath $chrome -PathType Leaf) -or (Sha $chrome) -ne $pin){throw 'installed chromium does not match the pinned image hash; no waiver'}
}
function Prepare-Restore([string]$dotnetExe){
 if(-not $PrepareDependencies){return}
 $csproj=Join-Path $ToolsRoot 'restore-prep\RestorePrep.csproj'
 [IO.Directory]::CreateDirectory((Split-Path $csproj -Parent))|Out-Null
 @'
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net472</TargetFramework><AutomaticallyUseReferenceAssemblyPackages>false</AutomaticallyUseReferenceAssemblyPackages></PropertyGroup>
<ItemGroup><PackageReference Include="fitsharp" Version="2022.11.13" /><PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" /></ItemGroup></Project>
'@ | Set-Content -LiteralPath $csproj -Encoding utf8
 & $dotnetExe restore $csproj /p:RestoreSources=https://api.nuget.org/v3/index.json
 if($LASTEXITCODE -ne 0){throw 'restore of the two existing tool packages failed at the command above; not waived'}
 # Pulls in Microsoft.Playwright (and the other 18 transitive packages) so Resolve-Browsers below has a
 # bundled node/cli to install chromium with, even on a fresh laptop that has never restored this repo.
 $main=Join-Path $root 'VerificationClaims\ProductGoals\ProductGoals.Tests.csproj'
 $restoreOut=(Join-Path $ToolsRoot 'restore-main')+[IO.Path]::DirectorySeparatorChar
 & $dotnetExe restore $main /p:RestoreSources=https://api.nuget.org/v3/index.json ("/p:MegaOut="+$restoreOut)
 if($LASTEXITCODE -ne 0){throw 'main ProductGoals restore failed at the command above; not waived'}
}
Stage 'resolve tools'
[IO.Directory]::CreateDirectory($ToolsRoot)|Out-Null
$dotnetHome=Resolve-DotnetRoot; $env:DOTNET_ROOT=$dotnetHome; $dotnetExe=Join-Path $dotnetHome 'dotnet.exe'
$javaExe=Resolve-Java; $war=Resolve-JenkinsWar; $gigaRoot=Resolve-GigaRoot
Prepare-Restore $dotnetExe
$browsersPath=Join-Path $ToolsRoot 'browsers'; Resolve-Browsers $browsersPath
# The bundled node.exe is used above to run chromium's installer but is never put on PATH by that call;
# the existing Controller's own Get-Command node.exe needs it there too, so prepend it here (this process only).
$nodeExe=Join-Path (Resolve-PlaywrightPackageRoot) 'node\win32_x64\node.exe'
if(-not(Test-Path -LiteralPath $nodeExe -PathType Leaf)){throw 'Microsoft.Playwright 1.61.0 bundled node.exe absent from the NuGet cache'}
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
$commit=(git -C $root rev-parse HEAD).Trim()
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'New-JenkinsCampaignConfig.ps1') -OutputDirectory $prepared -BuildName $BuildName -Course Giga -GigaRoot $gigaRoot -SourceCommit $commit -OwnedRoot $OwnedRoot -ServeSeconds $ServeSeconds -GigaRepeats $GigaRepeats
if($LASTEXITCODE -ne 0){Write-Output 'STAGE_FAILED prepare controller'; exit $LASTEXITCODE}
Stage 'invoke owned controller'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Invoke-JenkinsCampaignController.ps1') -PreparedDirectory $prepared -JavaExecutable $javaExe -JenkinsWar $war -EvidenceDirectory $EvidenceDirectory
$controllerExit=$LASTEXITCODE
Write-Output ('RESULT controllerExit='+$controllerExit+' prepared='+$prepared+' evidence='+$EvidenceDirectory)
exit $controllerExit
