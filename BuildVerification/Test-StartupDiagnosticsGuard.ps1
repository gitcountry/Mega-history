# Controls for the one admitted startup refusal-presentation capability at an Entry component: exactly
# Console.Error.WriteLine(TEXT) written as one expression, and System.ArgumentException's own Message read on a
# variable a catch clause declared. Each case is compiled twice against the pinned references: once with no
# analyzer, which must succeed, so a guarded failure is the guard's verdict and never an incidental C# error;
# then with the current guard. Each admitted chain must compile; every refused API, receiver, overload,
# member, role or exception type must produce exactly its declared diagnostics. A Mechanism remains allowed
# to call external technology; its control is an admission claim.
# Nothing product is donated: every case is a fresh minimal source file written here.
#   -Guard <...\Mega.ArchitectureChecks.dll> -Workspace <fresh folder> [-EvidencePath <json>]
param(
  [Parameter(Mandatory = $true)][string]$Guard,
  [Parameter(Mandatory = $true)][string]$Workspace,
  [string]$EvidencePath = ''
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Workspace) { throw "fresh control workspace required: $Workspace" }
if (-not (Test-Path -LiteralPath $Guard -PathType Leaf)) { throw "no guard assembly at $Guard" }
New-Item -ItemType Directory -Path $Workspace | Out-Null
# Explicit, owned temporary root for every child compile: nothing of this control reaches the shared user TEMP,
# and every produced log and output folder below is preserved for review rather than cleaned up.
$temporary = Join-Path $Workspace 'tmp'
New-Item -ItemType Directory -Path $temporary | Out-Null
$env:TEMP = $temporary
$env:TMP = $temporary
$dotnetRoot = if ($env:DOTNET_ROOT) { $env:DOTNET_ROOT } else { Join-Path $env:USERPROFILE '.dotnet' }
$dotnet = Join-Path $dotnetRoot 'dotnet.exe'
$csc = Join-Path $dotnetRoot 'sdk/10.0.302/Roslyn/bincore/csc.dll'
$framework = 'C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2'
foreach ($tool in $dotnet, $csc) { if (-not (Test-Path -LiteralPath $tool -PathType Leaf)) { throw "no pinned tool at $tool" } }
$references = @('mscorlib.dll', 'System.dll', 'System.Core.dll') | ForEach-Object { Join-Path $framework $_ }
# The comment marker by code point, not as a literal: this file has no byte-order mark, so a Windows
# PowerShell host would otherwise decode them with its ANSI code page and every probe source would break the
# comment grammar (MEGA017) instead of exercising the capability under test.
$mark = [string][char]0x25C6

# The real site of the capability: the startup/CLI boundary's own assembly name, the folder its node sits in and
# the one owning *.Entry.csproj the placement check looks for. Classify resolves this four-part name ending in
# Entry to Role.Entry (BoundaryGuard.cs:721), which is the role the amendment is scoped to; the role cases below
# keep this same assembly and vary only the file marker, exactly as the production tree already mixes markers in
# an Entry project.
$siteAssembly = 'Mega.TestExecution.Runs_RuntimeCommands.Entry'
$siteNamespace = 'Mega.TestExecution.Runs_RuntimeCommands'
$siteFolder = 'TestExecution/Runs_RuntimeCommands'
$entryCsproj = 'Runs_RuntimeCommands.Entry.csproj'
$stderrChain = 'global::System.Console.Error.WriteLine(text);'
$caughtMessage = 'try { Probe(); } catch (global::System.ArgumentException failure) { return failure.Message.Length; }'
$probe = 'private static void Probe() { }'

