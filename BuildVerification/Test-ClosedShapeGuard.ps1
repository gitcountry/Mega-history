# Compiles real value-storage and pure-generic specimens, first without the guard and then with it.
# Plain compilation must succeed; a negative passes only for MEGA013, never an unrelated compiler failure.
# These are scoped closed-shape controls, not a claim to exercise every architecture rule.
param(
  [Parameter(Mandatory = $true)][string]$Guard,
  [Parameter(Mandatory = $true)][string]$ImmutableReference,
  [Parameter(Mandatory = $true)][string]$Workspace,
  [string]$EvidencePath = ''
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Workspace) { throw 'fresh control workspace required' }
foreach ($file in $Guard, $ImmutableReference) { if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "missing control input: $file" } }
$dotnetRoot = if ($env:DOTNET_ROOT) { $env:DOTNET_ROOT } else { Join-Path $env:USERPROFILE '.dotnet' }
$dotnet = Join-Path $dotnetRoot 'dotnet.exe'
$sdkVersion = (Get-Content -LiteralPath (Join-Path (Split-Path $PSScriptRoot -Parent) 'global.json') -Raw | ConvertFrom-Json).sdk.version
$csc = Join-Path $dotnetRoot "sdk/$sdkVersion/Roslyn/bincore/csc.dll"
$framework = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2'
$references = @('mscorlib.dll', 'System.dll', 'System.Core.dll') | ForEach-Object { Join-Path $framework $_ }
$references += Join-Path $framework 'Facades/netstandard.dll'
$references += Join-Path $framework 'Facades/System.Runtime.dll'
$references += $ImmutableReference
foreach ($file in @($dotnet, $csc) + $references) { if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "missing pinned input: $file" } }
$mark = [string][char]0x25C6
$positive = @('int', 'string', 'global::System.Nullable<int>', 'global::System.DateTime',
  'global::System.TimeSpan', 'global::System.DateTimeOffset', 'global::System.Collections.Immutable.ImmutableArray<int>')
$negative = @('global::System.Array', 'global::System.IDisposable', 'global::System.Collections.IEnumerable',
  'global::System.AsyncCallback', 'global::System.Collections.Generic.IEnumerable<int>', 'object',
  'global::System.IntPtr', 'global::System.Delegate', 'global::System.Collections.Immutable.ImmutableArray<global::System.IDisposable>')
$rows = @(); $ordinal = 0
foreach ($site in 'value', 'generic') {
  foreach ($type in $positive + $negative) {
    $ordinal++
    $root = Join-Path $Workspace ($ordinal.ToString('D2') + '-' + $site)
    $sourceRoot = Join-Path $root 'ProductionRealization'; $testRoot = Join-Path $root 'VerificationClaims'
    $directory = Join-Path $sourceRoot 'TestExecution/Runs_RuntimeCommands'
    [void][IO.Directory]::CreateDirectory($directory); [void][IO.Directory]::CreateDirectory($testRoot)
    [IO.File]::WriteAllText((Join-Path $directory 'Runs_RuntimeCommands.Entry.csproj'), '<Project />')
    $marker = if ($site -eq 'value') { 'Value.Data' } else { 'Component.Computation' }
    $body = if ($site -eq 'value') {
      'internal sealed class Probe { internal Probe(' + $type + ' value) { Value = value; } internal ' + $type + ' Value { get; } }'
    } else {
      'internal static class Probe { internal static int Count<T>() { return 1; } internal static int Ask() { return Count<' + $type + '>(); } }'
    }
    $file = Join-Path $directory ($marker + '___Probe.cs')
    [IO.File]::WriteAllText($file, ('//' + $mark + ' Scope: Exercises one closed-shape guard specimen.' + "`n" +
      'namespace Mega.TestExecution.Runs_RuntimeCommands { ' + $body + ' }'))
    $configuration = Join-Path $root 'probe.globalconfig'
    [IO.File]::WriteAllLines($configuration, @('is_global = true', ('build_property.MegaSourceRoot = ' + $sourceRoot + '\'),
      ('build_property.MegaTestRoot = ' + $testRoot + '\')))
    $arguments = @('-noconfig', '-nologo', '-nostdlib+', '-langversion:7.3', '-target:library', '-warnaserror+',
      ('-out:' + (Join-Path $root 'Mega.TestExecution.Runs_RuntimeCommands.Entry.dll'))) +
      @($references | ForEach-Object { '-reference:' + $_ })
    $plain = @(& $dotnet exec $csc @arguments $file 2>&1 | ForEach-Object { [string]$_ })
    $plainExit = $LASTEXITCODE
    [IO.File]::WriteAllLines((Join-Path $root 'plain.log'), $plain)
    $guardedArguments = $arguments + @(('-analyzer:' + $Guard), ('-analyzerconfig:' + $configuration), $file)
    $guarded = @(& $dotnet exec $csc @guardedArguments 2>&1 | ForEach-Object { [string]$_ })
    $guardedExit = $LASTEXITCODE
    [IO.File]::WriteAllLines((Join-Path $root 'guarded.log'), $guarded)
    $diagnostics = @($guarded | ForEach-Object { if ($_ -match '\berror (MEGA\d+|CS\d+|AD\d+):') { $Matches[1] } } | Sort-Object -Unique)
    $admitted = $positive -ccontains $type
    $pass = $plainExit -eq 0 -and $(if ($admitted) { $guardedExit -eq 0 -and $diagnostics.Count -eq 0 }
      else { $guardedExit -ne 0 -and ($diagnostics -join ',') -ceq 'MEGA013' })
    $rows += [pscustomobject]@{ site = $site; type = $type; admitted = $admitted; pass = $pass; plainExit = $plainExit;
      guardedExit = $guardedExit; diagnostics = $diagnostics; sourceSha256 = (Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant() }
    Write-Output ('{0} {1} {2}: plain={3} guarded={4} diagnostics={5}' -f $(if ($pass) { 'PASS' } else { 'FAIL' }),
      $site, $type, $plainExit, $guardedExit, ($diagnostics -join ','))
  }
}
$wrong = @($rows | Where-Object { -not $_.pass }).Count
$result = [ordered]@{ scope = 'Value storage and pure-generic arguments only'; cases = $rows.Count; failed = $wrong;
  guardSha256 = (Get-FileHash -LiteralPath $Guard).Hash.ToLowerInvariant(); immutableSha256 = (Get-FileHash -LiteralPath $ImmutableReference).Hash.ToLowerInvariant(); rows = $rows }
if ($EvidencePath) { $result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $EvidencePath -Encoding utf8 }
Write-Output ("$($rows.Count) cases, $wrong failed")
if ($wrong) { exit 1 }
exit 0
