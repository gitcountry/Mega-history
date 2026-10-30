# Exercises the actual staging parser function without executing staging, verification or any child subject.
param([string]$EvidencePath = '')
$ErrorActionPreference = 'Stop'
$subject = Join-Path $PSScriptRoot 'Stage-ShippingFolders.ps1'
$tokens = $null; $parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($subject, [ref]$tokens, [ref]$parseErrors)
if (@($parseErrors).Count) { throw 'staging source does not parse' }
$functions = @($ast.FindAll({ param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Get-FixtureSettings' }, $true))
if ($functions.Count -ne 1) { throw 'expected exactly one actual staging settings parser' }
. ([scriptblock]::Create($functions[0].Extent.Text))

function Row([string]$Setting, [string]$Meaning) { return [pscustomobject]@{ setting = $Setting; meaning = $Meaning } }
$script:results = @()
function Check([string]$Name, [string[]]$Lines, [hashtable]$Names, [object[]]$Expected) {
  $actual = @(Get-FixtureSettings $Lines $Names)
  $passed = $actual.Count -eq $Expected.Count
  for ($i = 0; $passed -and $i -lt $Expected.Count; $i++) {
    $passed = $actual[$i].setting -ceq $Expected[$i].setting -and $actual[$i].meaning -ceq $Expected[$i].meaning
  }
  $script:results += [pscustomobject]@{ name = $Name; passed = $passed; expected = $Expected; actual = $actual }
}
$names = @{ MEGA_A = 'A'; MEGA_B = 'B' }
Check 'PeriodDoesNotEndAnAdjacentContinuation' @('// MEGA_A: First sentence.', '//     Second sentence.') $names @((Row 'MEGA_A' 'First sentence. Second sentence.'))
$omega = [string][char]0x03A9
Check 'ExistingUnpunctuatedContinuationKeepsUnicode' @('// MEGA_A: First', ('//     ' + $omega + ' continuation')) $names @((Row 'MEGA_A' ('First ' + $omega + ' continuation')))
Check 'CodeEndsTheCommentBlock' @('// MEGA_A: First', 'public const int value = 1;', '//     Unrelated prose') $names @((Row 'MEGA_A' 'First'))
Check 'UnknownNamedSettingEndsTheCommentBlock' @('// MEGA_A: First', '// MEGA_UNKNOWN: Another setting', '//     Its continuation') $names @((Row 'MEGA_A' 'First'))
Check 'NextKnownSettingOwnsItsContinuation' @('// MEGA_A: First', '// MEGA_B: Second.', '//     Its continuation.') $names @((Row 'MEGA_A' 'First'), (Row 'MEGA_B' 'Second. Its continuation.'))

$fixture = Join-Path (Split-Path $PSScriptRoot -Parent) 'ProductionRealization\TestRunnerIntegration\Exposes_FitSharpFixture\Component.Entry___FitSharpFixture.cs'
$fixtureLines = [IO.File]::ReadAllLines($fixture)
$fixtureNames = @{}
foreach ($line in $fixtureLines) { if ($line -match 'const string (\w+) = "(MEGA_\w+)"') { $fixtureNames[$matches[2]] = $matches[1] } }
$expectedFixture = @(
  (Row 'MEGA_RUNTIME_EXECUTABLE' 'the private host image, an absolute drive path (letter, '':'', ''\'', no ''"'').'),
  (Row 'MEGA_CHANNEL_MAX_FRAME_BYTES' 'the channel frame bound the host also reads, 1 to 65536.'),
  (Row 'MEGA_FIXTURE_START_TIMEOUT_MS' 'StartRuntimeRequest.Budget.'),
  (Row 'MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS' 'ScriptActivateRequest.Budget.'),
  (Row 'MEGA_FIXTURE_RELEASE_TIMEOUT_MS' 'the one release bound, ScriptActivateRequest.ReleaseBudget and ScriptEndRequest.Budget.'),
  (Row 'MEGA_FIXTURE_ROW_TIMEOUT_MS' 'ScriptRowRequest.Budget.'),
  (Row 'MEGA_FIXTURE_RETIRE_TIMEOUT_MS' 'ScriptRetireRequest.Budget.')
)
Check 'CurrentFixtureRetainsAllSevenLiteralDescriptions' $fixtureLines $fixtureNames $expectedFixture
$failed = @($results | Where-Object { -not $_.passed })
$record = [ordered]@{
  schema = 'shipping-setting-comment-control/v1'; atUtc = [DateTime]::UtcNow.ToString('o')
  subject = $subject; subjectSha256 = (Get-FileHash -LiteralPath $subject -Algorithm SHA256).Hash.ToLowerInvariant()
  control = $PSCommandPath; controlSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()
  fixture = $fixture; fixtureSha256 = (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash.ToLowerInvariant()
  powershell = $PSVersionTable.PSVersion.ToString(); expected = 6; executed = $results.Count; failed = $failed.Count; results = $results
  scope = 'Actual local parser function AST only. Full staging/prove/verify and source initializers were not invoked; no child subject, install or environment mutation.'
}
if ($EvidencePath) {
  if (Test-Path -LiteralPath $EvidencePath) { throw 'control evidence already exists' }
  [IO.File]::WriteAllText($EvidencePath, ($record | ConvertTo-Json -Depth 8), [Text.UTF8Encoding]::new($false))
}
if ($results.Count -ne 6) { throw 'control case membership differs' }
if ($failed.Count) {
  Write-Output ('FAIL shipping-setting-comments expected=6 executed=6 failed=' + $failed.Count)
  $failed | ForEach-Object { Write-Output $_.name }
  exit 1
}
Write-Output 'PASS shipping-setting-comments expected=6 executed=6 failed=0'
exit 0
