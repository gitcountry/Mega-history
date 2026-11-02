# One real Jenkins build of the approved course. No controller provisioning or synthetic failure exit lives here.
# CheckOnly is data-only preflight. The ordinary mode starts native participants only after Root's named frozen GO.
param(
 [Parameter(Mandatory=$true)][string]$BuildName,
 [Parameter(Mandatory=$true)][string]$StageRoot,
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{64}$')][string]$StageManifestSha256,
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{40}$')][string]$SourceCommit,
 [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9-]{1,64}$')][string]$CampaignId,
 [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9-]{1,64}$')][string]$ControllerId,
 [Parameter(Mandatory=$true)][string]$JsonLibraryDirectory,
 [Parameter(Mandatory=$true)][string]$UnsafeCompatibilityFile,
 [ValidateSet('green','red')][string]$Stimulus=$env:CourseStimulus,
 [ValidatePattern('^[A-Za-z0-9-]{1,64}$')][string]$RunId=$env:CourseRunId,
 [string]$OwnedRoot='C:\MW\t\j28',
 [string]$Workspace=$env:WORKSPACE,
 [switch]$CheckOnly
)
$ErrorActionPreference='Stop'; Set-StrictMode -Version Latest
function Sha([string]$p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function Plain([string]$p){if(-not(Test-Path -LiteralPath $p -PathType Container) -or ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw ('plain existing directory required: '+$p)}}
$source=[IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$owned=[IO.Path]::GetFullPath($OwnedRoot).TrimEnd('\'); Plain $owned
if($BuildName -notmatch '^out-[A-Za-z0-9-]+$'){throw 'fresh verified build name required'}
if(-not $RunId -or -not $Stimulus){throw 'generated per-build run ID and green/red stimulus required'}
$stage=[IO.Path]::GetFullPath($StageRoot); Plain $stage
if((Sha (Join-Path $stage 'stage-manifest.json')) -cne $StageManifestSha256){throw 'stage manifest hash differs'}
$stageIdentity=Get-Content -LiteralPath (Join-Path $stage 'stage-manifest.json') -Raw -Encoding UTF8|ConvertFrom-Json
if($stageIdentity.source.commit -cne $SourceCommit -or $stageIdentity.source.buildName -cne $BuildName){throw 'stage source/build identity differs from the declared course freeze'}
$build=Join-Path $source $BuildName
if(-not(Test-Path -LiteralPath (Join-Path $build 'provenance.json') -PathType Leaf)){throw 'verified build provenance absent'}
$tool=Join-Path $PSScriptRoot 'Invoke-JenkinsEvidence.ps1'
if(-not(Test-Path -LiteralPath $tool -PathType Leaf)){throw 'adopted data-only evidence tool absent'}
$oracle=Join-Path $source 'VerificationClaims\ProductGoals\Assertion.Product___JenkinsCourse.cs'
$workspacePath=[IO.Path]::GetFullPath($Workspace).TrimEnd('\')
$expectedWorkspace=Join-Path (Join-Path $owned 'workspaces') $RunId
if(-not [string]::Equals($workspacePath,$expectedWorkspace,[StringComparison]::OrdinalIgnoreCase)){throw 'Jenkins must expand the per-run custom workspace exactly; foreign or reused workspace refused'}
Plain $workspacePath
foreach($reserved in @('mega-run.json','mega-index.html',(Join-Path 'run' $RunId))){if(Test-Path -LiteralPath (Join-Path $workspacePath $reserved)){throw 'reserved outputs already exist; refusing reuse'}}
Plain ([IO.Path]::GetFullPath($JsonLibraryDirectory))
if(-not(Test-Path -LiteralPath $UnsafeCompatibilityFile -PathType Leaf)){throw 'explicit pinned Unsafe compatibility file absent'}
if($CheckOnly){Write-Output 'PREPARED_ONLY course command inputs checked; no process started';exit 0}
if($env:BUILD_NUMBER -notmatch '^[1-9][0-9]{0,8}$' -or -not $env:JOB_NAME){throw 'actual immutable Jenkins context required'}
$buildUri=[Uri]$env:BUILD_URL
if($buildUri.Scheme -cne 'http' -or $buildUri.Host -cne '127.0.0.1' -or $buildUri.Port -ne 4179 -or $buildUri.Query -or $buildUri.Fragment -or $buildUri.UserInfo -or -not $buildUri.AbsolutePath.EndsWith('/'+$env:BUILD_NUMBER+'/')){throw 'actual immutable loopback Jenkins URL required'}
$temp=Join-Path $owned ('c'+[Guid]::NewGuid().ToString('N').Substring(0,8))
if($temp.Length+1+16+2+2 -gt 46){throw 'course TEMP cannot fit the approved producing path profile'}
if(Test-Path -LiteralPath $temp){throw 'course temp already exists; refusing identity reuse'}
[IO.Directory]::CreateDirectory($temp)|Out-Null; Plain $temp
# This campaign owns this subtree, including runner/publication roots; retain for evidence review, then Root removes it after verified process drain.
Write-Output ('MEGA_COURSE_RETAINED_TEMP owner='+$CampaignId+'/'+$RunId+' path='+$temp+' until=evidence-review-and-verified-drain')
# A short fresh native course root is selected atomically by the compiled Setup under this TEMP. Nothing global changes.
$env:TEMP=$temp; $env:TMP=$temp
$env:MEGA_TEST_STAGE_ROOT=$stage; $env:MEGA_TEST_STAGE_MANIFEST_SHA256=$StageManifestSha256
$env:MEGA_TEST_JENKINS_TOOL=$tool; $env:MEGA_TEST_JENKINS_TOOL_SHA256=Sha $tool
$env:MEGA_TEST_JENKINS_JSON_LIB=[IO.Path]::GetFullPath($JsonLibraryDirectory); $env:MEGA_TEST_JENKINS_JSON_COMPAT=[IO.Path]::GetFullPath($UnsafeCompatibilityFile)
$env:MEGA_JENKINS_STIMULUS=$Stimulus; $env:MEGA_JENKINS_WORKSPACE=$workspacePath
$env:MEGA_JENKINS_RUN_ID=$RunId; $env:MEGA_JENKINS_CAMPAIGN_ID=$CampaignId; $env:MEGA_JENKINS_CONTROLLER_ID=$ControllerId
$env:MEGA_JENKINS_COURSE_BOUND_UTC=[DateTimeOffset]::UtcNow.AddSeconds(840).ToString('o')
$env:MEGA_JENKINS_SOURCE_COMMIT=$SourceCommit; $env:MEGA_JENKINS_ORACLE_SHA256=Sha $oracle
$case='Mega.Tests.ProductGoals.JenkinsCourseProductTest.ThreeStockRunners_ExerciseTheDeclaredLocalCourse_AndRetainExactRunEvidence'
$runName='jenkins-'+$RunId
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Invoke-Acceptance.ps1') -BuildName $BuildName -Assemblies Mega.Tests.ProductGoals -Cases $case -RunName $runName -TimeoutSeconds 900
$actualExit=$LASTEXITCODE
$receipt=Get-Content -LiteralPath (Join-Path $source ('runs\'+$runName+'\receipt.json')) -Raw|ConvertFrom-Json
$completion=$receipt.runner
if(@($receipt.expected).Count -ne 1 -or @($receipt.executed).Count -ne 1 -or $receipt.expected[0] -cne $case -or $receipt.executed[0] -cne $case -or -not $completion.normalCompletion -or -not $completion.launcherConsoleAttached -or $completion.timedOut -or $completion.forcedCleanup -or -not $completion.cleanupConfirmed -or $completion.liveMembers -ne 0 -or $completion.accountedActive -ne 0){throw 'course identity/normal process/console/cleanup gate failed; this is not intentional assertion red'}
foreach($listing in $receipt.listingHosts){if(-not $listing.completion.normalCompletion -or -not $listing.completion.launcherConsoleAttached -or $listing.completion.exitCode -ne 0 -or -not $listing.completion.cleanupConfirmed -or $listing.completion.liveMembers -ne 0 -or $listing.completion.forcedCleanup){throw 'metadata listing did not end normally and cleanly'}}
$front=Get-Content -LiteralPath (Join-Path $workspacePath 'mega-run.json') -Raw -Encoding UTF8|ConvertFrom-Json
$factsPath=[IO.Path]::GetFullPath((Join-Path $workspacePath $front.factsPath))
if(-not $factsPath.StartsWith($workspacePath+'\',[StringComparison]::OrdinalIgnoreCase) -or (Sha $factsPath) -cne $front.factsSha256){throw 'fixed front door/facts qualification failed'}
$facts=Get-Content -LiteralPath $factsPath -Raw -Encoding UTF8|ConvertFrom-Json
if($front.schema -cne 'mega.jenkins-evidence.front' -or $front.schemaVersion -ne 1 -or $facts.schema -cne 'mega.jenkins-evidence' -or $facts.schemaVersion -ne 1){throw 'complete supported canonical facts/front door required'}
if($facts.context.campaignId -cne $CampaignId -or $facts.context.controllerId -cne $ControllerId -or $facts.context.runId -cne $RunId -or $facts.context.buildNumber -cne $env:BUILD_NUMBER -or $facts.context.buildUrl -cne $buildUri.AbsoluteUri -or $facts.course.gates.automationArtifactsCleanup -cne 'Passed'){throw 'canonical context or automation/artifact/cleanup gate failed'}
$expectedCount=if($Stimulus -ceq 'green'){12}else{6}
if(@($facts.occurrences).Count -ne $expectedCount -or $facts.course.gates.actualStockProcesses -ne 3 -or -not $facts.course.overlapProved){throw 'actual occurrence/three-runner overlap gate failed'}
$failed=@($facts.occurrences|Where-Object {$_.assertion.status -ceq 'Failed'})
if($Stimulus -ceq 'green'){
 if($actualExit -ne 0 -or $receipt.verdict -cne 'PASS' -or $failed.Count -ne 0 -or @($receipt.notPassed).Count -ne 0){throw 'green course did not genuinely pass'}
}else{
 if($actualExit -ne 1 -or $receipt.verdict -cne 'FAIL' -or $failed.Count -ne 1 -or $failed[0].testName -cne 'Jenkins.Assertion.Http200AndConsole500' -or @($receipt.notPassed).Count -ne 1 -or $receipt.notPassed[0].message -notlike 'COURSE_ASSERTION_FAILURE:*'){throw 'red is not the one actual authored T10 assertion failure after artifact gates'}
}
# Archive primary run evidence only. The fixed front doors and exact run subtree already come from the ONE Report.
$canonicalRun=Split-Path $factsPath -Parent
foreach($leaf in @('receipt.json','receipt.md','results.trx','stdout.txt','stderr.txt','command.txt','listing.json')){
 $from=Join-Path $source ('runs\'+$runName+'\'+$leaf)
 if(Test-Path -LiteralPath $from -PathType Leaf){$destination=Join-Path $canonicalRun ('course-'+$leaf);if(Test-Path -LiteralPath $destination){throw 'receipt destination collision'};Copy-Item -LiteralPath $from -Destination $destination}
}
Write-Output ('MEGA_COURSE_FRONT_DOOR '+$buildUri.AbsoluteUri+'artifact/mega-run.json')
Write-Output ('MEGA_COURSE_HUMAN '+$buildUri.AbsoluteUri+'artifact/mega-index.html')
Write-Output ('MEGA_COURSE_FACTS '+$buildUri.AbsoluteUri+'artifact/'+$front.factsPath)
Write-Output ('MEGA_COURSE_NATIVE_EXIT '+$actualExit+'; source-qualified media; post-course decode still owed')
exit $actualExit