# Body: statements of one int-returning operation, so every case differs by those statements alone.
$cases = @(
  @{ Name = 'stderr.admitted.chain'; Body = "$stderrChain return 2;"; Admitted = $true }
  @{ Name = 'message.admitted.caught'; Body = "$caughtMessage return 0;"; Extra = $probe; Admitted = $true }
  # Console.Out and other Console APIs: the amendment names one property and one write, not a console capability.
  @{ Name = 'stderr.console.out'; Body = "global::System.Console.Out.WriteLine(text); return 2;" }
  @{ Name = 'stderr.console.readline'; Body = "return global::System.Console.ReadLine().Length;" }
  @{ Name = 'stderr.console.openstandarderror'; Body = "global::System.Console.OpenStandardError().Flush(); return 2;" }
  # The receiver, not the member name, is the control: a stored, held or received writer is a different capability.
  @{ Name = 'stderr.receiver.local'; Body = "global::System.IO.TextWriter writer = global::System.Console.Error; writer.WriteLine(text); return 2;" }
  @{ Name = 'stderr.receiver.field'; Body = "Held.WriteLine(text); return 2;"; Extra = 'private static readonly global::System.IO.TextWriter Held = global::System.Console.Error;' }
  @{ Name = 'stderr.receiver.parameter'; Body = "Say(global::System.Console.Error, text); return 2;"; Extra = 'private static void Say(global::System.IO.TextWriter writer, string line) { writer.WriteLine(line); }' }
  @{ Name = 'stderr.filewriter'; Body = "using (global::System.IO.StreamWriter writer = new global::System.IO.StreamWriter(text)) { writer.WriteLine(text); } return 2;" }
  # The exact write: one string overload of WriteLine, nothing else on that same stream.
  @{ Name = 'stderr.write.not-writeline'; Body = "global::System.Console.Error.Write(text); return 2;" }
  @{ Name = 'stderr.writeline.nonstring'; Body = "global::System.Console.Error.WriteLine(2); return 2;" }
  @{ Name = 'stderr.writeline.noargument'; Body = "global::System.Console.Error.WriteLine(); return 2;" }
  @{ Name = 'stderr.flush'; Body = "global::System.Console.Error.Flush(); return 2;" }
  # The caught refusal text: this exception type, this member, this receiver origin.
  @{ Name = 'message.general-exception'; Body = "try { Probe(); } catch (global::System.Exception failure) { return failure.Message.Length; } return 0;"; Extra = $probe }
  @{ Name = 'message.derived-exception'; Body = "try { Probe(); } catch (global::System.ArgumentNullException failure) { return failure.Message.Length; } return 0;"; Extra = $probe }
  @{ Name = 'message.receiver.parameter'; Body = "return Read(new global::System.ArgumentException(text));"; Extra = 'private static int Read(global::System.ArgumentException failure) { return failure.Message.Length; }' }
  @{ Name = 'message.receiver.local'; Body = "global::System.ArgumentException held = new global::System.ArgumentException(text); return held.Message.Length;" }
  @{ Name = 'message.other-member.stacktrace'; Body = "try { Probe(); } catch (global::System.ArgumentException failure) { return failure.StackTrace.Length; } return 0;"; Extra = $probe }
  # Other roles gain nothing: the amendment lives inside the Entry-only startup vocabulary.
  @{ Name = 'role.lifetime.stderr'; Body = "$stderrChain return 2;"; Marker = 'Component.Lifetime' }
  @{ Name = 'role.composition.stderr'; Body = "$stderrChain return 2;"; Marker = 'Wiring.Composition' }
  @{ Name = 'role.state.message'; Body = "$caughtMessage return 0;"; Extra = $probe; Marker = 'Component.State' }
  # Not a refusal claim: a Mechanism is where technology is isolated, so TargetProblem already admits ANY
  # external target there (ComponentGuard.cs "technology is isolated in Mechanism") and did so before this
  # amendment too. The sound bar is therefore that both guards keep agreeing with each other, and that their
  # agreed diagnostic set does not include MEGA012 - not that either one refuses it.
  @{ Name = 'role.mechanism.admitted'; Body = "$stderrChain return 2;"; Marker = 'Component.Mechanism'; Admitted = $true }
)

