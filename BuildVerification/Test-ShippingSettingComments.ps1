# Exercises the actual staging parser functions without executing staging, verification or any child subject.
param([string]$EvidencePath = '')
$ErrorActionPreference = 'Stop'
$expectedCases = 0
$subject = Join-Path $PSScriptRoot 'Stage-ShippingFolders.ps1'
$tokens = $null; $parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($subject, [ref]$tokens, [ref]$parseErrors)
if (@($parseErrors).Count) { throw 'staging source does not parse' }
foreach ($name in 'Get-FixtureSettings', 'Eval-Need', 'Get-RuntimeModes', 'Get-MethodStatements', 'Get-ReadRow', 'Get-MethodRows', 'Get-EntrySettings', 'Assert-NoSettingRead', 'Get-ProveMode', 'Read-ProveResourceProfile', 'Get-ProveCases', 'Assert-ProveArrangement', 'Job-Ended', 'Test-CaseOutcome') {
  $functions = @($ast.FindAll({ param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $name }, $true))
  if ($functions.Count -ne 1) { throw "expected exactly one actual staging $name" }
  . ([scriptblock]::Create($functions[0].Extent.Text))
}
$repository = Split-Path $PSScriptRoot -Parent
$mark = [string][char]0x25C6
$reason = [string][char]0x25C7
function Spec([string]$Text) { return '//' + $mark + $Text }

$script:results = @()
function Record([string]$Name, [bool]$Passed, $Expected, $Actual) { $script:results += [pscustomobject]@{ name = $Name; passed = $Passed; expected = $Expected; actual = $Actual } }

# Fixture settings: the marked form only.
function Row([string]$Setting, [string]$Meaning) { return [pscustomobject]@{ setting = $Setting; meaning = $Meaning } }
function Check([string]$Name, [string[]]$Lines, [hashtable]$Names, [object[]]$Expected) {
  $actual = @(Get-FixtureSettings $Lines $Names)
  $passed = $actual.Count -eq $Expected.Count
  for ($i = 0; $passed -and $i -lt $Expected.Count; $i++) {
    $passed = $actual[$i].setting -ceq $Expected[$i].setting -and $actual[$i].meaning -ceq $Expected[$i].meaning
  }
  Record $Name $passed $Expected $actual
}
$names = @{ MEGA_A = 'A'; MEGA_B = 'B' }
Check 'PeriodDoesNotEndAnAdjacentContinuation' @((Spec ' MEGA_A: First sentence.'), (Spec '     Second sentence.')) $names @((Row 'MEGA_A' 'First sentence. Second sentence.'))
$omega = [string][char]0x03A9
Check 'ExistingUnpunctuatedContinuationKeepsUnicode' @((Spec ' MEGA_A: First'), (Spec ('     ' + $omega + ' continuation'))) $names @((Row 'MEGA_A' ('First ' + $omega + ' continuation')))
Check 'CodeEndsTheCommentBlock' @((Spec ' MEGA_A: First'), 'public const int value = 1;', (Spec '     Unrelated prose')) $names @((Row 'MEGA_A' 'First'))
Check 'UnknownNamedSettingEndsTheCommentBlock' @((Spec ' MEGA_A: First'), (Spec ' MEGA_UNKNOWN: Another setting'), (Spec '     Its continuation')) $names @((Row 'MEGA_A' 'First'))
Check 'NextKnownSettingOwnsItsContinuation' @((Spec ' MEGA_A: First'), (Spec ' MEGA_B: Second.'), (Spec '     Its continuation.')) $names @((Row 'MEGA_A' 'First'), (Row 'MEGA_B' 'Second. Its continuation.'))
Check 'HangingContinuationJoinsItsIndentedSetting' @(('        ' + (Spec '    MEGA_A: First and')), ('        ' + (Spec '      hanging.'))) $names @((Row 'MEGA_A' 'First and hanging.'))
Check 'UnmarkedSettingIsNotRead' @('//     MEGA_A: First', '//       Its continuation') $names @()
Check 'UnmarkedContinuationEndsTheBlock' @((Spec '    MEGA_A: First'), '//       Unmarked prose') $names @((Row 'MEGA_A' 'First'))
Check 'RationaleMarkedSettingIsNotRead' @(('//' + $reason + '    MEGA_A: First')) $names @()

