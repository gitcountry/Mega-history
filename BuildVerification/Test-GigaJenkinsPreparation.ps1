# Exercises the actual Initialize-GigaJenkinsDemo.ps1 preparation functions -- the real $allowedHosts
# assignment plus Sha/Fetch/Install-PinnedSdk/Resolve-DeclaredPackages/Resolve-PlaywrightPackageRoot/
# Resolve-Browsers -- in process, without ever invoking the whole script (-GigaRoot, -PrepareDependencies
# full run, Jenkins, controller or any browser/media execution). Each extracted actual-source AST is run
# against synthetic repos/env, plus one -ArchivePath real archive (already independently verified and copied into this
# control's own owned Workspace, never the existing browser location) for the one positive real-archive
# publish case. No existing NuGet/USERPROFILE cache, the installed browser cache or network state is touched.
#   -Workspace <fresh folder> -ArchivePath <verified real chrome-win64-149.0.7827.55.zip> [-EvidencePath <json>]
param(
  [Parameter(Mandatory = $true)][string]$Workspace,
  [Parameter(Mandatory = $true)][string]$ArchivePath,
  [string]$EvidencePath = ''
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Workspace) { throw "fresh control workspace required: $Workspace" }
if (-not (Test-Path -LiteralPath $ArchivePath -PathType Leaf)) { throw "no archive at $ArchivePath" }
New-Item -ItemType Directory -Path $Workspace | Out-Null

$subject = Join-Path $PSScriptRoot 'Initialize-GigaJenkinsDemo.ps1'
$tokens = $null; $parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($subject, [ref]$tokens, [ref]$parseErrors)
if (@($parseErrors).Count) { throw 'preparation source does not parse' }
foreach ($name in 'Sha', 'Fetch', 'Install-PinnedSdk', 'Resolve-DeclaredPackages', 'Require-DeclaredPackages', 'Resolve-PlaywrightPackageRoot', 'Resolve-Browsers') {
  $functions = @($ast.FindAll({ param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $name }, $true))
  if ($functions.Count -ne 1) { throw "expected exactly one actual preparation function $name" }
  . ([scriptblock]::Create($functions[0].Extent.Text))
}
# The real trusted-host allowlist Fetch closes over, not a second retyped list.
$hostsNode = @($ast.FindAll({ param($node) $node -is [Management.Automation.Language.AssignmentStatementAst] -and $node.Left -is [Management.Automation.Language.VariableExpressionAst] -and $node.Left.VariablePath.UserPath -eq 'allowedHosts' }, $true))
if ($hostsNode.Count -ne 1) { throw 'expected exactly one actual allowedHosts assignment' }
. ([scriptblock]::Create($hostsNode[0].Extent.Text))