$results = @()
$wrong = 0
for ($index = 0; $index -lt $cases.Count; $index++) {
  $case = $cases[$index]
  $marker = if ($case.Marker) { $case.Marker } else { 'Component.Entry' }
  $root = Join-Path $Workspace ($index + 1).ToString('00')
  $sourceRoot = Join-Path $root 'src'
  $testRoot = Join-Path $root 'vc'
  $directory = Join-Path $sourceRoot $siteFolder
  New-Item -ItemType Directory -Path $directory -Force | Out-Null
  New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
  [IO.File]::WriteAllText((Join-Path $directory $entryCsproj), '<Project />')
  $file = Join-Path $directory ($marker + '___StartupDiagnostics.cs')
  $header = '//' + $mark + ' Scope: Presents this boundary''s own refusal.' + "`n"
  $extra = if ($case.Extra) { ' ' + $case.Extra } else { '' }
  $code = $header + 'namespace ' + $siteNamespace + ' { internal sealed class StartupDiagnostics {' + $extra +
    ' internal int Say(string text) { ' + $case.Body + ' } } }'
  [IO.File]::WriteAllText($file, $code)
  $configuration = Join-Path $root 'probe.globalconfig'
  [IO.File]::WriteAllLines($configuration, @('is_global = true', ('build_property.MegaSourceRoot = ' + $sourceRoot + '\'), ('build_property.MegaTestRoot = ' + $testRoot + '\')))
  $baseArgs = @('-noconfig', '-nologo', '-nostdlib+', '-langversion:7.3', '-target:library', '-warn:4', '-warnaserror-', ('-out:' + (Join-Path $root ($siteAssembly + '.dll')))) +
    @($references | ForEach-Object { '-reference:' + $_ })
  $plain = @(& $dotnet exec $csc @baseArgs $file 2>&1 | ForEach-Object { [string]$_ })
  $plainExit = $LASTEXITCODE
  [IO.File]::WriteAllLines((Join-Path $root 'plain.log'), $plain)
  $guardedArgs = $baseArgs + @(('-analyzer:' + $Guard), ('-analyzerconfig:' + $configuration), $file)
  $guarded = @(& $dotnet exec $csc @guardedArgs 2>&1 | ForEach-Object { [string]$_ })
  $guardedExit = $LASTEXITCODE
    [IO.File]::WriteAllLines((Join-Path $root 'current.log'), $guarded)
  $ids = @($guarded | ForEach-Object { if ($_ -match '\berror (MEGA\d+|CS\d+|AD\d+):') { $Matches[1] } } | Sort-Object -Unique)
  $current = [ordered]@{ exit = $guardedExit; diagnostics = $ids;
    sourceSha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() }
  # Unguarded compilation must succeed; unrelated C# or analyzer errors never prove the expected refusal.
  $expectedDiagnostics = @($(if ($case.Diagnostics) { $case.Diagnostics } else { @('MEGA012') }) | Sort-Object)
  $pass = $plainExit -eq 0 -and $(if ($case.Admitted) {
      $current.exit -eq 0 -and $current.diagnostics.Count -eq 0
    } else {
      $current.exit -ne 0 -and ($current.diagnostics -join ',') -ceq ($expectedDiagnostics -join ',')
    })
  if (-not $pass) { $wrong++ }
  $expectedLabel = if ($case.Admitted) { 'Admitted' } else { 'Refused:' + ($expectedDiagnostics -join ',') }
  $results += [ordered]@{ name = $case.Name; expected = $expectedLabel;
    plainExit = $plainExit; current = $current; pass = $pass;
    marker = $marker; assembly = $siteAssembly;
    sourceSha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant(); folder = $root }
  Write-Output ('{0,-36} {1} plain={2} current={3} diagnostics={4}' -f $case.Name, $(if ($pass) { 'PASS' } else { 'FAIL' }),
    $plainExit, $current.exit, ($current.diagnostics -join ','))
}
$record = [ordered]@{ schema = 'mega-startup-diagnostics-guard-controls/v2'; guard = (Get-FileHash -LiteralPath $Guard -Algorithm SHA256).Hash.ToLowerInvariant();
  workspace = $Workspace; temporary = $temporary;
  utc = (Get-Date).ToUniversalTime().ToString('o'); cases = $results.Count; failed = $wrong; results = $results }
if ($EvidencePath) { $record | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $EvidencePath -Encoding utf8 }
Write-Output ("$($results.Count) cases, $wrong failed")
if ($wrong -ne 0) { throw "$wrong control case(s) did not hold" }
