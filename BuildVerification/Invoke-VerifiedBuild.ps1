param([Parameter(Mandatory=$true)][string]$OutName,[string]$Project='')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Build-Provenance.ps1')
$before=Get-MegaWorkspaceSnapshot $root
$buildArgs=@('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $root 'build.ps1'),'-OutName',$OutName)
if($Project){$buildArgs+=@('-Project',$Project)}
& powershell @buildArgs
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
$out=Join-Path $root $OutName
$after=Get-MegaWorkspaceSnapshot $root
$bad=@(Compare-MegaSnapshot $before $after 'workspace during build') + @(Test-MegaCompileFacts $out)
if($bad.Count){$bad | Write-Output; exit 1}
$record=[ordered]@{builtUtc=[DateTime]::UtcNow.ToString('o');workspace=$after;artifacts=(Get-MegaRunArtifacts $root $out);note='Single-writer isolated build. MSBuild hashes actual compiler inputs before CoreCompile; unchanged workspace checked across build. System/runtime environment remains a disclosed platform dependency.'}
[IO.File]::WriteAllText((Join-Path $out 'provenance.json'),($record | ConvertTo-Json -Depth 5))
Write-Output 'PASS build provenance written; acceptance must match these exact bytes and membership.'
