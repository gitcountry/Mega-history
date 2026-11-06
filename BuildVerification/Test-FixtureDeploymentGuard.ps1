# Controls for the one admitted self-location capability: Assembly.GetExecutingAssembly().Location at
# Mega.Automation.RunnerIntegration.FixtureDeployment, kind Mechanism, in the fixture Entry assembly.
# Each case is compiled twice against the pinned references: once with no analyzer, which must succeed, so a
# guarded failure is the guard's verdict and never an incidental C# error; then with a guard. The admitted
# chain must be refused by -PriorGuard (the guard built before the capability) and allowed by -Guard; every
# other API, receiver, site, role, kind, assembly or source-lookalike must stay refused by both.
# Nothing product is donated: every case is a fresh minimal source file written here.
#   -Guard <...\Mega.ArchitectureChecks.dll> -PriorGuard <...> -Workspace <fresh folder> [-EvidencePath <json>]
param(
  [Parameter(Mandatory = $true)][string]$Guard,
  [Parameter(Mandatory = $true)][string]$PriorGuard,
  [Parameter(Mandatory = $true)][string]$Workspace,
  [string]$EvidencePath = ''
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Workspace) { throw "fresh control workspace required: $Workspace" }
foreach ($analyzer in $Guard, $PriorGuard) { if (-not (Test-Path -LiteralPath $analyzer -PathType Leaf)) { throw "no guard assembly at $analyzer" } }
New-Item -ItemType Directory -Path $Workspace | Out-Null
$dotnetRoot = if ($env:DOTNET_ROOT) { $env:DOTNET_ROOT } else { Join-Path $env:USERPROFILE '.dotnet' }
$dotnet = Join-Path $dotnetRoot 'dotnet.exe'
$csc = Join-Path $dotnetRoot 'sdk/10.0.302/Roslyn/bincore/csc.dll'
$framework = 'C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2'
foreach ($tool in $dotnet, $csc) { if (-not (Test-Path -LiteralPath $tool -PathType Leaf)) { throw "no pinned tool at $tool" } }
$references = @('mscorlib.dll', 'System.dll', 'System.Core.dll') | ForEach-Object { Join-Path $framework $_ }

# The real site: assembly name, namespace and the pinned folder BoundaryGuard requires for this exact
# assembly name (PinnedFixtureAssembly -> PinnedFixtureFolder, ComponentGuard.cs:43-45). Every production case
# below is placed there, with the one owning *.Entry.csproj the placement check looks for when the compiled
# assembly name is this exact pinned name; the test case mirrors the same folder under the test root with the
# non-Entry csproj its own TestBox placement expects.
$siteAssembly = 'Mega.Automation.RunnerIntegration'
$siteNamespace = 'Mega.Automation.RunnerIntegration'
$siteFolder = 'TestRunnerIntegration/Exposes_FitSharpFixture'
$entryCsproj = 'Exposes_FitSharpFixture.Entry.csproj'
$mirrorCsproj = 'Exposes_FitSharpFixture.csproj'
$testAssembly = 'Mega.Tests.TestRunnerIntegration.Exposes_FitSharpFixture'
$admitted = 'global::System.Reflection.Assembly.GetExecutingAssembly().Location'

