# Exercises the actual staging parser functions without executing staging, verification or any child subject.
param([string]$EvidencePath = '')
$ErrorActionPreference = 'Stop'
$expectedCases = 0
$subject = Join-Path $PSScriptRoot 'Stage-ShippingFolders.ps1'
$tokens = $null; $parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($subject, [ref]$tokens, [ref]$parseErrors)
if (@($parseErrors).Count) { throw 'staging source does not parse' }
foreach ($name in 'Get-FixtureSettings', 'Eval-Need', 'Get-RuntimeModes', 'Get-MethodStatements', 'Get-ReadRow', 'Get-MethodRows', 'Get-EntrySettings', 'Assert-ShippingSurface', 'Assert-ShippingFixtureSurface', 'Get-ProfileValues', 'Assert-ProfileValuesUsed', 'Assert-NoSettingRead', 'Get-ProveMode', 'Get-ProveCases', 'Assert-ProveArrangement', 'Job-Ended', 'Test-CaseOutcome', 'Copy-SettingsIfAbsent') {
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
#   Defined beside Record, its only dependency: PowerShell resolves functions at EXECUTION time, so a
#   control calling this before its definition stops the whole script, which a parse cannot detect.
function CheckThrows([string]$Name, [scriptblock]$Call, [string]$Message) {
  $thrown = ''
  try { $null = & $Call } catch { $thrown = $_.Exception.Message }
  Record $Name ($thrown -clike "*$Message*") $Message $thrown
}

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
# RETIRED: CurrentFixtureRetainsAllSixLiteralDescriptions. Those six descriptions documented six settings the
# fixture no longer reads, so there is nothing left for Get-FixtureSettings to find in that source and the old
# expectation can only ever be empty. The comment GRAMMAR those rows exercised is unchanged and is still
# covered, on synthetic sources, by the nine Check cases above - that is the right layer for it.
# What replaces the shipping half is the real binding, exercised against the real fixture source and against
# sources that violate it, so neither direction is a restatement and neither is always green.
$fixtureThrown = ''
try { Assert-ShippingFixtureSurface $fixtureLines } catch { $fixtureThrown = $_.Exception.Message }
Record 'CurrentFixtureReadsNoEnvironmentSettingAndTakesTheBoxWireBound' ($fixtureThrown -ceq '') 'no refusal' $fixtureThrown
$boxBound = '            new FixtureOptions(image, ChannelFraming.MaximumFrameBytes, clock));'
CheckThrows 'FixtureNamingASettingAgainIsRefused' {
  Assert-ShippingFixtureSurface @('        internal const string RowBudgetSetting = "MEGA_FIXTURE_ROW_TIMEOUT_MS";', $boxBound)
} 'names MEGA_FIXTURE_ROW_TIMEOUT_MS again'
CheckThrows 'FixtureReadingTheEnvironmentAgainIsRefused' {
  Assert-ShippingFixtureSurface @('            string raw = Environment.GetEnvironmentVariable(setting);', $boxBound)
} 'reads the process environment again'
CheckThrows 'FixtureDroppingTheBoxWireBoundIsRefused' {
  Assert-ShippingFixtureSurface @('            new FixtureOptions(image, 65536, clock));')
} 'no longer takes its frame bound from the channel box'
#   A commented-out read is not a read: the bars skip whole-line comments, as the grammar above does.
$commentedThrown = ''
try { Assert-ShippingFixtureSurface @('            // string raw = Environment.GetEnvironmentVariable(setting);', $boxBound) }
catch { $commentedThrown = $_.Exception.Message }
Record 'FixtureCommentedEnvironmentReadIsNotARead' ($commentedThrown -ceq '') 'no refusal' $commentedThrown

# The internal profile, per owner. The stage refused once because this read RuntimeDeployment alone, found 18
# and compared that against the whole increment's 24; the real disposition is 18 there, 5 at the fixture entry
# and 1 at the channel box. These controls exercise the reader against the REAL sources and against each way a
# value can be wrong, so neither the per-owner reading nor the validation is a restatement.
$deployForProfile = [IO.File]::ReadAllLines((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Value.Data___RuntimeDeployment.cs'))
$fixtureProfileThrown = ''
$realProfile = $null; $realFixtureProfile = $null
try {
  $realProfile = Get-ProfileValues $deployForProfile 'RuntimeDeployment' @{}
  Assert-ProfileValuesUsed $deployForProfile $realProfile 'RuntimeDeployment'
  $realFixtureProfile = Get-ProfileValues $fixtureLines 'the fixture entry' @{}
  Assert-ProfileValuesUsed $fixtureLines $realFixtureProfile 'the fixture entry'
}
catch { $fixtureProfileThrown = $_.Exception.Message }
Record 'CurrentProfileValuesAreAllPositiveFiniteAndUsedAtTheirOwnOwner' ($fixtureProfileThrown -ceq '') 'no refusal' $fixtureProfileThrown
#   Each owner's own set is read, and no owner is measured against another's total.
Record 'CurrentProfileSplitsAcrossItsRealOwners' (($realProfile.Count -gt 0) -and ($realFixtureProfile.Count -gt 0) -and ($realProfile.Count -ne $realFixtureProfile.Count)) 'both owners declare their own values' ("RuntimeDeployment $($realProfile.Count); fixture $($realFixtureProfile.Count)")
#   The alias form one value uses to be defined as another is read, not guessed.
$aliased = Get-ProfileValues @('        internal const long ProfileMaximumRowBytes = 1048576;', '        internal const long ProfileReviewSourcePageBytes = ProfileMaximumRowBytes;', '        X = ProfileMaximumRowBytes; Y = ProfileReviewSourcePageBytes;') 'o' @{}
Record 'ProfileAliasOfAnotherValueIsRead' ($aliased['ProfileReviewSourcePageBytes'] -eq 1048576) 1048576 $aliased['ProfileReviewSourcePageBytes']
CheckThrows 'ProfileWithNoValuesAtAllIsRefused' { Get-ProfileValues @('        internal const int Other = 1;') 'o' @{} } 'declares no Profile value at all'
CheckThrows 'ProfileUnreadableFormIsRefused' { Get-ProfileValues @('        internal static readonly TimeSpan ProfileX = TimeSpan.FromSeconds(30);', '        use ProfileX;') 'o' @{} } "is not a positive finite invariant decimal this gate can read"
CheckThrows 'ProfileNonPositiveValueIsRefused' { Get-ProfileValues @('        internal const int ProfileX = 0;', '        use ProfileX;') 'o' @{} } 'is 0, which is not positive'
CheckThrows 'ProfileValueNothingUsesIsRefused' {
  $only = Get-ProfileValues @('        internal const int ProfileOrphan = 5;') 'o' @{}
  Assert-ProfileValuesUsed @('        internal const int ProfileOrphan = 5;') $only 'o'
} 'declares ProfileOrphan but nothing uses it'
# The shipping EXTERNAL surface, separate from the generic grammar: the real source reads exactly the three
# agreed names, and any other set is refused by name rather than by count.
CheckThrows 'ShippingSurfaceWithAFourthInputIsRefused' {
  Assert-ShippingSurface @((Row 'MEGA_DATA_ROOT' ''), (Row 'MEGA_PUBLICATION_ROOT' ''), (Row 'MEGA_BROWSER_EXECUTABLE' ''), (Row 'MEGA_EXTRA' ''))
} 'but the agreed external surface is'
CheckThrows 'ShippingSurfaceMissingAnInputIsRefused' {
  Assert-ShippingSurface @((Row 'MEGA_DATA_ROOT' ''), (Row 'MEGA_PUBLICATION_ROOT' ''))
} 'but the agreed external surface is'
CheckThrows 'ShippingSurfaceWithARenamedInputIsRefused' {
  Assert-ShippingSurface @((Row 'MEGA_DATA_ROOT' ''), (Row 'MEGA_PUBLICATION_ROOT' ''), (Row 'MEGA_BROWSER_IMAGE' ''))
} 'but the agreed external surface is'

# Entry settings: synthetic sources in the CURRENT merged shape - ReadDeployment alone, PATH reads only, and the
# two derivations. The four numeric readers were retired with the 24 internal values, so the parser no longer
# knows them and a synthetic source using one must now be REFUSED rather than rowed; the cases below assert that
# directly, which is the bar against an operator setting returning. Letters give Live, SharedWorker, Recovery,
# Review and FinalWait in order: R required, O not required.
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
  [string]$RequirePathSignature = '        private static string RequirePath(IStartupPaths paths, string settingName, bool directory, bool required)',
  [string]$EnvironmentLine = '            string raw = Environment.GetEnvironmentVariable(settingName);') {
  return @(
    '        internal static int Run(string[] arguments, TimeProvider time)', '        {',
    $RunCall, '        }',
    '        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, IStartupPaths paths)', '        {') +
  @($Bools | ForEach-Object { '            ' + $_ }) + @($Reads) +
  @('            return new RuntimeDeployment(dataRoot);', '        }',
    '        private static string RequireCommonApplicationData(IStartupPaths paths)',
    $RequirePathSignature,
    $EnvironmentLine,
    '        private static string RequireOwnImage(IStartupPaths paths, bool required)',
    '        private static string RequireOwnStageSettings(IStartupPaths paths, bool required)') + @($Extra)
}
function Letters($Row, [string[]]$Columns) {
  return (($Columns | ForEach-Object { $v = $Row.$_; if ($v -ceq 'Required') { 'R' } elseif ($v -ceq 'Optional') { 'O' } elseif ($v -ceq 'Ignored') { '-' } else { "?$v?" } }) -join '')
}
function RowsText([object[]]$Rows, [string[]]$Columns) { return @($Rows | ForEach-Object { $_.setting + ' ' + $_.kind + ' ' + (Letters $_ $Columns) + ' ' + $_.note }) }
function CheckRows([string]$Name, [string[]]$Lines, [hashtable]$Settings, [string[]]$Expected, [string[]]$Columns = $modes) {
  try { $actual = @(RowsText @(Get-EntrySettings $Lines $Settings $Columns) $Columns) } catch { $actual = @('THREW ' + $_.Exception.Message) }
  Record $Name (($actual -join "`n") -ceq ($Expected -join "`n")) $Expected $actual
}
function CheckRefused([string]$Name, [string[]]$Lines, [hashtable]$Settings, [string]$Message) {
  $thrown = ''
  try { $null = Get-EntrySettings $Lines $Settings $modes } catch { $thrown = $_.Exception.Message }
  Record $Name ($thrown -clike "*$Message*") $Message $thrown
}
$one = @{ ASetting = 'MEGA_A' }
$two = @{ ASetting = 'MEGA_A'; BSetting = 'MEGA_B' }
$readA = '            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, live);'

# One kind remains, and that is the point: a Path read is rowed with its own note, and each of the four retired
# numeric readers is now REFUSED rather than rowed. That refusal is the real bar - it is what stops an operator
# setting returning under a shape the generator would have quietly accepted before.
CheckRows 'ThePathReadIsRowedWithItsSourceNote' (MiniEntry @(
    '            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, true);',
    '            string b = RequirePath(paths, RuntimeDeployment.BSetting, false, producing);')) $two @(
  'MEGA_A Path RRRRR existing local physical path', 'MEGA_B Path RRROO existing local physical path')
foreach ($retired in @(
  '            TimeSpan a = RequireMilliseconds(RuntimeDeployment.ASetting, live);',
  '            int a = RequirePositiveInt32(RuntimeDeployment.ASetting, live);',
  '            long a = RequirePositive(RuntimeDeployment.ASetting, live);',
  '            long a = ReadOptionalPositive(RuntimeDeployment.ASetting);')) {
  $reader = $retired.Trim().Split(' ')[2].Split('(')[0]
  CheckRefused ('RetiredNumericReader_' + $reader + '_IsRefused') (MiniEntry @($retired)) $one 'unrecognised setting read'
}
# The two derivations are not reads: they are recognised and rowed as nothing, so the surface stays at three.
CheckRows 'DerivationsAreNotRowedAsSettings' (MiniEntry @(
    $readA,
    '            string runtimeExecutable = RequireOwnImage(paths, live || recovery);',
    '            string evidenceSettings = RequireOwnStageSettings(paths, live);')) $one @(
  'MEGA_A Path ROOOO existing local physical path')
# Two reads bound to two different, non-standard condition names: each follows its own declared truth table, not a
# shared law (a single fixed mapping would give MEGA_A and MEGA_B the same columns; they differ here).
CheckRows 'EachReadFollowsItsOwnDeclaredConditionName' (MiniEntry @(
    '            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, onlyReview);',
    '            string b = RequirePath(paths, RuntimeDeployment.BSetting, true, liveOrRecovery);') @(
    'bool onlyReview = mode == RuntimeMode.Review;', 'bool liveOrRecovery = mode == RuntimeMode.Live || mode == RuntimeMode.Recovery;')) $two @(
  'MEGA_A Path OOORO existing local physical path', 'MEGA_B Path ROROO existing local physical path')
CheckRows 'ConditionFollowsInlineModeEquality' (MiniEntry @(
    '            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, mode == RuntimeMode.Recovery);')) $one @('MEGA_A Path OOROO existing local physical path')
CheckRows 'ModesFollowTheEnum' (MiniEntry @(
    '            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, mode == RuntimeMode.Extra);')) $one @('MEGA_A Path OR existing local physical path') -Columns @(Get-RuntimeModes @('    internal enum RuntimeMode { Live, Extra }'))
CheckRefused 'OmittedSettingIsRefused' (MiniEntry @($readA)) $two 'generated 1 Entry settings but RuntimeDeployment names 2'
CheckRefused 'DuplicateReadIsRefused' (MiniEntry @($readA, '            string b = RequirePath(paths, RuntimeDeployment.ASetting, true, live);')) $two 'reads more than once: MEGA_A'
CheckRefused 'ReadOfAnUnnamedConstantIsRefused' (MiniEntry @($readA)) @{ BSetting = 'MEGA_B' } 'reads ASetting, which RuntimeDeployment does not name'
CheckRefused 'UnrecognisedReaderIsRefused' (MiniEntry @('            int a = Probe(RuntimeDeployment.ASetting, live, ref refusal);')) $one 'unrecognised setting read: Probe('
CheckRefused 'ReadInsideAnIfIsRefused' (MiniEntry @('            if (live) { string a = RequirePath(paths, RuntimeDeployment.ASetting, true, true); }')) $one 'unrecognised statement among setting reads: if (live)'
CheckRefused 'NestedConditionalArgumentIsRefused' (MiniEntry @('            string a = producing ? RequirePath(paths, RuntimeDeployment.ASetting, true, true) : null;')) $one 'unrecognised statement among setting reads: string a = producing ?'
CheckRefused 'UnsupportedConditionIsRefused' (MiniEntry @('            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, live && sharedWorker);')) $one 'unsupported condition: live && sharedWorker'
CheckRefused 'UnboundConditionNameIsRefused' (MiniEntry @('            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, elsewhere);')) $one 'unknown token elsewhere'
CheckRefused 'DirectEnvironmentReadIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            string other = Environment.GetEnvironmentVariable("MEGA_OTHER");')) $one 'other than through its one path reader'
CheckRefused 'ReaderWithALiteralNameIsRefused' (MiniEntry @('            string other = RequirePath(paths, "MEGA_OTHER", true, true);', $readA)) $one 'unrecognised setting read'
CheckRefused 'ReadOutsideReadDeploymentIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            string other = RequirePath(paths, RuntimeDeployment.ASetting, true, true);')) $one 'a setting is read outside ReadDeployment'
CheckRefused 'ChangedReaderSignatureIsRefused' (MiniEntry @($readA) -RequirePathSignature '        private static string RequirePath(IStartupPaths paths, string settingName, Need need)') $one 'no longer declares RequirePath'
CheckRefused 'AssignmentAmongReadsIsRefused' (MiniEntry @('            review = review || finalWait;', $readA)) $one 'unrecognised statement among setting reads: review = review || finalWait'
CheckRefused 'EarlyReturnAmongReadsIsRefused' (MiniEntry @($readA, '            if (mode == RuntimeMode.Review) return null;', '            string b = RequirePath(paths, RuntimeDeployment.BSetting, true, true);')) $two 'unrecognised statement among setting reads: if (mode'
CheckRefused 'StringLiteralFakeReadIsRefused' (MiniEntry @('            string a = null; Report("; string b = RequirePath(paths, RuntimeDeployment.ASetting, true, true); ");')) $one 'unrecognised statement among setting reads: string a = null'
CheckRefused 'LocalHelperEnvironmentReadIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('        private static string Raw(string setting) { return Environment.GetEnvironmentVariable(setting); }')) $one 'other than through its one path reader'
CheckRefused 'PluralEnvironmentReadIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            var all = Environment.GetEnvironmentVariables();')) $one 'other than through its one path reader'
CheckRefused 'ReplacedHelperEnvironmentReadIsRefused' (MiniEntry @($readA) -EnvironmentLine '            string raw = Environment.GetEnvironmentVariable("MEGA_OTHER");') $one 'other than through its one path reader'
CheckRefused 'TrailingConditionTokensAreRefused' (MiniEntry @('            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, live == false);')) $one 'unsupported condition: live == false'
CheckRefused 'NegatedConditionIsRefused' (MiniEntry @('            string a = RequirePath(paths, RuntimeDeployment.ASetting, true, !live);')) $one 'unsupported condition: !live'
CheckRefused 'SecondReadDeploymentCallIsRefused' (MiniEntry @($readA) $standardBools '            try { deployment = ReadDeployment(invocation.Mode, paths); }' @('            var other = ReadDeployment(RuntimeMode.Live, paths);')) $one 'its one ReadDeployment(invocation.Mode, paths) call'
CheckRefused 'ConditionalReadDeploymentCallIsRefused' (MiniEntry @($readA) $standardBools '            if (mode == RuntimeMode.Live) deployment = ReadDeployment(invocation.Mode, paths);') $one 'its one ReadDeployment(invocation.Mode, paths) call'
CheckRefused 'OneSettingUnderTwoConstantsIsRefused' (MiniEntry @($readA, '            string b = RequirePath(paths, RuntimeDeployment.BSetting, true, live);')) @{ ASetting = 'MEGA_A'; BSetting = 'MEGA_A' } 'names one setting under two constants'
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
#   Three named settings: the two storage destinations and the pinned browser. The runtime image and the evidence
#   policy are derived from this stage's layout, and the other 24 are the program's own internal profile.
Record 'CurrentSourceRowsEveryNamedSettingOnce' ($sourceNames.Count -eq 3 -and $actualSet -ceq $expectedSet) $sourceNames.Count $sourceRows.Count
$realSurfaceThrown = ''
try { Assert-ShippingSurface $sourceRows } catch { $realSurfaceThrown = $_.Exception.Message }
Record 'CurrentSourceSatisfiesTheShippingSurfaceBinding' ($realSurfaceThrown -ceq '') 'no refusal' $realSurfaceThrown
Record 'CurrentSourceNamesExactlyTheThreeExternalInputs' ($actualSet -ceq 'MEGA_BROWSER_EXECUTABLE MEGA_DATA_ROOT MEGA_PUBLICATION_ROOT') 'the three external inputs' $actualSet
$sampleByConstant = @{
  DataRootSetting = 'Path RRRRR existing local physical path'
  PublicationRootSetting = 'Path RRROO existing local physical path'
  BrowserExecutableSetting = 'Path ROOOO existing local physical path'
}
$rowByName = @{}
foreach ($row in $sourceRows) { $rowByName[$row.setting] = $row.kind + ' ' + (Letters $row $sourceModes) + ' ' + $row.note }
$wrongSamples = @($sampleByConstant.Keys | Where-Object { $rowByName[$sourceNames[$_]] -cne $sampleByConstant[$_] } | ForEach-Object { $_ + ': ' + $rowByName[$sourceNames[$_]] })
Record 'CurrentSourceSampledRowsMatchTheirReads' ($wrongSamples.Count -eq 0) $sampleByConstant $wrongSamples
Record 'CurrentSourceModesAreTheFiveDeclared' (($sourceModes -join ' ') -ceq ($modes -join ' ')) $modes $sourceModes