$fixture = Join-Path $repository 'ProductionRealization\TestRunnerIntegration\Exposes_FitSharpFixture\Component.Entry___FitSharpFixture.cs'
$fixtureLines = [IO.File]::ReadAllLines($fixture)
$fixtureNames = @{}
foreach ($line in $fixtureLines) { if ($line -match 'const string (\w+) = "(MEGA_\w+)"') { $fixtureNames[$matches[2]] = $matches[1] } }
#   Six rows: the host image is no longer a setting at all, because the fixture derives it from the package
#   it was loaded from (Component.Mechanism___FixtureDeployment.cs).
$expectedFixture = @(
  (Row 'MEGA_CHANNEL_MAX_FRAME_BYTES' 'the channel frame bound the host also reads, 1 to 65536.'),
  (Row 'MEGA_FIXTURE_START_TIMEOUT_MS' 'StartRuntimeRequest.Budget.'),
  (Row 'MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS' 'ScriptActivateRequest.Budget.'),
  (Row 'MEGA_FIXTURE_RELEASE_TIMEOUT_MS' 'the one release bound, ScriptActivateRequest.ReleaseBudget and ScriptEndRequest.Budget.'),
  (Row 'MEGA_FIXTURE_ROW_TIMEOUT_MS' 'ScriptRowRequest.Budget.'),
  (Row 'MEGA_FIXTURE_RETIRE_TIMEOUT_MS' 'ScriptRetireRequest.Budget.')
)
Check 'CurrentFixtureRetainsAllSixLiteralDescriptions' $fixtureLines $fixtureNames $expectedFixture

# Entry settings: synthetic sources in the CURRENT merged shape (ReadDeployment alone; no separate ReadResources,
# no Need enum, no four-arg reader helpers). Letters give Live, SharedWorker, Recovery, Review and FinalWait in
# order: R required, O not required (the current source attempts every setting in every mode; there is no
# Ignored/skipped column any more - see RuntimeCommandEntry's own ReadDeployment doc comment).
$modes = @('Live', 'SharedWorker', 'Recovery', 'Review', 'FinalWait')
$standardBools = @(
  'bool live = mode == RuntimeMode.Live;',
  'bool recovery = mode == RuntimeMode.Recovery;',
  'bool sharedWorker = mode == RuntimeMode.SharedWorker;',
  'bool producing = live || recovery || sharedWorker;',
  'bool review = mode == RuntimeMode.Review;',
  'bool finalWait = mode == RuntimeMode.FinalWait;',
  'bool reviewOrWait = review || finalWait;'
)
function MiniEntry([string[]]$Reads, [string[]]$Bools = $standardBools,
  [string]$RunCall = '            try { deployment = ReadDeployment(invocation.Mode, paths); }', [string[]]$Extra = @(),
  [string]$RequirePositiveSignature = '        private static long RequirePositive(string settingName, bool required)',
  [string]$SecondEnvironmentLine = '            string raw = Environment.GetEnvironmentVariable(settingName);') {
  return @(
    '        internal static int Run(string[] arguments, TimeProvider time)', '        {',
    $RunCall, '        }',
    '        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, IStartupPaths paths)', '        {') +
  @($Bools | ForEach-Object { '            ' + $_ }) + @($Reads) +
  @('            return new RuntimeDeployment(dataRoot);', '        }',
    '        private static string RequireCommonApplicationData(IStartupPaths paths)',
    '        private static string RequirePath(IStartupPaths paths, string settingName, bool directory, bool required)',
    '            string raw = Environment.GetEnvironmentVariable(settingName);',
    $RequirePositiveSignature,
    '        private static int RequirePositiveInt32(string settingName, bool required)',
    '        private static long ReadOptionalPositive(string settingName)',
    $SecondEnvironmentLine,
    '        private static TimeSpan RequireMilliseconds(string settingName, bool required)') + @($Extra)
}
function Letters($Row, [string[]]$Columns) {
  return (($Columns | ForEach-Object { $v = $Row.$_; if ($v -ceq 'Required') { 'R' } elseif ($v -ceq 'Optional') { 'O' } elseif ($v -ceq 'Ignored') { '-' } else { "?$v?" } }) -join '')
}
function RowsText([object[]]$Rows, [string[]]$Columns) { return @($Rows | ForEach-Object { $_.setting + ' ' + $_.kind + ' ' + (Letters $_ $Columns) + ' ' + $_.note }) }
function CheckRows([string]$Name, [string[]]$Lines, [hashtable]$Settings, [string[]]$Expected, [string[]]$Columns = $modes) {
  try { $actual = @(RowsText @(Get-EntrySettings $Lines $Settings $Columns) $Columns) } catch { $actual = @('THREW ' + $_.Exception.Message) }
  Record $Name (($actual -join "`n") -ceq ($Expected -join "`n")) $Expected $actual
}
function CheckThrows([string]$Name, [scriptblock]$Call, [string]$Message) {
  $thrown = ''
  try { $null = & $Call } catch { $thrown = $_.Exception.Message }
  Record $Name ($thrown -clike "*$Message*") $Message $thrown
}
function CheckRefused([string]$Name, [string[]]$Lines, [hashtable]$Settings, [string]$Message) {
  $thrown = ''
  try { $null = Get-EntrySettings $Lines $Settings $modes } catch { $thrown = $_.Exception.Message }
  Record $Name ($thrown -clike "*$Message*") $Message $thrown
}
$one = @{ ASetting = 'MEGA_A' }
$two = @{ ASetting = 'MEGA_A'; BSetting = 'MEGA_B' }
$readA = '            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, live);'