# Body: one statement returning text, so every case differs by that statement alone.
$cases = @(
  @{ Name = 'admitted.chain'; Body = "return $admitted;"; Admitted = $true }
  @{ Name = 'receiver.local'; Body = "var own = global::System.Reflection.Assembly.GetExecutingAssembly(); return own.Location;" }
  @{ Name = 'receiver.parameter'; Body = "return Read(global::System.Reflection.Assembly.GetExecutingAssembly());"; Extra = 'private static string Read(global::System.Reflection.Assembly supplied) { return supplied.Location; }' }
  @{ Name = 'receiver.field'; Body = "return Held.Location;"; Extra = 'private static readonly global::System.Reflection.Assembly Held = global::System.Reflection.Assembly.GetExecutingAssembly();' }
  @{ Name = 'api.load'; Body = "return global::System.Reflection.Assembly.Load(""Mega.Other"").FullName;" }
  @{ Name = 'api.entryassembly'; Body = "return global::System.Reflection.Assembly.GetEntryAssembly().Location;" }
  @{ Name = 'api.callingassembly'; Body = "return global::System.Reflection.Assembly.GetCallingAssembly().Location;" }
  @{ Name = 'api.codebase'; Body = "return global::System.Reflection.Assembly.GetExecutingAssembly().CodeBase;" }
  @{ Name = 'api.gettypes'; Body = "return global::System.Reflection.Assembly.GetExecutingAssembly().GetTypes().Length.ToString();" }
  @{ Name = 'api.gettype'; Body = "return global::System.Reflection.Assembly.GetExecutingAssembly().GetType(""X"").FullName;" }
  @{ Name = 'api.createinstance'; Body = "return global::System.Reflection.Assembly.GetExecutingAssembly().CreateInstance(""X"").ToString();" }
  @{ Name = 'api.customattributes'; Body = "return global::System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(false).Length.ToString();" }
  @{ Name = 'api.assemblyname'; Body = "return global::System.Reflection.Assembly.GetExecutingAssembly().GetName().Name;" }
  @{ Name = 'api.manifestmodule'; Body = "return global::System.Reflection.Assembly.GetExecutingAssembly().ManifestModule.Name;" }
  @{ Name = 'api.methodbase'; Body = "return global::System.Reflection.MethodBase.GetCurrentMethod().Name;" }
  @{ Name = 'api.typeof-assembly'; Body = "return typeof(FixtureDeployment).Assembly.Location;" }
  @{ Name = 'site.other-type'; Body = "return $admitted;"; Type = 'OtherDeployment' }
  @{ Name = 'role.entry'; Body = "return $admitted;"; Marker = 'Component.Entry' }
  @{ Name = 'role.composition'; Body = "return $admitted;"; Marker = 'Wiring.Composition' }
  @{ Name = 'role.state'; Body = "return $admitted;"; Marker = 'Component.State' }
  @{ Name = 'role.lifetime'; Body = "return $admitted;"; Marker = 'Component.Lifetime' }
  @{ Name = 'kind.test'; Body = "return $admitted;"; Marker = 'Assertion.Unit'; Test = $true; Assembly = $testAssembly }
  # Deliberately placed at the one pinned production folder under a DIFFERENT compiled assembly name: the
  # placement check's own expected-name comparison (BoundaryGuard AssemblyNameOf) then co-fires MEGA005
  # alongside MEGA012 from OwnPackageAnchor's own assembly-name check. That second diagnostic is the intentional,
  # narrowly-named structural consequence of this one case's wrong-assembly premise, not an incidental C# error
  # and not a reason to relax the single-MEGA012 bar every other case keeps.
  @{ Name = 'project.other-assembly'; Body = "return $admitted;"; Assembly = 'Mega.Other.RunnerIntegration'; Diagnostics = @('MEGA005', 'MEGA012') }
  @{ Name = 'source.lookalike'; Body = "return fake::System.Reflection.Assembly.GetExecutingAssembly().Location;"; Fake = $true }
)

# A same-named source type is no authority: the lookalike resolves to this fixture, not the pinned corlib.
# This same-full-name collision against the referenced mscorlib's real System.Reflection.Assembly is exactly
# what makes it a lookalike, and csc expects it: CS0436 names the resolution (the locally declared type wins)
# rather than failing to compile. -nowarn:0436 only on this one fixture's own compile accepts that expected,
# intentional conflict; it does not relax -warnaserror+ for any guarded case below.
$fakeSource = Join-Path $Workspace 'Lookalike.cs'
$fakeDll = Join-Path $Workspace 'Lookalike.dll'
[IO.File]::WriteAllText($fakeSource, 'namespace System.Reflection { public class Assembly { public string Location { get { return string.Empty; } } public static Assembly GetExecutingAssembly() { return new Assembly(); } } }')
$fakeArgs = @('-noconfig', '-nologo', '-nostdlib+', '-langversion:7.3', '-target:library', '-warnaserror+', '-nowarn:0436', ('-out:' + $fakeDll)) +
  @($references | ForEach-Object { '-reference:' + $_ }) + @($fakeSource)
