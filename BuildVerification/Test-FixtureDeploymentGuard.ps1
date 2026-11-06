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

# The real site: assembly name, namespace, type name, file marker and folder depth of the authored Mechanism.
$siteAssembly = 'Mega.Automation.RunnerIntegration'
$siteNamespace = 'Mega.Automation.RunnerIntegration'
$siteFolder = 'Automation/RunnerIntegration'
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
  @{ Name = 'kind.test'; Body = "return $admitted;"; Marker = 'Assertion.Unit'; Test = $true }
  @{ Name = 'project.other-assembly'; Body = "return $admitted;"; Assembly = 'Mega.Other.RunnerIntegration' }
  @{ Name = 'source.lookalike'; Body = "return fake::System.Reflection.Assembly.GetExecutingAssembly().Location;"; Fake = $true }
)

# A same-named source type is no authority: the lookalike resolves to this fixture, not the pinned corlib.
$fakeSource = Join-Path $Workspace 'Lookalike.cs'
$fakeDll = Join-Path $Workspace 'Lookalike.dll'
[IO.File]::WriteAllText($fakeSource, 'namespace System.Reflection { public class Assembly { public string Location { get { return string.Empty; } } public static Assembly GetExecutingAssembly() { return new Assembly(); } } }')
$fakeArgs = @('-noconfig', '-nologo', '-nostdlib+', '-langversion:7.3', '-target:library', '-warnaserror+', ('-out:' + $fakeDll)) +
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
  $file = Join-Path $directory ($marker + '___' + $type + '.cs')
  $header = '//◆ Names this package''s own deployed location.' + "`n"
  if ($marker.StartsWith('Component.') -or $marker.StartsWith('Wiring.')) {
    $header += '//◆ Best-known arts: platform adapter; least authority.' + "`n" + '//◇ Minimal sufficiency: one own-location answer.' + "`n"
  }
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
  # Admitted: refused by the prior guard and allowed by the current one. Refused: MEGA012 from both, and the
  # unguarded compile must have succeeded in every case, so no verdict rests on a C# error.
  $refusedBy = { param($seen) $seen.exit -ne 0 -and $seen.diagnostics.Count -eq 1 -and $seen.diagnostics[0] -eq 'MEGA012' }
  $pass = $plainExit -eq 0 -and $(if ($case.Admitted) {
      $observed['current'].exit -eq 0 -and (& $refusedBy $observed['prior'])
    } else {
      (& $refusedBy $observed['current']) -and (& $refusedBy $observed['prior'])
    })
  if (-not $pass) { $wrong++ }
  $results += [ordered]@{ name = $case.Name; expected = $(if ($case.Admitted) { 'AdmittedNowRefusedBefore' } else { 'MEGA012Always' });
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