$script:results = @()
function Record([string]$Name, [bool]$Passed, $Expected, $Actual) { $script:results += [pscustomobject]@{ name = $Name; passed = $Passed; expected = $Expected; actual = $Actual } }
function CheckThrows([string]$Name, [scriptblock]$Call, [string]$Message) {
  $thrown = ''
  try { $null = & $Call } catch { $thrown = $_.Exception.Message }
  Record $Name ($thrown -clike "*$Message*") $Message $thrown
}
function CheckNoThrow([string]$Name, [scriptblock]$Call) {
  $thrown = ''
  try { $null = & $Call } catch { $thrown = $_.Exception.Message }
  Record $Name ($thrown -ceq '') 'no refusal' $thrown
}
function New-SyntheticRepo([string]$Base, [string[]]$PlaywrightVersions) {
  $repo = Join-Path $Base ('repo-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
  New-Item -ItemType Directory -Path (Join-Path $repo 'ProductionRealization\Unit') -Force | Out-Null
  New-Item -ItemType Directory -Path (Join-Path $repo 'VerificationClaims') -Force | Out-Null
  [IO.File]::WriteAllText((Join-Path $repo 'Mega.Skeleton.targets'), '<Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003" />')
  $index = 0
  foreach ($version in $PlaywrightVersions) {
    $index++
    $body = '<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Microsoft.Playwright" Version="' + $version + '" /></ItemGroup></Project>'
    [IO.File]::WriteAllText((Join-Path $repo ('ProductionRealization\Unit\P' + $index + '.csproj')), $body)
  }
  return $repo
}

$savedUserProfile = $env:USERPROFILE
$savedBrowsersPath = $env:PLAYWRIGHT_BROWSERS_PATH
try {
  # Group A: Resolve-PlaywrightPackageRoot -- zero or more than one distinct declared version is refused.
  $packageWork = Join-Path $Workspace 'package-cases'
  New-Item -ItemType Directory -Path $packageWork | Out-Null

  $root = New-SyntheticRepo $packageWork @()
  CheckThrows 'ZeroDeclaredPlaywrightVersionsRefuses' { Resolve-PlaywrightPackageRoot } 'not declared by any real project'

  $root = New-SyntheticRepo $packageWork @('1.63.0', '1.64.0')
  CheckThrows 'TwoDistinctDeclaredPlaywrightVersionsRefuses' { Resolve-PlaywrightPackageRoot } 'more than one distinct version'

  $root = New-SyntheticRepo $packageWork @('1.63.0')
  $profileAbsent = Join-Path $packageWork 'profile-absent'
  New-Item -ItemType Directory -Path $profileAbsent | Out-Null
  $env:USERPROFILE = $profileAbsent
  CheckThrows 'OneDeclaredVersionAbsentFromNuGetCacheRefuses' { Resolve-PlaywrightPackageRoot } 'absent from the NuGet cache'

  $profilePresent = Join-Path $packageWork 'profile-present'
  $expectedPackageRoot = Join-Path $profilePresent '.nuget\packages\microsoft.playwright\1.63.0\.playwright'
  New-Item -ItemType Directory -Path $expectedPackageRoot -Force | Out-Null
  $env:USERPROFILE = $profilePresent
  $resolvedPackageRoot = $null; $resolvedThrown = ''
  try { $resolvedPackageRoot = Resolve-PlaywrightPackageRoot } catch { $resolvedThrown = $_.Exception.Message }
  Record 'OneDeclaredVersionResolvesToItsOwnNuGetCachePath' ($resolvedThrown -ceq '' -and $resolvedPackageRoot -ceq $expectedPackageRoot) $expectedPackageRoot $resolvedPackageRoot

  # The real repository itself: exactly one declared Microsoft.Playwright version, the current 1.63.0 pin.
  $realRoot = Split-Path $PSScriptRoot -Parent
  $realVersions = $null; $realThrown = ''
  try { $realVersions = @(Resolve-DeclaredPackages $realRoot | Where-Object { $_.Id -eq 'Microsoft.Playwright' } | Select-Object -ExpandProperty Version -Unique) } catch { $realThrown = $_.Exception.Message }
  Record 'TheRealRepositoryDeclaresExactlyOnePlaywrightVersion1630' ($realThrown -ceq '' -and $realVersions.Count -eq 1 -and $realVersions[0] -ceq '1.63.0') '1.63.0' ($realVersions -join ',')

  $root = New-SyntheticRepo $packageWork @('1.63.0', '[1.63.0]')
  $pins = @(Resolve-DeclaredPackages $root)
  Record 'ExactBracketsAndBarePinResolveToOneVersion' ($pins.Count -eq 1 -and $pins[0].Version -ceq '1.63.0') '1.63.0' ($pins.Version -join ',')
  $root = New-SyntheticRepo $packageWork @('[1.63.0,2.0.0)')
  CheckThrows 'VersionRangeStillRefuses' { Resolve-DeclaredPackages $root } 'unresolved PackageReference pin shape'
  $cache = Join-Path $packageWork 'owned-cache'
  CheckThrows 'OldCacheNamesTheMissingPinAndThePreparationSwitch' {
    Require-DeclaredPackages $pins $cache
  } 'NuGet cache is missing Microsoft.Playwright 1.63.0. Run with -PrepareDependencies'
  $package = Join-Path $cache 'microsoft.playwright\1.63.0\microsoft.playwright.1.63.0.nupkg'
  [void](New-Item -ItemType Directory -Path (Split-Path $package -Parent) -Force)
  [IO.File]::WriteAllText($package, 'presence marker for the cache preflight')
  CheckNoThrow 'DeclaredPackagePreflightAcceptsTheExactCachePath' { Require-DeclaredPackages $pins $cache }

  # Group B: Fetch's real allowlist/cache-or-prepare behavior.
  $fetchWork = Join-Path $Workspace 'fetch-cases'
  New-Item -ItemType Directory -Path $fetchWork | Out-Null
  $PrepareDependencies = $false
  CheckThrows 'FetchRefusesANonAllowedHostWithoutAttemptingAnyRequest' {
    Fetch 'https://example.invalid/chrome-win64.zip' (Join-Path $fetchWork 'never.zip') 'deadbeef' 'SHA256'
  } 'refusing non-official host'
  CheckThrows 'FetchAllowsTheFixedCdnHostThenRefusesMissingWithoutPrepareDependencies' {
    Fetch 'https://cdn.playwright.dev/builds/cft/149.0.7827.55/win64/chrome-win64.zip' (Join-Path $fetchWork 'missing.zip') 'ebc0c2b75e2ea98151a7f18ff47037bfcbab44a8660e79b9ffa6520f9b7607ab' 'SHA256'
  } 'missing tool and -PrepareDependencies not set'

  $wrongCached = Join-Path $fetchWork 'wrong-hash.zip'
  [IO.File]::WriteAllText($wrongCached, 'not the real archive')
  $wrongCachedBefore = (Get-FileHash -LiteralPath $wrongCached -Algorithm SHA256).Hash
  CheckThrows 'FetchRefusesAWrongCachedHashWithoutOverwriting' {
    Fetch 'https://cdn.playwright.dev/builds/cft/149.0.7827.55/win64/chrome-win64.zip' $wrongCached 'ebc0c2b75e2ea98151a7f18ff47037bfcbab44a8660e79b9ffa6520f9b7607ab' 'SHA256'
  } 'cached file hash mismatch'
  $wrongCachedAfter = (Get-FileHash -LiteralPath $wrongCached -Algorithm SHA256).Hash
  Record 'FetchLeftTheWrongCachedFileByteForByteUnchanged' ($wrongCachedAfter -ceq $wrongCachedBefore) $wrongCachedBefore $wrongCachedAfter

  $correctCached = Join-Path $fetchWork 'correct.zip'
  [IO.File]::WriteAllText($correctCached, 'arbitrary cached content')
  $correctHash = (Get-FileHash -LiteralPath $correctCached -Algorithm SHA256).Hash.ToLowerInvariant()
  $PrepareDependencies = $false
  CheckNoThrow 'FetchReturnsImmediatelyForACorrectlyCachedFileWithoutPrepareDependencies' {
    Fetch 'https://cdn.playwright.dev/builds/cft/149.0.7827.55/win64/chrome-win64.zip' $correctCached $correctHash 'SHA256'
  }

  # A newly-created partial download is ours to remove; an existing bad cache above is not.
  $partialDownload = Join-Path $fetchWork 'partial-download.zip'
  $PrepareDependencies = $true
  function Invoke-WebRequest {
    param($Uri, $OutFile, [switch]$UseBasicParsing)
    [IO.File]::WriteAllText($OutFile, 'an incomplete new download')
    throw 'synthetic test-local download failure'
  }
  try {
    CheckThrows 'NewDownloadFailurePreservesItsOriginalError' {
      Fetch 'https://cdn.playwright.dev/builds/cft/149.0.7827.55/win64/chrome-win64.zip' $partialDownload 'ebc0c2b75e2ea98151a7f18ff47037bfcbab44a8660e79b9ffa6520f9b7607ab' 'SHA256'
    } 'synthetic test-local download failure'
  } finally { Remove-Item Function:\Invoke-WebRequest -ErrorAction SilentlyContinue }
  $onlyNewPartialRemoved = -not (Test-Path -LiteralPath $partialDownload) -and (Get-FileHash -LiteralPath $wrongCached -Algorithm SHA256).Hash -ceq $wrongCachedBefore
  Record 'NewDownloadFailureRemovesOnlyItsNewPartialFile' $onlyNewPartialRemoved $true $onlyNewPartialRemoved

  # Group D: Install-PinnedSdk's own in-memory-only metadata fetch (S06: no on-disk metadata cache) plus its
  # atomic stage->verify->publish extraction (S06), both exercised against synthetic fixtures/failure stimuli
  # only -- no real SDK download, no real SDK execution, no masquerading fixture binary as a healthy SDK.
  $sdkWork = Join-Path $Workspace 'sdk-cases'
  New-Item -ItemType Directory -Path $sdkWork | Out-Null
  $ToolsRoot = $sdkWork
  $SdkChannel = 'test-channel'
  $SdkVersion = '99.9.9'
  $legacyMetaPath = Join-Path $sdkWork ('dotnet-releases-' + $SdkChannel + '.json')
  $zipUrl = 'https://builds.dotnet.microsoft.com/dotnet/Sdk/99.9.9/dotnet-sdk-99.9.9-win-x64.zip'

  # One small, clearly-synthetic SDK zip fixture: a fixture dotnet.exe marker (never executed) plus the
  # sdk\<version> directory Install-PinnedSdk's own completed-layout check requires. A real Compress-Archive
  # over real bytes, so the real SHA512 Fetch check below runs honestly against it, never weakened/skipped.
  $fixtureRoot = Join-Path $sdkWork 'fixture-tree'
  New-Item -ItemType Directory -Path (Join-Path $fixtureRoot ('sdk\' + $SdkVersion)) -Force | Out-Null
  [IO.File]::WriteAllText((Join-Path $fixtureRoot 'dotnet.exe'), 'fixture dotnet.exe marker; not a real SDK binary, never executed')
  [IO.File]::WriteAllText((Join-Path $fixtureRoot ('sdk\' + $SdkVersion + '\marker.txt')), 'fixture sdk layout marker')
  $fixtureZip = Join-Path $sdkWork 'fixture-sdk.zip'
  Compress-Archive -Path (Join-Path $fixtureRoot '*') -DestinationPath $fixtureZip
  $fixtureZipHash = (Get-FileHash -LiteralPath $fixtureZip -Algorithm SHA512).Hash.ToLowerInvariant()
  $validCatalogJson = @{ releases = @(@{ sdk = @{ version = $SdkVersion; files = @(@{ rid = 'win-x64'; name = 'dotnet-sdk-99.9.9-win-x64.zip'; url = $zipUrl; hash = $fixtureZipHash }) } }) } | ConvertTo-Json -Depth 6

  # Fresh metadata fetch throws: original error propagates, no legacy-shaped cache file is ever created.
  function Invoke-WebRequest { param($Uri, $OutFile, [switch]$UseBasicParsing) throw 'synthetic test-local metadata fetch failure' }
  try {
    CheckThrows 'FreshMetadataFetchFailurePreservesItsOriginalError' {
      Install-PinnedSdk (Join-Path $sdkWork 'cand-a')
    } 'synthetic test-local metadata fetch failure'
  } finally { Remove-Item Function:\Invoke-WebRequest -ErrorAction SilentlyContinue }
  Record 'FreshMetadataFetchFailureWritesNoCatalogCache' (-not (Test-Path -LiteralPath $legacyMetaPath)) $true (-not (Test-Path -LiteralPath $legacyMetaPath))

  # Fresh metadata fetch "succeeds" but returns invalid JSON: parse error propagates, no cache file appears.
  function Invoke-WebRequest { param($Uri, $OutFile, [switch]$UseBasicParsing) return [pscustomobject]@{ Content = 'this is not valid json {{{' } }
  $invalidJsonThrown = ''
  try { Install-PinnedSdk (Join-Path $sdkWork 'cand-b') } catch { $invalidJsonThrown = $_.Exception.Message } finally { Remove-Item Function:\Invoke-WebRequest -ErrorAction SilentlyContinue }
  Record 'FreshInvalidMetadataJsonThrows' ($invalidJsonThrown -ne '') 'a parse error' $invalidJsonThrown
  Record 'FreshInvalidMetadataJsonWritesNoCatalogCache' (-not (Test-Path -LiteralPath $legacyMetaPath)) $true (-not (Test-Path -LiteralPath $legacyMetaPath))

  # A fake, wrong OLD-STYLE cache file at the legacy on-disk path cannot steer anything: the fresh in-memory
  # response (real synthetic hash) alone decides the outcome, and the stale fake file is left byte-for-byte
  # untouched -- never read, never deleted. This also doubles as the successful stage->verify->atomic-publish
  # proof: a real Expand-Archive against the real fixture zip, published whole in one rename.
  [IO.File]::WriteAllText($legacyMetaPath, '{"releases":[{"sdk":{"version":"99.9.9","files":[{"rid":"win-x64","name":"x.zip","url":"https://builds.dotnet.microsoft.com/dotnet/Sdk/fake/fake.zip","hash":"deadbeef"}]}}]}')
  $legacyBefore = (Get-FileHash -LiteralPath $legacyMetaPath -Algorithm SHA256).Hash
  function Invoke-WebRequest {
    param($Uri, $OutFile, [switch]$UseBasicParsing)
    if ($Uri -like '*release-metadata*') { return [pscustomobject]@{ Content = $validCatalogJson } }
    Copy-Item -LiteralPath $fixtureZip -Destination $OutFile -Force
  }
  $candC = Join-Path $sdkWork 'cand-c'
  try { Install-PinnedSdk $candC } finally { Remove-Item Function:\Invoke-WebRequest -ErrorAction SilentlyContinue }
  $legacyAfter = (Get-FileHash -LiteralPath $legacyMetaPath -Algorithm SHA256).Hash
  Record 'FakeOldCacheFileNeverSteersTheFreshFetch' (Test-Path -LiteralPath (Join-Path $candC 'dotnet.exe') -PathType Leaf) $true (Test-Path -LiteralPath (Join-Path $candC 'dotnet.exe') -PathType Leaf)
  Record 'FakeOldCacheFileIsLeftByteForByteUnchanged' ($legacyAfter -ceq $legacyBefore) $legacyBefore $legacyAfter
  Record 'SuccessfulPublishHasTheExpectedDotnetAndSdkLayout' ((Test-Path -LiteralPath (Join-Path $candC 'dotnet.exe') -PathType Leaf) -and (Test-Path -LiteralPath (Join-Path $candC ('sdk\' + $SdkVersion)) -PathType Container)) $true "dotnet.exe+sdk\$SdkVersion present"
  $leftoverSdkStagesC = @(Get-ChildItem -LiteralPath $sdkWork -Directory -Filter '.stage-sdk-*' -ErrorAction SilentlyContinue)
  Record 'SuccessfulPublishLeavesNoLeftoverOwnStage' ($leftoverSdkStagesC.Count -eq 0) 0 $leftoverSdkStagesC.Count

  # An existing (partial/not-ready) $cand refuses before any metadata fetch at all -- network-free, proven by
  # a downloader sentinel that would itself fail the test if ever reached.
  $candD = Join-Path $sdkWork 'cand-d'
  New-Item -ItemType Directory -Path $candD -Force | Out-Null
  function Invoke-WebRequest { param($Uri, $OutFile, [switch]$UseBasicParsing) throw 'Invoke-WebRequest must never be called when $cand already exists' }
  try {
    CheckThrows 'ExistingCandidateRefusesBeforeAnyMetadataFetch' { Install-PinnedSdk $candD } 'already exists but is not ready; refusing to extract into it'
  } finally { Remove-Item Function:\Invoke-WebRequest -ErrorAction SilentlyContinue }
  $leftoverSdkStagesD = @(Get-ChildItem -LiteralPath $sdkWork -Directory -Filter '.stage-sdk-*' -ErrorAction SilentlyContinue)
  Record 'ExistingCandidateRefusalNeverCreatesAnyStage' ($leftoverSdkStagesD.Count -eq 0) 0 $leftoverSdkStagesD.Count

  # A real failed extraction (test-local Expand-Archive shadow writes only dotnet.exe then throws): the
  # original failure propagates, the final target stays absent, the private stage is gone, and a pre-existing
  # unrelated sibling is left untouched.
  $candE = Join-Path $sdkWork 'cand-e'
  $sentinelE = Join-Path $sdkWork 'sibling-sentinel.txt'
  [IO.File]::WriteAllText($sentinelE, 'pre-existing sibling, must survive a failed SDK extraction untouched')
  function Invoke-WebRequest {
    param($Uri, $OutFile, [switch]$UseBasicParsing)
    if ($Uri -like '*release-metadata*') { return [pscustomobject]@{ Content = $validCatalogJson } }
    Copy-Item -LiteralPath $fixtureZip -Destination $OutFile -Force
  }
  function Expand-Archive {
    param($LiteralPath, $DestinationPath, [switch]$Force)
    [IO.File]::WriteAllText((Join-Path $DestinationPath 'dotnet.exe'), 'partial, synthetic SDK extraction failure')
    throw 'synthetic test-local SDK extraction failure'
  }
  $sdkExtractionThrown = ''
  try { Install-PinnedSdk $candE } catch { $sdkExtractionThrown = $_.Exception.Message } finally {
    Remove-Item Function:\Invoke-WebRequest -ErrorAction SilentlyContinue
    Remove-Item Function:\Expand-Archive -ErrorAction SilentlyContinue
  }
  $leftoverSdkStagesE = @(Get-ChildItem -LiteralPath $sdkWork -Directory -Filter '.stage-sdk-*' -ErrorAction SilentlyContinue)
  Record 'FailedSdkExtractionPreservesItsOriginalError' ($sdkExtractionThrown -clike '*synthetic test-local SDK extraction failure*') 'synthetic test-local SDK extraction failure' $sdkExtractionThrown
  Record 'FailedSdkExtractionLeavesTheFinalTargetAbsent' (-not (Test-Path -LiteralPath $candE)) $true (-not (Test-Path -LiteralPath $candE))
  Record 'FailedSdkExtractionCleansUpOnlyItsOwnStage' ($leftoverSdkStagesE.Count -eq 0) 0 $leftoverSdkStagesE.Count
  $sentinelIntactE = (Test-Path -LiteralPath $sentinelE -PathType Leaf) -and ([IO.File]::ReadAllText($sentinelE) -ceq 'pre-existing sibling, must survive a failed SDK extraction untouched')
  Record 'FailedSdkExtractionLeavesThePreExistingSiblingIntact' $sentinelIntactE $true $sentinelIntactE

  # Group C: Resolve-Browsers, against the one pre-verified real archive copied into this control's own
  # owned Workspace (never the archive's original location, never the existing browser cache).
  $archiveHashExpected = 'ebc0c2b75e2ea98151a7f18ff47037bfcbab44a8660e79b9ffa6520f9b7607ab'
  $archiveHashActual = (Get-FileHash -LiteralPath $ArchivePath -Algorithm SHA256).Hash.ToLowerInvariant()
  if ($archiveHashActual -ne $archiveHashExpected) { throw "supplied -ArchivePath does not match the pinned archive hash; refusing to use it as the verified real archive" }
  $chromePin = 'b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1'

  $browserToolsRoot = Join-Path $Workspace 'browser-tools'
  New-Item -ItemType Directory -Path $browserToolsRoot | Out-Null
  $ToolsRoot = $browserToolsRoot
  Copy-Item -LiteralPath $ArchivePath -Destination (Join-Path $ToolsRoot 'chrome-win64-149.0.7827.55.zip')

  $browsersPathA = Join-Path $Workspace 'browsers-a'
  $PrepareDependencies = $false
  CheckThrows 'MissingCacheWithoutPrepareDependenciesRefuses' { Resolve-Browsers $browsersPathA } 'pinned chromium-1228 not cached; -PrepareDependencies not set'

  $browsersPathB = Join-Path $Workspace 'browsers-b'
  $PrepareDependencies = $true
  $publishThrown = ''
  try { Resolve-Browsers $browsersPathB } catch { $publishThrown = $_.Exception.Message }
  $publishedChrome = Join-Path $browsersPathB 'chromium-1228\chrome-win64\chrome.exe'
  $publishedHash = if (Test-Path -LiteralPath $publishedChrome -PathType Leaf) { Sha $publishedChrome } else { $null }
  $leftoverStagesB = @(Get-ChildItem -LiteralPath $browsersPathB -Directory -Filter '.stage-1228-*' -ErrorAction SilentlyContinue)
  Record 'RealArchivePublishesTheVerifiedPinnedImage' ($publishThrown -ceq '' -and $publishedHash -ceq $chromePin) $chromePin ("thrown=$publishThrown hash=$publishedHash")
  Record 'RealArchivePublishLeavesNoLeftoverOwnStage' ($leftoverStagesB.Count -eq 0) 0 $leftoverStagesB.Count

  # Cached-valid return: the real published image is read back without the archive, proving no re-fetch.
  Remove-Item -LiteralPath (Join-Path $ToolsRoot 'chrome-win64-149.0.7827.55.zip') -Force
  $PrepareDependencies = $false
  CheckNoThrow 'ValidCachedImageReturnsImmediatelyWithoutTheArchive' { Resolve-Browsers $browsersPathB }
  Copy-Item -LiteralPath $ArchivePath -Destination (Join-Path $ToolsRoot 'chrome-win64-149.0.7827.55.zip')

  # Wrong/partial existing cache: explicit refusal, no overwrite or deletion of the bad file.
  $browsersPathC = Join-Path $Workspace 'browsers-c'
  New-Item -ItemType Directory -Path (Join-Path $browsersPathC 'chromium-1228\chrome-win64') -Force | Out-Null
  $fakeChrome = Join-Path $browsersPathC 'chromium-1228\chrome-win64\chrome.exe'
  [IO.File]::WriteAllText($fakeChrome, 'not the real chrome binary')
  $fakeBefore = (Get-FileHash -LiteralPath $fakeChrome -Algorithm SHA256).Hash
  $PrepareDependencies = $true
  CheckThrows 'WrongCachedChromeExeRefuses' { Resolve-Browsers $browsersPathC } 'cached chromium does not match the pinned image hash'
  $fakeAfter = (Get-FileHash -LiteralPath $fakeChrome -Algorithm SHA256).Hash
  Record 'WrongCachedChromeExeIsLeftUnchanged' ($fakeAfter -ceq $fakeBefore) $fakeBefore $fakeAfter

  # Partial target (an already-present chromium-1228 with no chrome.exe): refuses before any Fetch/extract,
  # proven network-free here by pointing ToolsRoot at an empty directory holding no cached archive at all.
  $browsersPathD = Join-Path $Workspace 'browsers-d'
  New-Item -ItemType Directory -Path (Join-Path $browsersPathD 'chromium-1228') -Force | Out-Null
  $emptyToolsRoot = Join-Path $Workspace 'browser-tools-empty'
  New-Item -ItemType Directory -Path $emptyToolsRoot | Out-Null
  $savedToolsRootForD = $ToolsRoot
  $ToolsRoot = $emptyToolsRoot
  $PrepareDependencies = $true
  CheckThrows 'ExistingTargetRefusesBeforeAnyFetchOrExtract' { Resolve-Browsers $browsersPathD } 'chromium-1228 target already exists; refusing to overwrite'
  $ToolsRoot = $savedToolsRootForD
  $partialRemains = Test-Path -LiteralPath (Join-Path $browsersPathD 'chromium-1228') -PathType Container
  $partialStillEmpty = (@(Get-ChildItem -LiteralPath (Join-Path $browsersPathD 'chromium-1228') -ErrorAction SilentlyContinue)).Count -eq 0
  $leftoverStagesD = @(Get-ChildItem -LiteralPath $browsersPathD -Directory -Filter '.stage-1228-*' -ErrorAction SilentlyContinue)
  $noArchiveFetched = (@(Get-ChildItem -LiteralPath $emptyToolsRoot -ErrorAction SilentlyContinue)).Count -eq 0
  Record 'PartialExistingTargetIsLeftExactlyAsItWas' ($partialRemains -and $partialStillEmpty) $true "$partialRemains,$partialStillEmpty"
  # Named for what is actually true here: an invalid existing target refuses before any stage/archive exists
  # at all, so there is nothing to clean up -- this is not a finally-cleanup-after-failure proof.
  Record 'InvalidTargetCreatesNoStage' ($leftoverStagesD.Count -eq 0) 0 $leftoverStagesD.Count
  Record 'InvalidTargetNeverFetchesTheArchive' $noArchiveFetched $true $noArchiveFetched

  # Malformed cached archive: Fetch's own hash-mismatch refusal, left untouched, network-free, never reaching
  # extraction (the browsers root is never even created).
  $browsersPathE = Join-Path $Workspace 'browsers-e'
  $malformedToolsRoot = Join-Path $Workspace 'browser-tools-malformed'
  New-Item -ItemType Directory -Path $malformedToolsRoot | Out-Null
  $malformedZip = Join-Path $malformedToolsRoot 'chrome-win64-149.0.7827.55.zip'
  [IO.File]::WriteAllText($malformedZip, 'this is not a real zip')
  $malformedBefore = (Get-FileHash -LiteralPath $malformedZip -Algorithm SHA256).Hash
  $savedToolsRoot = $ToolsRoot
  $ToolsRoot = $malformedToolsRoot
  $PrepareDependencies = $true
  CheckThrows 'MalformedCachedArchiveRefusesWithoutExtracting' { Resolve-Browsers $browsersPathE } 'cached file hash mismatch'
  $malformedAfter = (Get-FileHash -LiteralPath $malformedZip -Algorithm SHA256).Hash
  Record 'MalformedCachedArchiveIsLeftUnchanged' ($malformedAfter -ceq $malformedBefore) $malformedBefore $malformedAfter
  Record 'MalformedCachedArchiveNeverCreatedTheBrowsersRoot' (-not (Test-Path -LiteralPath $browsersPathE)) $false (Test-Path -LiteralPath $browsersPathE)
  $ToolsRoot = $savedToolsRoot

  # One small real failed-EXTRACTION cleanup control: a test-local-only Expand-Archive substitute writes a
  # partial file into the real, freshly-created stage DestinationPath and then throws, so the real
  # Resolve-Browsers (approved real archive already cached, existing Fetch hash check still real, no network)
  # actually reaches its own extraction step and must clean up only its own stage on failure, leaving the
  # publish target absent and a pre-existing sibling untouched. The shadow function is removed again
  # immediately after (own finally), so every other case here still extracts through the real Expand-Archive.
  $browsersPathF = Join-Path $Workspace 'browsers-f'
  New-Item -ItemType Directory -Path $browsersPathF -Force | Out-Null
  $sentinel = Join-Path $browsersPathF 'sentinel.txt'
  [IO.File]::WriteAllText($sentinel, 'pre-existing sibling, must survive a failed extraction untouched')
  $ToolsRoot = $browserToolsRoot
  $PrepareDependencies = $true
  function Expand-Archive {
    param($LiteralPath, $DestinationPath, [switch]$Force)
    [IO.File]::WriteAllText((Join-Path $DestinationPath 'partial-extract.marker'), 'partial, synthetic extraction failure')
    throw 'synthetic test-local extraction failure'
  }
  $extractionThrown = ''
  try { Resolve-Browsers $browsersPathF } catch { $extractionThrown = $_.Exception.Message } finally { Remove-Item Function:\Expand-Archive -ErrorAction SilentlyContinue }
  $leftoverStagesF = @(Get-ChildItem -LiteralPath $browsersPathF -Directory -Filter '.stage-1228-*' -ErrorAction SilentlyContinue)
  $publishedTargetAbsent = -not (Test-Path -LiteralPath (Join-Path $browsersPathF 'chromium-1228'))
  $sentinelIntact = (Test-Path -LiteralPath $sentinel -PathType Leaf) -and ([IO.File]::ReadAllText($sentinel) -ceq 'pre-existing sibling, must survive a failed extraction untouched')
  Record 'FailedExtractionThrowsThroughResolveBrowsers' ($extractionThrown -clike '*synthetic test-local extraction failure*') 'synthetic test-local extraction failure' $extractionThrown
  Record 'FailedExtractionCleansUpOnlyItsOwnStageAndLeavesNoTarget' ($leftoverStagesF.Count -eq 0 -and $publishedTargetAbsent) $true "stages=$($leftoverStagesF.Count) targetAbsent=$publishedTargetAbsent"
  Record 'FailedExtractionLeavesThePreExistingSiblingIntact' $sentinelIntact $true $sentinelIntact
}
finally {
  $env:USERPROFILE = $savedUserProfile
  if ($null -eq $savedBrowsersPath) { Remove-Item Env:\PLAYWRIGHT_BROWSERS_PATH -ErrorAction SilentlyContinue } else { $env:PLAYWRIGHT_BROWSERS_PATH = $savedBrowsersPath }
}

$failed = @($results | Where-Object { -not $_.passed })
$record = [ordered]@{
  schema       = 'giga-jenkins-preparation-control/v1'; atUtc = [DateTime]::UtcNow.ToString('o')
  subject      = $subject; subjectSha256 = (Get-FileHash -LiteralPath $subject -Algorithm SHA256).Hash.ToLowerInvariant()
  control      = $PSCommandPath; controlSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()
  archivePath  = $ArchivePath; archiveSha256 = $archiveHashActual
  powershell   = $PSVersionTable.PSVersion.ToString(); executed = $results.Count; failed = $failed.Count; results = $results
  scope        = 'Actual local parser function ASTs (Sha/Fetch/Install-PinnedSdk/Resolve-DeclaredPackages/Resolve-PlaywrightPackageRoot/Resolve-Browsers) and the real $allowedHosts assignment from Initialize-GigaJenkinsDemo.ps1, exercised in-process against synthetic repos/env and one pre-verified real archive copied into this control''s own owned Workspace. No -PrepareDependencies full script run, no browser execution, no Jenkins/controller/native/media, no change to any existing NuGet/USERPROFILE cache or the installed browser cache.'
}
if ($EvidencePath) {
  if (Test-Path -LiteralPath $EvidencePath) { throw 'control evidence already exists' }
  [IO.File]::WriteAllText($EvidencePath, ($record | ConvertTo-Json -Depth 8), [Text.UTF8Encoding]::new($false))
}
if ($failed.Count) {
  Write-Output ("FAIL giga-jenkins-preparation executed=$($results.Count) failed=" + $failed.Count)
  $failed | ForEach-Object { Write-Output ($_.name + ' expected: ' + (($_.expected | Out-String).Trim()) + ' actual: ' + (($_.actual | Out-String).Trim())) }
  exit 1
}
Write-Output "PASS giga-jenkins-preparation executed=$($results.Count) failed=0"
exit 0