& $dotnet exec $csc @fakeArgs 2>&1 | Set-Content -LiteralPath (Join-Path $Workspace 'lookalike.log')
if ($LASTEXITCODE -ne 0) { throw 'the lookalike fixture did not compile' }

$results = @()
$wrong = 0
for ($index = 0; $index -lt $cases.Count; $index++) {
  $case = $cases[$index]
  $marker = if ($case.Marker) { $case.Marker } else { 'Component.Mechanism' }
  $type = if ($case.Type) { $case.Type } else { 'FixtureDeployment' }
  $assembly = if ($case.Assembly) { $case.Assembly } else { $siteAssembly }
  $root = Join-Path $Workspace ($index + 1).ToString('00')
  $sourceRoot = Join-Path $root 'src'
  $testRoot = Join-Path $root 'vc'
  $holder = if ($case.Test) { $testRoot } else { $sourceRoot }
  $directory = Join-Path $holder $siteFolder
  New-Item -ItemType Directory -Path $directory -Force | Out-Null
  New-Item -ItemType Directory -Path $sourceRoot -Force | Out-Null
  New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
  # The owning project the placement check looks for, same folder, the opposite root from the probe source so
  # it is never itself compiled. A test case mirrors a TestBox over this real production Box (no Entry suffix,
  # Identify's Role.TestBox branch); every other case is this exact pinned Entry (its own name match requires
  # the one *.Entry.csproj recursively under the folder). The deliberately wrong-assembly case gets neither, so
  # its own expected MEGA005 comes from the plain name mismatch, not from an entry/non-entry project conflict.
  if ($case.Test) {
    $productionMirror = Join-Path $sourceRoot $siteFolder
    New-Item -ItemType Directory -Path $productionMirror -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $productionMirror $mirrorCsproj), '<Project />')
  } elseif ($case.Name -ne 'project.other-assembly') {
    [IO.File]::WriteAllText((Join-Path $directory $entryCsproj), '<Project />')
  }
  $file = Join-Path $directory ($marker + '___' + $type + '.cs')
  # Every marker here resolves to a known kind (Mechanism/Entry/Composition/State/Lifetime) or an assertion
  # marker, so BoundaryGuard's HeaderFor requires the full three-line Engineering header for all of them alike
  # (CommentGrammar.cs:36-48); there is no PurposeOnly-only marker among these cases.
  $header = '//◆ Names this package''s own deployed location.' + "`n" +
    '//◆ Best-known arts: platform adapter; least authority.' + "`n" + '//◇ Minimal sufficiency: one own-location answer.' + "`n"
  $extra = if ($case.Extra) { ' ' + $case.Extra } else { '' }
  $code = $header + $(if ($case.Fake) { 'extern alias fake;' + "`n" } else { '' }) +
    'namespace ' + $siteNamespace + ' { internal sealed class ' + $type + ' {' + $extra +
    ' internal string Where() { ' + $case.Body + ' } } }'
  [IO.File]::WriteAllText($file, $code)
  $configuration = Join-Path $root 'probe.globalconfig'
  [IO.File]::WriteAllLines($configuration, @('is_global = true', ('build_property.MegaSourceRoot = ' + $sourceRoot + '\'), ('build_property.MegaTestRoot = ' + $testRoot + '\')))
  $baseArgs = @('-noconfig', '-nologo', '-nostdlib+', '-langversion:7.3', '-target:library', '-warn:4', '-warnaserror-', ('-out:' + (Join-Path $root ($assembly + '.dll')))) +
    @($references | ForEach-Object { '-reference:' + $_ })
  if ($case.Fake) { $baseArgs += '-reference:fake=' + $fakeDll }
  $plain = @(& $dotnet exec $csc @baseArgs $file 2>&1 | ForEach-Object { [string]$_ })
  $plainExit = $LASTEXITCODE
  [IO.File]::WriteAllLines((Join-Path $root 'plain.log'), $plain)
  $observed = [ordered]@{}
  foreach ($analyzer in @(@{ Label = 'current'; Path = $Guard }, @{ Label = 'prior'; Path = $PriorGuard })) {
    $guardedArgs = $baseArgs + @(('-analyzer:' + $analyzer.Path), ('-analyzerconfig:' + $configuration), $file)
    $guarded = @(& $dotnet exec $csc @guardedArgs 2>&1 | ForEach-Object { [string]$_ })
    $guardedExit = $LASTEXITCODE
    [IO.File]::WriteAllLines((Join-Path $root ($analyzer.Label + '.log')), $guarded)
    $ids = @($guarded | ForEach-Object { if ($_ -match '\berror (MEGA\d+|CS\d+|AD\d+):') { $Matches[1] } } | Sort-Object -Unique)
    $observed[$analyzer.Label] = [ordered]@{ exit = $guardedExit; diagnostics = $ids }
  }
  # Admitted: refused by the prior guard and allowed by the current one. Refused: the case's expected
  # diagnostic set from both, and the unguarded compile must have succeeded in every case, so no verdict rests
  # on a C# error. Every case keeps exactly MEGA012 alone except the one deliberately wrong-assembly case,
  # whose second, narrowly named diagnostic is declared above, not accepted by a loosened general predicate.
  $expectedDiagnostics = @($(if ($case.Diagnostics) { $case.Diagnostics } else { @('MEGA012') }) | Sort-Object)
  $refusedBy = { param($seen) $seen.exit -ne 0 -and @(@($seen.diagnostics | Sort-Object) -join ',') -eq ($expectedDiagnostics -join ',') }
  $pass = $plainExit -eq 0 -and $(if ($case.Admitted) {
      $observed['current'].exit -eq 0 -and (& $refusedBy $observed['prior'])
    } else {
      (& $refusedBy $observed['current']) -and (& $refusedBy $observed['prior'])
    })
  if (-not $pass) { $wrong++ }
  $results += [ordered]@{ name = $case.Name; expected = $(if ($case.Admitted) { 'AdmittedNowRefusedBefore' } else { 'Refused:' + ($expectedDiagnostics -join ',') });
    plainExit = $plainExit; current = $observed['current']; prior = $observed['prior']; pass = $pass;
    marker = $marker; type = $type; assembly = $assembly; test = [bool]$case.Test;
    sourceSha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant(); folder = $root }
  Write-Output ('{0,-28} {1} plain={2} current={3} prior={4} diagnostics={5}' -f $case.Name, $(if ($pass) { 'PASS' } else { 'FAIL' }),
    $plainExit, $observed['current'].exit, $observed['prior'].exit, (($observed['current'].diagnostics + $observed['prior'].diagnostics | Sort-Object -Unique) -join ','))
}
$record = [ordered]@{ schema = 'mega-fixture-deployment-guard-controls/v1'; guard = (Get-FileHash -LiteralPath $Guard -Algorithm SHA256).Hash.ToLowerInvariant();
  priorGuard = (Get-FileHash -LiteralPath $PriorGuard -Algorithm SHA256).Hash.ToLowerInvariant(); workspace = $Workspace;
  utc = (Get-Date).ToUniversalTime().ToString('o'); cases = $results.Count; failed = $wrong; results = $results }
if ($EvidencePath) { $record | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $EvidencePath -Encoding utf8 }
Write-Output ("$($results.Count) cases, $wrong failed")
if ($wrong -ne 0) { throw "$wrong control case(s) did not hold" }