# -Prove configuration: the real source rows, then each refusal. Nothing launches; no -Prove runs.
# The publication-root character budget is the generator's named constant. It must equal the Entry's own producing
# limit in RuntimeDeployment, which refuses a longer root at startup; both are read from their sources here.
$publicationBudget = 44
$generatorBudget = @($ast.EndBlock.Statements | Where-Object { $_.Extent.Text -cmatch '^\$PublicationRootMaximum = (\d+)$' } | ForEach-Object { [int]$matches[1] })
$runtimeLimit = @([IO.File]::ReadAllLines((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Value.Data___RuntimeDeployment.cs')) | Where-Object { $_ -cmatch '^\s*internal const int MaximumProducingPublicationRootLength = (\d+);\s*$' } | ForEach-Object { [int]$matches[1] })
Record 'ProvePublicationBudgetEqualsTheRuntimeProducingLimit' ($generatorBudget.Count -eq 1 -and $runtimeLimit.Count -eq 1 -and $generatorBudget[0] -eq $publicationBudget -and $runtimeLimit[0] -eq $publicationBudget) "generator and runtime both $publicationBudget" ("generator $($generatorBudget -join ',') runtime $($runtimeLimit -join ',')")
function ProveCases([string]$Pub = 'C:\p\pub') { return @(Get-ProveCases 'C:\p\x.exe' 'C:\p\data' $Pub 'C:\p\s' 'C:\p\s\r.txt') }
$realThrown = ''; $realCases = @()
try { $realCases = @(ProveCases); Assert-ProveArrangement $realCases $sourceRows $publicationBudget } catch { $realThrown = $_.Exception.Message }
Record 'ProveRealArrangementsAreComplete' ($realCases.Count -eq 11 -and $realThrown -ceq '') 'eleven complete arrangements' ("$($realCases.Count) cases; " + $realThrown)
function ProveRow([string]$Setting, [string]$Live, [string]$Review) { return [pscustomobject]@{ setting = $Setting; Live = $Live; SharedWorker = $Live; Recovery = $Live; Review = $Review; FinalWait = 'Ignored' } }
$proveRows = @((ProveRow 'MEGA_A' 'Required' 'Required'), (ProveRow 'MEGA_B' 'Required' 'Ignored'))
function ProveCase([object[]]$Arguments, $Held, [string]$Text = 't', $Omits = $null) { return ,@(,@('c', $Arguments, $Held, @(2), $Text, $null, $Omits)) }
CheckThrows 'ProveMissingKeyInPositiveCaseIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{ MEGA_A = '1' })) $proveRows 44 } 'lacks MEGA_B for Live'
CheckThrows 'ProveOmitAllCaseHoldingAKeyIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{ MEGA_A = '1' } 'deployment refused: MEGA_A is missing' 'all')) $proveRows 44 } 'names every setting omitted'
CheckThrows 'ProveOmitAllRefusesOnItsFirstRequiredRead' { Assert-ProveArrangement @((ProveCase @('x') @{} 'deployment refused: MEGA_B is missing' 'all')) $proveRows 44 } 'so it refuses on MEGA_A'
CheckThrows 'ProveCaseBeforeAnyReadHoldingASettingIsRefused' { Assert-ProveArrangement @((ProveCase @() @{ MEGA_A = '1' })) $proveRows 44 } 'refuses before any read but holds settings'
CheckThrows 'ProveModeWithoutARequiredRowIsRefused' { Assert-ProveArrangement @((ProveCase @('x') @{})) @() 44 } 'has no Required row for Live'
$modeSource = ([IO.File]::ReadAllText((Join-Path $repository 'ProductionRealization\TestExecution\Settles_ExecutionObligations\Value.Data___WorkerLaunchTerms.cs'))) + "`n" +
  ([IO.File]::ReadAllText((Join-Path $repository 'ProductionRealization\TestExecution\Runs_RuntimeCommands\Component.Computation___RuntimeArguments.cs')))
$modeConstants = @('SharedWorkerMode = "--mega-shared-worker"', 'RecoverFlag = "--mega-recover"', 'ReviewFlag = "--mega-review"', 'FinalWaitFlag = "--mega-final-wait"')
$modeAnswers = @((Get-ProveMode @()), (Get-ProveMode @('--mega-bogus')), (Get-ProveMode @('x')), (Get-ProveMode @('--mega-shared-worker')), (Get-ProveMode @('--mega-recover')), (Get-ProveMode @('--mega-review')), (Get-ProveMode @('--mega-final-wait')))
$modesExpected = @($null, $null, 'Live', 'SharedWorker', 'Recovery', 'Review', 'FinalWait')
$modeSame = $true; for ($i = 0; $i -lt 7; $i++) { if ($modeAnswers[$i] -cne $modesExpected[$i]) { $modeSame = $false } }
Record 'ProveModeFollowsTheEntryArguments' ($modeSame -and @($modeConstants | Where-Object { -not $modeSource.Contains($_) }).Count -eq 0) ($modesExpected -join ',') ($modeAnswers -join ',')
# The managed-review-small-v1 profile's own identity and malformed-value refusals are RETIRED with it: it supplied
# operator dimensions that are the program's internal profile now, so there is no profile text left to refuse.
# What survived it is checked here instead - that a -Prove case cannot hold a setting no Entry row reads, and the
# publication-root character budget's behavioural enforcement.
$unreadAnswer = ''; try { Assert-ProveArrangement @((ProveCase @('x') @{ MEGA_A = '1'; MEGA_B = '1'; MEGA_Z = '1' })) $proveRows 44 } catch { $unreadAnswer = $_.Exception.Message }
Record 'ProveCaseHoldingAnUnreadSettingIsRefused' ($unreadAnswer -clike '*holds MEGA_Z, which no Entry row reads*') 'refused' $unreadAnswer
# The budget is the generator's own named constant now, and this keeps the independent literal expectation plus the
# real behavioural enforcement by Assert-ProveArrangement.
$atBudget = 'C:\' + ('p' * 41)
$budgetRows = @($proveRows) + @((ProveRow 'MEGA_PUBLICATION_ROOT' 'Required' 'Optional'))
function BudgetAnswer([object[]]$Arguments, [string]$Root) { try { Assert-ProveArrangement @((ProveCase $Arguments @{ MEGA_A = '1'; MEGA_B = '1'; MEGA_PUBLICATION_ROOT = $Root })) $budgetRows 44; return '' } catch { return $_.Exception.Message } }
$budgetAnswers = @((BudgetAnswer @('x') $atBudget), (BudgetAnswer @('x') ($atBudget + 'p')), (BudgetAnswer @('--mega-review') ($atBudget + 'p')), (BudgetAnswer @('--mega-shared-worker') ($atBudget + 'p')), (BudgetAnswer @('--mega-recover') ($atBudget + 'p')))
Record 'ProvePublicationBudgetIsEnforcedForProducingModes' ($publicationBudget -eq 44 -and $atBudget.Length -eq 44 -and $budgetAnswers[0] -ceq '' -and $budgetAnswers[1] -clike '*over the budget of 44*' -and $budgetAnswers[2] -ceq '' -and $budgetAnswers[3] -clike '*over the budget of 44*' -and $budgetAnswers[4] -clike '*over the budget of 44*') 'budget 44 enforced for producing modes only' ($budgetAnswers -join ' | ')
$proveBlock = @($ast.EndBlock.Statements | Where-Object { $_.Extent.Text.StartsWith('if ($Prove) {') })
$proveText = if ($proveBlock.Count -eq 1) { $proveBlock[0].Extent.Text } else { '' }
$proveOrder = @('$cases = @(Get-ProveCases $exe $data $pub $scratch $report)', 'Assert-ProveArrangement $cases @($m.settings.entry) $PublicationRootMaximum', 'catch { $configurationProblem = $_.Exception.Message }', 'configurationComplete = ($null -eq $configurationProblem)', 'configurationProblem = $configurationProblem', 'if ($null -ne $configurationProblem) { Save-JobEvidence $json $record; Fail ', 'foreach ($case in $cases) {', 'RunWithEnvironment(')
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
$refusalCase = OutcomeCase @(2) @('deployment refused: MEGA_DATA_ROOT is missing')
$refusalLine = $refusalCase[4][0] + [Environment]::NewLine
Record 'CaseOutcomeWrongNonzeroExitFailsARefusal' (-not (Test-CaseOutcome $refusalCase (OutcomeJob 3) '' $refusalLine)) $false $null
Record 'CaseOutcomeForcedCleanupNeverCountsAsEnded' (-not (Test-CaseOutcome $refusalCase (OutcomeJob 2 @{ ForcedCleanup = $true }) '' $refusalLine)) $false $null
Record 'CaseOutcomeRefusalAcceptsItsSingleStderrLine' (Test-CaseOutcome $refusalCase (OutcomeJob 2) '' $refusalLine) $true $null
Record 'CaseOutcomeRefusalRejectsMissingDiagnostic' (-not (Test-CaseOutcome $refusalCase (OutcomeJob 2) '' '')) $false $null
Record 'CaseOutcomeRefusalRejectsTheWrongReason' (-not (Test-CaseOutcome $refusalCase (OutcomeJob 2) '' ($refusalLine.Replace('MEGA_DATA_ROOT', 'MEGA_BROWSER_EXECUTABLE')))) $false $null
Record 'CaseOutcomeRefusalRejectsStdoutEvenWithItsOwnStderr' (-not (Test-CaseOutcome $refusalCase (OutcomeJob 2) 'unexpected stdout' $refusalLine)) $false $null
Record 'CaseOutcomeRefusalRejectsASecondLine' (-not (Test-CaseOutcome $refusalCase (OutcomeJob 2) '' ($refusalLine + $refusalLine))) $false $null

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

# Copy-SettingsIfAbsent: the actual no-overwrite primitive the active evidence-settings sibling uses, exercised
# directly against real files under a fresh, owned, short TEMP folder - no staging, no build, no real profile.
$copyScratch = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
try {
  New-Item -ItemType Directory -Path $copyScratch | Out-Null
  $copySource = Join-Path $copyScratch 'source.default'
  [IO.File]::WriteAllText($copySource, 'the shipped default bytes', [Text.UTF8Encoding]::new($false))
  # A: the active file is absent -> copied, and its bytes are exactly the source's.
  $destA = Join-Path $copyScratch 'absent.evidence.settings'
  $copiedA = Copy-SettingsIfAbsent $copySource $destA
  Record 'CopyIfAbsent_WhenDestinationIsAbsent_CopiesExactBytes' ($copiedA -eq $true -and [IO.File]::ReadAllText($destA) -ceq 'the shipped default bytes') $true ($copiedA.ToString() + '; ' + [IO.File]::ReadAllText($destA))
  # B: the active file already holds different, real (operator-edited) bytes -> left untouched byte-for-byte.
  $destB = Join-Path $copyScratch 'preexisting.evidence.settings'
  [IO.File]::WriteAllText($destB, 'an operator already edited this', [Text.UTF8Encoding]::new($false))
  $copiedB = Copy-SettingsIfAbsent $copySource $destB
  Record 'CopyIfAbsent_WhenDestinationAlreadyExists_PreservesItsExistingBytesByteForByte' ($copiedB -eq $false -and [IO.File]::ReadAllText($destB) -ceq 'an operator already edited this') $false ($copiedB.ToString() + '; ' + [IO.File]::ReadAllText($destB))
  # A second call at the now-populated destA (idempotent re-run) behaves exactly like case B: left untouched.
  $copiedA2 = Copy-SettingsIfAbsent $copySource $destA
  Record 'CopyIfAbsent_CalledAgainAtAnAlreadyPopulatedDestination_LeavesItUntouched' ($copiedA2 -eq $false -and [IO.File]::ReadAllText($destA) -ceq 'the shipped default bytes') $false $copiedA2
  # C: a genuine other failure (the destination's own parent folder does not exist) is rethrown, never
  # mistaken for "already there" - the bar against silently swallowing a real problem.
  $destC = Join-Path $copyScratch 'no-such-folder\active.evidence.settings'
  CheckThrows 'CopyIfAbsent_WhenCopyFailsForAnyOtherReason_Rethrows' { Copy-SettingsIfAbsent $copySource $destC } 'Could not find a part of the path'
}
finally { if (Test-Path -LiteralPath $copyScratch) { Remove-Item -LiteralPath $copyScratch -Recurse -Force } }

$failed = @($results | Where-Object { -not $_.passed })
$expectedCases = $results.Count
$record = [ordered]@{
  schema = 'shipping-setting-comment-control/v3'; atUtc = [DateTime]::UtcNow.ToString('o')
  subject = $subject; subjectSha256 = (Get-FileHash -LiteralPath $subject -Algorithm SHA256).Hash.ToLowerInvariant()
  control = $PSCommandPath; controlSha256 = (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash.ToLowerInvariant()
  fixture = $fixture; fixtureSha256 = (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash.ToLowerInvariant()
  powershell = $PSVersionTable.PSVersion.ToString(); expected = $expectedCases; executed = $results.Count; failed = $failed.Count; results = $results
  scope = 'Actual local parser function ASTs only, over synthetic sources and the current source text, plus Copy-SettingsIfAbsent exercised against real files under one fresh, owned, short TEMP folder removed at the end. Full staging/prove/verify and source initializers were not invoked; no child subject, install, real profile or environment mutation.'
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