CheckRows 'EveryKindIsRowedWithItsSourceNote' (MiniEntry @(
    '            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, true);',
    '            TimeSpan b = RequireMilliseconds(RuntimeDeployment.BSetting, producing);',
    '            int c = RequirePositiveInt32(RuntimeDeployment.CSetting, live);',
    '            long d = RequirePositive(RuntimeDeployment.DSetting, reviewOrWait);',
    '            long e = ReadOptionalPositive(RuntimeDeployment.ESetting);')) @{ ASetting = 'MEGA_A'; BSetting = 'MEGA_B'; CSetting = 'MEGA_C'; DSetting = 'MEGA_D'; ESetting = 'MEGA_E' } @(
  'MEGA_A Path RRRRR existing local physical path', 'MEGA_B Budget RRROO positive decimal milliseconds',
  'MEGA_C Count ROOOO positive decimal', 'MEGA_D Bytes OOORR positive decimal bytes', 'MEGA_E Bytes OOOOO positive decimal bytes')
# Two reads bound to two different, non-standard condition names: each follows its own declared truth table, not a
# shared law (a single fixed mapping would give MEGA_A and MEGA_B the same columns; they differ here).
CheckRows 'EachReadFollowsItsOwnDeclaredConditionName' (MiniEntry @(
    '            TimeSpan a = RequireMilliseconds(RuntimeDeployment.ASetting, onlyReview);',
    '            long b = RequirePositive(RuntimeDeployment.BSetting, liveOrRecovery);') @(
    'bool onlyReview = mode == RuntimeMode.Review;', 'bool liveOrRecovery = mode == RuntimeMode.Live || mode == RuntimeMode.Recovery;')) $two @(
  'MEGA_A Budget OOORO positive decimal milliseconds', 'MEGA_B Bytes ROROO positive decimal bytes')
CheckRows 'ConditionFollowsInlineModeEquality' (MiniEntry @(
    '            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, mode == RuntimeMode.Recovery);')) $one @('MEGA_A Count OOROO positive decimal')
CheckRows 'ModesFollowTheEnum' (MiniEntry @(
    '            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, mode == RuntimeMode.Extra);')) $one @('MEGA_A Count OR positive decimal') -Columns @(Get-RuntimeModes @('    internal enum RuntimeMode { Live, Extra }'))
