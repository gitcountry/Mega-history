# Exercises the actual staging parser functions without executing staging, verification or any child subject.
param([string]$EvidencePath = '')
$ErrorActionPreference = 'Stop'
$expectedCases = 75
$subject = Join-Path $PSScriptRoot 'Stage-ShippingFolders.ps1'
$tokens = $null; $parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($subject, [ref]$tokens, [ref]$parseErrors)
if (@($parseErrors).Count) { throw 'staging source does not parse' }
foreach ($name in 'Get-FixtureSettings', 'Eval-Need', 'Get-RuntimeModes', 'Get-MethodStatements', 'Split-Arguments', 'Get-ReadRow', 'Get-MethodRows', 'Get-EntrySettings', 'Assert-NoSettingRead', 'Get-StartupSpecification', 'Get-ProveMode', 'Read-ProveResourceProfile', 'Get-ProveCases', 'Assert-ProveArrangement') {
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

# The StartupPaths quote: the marked form only.
function CheckQuote([string]$Name, [string[]]$Lines, [string[]]$Expected) {
  $actual = @(Get-StartupSpecification $Lines)
  Record $Name (($actual -join "`n") -ceq ($Expected -join "`n")) $Expected $actual
}
function CheckQuoteRefused([string]$Name, [string[]]$Lines) {
  $message = ''
  try { $null = Get-StartupSpecification $Lines } catch { $message = $_.Exception.Message }
  Record $Name ($message -clike '*not marked specification*') 'refused' $message
}
$startRule = ' Which paths each mode admits, in this order'
CheckQuote 'StartupRunOmitsEachMarkerAndKeepsHangingIndent' @('    // above', ('    ' + (Spec $startRule)), ('    ' + (Spec '   hanging text')), '    internal sealed class StartupPaths') @(($startRule.Substring(1)), '  hanging text')
CheckQuote 'StartupUnmarkedRuleYieldsNothing' @('    // Which paths each mode admits, in this order', '    //   hanging text', '    internal sealed class StartupPaths') @()
CheckQuoteRefused 'StartupUnmarkedLineInTheRunIsRefused' @(('    ' + (Spec $startRule)), '    //   unmarked text', '    internal sealed class StartupPaths')
CheckQuoteRefused 'StartupRationaleLineInTheRunIsRefused' @(('    ' + (Spec $startRule)), ('    //' + $reason + ' a reason'), '    internal sealed class StartupPaths')

# Entry settings: synthetic sources in the shapes RuntimeCommandEntry uses. Letters give Live, SharedWorker, Recovery,
# Review and FinalWait in order: R required, O optional, - ignored.
$modes = @('Live', 'SharedWorker', 'Recovery', 'Review', 'FinalWait')
$deployReview = '            bool review = mode == RuntimeMode.Review, wait = mode == RuntimeMode.FinalWait, kicks = live || recovery;'
$resourceReview = '            bool review = mode == RuntimeMode.Review || mode == RuntimeMode.FinalWait;'
function MiniEntry([string[]]$Deployment, [string[]]$Resources, [string]$Call = '            RuntimeResourceProfile resources = ReadResources(mode, ref refusal);', [string[]]$Extra = @(), [string]$OwnReview = $resourceReview, [string]$BytesHelper = '        private static long Bytes(string setting, bool required, ref string refusal)', [string]$RunCall = '            try { deployment = ReadDeployment(mode, RuntimeHostComposition.CreateStartupPaths(time), time); }') {
  return @(
    '        internal static int Run(string[] arguments, TimeProvider time)', '        {',
    $RunCall, '        }',
    '        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, IStartupPaths paths, TimeProvider time)', '        {',
    '            bool live = mode == RuntimeMode.Live, worker = mode == RuntimeMode.SharedWorker, recovery = mode == RuntimeMode.Recovery;',
    $deployReview, '            string refusal = null;') + @($Deployment) + @($Call, '            return Refuse("a; b {");', '        }',
    '        private static RuntimeResourceProfile ReadResources(RuntimeMode mode, ref string refusal)', '        {',
    '            bool producing = mode == RuntimeMode.Live || mode == RuntimeMode.SharedWorker || mode == RuntimeMode.Recovery;',
    $OwnReview) + @($Resources) + @('            return null;', '        }',
    '        private static string Text(string setting, Need need, ref string refusal)',
    '        private static TimeSpan Budget(string setting, Need need, ref string refusal)',
    '        private static int Count(string setting, bool required, long maximum, ref string refusal)',
    $BytesHelper,
    '            string value = Environment.GetEnvironmentVariable(setting);',
    '            string text = Environment.GetEnvironmentVariable(setting);',
    '            string text = Environment.GetEnvironmentVariable(setting);',
    '            string text = Environment.GetEnvironmentVariable(setting);') + @($Extra)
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
$readA = '            int a = Count(RuntimeDeployment.ASetting, live, 65536, ref refusal);'

CheckRows 'EveryKindIsRowedWithItsSourceNote' (MiniEntry @(
    '            string a = Text(RuntimeDeployment.ASetting, Need.Required, ref refusal);',
    '            TimeSpan b = Budget(RuntimeDeployment.BSetting, kicks || worker || wait ? Need.Required : review ? Need.Optional : Need.Ignored, ref refusal);',
    '            int c = Count(RuntimeDeployment.CSetting, live, 65536, ref refusal);') @(
    '            var d = new Limits(Bytes(RuntimeDeployment.DSetting, true, ref refusal),',
    '                Count(RuntimeDeployment.ESetting, true, int.MaxValue, ref refusal));')) @{ ASetting = 'MEGA_A'; BSetting = 'MEGA_B'; CSetting = 'MEGA_C'; DSetting = 'MEGA_D'; ESetting = 'MEGA_E' } @(
  'MEGA_A Text RRRRR text', 'MEGA_B Budget RRROR positive decimal milliseconds', 'MEGA_C Count R---- positive decimal at most 65536',
  'MEGA_D Bytes RRRRR positive decimal bytes', 'MEGA_E Count RRRRR positive decimal')
# A single global review would give MEGA_A and MEGA_B the same FinalWait letter: either -- or RR, never this pair.
CheckRows 'EachMethodKeepsItsOwnReview' (MiniEntry @('            TimeSpan a = Budget(RuntimeDeployment.ASetting, review ? Need.Required : Need.Ignored, ref refusal);') @(
    '            return new Profile(Bytes(RuntimeDeployment.BSetting, review, ref refusal));')) $two @('MEGA_A Budget ---R- positive decimal milliseconds', 'MEGA_B Bytes ---RR positive decimal bytes')
# The same read under a narrowed declarator: the letters follow that method's source, not a table of what review means.
CheckRows 'ReadResourcesReviewFollowsItsDeclarator' (MiniEntry @() @('            return new Profile(Bytes(RuntimeDeployment.ASetting, review, ref refusal));') -OwnReview '            bool review = mode == RuntimeMode.Review;') $one @('MEGA_A Bytes ---R- positive decimal bytes')
CheckRows 'ConditionalGroupIsIgnoredOutsideItsGuard' (MiniEntry @() @(
    '            var encoder = producing ? new Encoder(',
    '                Bytes(RuntimeDeployment.ASetting, true, ref refusal),',
    '                Bytes(RuntimeDeployment.BSetting, true, ref refusal)) : null;')) $two @('MEGA_A Bytes RRR-- positive decimal bytes', 'MEGA_B Bytes RRR-- positive decimal bytes')
CheckRows 'ExactModeArgumentIsNarrowerThanTheReviewGroup' (MiniEntry @() @(
    '            return new Profile(Count(RuntimeDeployment.ASetting, review, int.MaxValue, ref refusal),',
    '                Count(RuntimeDeployment.BSetting, mode == RuntimeMode.Review, int.MaxValue, ref refusal));')) $two @('MEGA_A Count ---RR positive decimal', 'MEGA_B Count ---R- positive decimal')
CheckRows 'ModesFollowTheEnum' (MiniEntry @('            string a = Text(RuntimeDeployment.ASetting, mode == RuntimeMode.Extra ? Need.Required : Need.Ignored, ref refusal);') @()) $one @('MEGA_A Text -R text') -Columns @(Get-RuntimeModes @('    internal enum RuntimeMode { Live, Extra }'))
CheckRefused 'OmittedSettingIsRefused' (MiniEntry @($readA) @()) $two 'generated 1 Entry settings but RuntimeDeployment names 2'
CheckRefused 'DuplicateReadIsRefused' (MiniEntry @($readA, '            int b = Count(RuntimeDeployment.ASetting, live, 65536, ref refusal);') @()) $two 'reads more than once: MEGA_A'
CheckRefused 'ReadOfAnUnnamedConstantIsRefused' (MiniEntry @($readA) @()) @{ BSetting = 'MEGA_B' } 'reads ASetting, which RuntimeDeployment does not name'
CheckRefused 'UnrecognisedReaderIsRefused' (MiniEntry @('            int a = Probe(RuntimeDeployment.ASetting, live, ref refusal);') @()) $one 'unrecognised setting read: Probe('
CheckRefused 'ReadInsideAnIfIsRefused' (MiniEntry @('            if (live) { int a = Count(RuntimeDeployment.ASetting, true, int.MaxValue, ref refusal); }') @()) $one 'unrecognised setting read statement'
CheckRefused 'NestedConditionalArgumentIsRefused' (MiniEntry @() @('            return new Profile(producing ? Bytes(RuntimeDeployment.ASetting, true, ref refusal) : 0);')) $one 'unrecognised setting read: producing ?'
CheckRefused 'UnsupportedConditionIsRefused' (MiniEntry @('            int a = Count(RuntimeDeployment.ASetting, live && worker, int.MaxValue, ref refusal);') @()) $one 'unsupported condition'
CheckRefused 'UnboundConditionNameIsRefused' (MiniEntry @('            int a = Count(RuntimeDeployment.ASetting, elsewhere, int.MaxValue, ref refusal);') @()) $one 'unknown token elsewhere'
CheckRefused 'DirectEnvironmentReadIsRefused' (MiniEntry @($readA) @() -Extra @('            string other = Environment.GetEnvironmentVariable("MEGA_OTHER");')) $one 'other than through its four reader helpers'
CheckRefused 'ReaderWithALiteralNameIsRefused' (MiniEntry @($readA) @() -Extra @('            int other = Count("MEGA_OTHER", true, 1, ref refusal);')) $one 'unrecognised setting read'
CheckRefused 'ReadOutsideTheTwoMethodsIsRefused' (MiniEntry @($readA) @() -Extra @('            int other = Count(RuntimeDeployment.ASetting, true, 1, ref refusal);')) $one 'read outside ReadDeployment and ReadResources'
CheckRefused 'ConditionalResourceCallIsRefused' (MiniEntry @($readA) @() -Call '            RuntimeResourceProfile resources = live ? ReadResources(mode, ref refusal) : null;') $one 'unrecognised setting read statement'
CheckRefused 'ChangedReaderSignatureIsRefused' (MiniEntry @($readA) @() -BytesHelper '        private static long Bytes(string setting, Need need, ref string refusal)') $one 'no longer declares Bytes'

# Statements that are not reads, reads beyond the two methods, and the remaining fail-closed branches.
CheckRefused 'AssignmentAmongReadsIsRefused' (MiniEntry @('            review = review || wait;', $readA) @()) $one 'unrecognised statement among setting reads: review = review || wait'
CheckRefused 'EarlyReturnAmongReadsIsRefused' (MiniEntry @($readA) @('            if (mode == RuntimeMode.Review) return null;', '            return new Profile(Bytes(RuntimeDeployment.BSetting, true, ref refusal));')) $two 'unrecognised statement among setting reads: if (mode'
CheckRefused 'StringLiteralFakeReadIsRefused' (MiniEntry @('            string a = null; Report("; string b = Text(RuntimeDeployment.ASetting, Need.Required, ref refusal); ");') @()) $one 'unrecognised statement among setting reads: string a = null'
CheckRefused 'LocalHelperEnvironmentReadIsRefused' (MiniEntry @($readA) @() -Extra @('        private static string Raw(string setting) { return Environment.GetEnvironmentVariable(setting); }')) $one 'other than through its four reader helpers'
CheckRefused 'PluralEnvironmentReadIsRefused' (MiniEntry @($readA) @() -Extra @('            var all = Environment.GetEnvironmentVariables();')) $one 'other than through its four reader helpers'
$replacedHelper = @(MiniEntry @($readA) @() | ForEach-Object { if ($_ -ceq '            string value = Environment.GetEnvironmentVariable(setting);') { '            string value = Environment.GetEnvironmentVariable("MEGA_OTHER");' } else { $_ } })
CheckRefused 'ReplacedHelperEnvironmentReadIsRefused' $replacedHelper $one 'other than through its four reader helpers'
CheckRefused 'SecondReadResourcesCallIsRefused' (MiniEntry @($readA) @() -Extra @('            ReadResources(RuntimeMode.Live, ref refusal);')) $one 'no longer has its one ReadResources call'
CheckThrows 'PartEnvironmentReadIsRefused' { Assert-NoSettingRead 'Part.cs' @('            string a = Environment.GetEnvironmentVariable("MEGA_OTHER");') } 'Part.cs reads a setting outside'
CheckThrows 'PartReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            string a = Text(RuntimeDeployment.ASetting, Need.Required, ref refusal);') } 'Part.cs reads a setting outside'
CheckThrows 'PartNextLineReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            long a = Bytes(', '                RuntimeDeployment.ASetting, true, ref refusal);') } 'Part.cs reads a setting outside'
CheckThrows 'PartResourceReadCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            var a = ReadResources(mode, ref refusal);') } 'Part.cs reads a setting outside'
CheckThrows 'PartLiteralNameReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            string a = Text("MEGA_OTHER", Need.Required, ref refusal);') } 'Part.cs reads a setting outside'
CheckThrows 'PartQualifiedReaderCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            string a = RuntimeCommandEntry.Text("MEGA_OTHER", Need.Required, ref refusal);') } 'Part.cs reads a setting outside'
CheckThrows 'PartReadDeploymentCallIsRefused' { Assert-NoSettingRead 'Part.cs' @('            var a = ReadDeployment(mode, paths, time);') } 'Part.cs reads a setting outside'
CheckThrows 'PartPluralEnvironmentReadIsRefused' { Assert-NoSettingRead 'Part.cs' @('            var a = Environment.GetEnvironmentVariables();') } 'Part.cs reads a setting outside'
$partThrown = ''
try { Assert-NoSettingRead 'Part.cs' @('    // Text(RuntimeDeployment.ASetting, Need.Required, ref refusal) is read by the Entry.', '            return RuntimeDeployment.ASetting + " is missing";') } catch { $partThrown = $_.Exception.Message }
Record 'PartCommentAndMessageAreNotReads' ($partThrown -ceq '') '' $partThrown
$partFolder = Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands'
$partThrown = ''; $partCount = 0
foreach ($part in @(Get-ChildItem -LiteralPath $partFolder -Filter '*.cs' -File)) {
  if ($part.Name -ceq 'Component.Entry___RuntimeCommandEntry.cs') { continue }
  $partCount++
  try { Assert-NoSettingRead $part.Name ([IO.File]::ReadAllLines($part.FullName)) } catch { $partThrown = $_.Exception.Message }
}
Record 'CurrentPartsHoldNoSettingRead' ($partCount -gt 0 -and $partThrown -ceq '') 'no read' ("$partCount parts; " + $partThrown)
CheckRefused 'TrailingConditionTokensAreRefused' (MiniEntry @('            int a = Count(RuntimeDeployment.ASetting, live == false, int.MaxValue, ref refusal);') @()) $one 'unsupported condition: live == false'
CheckRefused 'NegatedConditionIsRefused' (MiniEntry @('            int a = Count(RuntimeDeployment.ASetting, !live, int.MaxValue, ref refusal);') @()) $one 'unsupported condition: !live'
CheckRefused 'SecondReadDeploymentCallIsRefused' (MiniEntry @($readA) @() -Extra @('            var other = ReadDeployment(RuntimeMode.Live, paths, time);')) $one 'its one ReadDeployment(mode, ...) call'
CheckRefused 'ConditionalReadDeploymentCallIsRefused' (MiniEntry @($readA) @() -RunCall '            if (mode == RuntimeMode.Live) deployment = ReadDeployment(mode, paths, time);') $one 'its one ReadDeployment(mode, ...) call'
CheckRefused 'OneSettingUnderTwoConstantsIsRefused' (MiniEntry @($readA, '            int b = Count(RuntimeDeployment.BSetting, live, 65536, ref refusal);') @()) @{ ASetting = 'MEGA_A'; BSetting = 'MEGA_A' } 'names one setting under two constants'
CheckThrows 'MultiLineEnumIsRefused' { Get-RuntimeModes @('    internal enum RuntimeMode', '    {', '        Live, Review', '    }') } 'does not declare RuntimeMode in its one-line form'
CheckRefused 'MethodOverloadIsRefused' (MiniEntry @($readA) @() -Extra @('        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, int other)')) $one 'does not declare one RuntimeDeployment ReadDeployment'
$changedClose = @(MiniEntry @($readA) @() | ForEach-Object { if ($_ -ceq '        }') { '         }' } else { $_ } })
CheckRefused 'ChangedClosingIndentIsRefused' $changedClose $one 'has no end of RuntimeDeployment ReadDeployment'

