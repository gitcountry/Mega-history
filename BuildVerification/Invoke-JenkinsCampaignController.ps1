# Starts one finite loopback controller; its prepared startup owns the declared course builds.
# Uses the existing process Job and reports actual exit and cleanup observations.
param(
 [Parameter(Mandatory=$true)][string]$PreparedDirectory,
 [Parameter(Mandatory=$true)][string]$JavaExecutable,
 [Parameter(Mandatory=$true)][string]$JenkinsWar,
 [Parameter(Mandatory=$true)][string]$EvidenceDirectory
)
$ErrorActionPreference='Stop'; Set-StrictMode -Version Latest
$prep=[IO.Path]::GetFullPath($PreparedDirectory)
$info=Get-Content -LiteralPath (Join-Path $prep 'prepared.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$homeRoot=$info.home
$evidence=[IO.Path]::GetFullPath($EvidenceDirectory)
if(Test-Path -LiteralPath $evidence){throw 'evidence directory already exists; refusing reuse'}
if(Test-Path -LiteralPath $homeRoot){throw 'the prepared controller home already exists; refusing reuse'}
if(-not(Test-Path -LiteralPath $JavaExecutable -PathType Leaf)){throw 'explicit prerequisite Java executable absent'}
if(-not(Test-Path -LiteralPath $JenkinsWar -PathType Leaf)){throw 'explicit prerequisite Jenkins WAR absent'}
foreach($leaf in @('controller-config.xml','api-token-config.xml','startup.groovy','job-config.xml')){
 if(-not(Test-Path -LiteralPath (Join-Path $prep $leaf) -PathType Leaf)){throw ('prepared output missing '+$leaf)}
}
$node=Get-Command node.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
$git=Get-Command git.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if(-not $node -or -not $git){throw 'node.exe and git.exe must already resolve on the explicit checked PATH'}
$head=(& $git.Source -C $info.sourceRoot rev-parse HEAD).Trim()
if($LASTEXITCODE -ne 0 -or $head -cne $info.sourceCommit){throw 'prepared source commit differs from the actual checkout'}
$dirty=@(& $git.Source -C $info.sourceRoot status --porcelain)
if($LASTEXITCODE -ne 0){throw "could not establish source cleanliness: git status exited $LASTEXITCODE"}
if($dirty.Count){throw 'prepared source checkout is dirty'}
$bindings=@{'controller-config.xml'=$info.controllerConfigSha256;'api-token-config.xml'=$info.apiTokenConfigSha256;'startup.groovy'=$info.startupSha256;'job-config.xml'=$info.jobConfigSha256}
foreach($leaf in $bindings.Keys){
 if((Get-FileHash -LiteralPath (Join-Path $prep $leaf) -Algorithm SHA256).Hash.ToLowerInvariant() -cne $bindings[$leaf]){throw ('prepared input changed: '+$leaf)}
}
$campaignScript=Join-Path $info.sourceRoot 'BuildVerification/Invoke-JenkinsCampaign.ps1'
if((Get-FileHash -LiteralPath $campaignScript -Algorithm SHA256).Hash.ToLowerInvariant() -cne $info.campaignScriptSha256){throw 'prepared campaign script changed'}
# A probe, not a reservation: acceptable for this one bounded dev controller (no concurrent launcher
# contends for this port in this campaign), not a general port-allocation guarantee.
if(Get-NetTCPConnection -LocalPort 4179 -State Listen -ErrorAction SilentlyContinue){throw '127.0.0.1:4179 is already held'}
New-Item -ItemType Directory -Path $evidence | Out-Null
New-Item -ItemType Directory -Path "$evidence/temp" | Out-Null
New-Item -ItemType Directory -Path "$homeRoot/init.groovy.d" -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $prep 'controller-config.xml') -Destination "$homeRoot/config.xml"
Copy-Item -LiteralPath (Join-Path $prep 'api-token-config.xml') -Destination "$homeRoot/jenkins.security.apitoken.ApiTokenPropertyConfiguration.xml"
Copy-Item -LiteralPath (Join-Path $prep 'startup.groovy') -Destination "$homeRoot/init.groovy.d/startup.groovy"
# Resolved from the one already HEAD/clean-verified $info.sourceRoot (:24-26), never a script-relative
# path that could point at a different, unverified tree.
Add-Type -Path (Join-Path $info.sourceRoot 'VerificationClaims/TestFacilities/Controls_TestProcesses/Arrangement.Setup___OwnedJob.cs')
# Normal inherited Windows/user context, not a hand-picked standard-variable allowlist; only the named
# run-owned overrides below are then set/replaced.
$childEnv=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($entry in [Environment]::GetEnvironmentVariables().GetEnumerator()){
 if($null -ne $entry.Value){$childEnv[[string]$entry.Key]=$entry.Value}
}
# Prepend only the two proved-required pinned directories; the rest of the inherited PATH is kept.
$childEnv['PATH']="$(Split-Path $node.Source);$(Split-Path $git.Source);$($childEnv['PATH'])"
$childEnv['TEMP']="$evidence/temp"; $childEnv['TMP']="$evidence/temp"; $childEnv['JENKINS_HOME']=$homeRoot
$command='"'+$JavaExecutable+'" -Djenkins.install.runSetupWizard=false -jar "'+$JenkinsWar+'" --httpListenAddress=127.0.0.1 --httpPort=4179 --webroot="'+$homeRoot+'/war"'
$record=[ordered]@{schema='mega-jenkins-controller-launch/v1';prepared=$prep;home=$homeRoot;command=$command;startedUtc=[DateTime]::UtcNow.ToString('o');environmentNames=@($childEnv.Keys);job=$info.job;campaignId=$info.campaignId;controllerId=$info.controllerId;course=$info.course}
$record | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath "$evidence/launch.json" -Encoding utf8
Write-Output ('MEGA_CONTROLLER_BROWSE_URL http://127.0.0.1:4179/job/'+$info.job+'/ (available after controller initialization)')
$result=[Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::RunWithEnvironment($command,$prep,$childEnv,"$evidence/controller.stdout.txt","$evidence/controller.stderr.txt",([int]$info.controllerOuterBoundSeconds)*1000)
$result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$evidence/job.json" -Encoding utf8
$result.Describe()
Write-Output ('MEGA_CONTROLLER_RUN_URL http://127.0.0.1:4179/job/'+$info.job+'/')
Write-Output ('MEGA_CONTROLLER_RESULTS '+(Join-Path $prep 'controller-results.json'))
Write-Output ('MEGA_CONTROLLER_EXIT_REPORT '+(Join-Path $prep 'controller-exit.json'))
Write-Output ('MEGA_CONTROLLER_READINESS normalCompletion='+$result.NormalCompletion+' consoleAttached='+$result.LauncherConsoleAttached+' exitCode='+$result.ExitCode+' cleanupConfirmed='+$result.CleanupConfirmed)
if(-not $result.NormalCompletion -or -not $result.LauncherConsoleAttached -or -not $result.CleanupConfirmed -or $result.ExitCode -ne 0){exit 1}
exit 0