CheckRefused 'OmittedSettingIsRefused' (MiniEntry @($readA)) $two 'generated 1 Entry settings but RuntimeDeployment names 2'
CheckRefused 'DuplicateReadIsRefused' (MiniEntry @($readA, '            int b = RequirePositiveInt32(RuntimeDeployment.ASetting, live);')) $two 'reads more than once: MEGA_A'
CheckRefused 'ReadOfAnUnnamedConstantIsRefused' (MiniEntry @($readA)) @{ BSetting = 'MEGA_B' } 'reads ASetting, which RuntimeDeployment does not name'
CheckRefused 'UnrecognisedReaderIsRefused' (MiniEntry @('            int a = Probe(RuntimeDeployment.ASetting, live, ref refusal);')) $one 'unrecognised setting read: Probe('
CheckRefused 'ReadInsideAnIfIsRefused' (MiniEntry @('            if (live) { int a = RequirePositiveInt32(RuntimeDeployment.ASetting, true); }')) $one 'unrecognised statement among setting reads: if (live)'
CheckRefused 'NestedConditionalArgumentIsRefused' (MiniEntry @('            long a = producing ? RequirePositive(RuntimeDeployment.ASetting, true) : 0;')) $one 'unrecognised statement among setting reads: long a = producing ?'
CheckRefused 'UnsupportedConditionIsRefused' (MiniEntry @('            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, live && sharedWorker);')) $one 'unsupported condition: live && sharedWorker'
CheckRefused 'UnboundConditionNameIsRefused' (MiniEntry @('            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, elsewhere);')) $one 'unknown token elsewhere'
CheckRefused 'DirectEnvironmentReadIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            string other = Environment.GetEnvironmentVariable("MEGA_OTHER");')) $one 'other than through its reader helpers'
CheckRefused 'ReaderWithALiteralNameIsRefused' (MiniEntry @('            int other = RequirePositiveInt32("MEGA_OTHER", true);', $readA)) $one 'unrecognised setting read'
CheckRefused 'ReadOutsideReadDeploymentIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            int other = RequirePositiveInt32(RuntimeDeployment.ASetting, true);')) $one 'a setting is read outside ReadDeployment'
CheckRefused 'ChangedReaderSignatureIsRefused' (MiniEntry @($readA) -RequirePositiveSignature '        private static long RequirePositive(string settingName, Need need)') $one 'no longer declares RequirePositive'
CheckRefused 'AssignmentAmongReadsIsRefused' (MiniEntry @('            review = review || finalWait;', $readA)) $one 'unrecognised statement among setting reads: review = review || finalWait'
CheckRefused 'EarlyReturnAmongReadsIsRefused' (MiniEntry @($readA, '            if (mode == RuntimeMode.Review) return null;', '            long b = RequirePositive(RuntimeDeployment.BSetting, true);')) $two 'unrecognised statement among setting reads: if (mode'
CheckRefused 'StringLiteralFakeReadIsRefused' (MiniEntry @('            string a = null; Report("; string b = RequirePath(paths, RuntimeDeployment.ASetting, true, true); ");')) $one 'unrecognised statement among setting reads: string a = null'
CheckRefused 'LocalHelperEnvironmentReadIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('        private static string Raw(string setting) { return Environment.GetEnvironmentVariable(setting); }')) $one 'other than through its reader helpers'
CheckRefused 'PluralEnvironmentReadIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            var all = Environment.GetEnvironmentVariables();')) $one 'other than through its reader helpers'
CheckRefused 'ReplacedHelperEnvironmentReadIsRefused' (MiniEntry @($readA) -SecondEnvironmentLine '            string raw = Environment.GetEnvironmentVariable("MEGA_OTHER");') $one 'other than through its reader helpers'
CheckRefused 'TrailingConditionTokensAreRefused' (MiniEntry @('            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, live == false);')) $one 'unsupported condition: live == false'
CheckRefused 'NegatedConditionIsRefused' (MiniEntry @('            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, !live);')) $one 'unsupported condition: !live'
CheckRefused 'SecondReadDeploymentCallIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            var other = ReadDeployment(RuntimeMode.Live, paths);')) $one 'its one ReadDeployment(invocation.Mode, paths) call'
CheckRefused 'ConditionalReadDeploymentCallIsRefused' (MiniEntry @($readA) $standardBools '            if (mode == RuntimeMode.Live) deployment = ReadDeployment(invocation.Mode, paths);') $one 'its one ReadDeployment(invocation.Mode, paths) call'
CheckRefused 'OneSettingUnderTwoConstantsIsRefused' (MiniEntry @($readA, '            long b = RequirePositive(RuntimeDeployment.BSetting, live);')) @{ ASetting = 'MEGA_A'; BSetting = 'MEGA_A' } 'names one setting under two constants'
CheckThrows 'MultiLineEnumIsRefused' { Get-RuntimeModes @('    internal enum RuntimeMode', '    {', '        Live, Review', '    }') } 'does not declare RuntimeMode in its one-line form'
CheckRefused 'MethodOverloadIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, int other)')) $one 'does not declare one RuntimeDeployment ReadDeployment'
$changedClose = @(MiniEntry @($readA) | ForEach-Object { if ($_ -ceq '        }') { '         }' } else { $_ } })
CheckRefused 'ChangedClosingIndentIsRefused' $changedClose $one 'has no end of RuntimeDeployment ReadDeployment'

# Statements that are not reads, reads beyond ReadDeployment's one method, and the remaining fail-closed branches.
CheckThrows 'PartEnvironmentReadIsRefused' { Assert-NoSettingRead 'Part.cs' @('            string a = Environment.GetEnvironmentVariable("MEGA_OTHER");') } 'Part.cs reads a setting outside'
CheckThrows 'PartReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            long a = RequirePositive(RuntimeDeployment.ASetting, true);') } 'Part.cs reads a setting outside'
CheckThrows 'PartNextLineReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            long a = RequirePositive(', '                RuntimeDeployment.ASetting, true);') } 'Part.cs reads a setting outside'
CheckThrows 'PartReadDeploymentCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            var a = ReadDeployment(mode, paths);') } 'Part.cs reads a setting outside'
CheckThrows 'PartLiteralNameReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            long a = RequirePositive("MEGA_OTHER", true);') } 'Part.cs reads a setting outside'
CheckThrows 'PartQualifiedReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            long a = RuntimeCommandEntry.RequirePositive("MEGA_OTHER", true);') } 'Part.cs reads a setting outside'
CheckThrows 'PartPluralEnvironmentReadIsRefused' { Assert-NoSettingRead 'Part.cs' @('            var a = Environment.GetEnvironmentVariables();') } 'Part.cs reads a setting outside'
$partThrown = ''
try { Assert-NoSettingRead 'Part.cs' @('    // RequirePath(paths, RuntimeDeployment.ASetting, true, true) is read by the Entry.', '            return RuntimeDeployment.ASetting + " is missing";') } catch { $partThrown = $_.Exception.Message }
Record 'PartCommentAndMessageAreNotReads' ($partThrown -ceq '') '' $partThrown
$partFolder = Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands'
$partThrown = ''; $partCount = 0
foreach ($part in @(Get-ChildItem -LiteralPath $partFolder -Filter '*.cs' -File)) {
  if ($part.Name -ceq 'Component.Entry___RuntimeCommandEntry.cs') { continue }
  $partCount++
  try { Assert-NoSettingRead $part.Name ([IO.File]::ReadAllLines($part.FullName)) } catch { $partThrown = $_.Exception.Message }
}
Record 'CurrentPartsHoldNoSettingRead' ($partCount -gt 0 -and $partThrown -ceq '') 'no read' ("$partCount parts; " + $partThrown)