# The current source: every named setting once, with sampled rows written here independently of the generator.
$deployLines = [IO.File]::ReadAllLines((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Value.Data___RuntimeDeployment.cs'))
$entryLines = [IO.File]::ReadAllLines((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Entry___RuntimeCommandEntry.cs'))
$sourceNames = @{}
foreach ($line in $deployLines) { if ($line -match 'const string (\w+Setting) = "(MEGA_\w+)"') { $sourceNames[$matches[1]] = $matches[2] } }
$sourceModes = @(Get-RuntimeModes $deployLines)
$sourceRows = @(Get-EntrySettings $entryLines $sourceNames $sourceModes)
$expectedSet = @($sourceNames.Values | Sort-Object) -join ' '
$actualSet = @($sourceRows | ForEach-Object { $_.setting } | Sort-Object) -join ' '
Record 'CurrentSourceRowsEveryNamedSettingOnce' ($sourceNames.Count -gt 0 -and $actualSet -ceq $expectedSet) $sourceNames.Count $sourceRows.Count
$sampleByConstant = @{
  RetirementBudgetSetting = 'Budget RRROR positive decimal milliseconds'
  OutputBudgetSetting = 'Budget ---OR positive decimal milliseconds'
  ReadBudgetSetting = 'Budget ---R- positive decimal milliseconds'
  ExecutionMaxScansSetting = 'Count RRRRR positive decimal'
  ExecutionPageBytesSetting = 'Bytes RRRRR positive decimal bytes'
  PublicationWorkBytesSetting = 'Bytes RRR-- positive decimal bytes'
  EncoderNativeReserveBytesSetting = 'Bytes RRR-- positive decimal bytes'
  DispatchWindowItemsSetting = 'Count RRR-- positive decimal'
  ReviewMaxPageItemsSetting = 'Count ---RR positive decimal'
  OutputSegmentCharactersSetting = 'Count ---R- positive decimal'
  OutputTransientBytesSetting = 'Bytes ---R- positive decimal bytes'
  MaxFrameBytesSetting = 'Count R---- positive decimal at most 65536'
  DataRootSetting = 'Text RRRRR text'
  RuntimeExecutableSetting = 'Text R-R-- text'
  ReconciliationBudgetSetting = 'Budget -R--- positive decimal milliseconds'
}
$rowByName = @{}
foreach ($row in $sourceRows) { $rowByName[$row.setting] = $row.kind + ' ' + (Letters $row $sourceModes) + ' ' + $row.note }
$wrongSamples = @($sampleByConstant.Keys | Where-Object { $rowByName[$sourceNames[$_]] -cne $sampleByConstant[$_] } | ForEach-Object { $_ + ': ' + $rowByName[$sourceNames[$_]] })
Record 'CurrentSourceSampledRowsMatchTheirReads' ($wrongSamples.Count -eq 0) $sampleByConstant $wrongSamples
Record 'CurrentSourceModesAreTheFiveDeclared' (($sourceModes -join ' ') -ceq ($modes -join ' ')) $modes $sourceModes
$startupLines = [IO.File]::ReadAllLines((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Mechanism___StartupPaths.cs'))
$startupQuote = @(Get-StartupSpecification $startupLines)
Record 'CurrentStartupQuoteIsTheWholeSpecification' ($startupQuote.Count -eq 9 -and $startupQuote[0] -clike 'Which paths each mode admits, in this order: *' -and $startupQuote[8] -clike '  is Invalid; a query that failed is Unavailable.') 9 $startupQuote.Count

# -Prove configuration: the real profile and the real source rows, then each refusal. Nothing launches; no -Prove runs.
$profileName = 'managed-review-small-v1'
$resource = Read-ProveResourceProfile ([IO.File]::ReadAllText((Join-Path $PSScriptRoot "LaunchProfiles\$profileName.json"))) $profileName
function ProveCases($Resources, [string]$Pub = 'C:\p\pub') { return @(Get-ProveCases 'C:\p\x.exe' 'C:\p\data' $Pub 'C:\p\s' 'C:\p\s\r.txt' 'C:\p\s\e.json' $Resources) }
$realThrown = ''; $realCases = @()
try { $realCases = @(ProveCases $resource.resources); Assert-ProveArrangement $realCases $sourceRows $resource.resources $resource.publicationRootMaximum } catch { $realThrown = $_.Exception.Message }
Record 'ProveRealArrangementsAreComplete' ($realCases.Count -eq 12 -and $realThrown -ceq '') 'twelve complete arrangements' ("$($realCases.Count) cases; " + $realThrown)
$resourceMethod = Get-MethodStatements $entryLines 'RuntimeResourceProfile ReadResources\(RuntimeMode mode, ref string refusal\)'
$resourceNames = @(Get-MethodRows $resourceMethod.statements $sourceModes $sourceNames @() | ForEach-Object { $_.setting } | Sort-Object)
$heldNames = @($resource.resources.Keys | Sort-Object)
Record 'ProveResourceProfileIsExactlyReadResources' ($resourceNames.Count -gt 0 -and ($heldNames -join ' ') -ceq ($resourceNames -join ' ')) ($resourceNames -join ' ') ($heldNames -join ' ')
function ProveRow([string]$Setting, [string]$Live, [string]$Review) { return [pscustomobject]@{ setting = $Setting; Live = $Live; SharedWorker = $Live; Recovery = $Live; Review = $Review; FinalWait = 'Ignored' } }
$proveRows = @((ProveRow 'MEGA_A' 'Required' 'Required'), (ProveRow 'MEGA_B' 'Required' 'Ignored'))
function ProveCase([object[]]$Arguments, $Held, [string]$Text = 't', $Omits = $null) { return ,@(,@('c', $Arguments, $Held, @(2), $Text, $null, $Omits)) }
CheckThrows 'ProveMissingKeyInPositiveCaseIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{ MEGA_A = '1' })) $proveRows @{} 46 } 'lacks MEGA_B for Live'
CheckThrows 'ProveOmitAllCaseHoldingAKeyIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{ MEGA_A = '1' } 'MEGA_A is missing' 'all')) $proveRows @{} 46 } 'names every setting omitted'
CheckThrows 'ProveOmitAllRefusesOnItsFirstRequiredRead' { Assert-ProveArrangement @((ProveCase @('x') @{} 'MEGA_B is missing' 'all')) $proveRows @{} 46 } 'so it refuses on MEGA_A'
CheckThrows 'ProveCaseBeforeAnyReadHoldingASettingIsRefused' { Assert-ProveArrangement @((ProveCase @() @{ MEGA_A = '1' })) $proveRows @{} 46 } 'refuses before any read but holds settings'
CheckThrows 'ProveModeWithoutARequiredRowIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{})) @() @{} 46 } 'has no Required row for Live'
$modeSource = ($entryLines -join "`n") + "`n" + [IO.File]::ReadAllText((Join-Path $repository 'ProductionRealization\TestExecution\Settles_ExecutionObligations\Value.Data___ExecutionObligations.cs'))
$modeConstants = @('SharedWorkerMode = "--mega-shared-worker"', 'RecoverMode = "--mega-recover"', 'ReviewMode = "--mega-review"', 'FinalWaitMode = "--mega-final-wait"', 'ReservedPrefix = "--mega-"')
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
$sourceBudget = [regex]::Match([IO.File]::ReadAllText((Join-Path $repository 'ProductionRealization\TestExecutionReview\Publishes_SealedReviewBundles\Value.Data___Publication.cs')), 'public const int MaxLength = (\d+);').Groups[1].Value
$atBudget = 'C:\' + ('p' * 43)
function BudgetAnswer([object[]]$Arguments, [string]$Root) { try { Assert-ProveArrangement @((ProveCase $Arguments @{ MEGA_A = '1'; MEGA_B = '1'; MEGA_PUBLICATION_ROOT = $Root })) $proveRows @{} 46; return '' } catch { return $_.Exception.Message } }
$budgetAnswers = @((BudgetAnswer @('x') $atBudget), (BudgetAnswer @('x') ($atBudget + 'p')), (BudgetAnswer @('--mega-review') ($atBudget + 'p')), (BudgetAnswer @('--mega-shared-worker') ($atBudget + 'p')), (BudgetAnswer @('--mega-recover') ($atBudget + 'p')))
Record 'ProvePublicationBudgetIsTheSources' ($sourceBudget -ceq [string]$resource.publicationRootMaximum -and $atBudget.Length -eq 46 -and $budgetAnswers[0] -ceq '' -and $budgetAnswers[1] -clike '*over the budget of 46*' -and $budgetAnswers[2] -ceq '' -and $budgetAnswers[3] -clike '*over the budget of 46*' -and $budgetAnswers[4] -clike '*over the budget of 46*') ("source $sourceBudget") ("profile $($resource.publicationRootMaximum); " + ($budgetAnswers -join ' | '))
$proveBlock = @($ast.EndBlock.Statements | Where-Object { $_.Extent.Text.StartsWith('if ($Prove) {') })
$proveText = if ($proveBlock.Count -eq 1) { $proveBlock[0].Extent.Text } else { '' }
$proveOrder = @('$profilePath = Join-Path $PSScriptRoot ''LaunchProfiles\managed-review-small-v1.json''', 'Read-ProveResourceProfile ([IO.File]::ReadAllText($profilePath)) ''managed-review-small-v1''', 'catch { Fail (''-Prove: '' + $_.Exception.Message', '$cases = @(Get-ProveCases $exe $data $pub $scratch $report $settingsFile $resource.resources)', 'Assert-ProveArrangement $cases @($m.settings.entry) $resource.resources $resource.publicationRootMaximum', 'catch { $configurationProblem = $_.Exception.Message }', 'resourceProfile = [ordered]@{ name = $resource.name; sha256 = (Get-Sha $profilePath); scope = $resource.scope }', 'configurationComplete = ($null -eq $configurationProblem)', 'configurationProblem = $configurationProblem', 'if ($null -ne $configurationProblem) { Save-JobEvidence $json $record; Fail ', 'foreach ($case in $cases) {', 'RunWithEnvironment(')
$proveAt = -1; $proveOut = @()
foreach ($step in $proveOrder) { $found = $proveText.IndexOf($step, [StringComparison]::Ordinal); if ($found -le $proveAt) { $proveOut += $step } else { $proveAt = $found } }
Record 'ProveBlockTextOrdersTheCheckBeforeTheLaunch' ($proveText -cne '' -and $proveOut.Count -eq 0) 'text order only; the block is unexecuted' ($proveOut -join ' | ')

$failed = @($results | Where-Object { -not $_.passed })
$record = [ordered]@{
  schema = 'shipping-setting-comment-control/v2'; atUtc = [DateTime]::UtcNow.ToString('o')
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
