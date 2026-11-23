# Scope: Check the native result publisher's identity gate and its bound or unavailable output.
param([Parameter(Mandatory = $true)][string]$Folder)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Build-Provenance.ps1')
. (Join-Path $PSScriptRoot 'Native-TestReports.ps1')

$work = Join-Path $Folder ('native-results-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($work)
$assemblyPath = Join-Path $work 'Proof.Tests.dll'
$definitions = Join-Path $work 'test-definitions.xml'
$provenance = Join-Path $work 'provenance.json'
$trxPath = Join-Path $work 'results.trx'
$xmlPath = Join-Path $work 'test-results.xml'
$blockedPath = Join-Path $work 'directory-at-output.xml'
$assemblies = @{ 'Proof.Tests' = $assemblyPath }
[IO.File]::WriteAllText($definitions, '<testsuites sourceVersion="fixture"><testsuite name="Proof.Tests"><testcase classname="Proof.SubjectTest" name="ProducesReceipt" /></testsuite></testsuites>')
[IO.File]::WriteAllText($provenance, '{}')
$codeBase = [Security.SecurityElement]::Escape($assemblyPath)
$trxText = @"
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results><UnitTestResult testId="right" testName="Proof.SubjectTest.ProducesReceipt" outcome="Passed" /></Results>
  <TestDefinitions><UnitTest id="right"><TestMethod codeBase="$codeBase" className="Proof.SubjectTest" name="ProducesReceipt" /></UnitTest></TestDefinitions>
</TestRun>
"@
[IO.File]::WriteAllText($trxPath, $trxText)
[xml]$trx = Get-Content -LiteralPath $trxPath -Raw

# A directory at the destination makes the publish rename fail without changing permissions.
[void][IO.Directory]::CreateDirectory($blockedPath)
$blocked = Write-MegaNativeTestReport $trx $work $trxPath $blockedPath 'proof' $assemblies
if ($null -ne $blocked.export -or [string]::IsNullOrWhiteSpace($blocked.failure) -or
    -not [IO.Directory]::Exists($blockedPath) -or @(Get-ChildItem -LiteralPath $work -File -Filter 'directory-at-output.xml.*').Count -ne 0) {
  throw 'Output failure must return no bound result, preserve the destination, and remove its temporary file'
}

$written = Write-MegaNativeTestReport $trx $work $trxPath $xmlPath 'proof' $assemblies
[xml]$export = Get-Content -LiteralPath $xmlPath -Raw
$entry = $export.testsuites.testsuite.testcase
if ($null -ne $written.failure -or $written.export.cases -ne 1 -or
    $written.export.sha256 -cne (Get-FileHash -LiteralPath $xmlPath -Algorithm SHA256).Hash.ToLowerInvariant() -or
    $written.export.trxSha256 -cne (Get-MegaHash $trxPath) -or
    $written.export.definitionsSha256 -cne (Get-MegaHash $definitions) -or
    $written.export.buildProvenanceSha256 -cne (Get-MegaHash $provenance) -or
    $entry.name -cne 'ProducesReceipt' -or $entry.outcome -cne 'Passed') {
  throw 'Valid result must have exact lineage, a real row and a hash of the complete file'
}

# Keep the expected displayed name while contradicting the compiled identity.
$badPath = Join-Path $work 'wrong-member.trx'
[IO.File]::WriteAllText($badPath, $trxText.Replace('name="ProducesReceipt"', 'name="DifferentMember"'))
[xml]$bad = Get-Content -LiteralPath $badPath -Raw
$refusedPath = Join-Path $work 'wrong-member.xml'
$refused = $null
try { $null = Write-MegaNativeTestReport $bad $work $badPath $refusedPath 'proof' $assemblies }
catch { $refused = $_.Exception.Message }
if ($refused -cne 'TRX method is not a declaration in this verified build' -or
    (Test-Path -LiteralPath $refusedPath) -or
    @(Get-ChildItem -LiteralPath $work -File -Filter 'wrong-member.xml.*').Count -ne 0) {
  throw 'Wrong compiled identity must throw and leave no output despite the expected displayed name'
}
Write-Output "PASS native result output failure, exact published hash, and wrong compiled identity ($work)"