# The current source: every named setting once, with sampled rows written here independently of the generator.
$deployLines = [IO.File]::ReadAllLines((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Value.Data___RuntimeDeployment.cs'))
$entryLines = [IO.File]::ReadAllLines((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Entry___RuntimeCommandEntry.cs'))
$sourceNames = @{}
foreach ($line in $deployLines) { if ($line -match 'const string (\w+Setting) = "(MEGA_\w+)"') { $sourceNames[$matches[1]] = $matches[2] } }
$sourceModes = @(Get-RuntimeModes $deployLines)
$sourceRows = @(Get-EntrySettings $entryLines $sourceNames $sourceModes)
$expectedSet = @($sourceNames.Values | Sort-Object) -join ' '
$actualSet = @($sourceRows | ForEach-Object { $_.setting } | Sort-Object) -join ' '
#   23 named settings: the runtime image is no longer one of them, because a worker runs the Entry's own image.
Record 'CurrentSourceRowsEveryNamedSettingOnce' ($sourceNames.Count -eq 23 -and $actualSet -ceq $expectedSet) $sourceNames.Count $sourceRows.Count
$sampleByConstant = @{
  DataRootSetting = 'Path RRRRR existing local physical path'
  PublicationRootSetting = 'Path RRROO existing local physical path'
  RetirementBudgetSetting = 'Budget RRRRR positive decimal milliseconds'
  ReconciliationBudgetSetting = 'Budget OROOO positive decimal milliseconds'
  ReadBudgetSetting = 'Budget OOORO positive decimal milliseconds'
  OutputBudgetSetting = 'Budget OOORR positive decimal milliseconds'
  MaximumFrameBytesSetting = 'Count ROOOO positive decimal'
  MaximumRowBytesSetting = 'Bytes RRRRR positive decimal bytes'
  DispatchWindowItemsSetting = 'Count OROOO positive decimal'
  ReviewMaximumFoldEntriesSetting = 'Bytes OOOOO positive decimal bytes'
  ReviewMaximumConcurrentReadsSetting = 'Count OOORR positive decimal'
  OutputBufferBytesSetting = 'Count OOORR positive decimal'
  MaximumOutputBytesSetting = 'Bytes OOORR positive decimal bytes'
}
$rowByName = @{}
foreach ($row in $sourceRows) { $rowByName[$row.setting] = $row.kind + ' ' + (Letters $row $sourceModes) + ' ' + $row.note }
$wrongSamples = @($sampleByConstant.Keys | Where-Object { $rowByName[$sourceNames[$_]] -cne $sampleByConstant[$_] } | ForEach-Object { $_ + ': ' + $rowByName[$sourceNames[$_]] })
Record 'CurrentSourceSampledRowsMatchTheirReads' ($wrongSamples.Count -eq 0) $sampleByConstant $wrongSamples
Record 'CurrentSourceModesAreTheFiveDeclared' (($sourceModes -join ' ') -ceq ($modes -join ' ')) $modes $sourceModes

# -Prove configuration: the real profile and the real source rows, then each refusal. Nothing launches; no -Prove runs.
$profileName = 'managed-review-small-v1'
$resource = Read-ProveResourceProfile ([IO.File]::ReadAllText((Join-Path $PSScriptRoot "LaunchProfiles\$profileName.json"))) $profileName
function ProveCases($Resources, [string]$Pub = 'C:\p\pub') { return @(Get-ProveCases 'C:\p\x.exe' 'C:\p\data' $Pub 'C:\p\s' 'C:\p\s\r.txt' 'C:\p\s\e.json' $Resources) }
$realThrown = ''; $realCases = @()
try { $realCases = @(ProveCases $resource.resources); Assert-ProveArrangement $realCases $sourceRows $resource.resources $resource.publicationRootMaximum } catch { $realThrown = $_.Exception.Message }
Record 'ProveRealArrangementsAreComplete' ($realCases.Count -eq 11 -and $realThrown -ceq '') 'eleven complete arrangements' ("$($realCases.Count) cases; " + $realThrown)
function ProveRow([string]$Setting, [string]$Live, [string]$Review) { return [pscustomobject]@{ setting = $Setting; Live = $Live; SharedWorker = $Live; Recovery = $Live; Review = $Review; FinalWait = 'Ignored' } }
$proveRows = @((ProveRow 'MEGA_A' 'Required' 'Required'), (ProveRow 'MEGA_B' 'Required' 'Ignored'))
function ProveCase([object[]]$Arguments, $Held, [string]$Text = 't', $Omits = $null) { return ,@(,@('c', $Arguments, $Held, @(2), $Text, $null, $Omits)) }
CheckThrows 'ProveMissingKeyInPositiveCaseIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{ MEGA_A = '1' })) $proveRows @{} 46 } 'lacks MEGA_B for Live'
CheckThrows 'ProveOmitAllCaseHoldingAKeyIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{ MEGA_A = '1' } 'MEGA_A is missing' 'all')) $proveRows @{} 46 } 'names every setting omitted'
CheckThrows 'ProveOmitAllRefusesOnItsFirstRequiredRead' { Assert-ProveArrangement @((ProveCase @('x') @{} 'MEGA_B is missing' 'all')) $proveRows @{} 46 } 'so it refuses on MEGA_A'
CheckThrows 'ProveCaseBeforeAnyReadHoldingASettingIsRefused' { Assert-ProveArrangement @((ProveCase @() @{ MEGA_A = '1' })) $proveRows @{} 46 } 'refuses before any read but holds settings'
CheckThrows 'ProveModeWithoutARequiredRowIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{})) @() @{} 46 } 'has no Required row for Live'
$modeSource = ([IO.File]::ReadAllText((Join-Path $repository 'ProductionRealization\TestExecution\Settles_ExecutionObligations\Value.Data___WorkerLaunchTerms.cs'))) + "`n" +
  ([IO.File]::ReadAllText((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Computation___RuntimeArguments.cs')))
$modeConstants = @('SharedWorkerMode = "--mega-shared-worker"', 'RecoverFlag = "--mega-recover"', 'ReviewFlag = "--mega-review"', 'FinalWaitFlag = "--mega-final-wait"')
$modeAnswers = @((Get-ProveMode @()), (Get-ProveMode @('--mega-bogus')), (Get-ProveMode @('x')), (Get-ProveMode @('--mega-shared-worker')), (Get-ProveMode @('--mega-recover')), (Get-ProveMode @('--mega-review')), (Get-ProveMode @('--mega-final-wait')))
$modesExpected = @($null, $null, 'Live', 'SharedWorker', 'Recovery', 'Review', 'FinalWait')
$modeSame = $true; for ($i = 0; $i -lt 7; $i++) { if ($modeAnswers[$i] -cne $modesExpected[$i]) { $modeSame = $false } }
Record 'ProveModeFollowsTheEntryArguments' ($modeSame -and @($modeConstants | Where-Object { -not $modeSource.Contains($_) }).Count -eq 0) ($modesExpected -join ',') ($modeAnswers -join ',')
function ProfileText([string]$Schema = 'mega.runtime-launch-profile', [string]$Version = '1', [string]$Name = 'n', [string]$Value = '"1"') { return '{"schema":"' + $Schema + '","version":' + $Version + ',"name":"' + $Name + '","scope":"s","environment":{"MEGA_A":' + $Value + '},"basis":{"publication_root_max_characters":46}}' }
function ProfileRefusal([string]$Text) { try { $null = Read-ProveResourceProfile $Text 'n'; return '' } catch { return $_.Exception.Message } }
$identityAnswers = @((ProfileRefusal (ProfileText -Schema 'other')), (ProfileRefusal (ProfileText -Version '2')), (ProfileRefusal (ProfileText -Name 'other')))
$acceptedProfile = Read-ProveResourceProfile (ProfileText) 'n'
Record 'ProveProfileWrongIdentityIsRefused' (@($identityAnswers | Where-Object { $_ -clike '*is not the resource profile n*' }).Count -eq 3 -and $acceptedProfile.name -ceq 'n' -and $acceptedProfile.scope -ceq 's' -and $acceptedProfile.publicationRootMaximum -eq 46) 'schema, version and name refused; the identity kept verbatim' ($identityAnswers -join ' | ')
$malformedAnswers = @('"0"', '"-5"', '"+5"', '"x"', '""', '" 7"', '"1e3"', '"9223372036854775808"', '7' | ForEach-Object { ProfileRefusal (ProfileText -Value $_) })
Record 'ProveProfileMalformedValueIsRefused' (@($malformedAnswers | Where-Object { $_ -clike '*holds a malformed MEGA_A*' }).Count -eq 9) 'nine malformed values refused' ($malformedAnswers -join ' | ')
$unreadAnswer = ''; try { Assert-ProveArrangement @() $proveRows @{ MEGA_Z = '1' } 46 } catch { $unreadAnswer = $_.Exception.Message }
$namedAnswer = ''; try { $null = ProveCases @{ MEGA_DATA_ROOT = '1' } } catch { $namedAnswer = $_.Exception.Message }
Record 'ProveProfileUnreadOrNamedSettingIsRefused' ($unreadAnswer -clike '*holds MEGA_Z, which no Entry row reads*' -and $namedAnswer -ne '') 'both refused' ($unreadAnswer + ' | ' + $namedAnswer)
# The publication-root character budget is now purely a property of the resource profile (basis.publication_root_max_characters):
# the former cross-check against a Publications.MaxLength source constant is retired along with that constant (see census);
# this keeps the independent literal expectation and the real behavioural enforcement by Assert-ProveArrangement.
$atBudget = 'C:\' + ('p' * 43)
function BudgetAnswer([object[]]$Arguments, [string]$Root) { try { Assert-ProveArrangement @((ProveCase $Arguments @{ MEGA_A = '1'; MEGA_B = '1'; MEGA_PUBLICATION_ROOT = $Root })) $proveRows @{} 46; return '' } catch { return $_.Exception.Message } }
$budgetAnswers = @((BudgetAnswer @('x') $atBudget), (BudgetAnswer @('x') ($atBudget + 'p')), (BudgetAnswer @('--mega-review') ($atBudget + 'p')), (BudgetAnswer @('--mega-shared-worker') ($atBudget + 'p')), (BudgetAnswer @('--mega-recover') ($atBudget + 'p')))
Record 'ProvePublicationBudgetIsTheProfiles' ($resource.publicationRootMaximum -eq 46 -and $atBudget.Length -eq 46 -and $budgetAnswers[0] -ceq '' -and $budgetAnswers[1] -clike '*over the budget of 46*' -and $budgetAnswers[2] -ceq '' -and $budgetAnswers[3] -clike '*over the budget of 46*' -and $budgetAnswers[4] -clike '*over the budget of 46*') 'profile budget 46' ("profile $($resource.publicationRootMaximum); " + ($budgetAnswers -join ' | '))
$proveBlock = @($ast.EndBlock.Statements | Where-Object { $_.Extent.Text.StartsWith('if ($Prove) {') })
$proveText = if ($proveBlock.Count -eq 1) { $proveBlock[0].Extent.Text } else { '' }
$proveOrder = @('$profilePath = Join-Path $PSScriptRoot ''LaunchProfiles\managed-review-small-v1.json''', 'Read-ProveResourceProfile ([IO.File]::ReadAllText($profilePath)) ''managed-review-small-v1''', 'catch { Fail (''-Prove: '' + $_.Exception.Message', '$cases = @(Get-ProveCases $exe $data $pub $scratch $report $settingsFile $resource.resources)', 'Assert-ProveArrangement $cases @($m.settings.entry) $resource.resources $resource.publicationRootMaximum', 'catch { $configurationProblem = $_.Exception.Message }', 'resourceProfile = [ordered]@{ name = $resource.name; sha256 = (Get-Sha $profilePath); scope = $resource.scope }', 'configurationComplete = ($null -eq $configurationProblem)', 'configurationProblem = $configurationProblem', 'if ($null -ne $configurationProblem) { Save-JobEvidence $json $record; Fail ', 'foreach ($case in $cases) {', 'RunWithEnvironment(')
$proveAt = -1; $proveOut = @()
foreach ($step in $proveOrder) { $found = $proveText.IndexOf($step, [StringComparison]::Ordinal); if ($found -le $proveAt) { $proveOut += $step } else { $proveAt = $found } }
Record 'ProveBlockTextOrdersTheCheckBeforeTheLaunch' ($proveText -cne '' -and $proveOut.Count -eq 0) 'text order only; the block is unexecuted' ($proveOut -join ' | ')

# Test-CaseOutcome: the real per-case outcome predicate -Prove actually runs, exercised here against synthetic
# Job accounting only (no child process). A case's Case[3] is its own accepted-exit list (0 means a positive case).
function OutcomeJob([int]$ExitCode, [hashtable]$Overrides = @{}) {
  $instant = [DateTime]::new(2026, 1, 1, 0, 0, 0, [DateTimeKind]::Utc)
  $j = [ordered]@{
    NormalCompletion = $true; RootExitEstablished = $true; ExitCode = $ExitCode; TimedOut = $false
    ChildPid = 100; ChildCreatedUtc = $instant; ChildExitedUtc = $instant
    TotalProcesses = 1; AccountedActive = 0; LiveMembers = 0; Members = @()
    ForcedCleanup = $false; CleanupConfirmed = $true; MembershipChanged = $false
    Unestablished = $null; ElapsedMs = 10; LauncherConsoleAttached = $true; SingleProcess = $true
  }
  foreach ($k in $Overrides.Keys) { $j[$k] = $Overrides[$k] }
  return [pscustomobject]$j
}
function OutcomeCase([object[]]$AcceptedExit, [object[]]$MustContain = @(), [string]$MustExist = $null) {
  return @('outcome-case', @(), @{}, $AcceptedExit, $MustContain, $MustExist)
}
Record 'CaseOutcomeAcceptsAMatchingPositiveCase' (Test-CaseOutcome (OutcomeCase @(0) @('ready')) (OutcomeJob 0) 'all ready now') $true $null
Record 'CaseOutcomeGlobalAlwaysTwoFailsAPositiveCase' (-not (Test-CaseOutcome (OutcomeCase @(0) @('ready')) (OutcomeJob 2) 'ready')) $false $null
Record 'CaseOutcomeMissingPositiveContentFails' (-not (Test-CaseOutcome (OutcomeCase @(0) @('ready')) (OutcomeJob 0) 'not what was promised')) $false $null
$missingOutcomeFile = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N') + '.missing')
Record 'CaseOutcomeMissingReportFileFails' (-not (Test-CaseOutcome (OutcomeCase @(0) @() $missingOutcomeFile) (OutcomeJob 0) '')) $false $null
Record 'CaseOutcomeWrongNonzeroExitFailsARefusal' (-not (Test-CaseOutcome (OutcomeCase @(2)) (OutcomeJob 3) '')) $false $null
Record 'CaseOutcomeForcedCleanupNeverCountsAsEnded' (-not (Test-CaseOutcome (OutcomeCase @(2)) (OutcomeJob 2 @{ ForcedCleanup = $true }) '')) $false $null
Record 'CaseOutcomeRefusalNeverChecksText' (Test-CaseOutcome (OutcomeCase @(2) @('never printed')) (OutcomeJob 2) '') $true $null

# Final wait publishes its verified result to the requested file, not stdout. Use a private temporary file;
# console text cannot rescue a wrong report, and an existing empty report cannot satisfy the content claim.
$outcomeReport = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N') + '.report')
try {
  [IO.File]::WriteAllText($outcomeReport, "exit: Ready (0)`nselected: 0`n")
  $reportCase = OutcomeCase @(0) @('Ready (0)', 'selected: 0') $outcomeReport
  Record 'CaseOutcomeReadsDeclaredReportInsteadOfConsole' (Test-CaseOutcome $reportCase (OutcomeJob 0) '') $true $null
  [IO.File]::WriteAllText($outcomeReport, 'wrong report')
  Record 'CaseOutcomeConsoleCannotRescueWrongReport' (-not (Test-CaseOutcome $reportCase (OutcomeJob 0) "Ready (0)`nselected: 0")) $false $null
  [IO.File]::WriteAllText($outcomeReport, '')
  Record 'CaseOutcomeEmptyReportFails' (-not (Test-CaseOutcome $reportCase (OutcomeJob 0) '')) $false $null
}
finally { if ([IO.File]::Exists($outcomeReport)) { [IO.File]::Delete($outcomeReport) } }

$failed = @($results | Where-Object { -not $_.passed })
$expectedCases = $results.Count
$record = [ordered]@{
  schema = 'shipping-setting-comment-control/v3'; atUtc = [DateTime]::UtcNow.ToString('o')
  subject = $subject; subjectSha256 = (Get-FileHash -LiteralPath $subject -Algorithm SHA256).Hash.ToLowerInvariant()
  control = $PSCommandPath; controlSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()
  fixture = $fixture; fixtureSha256 = (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash.ToLowerInvariant()
  profileSha256 = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot "LaunchProfiles\$profileName.json") -Algorithm SHA256).Hash.ToLowerInvariant()
  powershell = $PSVersionTable.PSVersion.ToString(); expected = $expectedCases; executed = $results.Count; failed = $failed.Count; results = $results
  scope = 'Actual local parser function ASTs only, over synthetic sources and the current source text. Full staging/prove/verify and source initializers were not invoked; no child subject, install or environment mutation.'
}
if ($EvidencePath) {
  if (Test-Path -LiteralPath $EvidencePath) { throw 'control evidence already exists' }
  [IO.File]::WriteAllText($EvidencePath, ($record | ConvertTo-Json -Depth 8), [Text.UTF8Encoding]::new($false))
}
if ($results.Count -ne $expectedCases) { throw "control case membership differs: expected $expectedCases, executed $($results.Count)" }
if ($failed.Count) {
  Write-Output ("FAIL shipping-setting-comments expected=$expectedCases executed=$($results.Count) failed=" + $failed.Count)
  $failed | ForEach-Object { Write-Output ($_.name + ' expected: ' + (($_.expected | Out-String).Trim()) + ' actual: ' + (($_.actual | Out-String).Trim())) }
  exit 1
}
Write-Output "PASS shipping-setting-comments expected=$expectedCases executed=$($results.Count) failed=0"
exit 0
