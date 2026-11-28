# Runs one declared Jenkins course build and retains its actual outcome and run-owned artifacts.
# CheckOnly validates inputs without starting a course; Giga uses the verified build's Entry closure.
param(
 [Parameter(Mandatory=$true)][string]$BuildName,
 [ValidateSet('LocalHttp','Giga')][string]$Course='LocalHttp',
 [string]$StageRoot,
 [string]$StageManifestSha256,
 [Parameter(Mandatory=$true)][ValidatePattern('\A[0-9A-Fa-f]{40}\z')][string]$SourceCommit,
 [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9-]{1,64}$')][string]$CampaignId,
 [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9-]{1,64}$')][string]$ControllerId,
 [string]$JsonLibraryDirectory,
 [string]$UnsafeCompatibilityFile,
 [string]$GigaRoot,
 [string]$GigaGreenCase='Mega.Tests.ProductGoals.GigaWalkingCourseProductTest.GigaDrivenWalkingCourse_PassesEveryTranscribedRowAndReleasesSucceeded_AndTheSealedGigaRecordShowsTheCompletedFinalState',
 # The failure case must establish its artifact/cleanup prerequisites before its real business assertion.
 [string]$GigaRedCase='Mega.Tests.ProductGoals.GigaWalkingCourseProductTest.GigaDrivenWalkingSoftCourse_CapturesTheRequiredFailureVideoAcrossTheContinuedMissingConfirmation_ThenFailsOnTheRealQuickEntryConfirmation',
 [ValidateSet('green','red')][string]$Stimulus=$env:CourseStimulus,
 [ValidatePattern('^[A-Za-z0-9-]{1,64}$')][string]$RunId=$env:CourseRunId,
 [Parameter(Mandatory=$true)][string]$OwnedRoot,
 [string]$Workspace=$env:WORKSPACE,
 [switch]$CheckOnly
)
$ErrorActionPreference='Stop'; Set-StrictMode -Version Latest
$SourceCommit=$SourceCommit.ToLowerInvariant()
function Sha([string]$p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function Plain([string]$p){if(-not(Test-Path -LiteralPath $p -PathType Container) -or ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw ('plain existing directory required: '+$p)}}
$source=[IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$owned=[IO.Path]::GetFullPath($OwnedRoot).TrimEnd('\'); Plain $owned
if($BuildName -notmatch '^out-[A-Za-z0-9-]+$'){throw 'fresh verified build name required'}
if(-not $RunId -or -not $Stimulus){throw 'generated per-build run ID and green/red stimulus required'}
$build=Join-Path $source $BuildName
if(-not(Test-Path -LiteralPath (Join-Path $build 'provenance.json') -PathType Leaf)){throw 'verified build provenance absent'}
if($Course -eq 'LocalHttp'){
 if(-not $StageRoot -or -not $StageManifestSha256 -or -not $JsonLibraryDirectory -or -not $UnsafeCompatibilityFile){throw 'the LocalHttp course requires StageRoot/StageManifestSha256/JsonLibraryDirectory/UnsafeCompatibilityFile'}
 if($StageManifestSha256 -cnotmatch '\A[0-9A-Fa-f]{64}\z'){throw 'stage manifest SHA-256 must be exactly 64 hexadecimal digits'}
 $StageManifestSha256=$StageManifestSha256.ToLowerInvariant()
 if($GigaRoot -or $PSBoundParameters.ContainsKey('GigaRedCase') -or $PSBoundParameters.ContainsKey('GigaGreenCase')){throw 'the LocalHttp course does not take Giga inputs'}
 $stage=[IO.Path]::GetFullPath($StageRoot); Plain $stage
 if((Sha (Join-Path $stage 'stage-manifest.json')) -cne $StageManifestSha256){throw 'stage manifest hash differs'}
 $stageIdentity=Get-Content -LiteralPath (Join-Path $stage 'stage-manifest.json') -Raw -Encoding UTF8|ConvertFrom-Json
 if($stageIdentity.source.commit -cne $SourceCommit -or $stageIdentity.source.buildName -cne $BuildName){throw 'stage source/build identity differs from the declared course freeze'}
 $tool=Join-Path $PSScriptRoot 'Invoke-JenkinsEvidence.ps1'
 if(-not(Test-Path -LiteralPath $tool -PathType Leaf)){throw 'adopted data-only evidence tool absent'}
 $oracle=Join-Path $source 'VerificationClaims\ProductGoals\Assertion.Product___JenkinsCourse.cs'
 Plain ([IO.Path]::GetFullPath($JsonLibraryDirectory))
 if(-not(Test-Path -LiteralPath $UnsafeCompatibilityFile -PathType Leaf)){throw 'explicit pinned Unsafe compatibility file absent'}
 $case='Mega.Tests.ProductGoals.JenkinsCourseProductTest.ThreeStockRunners_ExerciseTheDeclaredLocalCourse_AndRetainExactRunEvidence'
}else{
 if($StageRoot -or $StageManifestSha256 -or $JsonLibraryDirectory -or $UnsafeCompatibilityFile){throw 'the Giga course does not use Stage/JsonLibrary inputs; its driver uses the whole verified build Entry closure directly'}
 if(-not $GigaRoot){throw 'the Giga course requires GigaRoot (the pinned external GIGA checkout)'}
 $giga=[IO.Path]::GetFullPath($GigaRoot); Plain $giga
 if(-not(Test-Path -LiteralPath (Join-Path $giga 'scripts\giga-fitnesse-vs1.ps1') -PathType Leaf)){throw 'GigaRoot has no scripts\giga-fitnesse-vs1.ps1 launcher'}
 if(-not $GigaGreenCase -or $GigaGreenCase -notmatch '^[A-Za-z0-9_.]+$'){throw 'GigaGreenCase must be a non-blank dotted Fact name'}
 if($Stimulus -ceq 'red'){
  if(-not $GigaRedCase -or $GigaRedCase -notmatch '^[A-Za-z0-9_.]+$'){throw 'the red Giga stimulus requires an explicit, well-formed GigaRedCase; no blank or guessed Fact name is substituted'}
 }
 $oracle=Join-Path $source 'VerificationClaims\ProductGoals\Assertion.Product___GigaWalkingCourse.cs'
 $case=if($Stimulus -ceq 'green'){$GigaGreenCase}else{$GigaRedCase}
}
if(-not(Test-Path -LiteralPath $oracle -PathType Leaf)){throw ('declared oracle source absent: '+$oracle)}
$workspacePath=[IO.Path]::GetFullPath($Workspace).TrimEnd('\')
$expectedWorkspace=Join-Path (Join-Path $owned 'workspaces') $(if($Course -eq 'Giga'){$env:BUILD_NUMBER}else{$RunId})
if(-not [string]::Equals($workspacePath,$expectedWorkspace,[StringComparison]::OrdinalIgnoreCase)){throw 'Jenkins must expand the per-run custom workspace exactly; foreign or reused workspace refused'}
Plain $workspacePath
foreach($reserved in @('mega-run.json','mega-index.html',(Join-Path 'run' $RunId))){if(Test-Path -LiteralPath (Join-Path $workspacePath $reserved)){throw 'reserved outputs already exist; refusing reuse'}}
if($CheckOnly){Write-Output 'PREPARED_ONLY course command inputs checked; no process started';exit 0}
if($env:BUILD_NUMBER -notmatch '^[1-9][0-9]{0,8}$' -or -not $env:JOB_NAME){throw 'actual immutable Jenkins context required'}
$buildUri=[Uri]$env:BUILD_URL
if($buildUri.Scheme -cne 'http' -or $buildUri.Host -cne '127.0.0.1' -or $buildUri.Port -ne 4179 -or $buildUri.Query -or $buildUri.Fragment -or $buildUri.UserInfo -or -not $buildUri.AbsolutePath.EndsWith('/'+$env:BUILD_NUMBER+'/')){throw 'actual immutable loopback Jenkins URL required'}
$temp=Join-Path $owned ('c'+[Guid]::NewGuid().ToString('N').Substring(0,8))
# The course roots under this TEMP (T): the publication parent T\<8 hex> is T+9 (StockRunnerCase and
# GigaWalkingCourse.AllocatePublicationParent); the data root is T\mega-sr-<32 hex>\data, T+46 (StockRunnerCase),
# or T\mega-giga-giga-<acc|sft>-<8 hex>\data, T+33 (GigaWalkingCourse). The runtime refuses more than 44 and 118.
if($temp.Length+9 -gt 44 -or $temp.Length+$(if($Course -eq 'Giga'){33}else{46}) -gt 118){throw 'course TEMP cannot fit the runtime producing root limits (publication 44, data 118)'}
if(Test-Path -LiteralPath $temp){throw 'course temp already exists; refusing identity reuse'}
[IO.Directory]::CreateDirectory($temp)|Out-Null; Plain $temp
# This campaign owns this subtree, including runner/publication roots; retain for evidence review, then Root removes it after verified process drain.
Write-Output ('MEGA_COURSE_RETAINED_TEMP owner='+$CampaignId+'/'+$RunId+' path='+$temp+' until=evidence-review-and-verified-drain')
# A short fresh native course root is selected atomically by the compiled Setup under this TEMP. Nothing global changes.
$env:TEMP=$temp; $env:TMP=$temp
if($Course -eq 'LocalHttp'){
 $env:MEGA_TEST_STAGE_ROOT=$stage; $env:MEGA_TEST_STAGE_MANIFEST_SHA256=$StageManifestSha256
 $env:MEGA_TEST_JENKINS_TOOL=$tool; $env:MEGA_TEST_JENKINS_TOOL_SHA256=Sha $tool
 $env:MEGA_TEST_JENKINS_JSON_LIB=[IO.Path]::GetFullPath($JsonLibraryDirectory); $env:MEGA_TEST_JENKINS_JSON_COMPAT=[IO.Path]::GetFullPath($UnsafeCompatibilityFile)
}else{
 # The acceptance child inherits the selected SDK/browser roots; the GIGA checkout is this course's input.
 $env:GIGA_CHECKOUT_ROOT=$giga
}
$env:MEGA_JENKINS_STIMULUS=$Stimulus; $env:MEGA_JENKINS_WORKSPACE=$workspacePath
$env:MEGA_JENKINS_RUN_ID=$RunId; $env:MEGA_JENKINS_CAMPAIGN_ID=$CampaignId; $env:MEGA_JENKINS_CONTROLLER_ID=$ControllerId
$env:MEGA_JENKINS_COURSE_BOUND_UTC=[DateTimeOffset]::UtcNow.AddSeconds(840).ToString('o')
$env:MEGA_JENKINS_SOURCE_COMMIT=$SourceCommit; $env:MEGA_JENKINS_ORACLE_SHA256=Sha $oracle
$runName='jenkins-'+$RunId
$fixedPowershell=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
if(-not(Test-Path -LiteralPath $fixedPowershell -PathType Leaf)){throw 'the fixed PowerShell route is unavailable'}
& $fixedPowershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Invoke-Acceptance.ps1') -BuildName $BuildName -Assemblies Mega.Tests.ProductGoals -Cases $case -RunName $runName -TimeoutSeconds 900
# The aggregate acceptance wrapper's own exit (PASS/FAIL across every gate it checks) controls this
# script's own exit below; it is not the native VSTest root process exit, which is read independently
# from the bound receipt once normalCompletion (and so rootExitEstablished) is confirmed.
$wrapperExit=$LASTEXITCODE
$receipt=Get-Content -LiteralPath (Join-Path $source ('runs\'+$runName+'\receipt.json')) -Raw -Encoding UTF8|ConvertFrom-Json
$completion=$receipt.runner
if(@($receipt.expected).Count -ne 1 -or @($receipt.executed).Count -ne 1 -or $receipt.expected[0] -cne $case -or $receipt.executed[0] -cne $case -or -not $completion.normalCompletion -or -not $completion.launcherConsoleAttached -or $completion.timedOut -or $completion.forcedCleanup -or -not $completion.cleanupConfirmed -or $completion.liveMembers -ne 0 -or $completion.accountedActive -ne 0){throw 'course identity/normal process/console/cleanup gate failed; this is not intentional assertion red'}
$nativeExit=$completion.exitCode
foreach($listing in $receipt.listingHosts){if(-not $listing.completion.normalCompletion -or -not $listing.completion.launcherConsoleAttached -or $listing.completion.exitCode -ne 0 -or -not $listing.completion.cleanupConfirmed -or $listing.completion.liveMembers -ne 0 -or $listing.completion.forcedCleanup){throw 'metadata listing did not end normally and cleanly'}}
if($Course -eq 'LocalHttp'){
 $front=Get-Content -LiteralPath (Join-Path $workspacePath 'mega-run.json') -Raw -Encoding UTF8|ConvertFrom-Json
 $factsPath=[IO.Path]::GetFullPath((Join-Path $workspacePath $front.factsPath))
 if(-not $factsPath.StartsWith($workspacePath+'\',[StringComparison]::OrdinalIgnoreCase) -or (Sha $factsPath) -cne $front.factsSha256){throw 'fixed front door/facts qualification failed'}
 $facts=Get-Content -LiteralPath $factsPath -Raw -Encoding UTF8|ConvertFrom-Json
 if($front.schema -cne 'mega.jenkins-evidence.front' -or $front.schemaVersion -ne 1 -or $facts.schema -cne 'mega.jenkins-evidence' -or $facts.schemaVersion -ne 2){throw 'complete supported canonical facts/front door required'}
 if($facts.context.campaignId -cne $CampaignId -or $facts.context.controllerId -cne $ControllerId -or $facts.context.runId -cne $RunId -or $facts.context.buildNumber -cne $env:BUILD_NUMBER -or $facts.context.buildUrl -cne $buildUri.AbsoluteUri -or $facts.course.gates.automationArtifactsCleanup -cne 'Passed'){throw 'canonical context or automation/artifact/cleanup gate failed'}
 $expectedCount=if($Stimulus -ceq 'green'){12}else{6}
 if(@($facts.occurrences).Count -ne $expectedCount -or $facts.course.gates.actualStockProcesses -ne 3 -or -not $facts.course.overlapProved){throw 'actual occurrence/three-runner overlap gate failed'}
 $failed=@($facts.occurrences|Where-Object {$_.assertion.status -ceq 'Failed'})
 if($Stimulus -ceq 'green'){
  if($wrapperExit -ne 0 -or $nativeExit -ne 0 -or $receipt.verdict -cne 'PASS' -or $failed.Count -ne 0 -or @($receipt.notPassed).Count -ne 0){throw 'green course did not genuinely pass'}
 }else{
  if($wrapperExit -ne 1 -or $nativeExit -ne 1 -or $receipt.verdict -cne 'FAIL' -or $failed.Count -ne 1 -or $failed[0].testName -cne 'Jenkins.Assertion.Http200AndConsole500' -or @($receipt.notPassed).Count -ne 1 -or $receipt.notPassed[0].message -notlike 'COURSE_ASSERTION_FAILURE:*' -or @($receipt.failures).Count -ne 1){throw 'red is not the one actual authored T10 assertion failure after artifact gates, free of any independent binding/resource/input failure'}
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
}else{
 # GigaWalkingCourseProductTest picks its own caseRoot/oracle-record/launcher-stdout names (a per-run
 # GUID); they are reachable only because $temp is this run's one exclusively-owned Path.GetTempPath() root.
 $caseDirs=@(Get-ChildItem -LiteralPath $temp -Directory -Filter 'mega-giga-*' -ErrorAction SilentlyContinue)
 if(@($caseDirs).Count -ne 1){throw ('expected exactly one Giga case root under the owned run temp, found '+@($caseDirs).Count+'; this is a missing-prerequisite/launch gap, never a business result')}
 $caseRoot=$caseDirs[0]
 foreach($required in @('giga-walking-course.txt','giga-course-rows.txt','giga-course-overview.txt')){
  if(-not(Test-Path -LiteralPath (Join-Path $caseRoot.FullName $required) -PathType Leaf)){throw ('missing prerequisite Giga evidence file '+$required+'; the course never reached its own public reads')}
 }
 # The receipt's own notPassed.message is first-line-only; the real TRX ErrorInfo.Message (full) is the
 # only way to discriminate the one named final business assertion
 # (Assertion.Product___GigaWalkingCourse.cs's GigaDrivenWalkingSoftCourse_... Fact) from any earlier
 # prerequisite assertion (artifact/video/read/cleanup) that could also raise a nonzero exit.
 function TrxResult([string]$TrxPath,[string]$TestName){
  [xml]$trxDoc=Get-Content -LiteralPath $TrxPath -Raw -Encoding UTF8
  $trxNs=New-Object Xml.XmlNamespaceManager($trxDoc.NameTable); $trxNs.AddNamespace('t',$trxDoc.DocumentElement.NamespaceURI)
  $found=@($trxDoc.SelectNodes('//t:UnitTestResult',$trxNs)|Where-Object{$_.testName -ceq $TestName})
  if(@($found).Count -ne 1){throw ('expected exactly one TRX UnitTestResult for '+$TestName+', found '+@($found).Count)}
  $messageNode=$found[0].SelectSingleNode('.//t:Message',$trxNs)
  return [ordered]@{outcome=$found[0].outcome;message=if($messageNode){$messageNode.InnerText}else{$null}}
 }
 $trxPath=Join-Path $source ('runs\'+$runName+'\results.trx')
 if(-not(Test-Path -LiteralPath $trxPath -PathType Leaf)){throw 'no TRX result file from this run'}
 $trxResult=TrxResult $trxPath $case
 $failureMessage=$null
 if($Stimulus -ceq 'green'){
  if($wrapperExit -ne 0 -or $nativeExit -ne 0 -or $receipt.verdict -cne 'PASS' -or @($receipt.notPassed).Count -ne 0 -or $trxResult.outcome -cne 'Passed'){throw 'green Giga course did not genuinely pass'}
 }else{
  #◇ "the real Quick Entry confirmation ('" is the one literal this exact Fact's own final Assert.True
  #◇ message starts with; any other
  #◇ notPassed/TRX outcome is a real defect upstream of the business result, never the intended red.
  if($wrapperExit -ne 1 -or $nativeExit -ne 1 -or $receipt.verdict -cne 'FAIL' -or @($receipt.notPassed).Count -ne 1 -or $receipt.notPassed[0].id -cne $case -or @($receipt.failures).Count -ne 1 -or
     $trxResult.outcome -ceq 'Passed' -or $null -eq $trxResult.message -or
     -not $trxResult.message.StartsWith("the real Quick Entry confirmation ('",[StringComparison]::Ordinal)){
   throw 'red is not the one actual authored final Quick Entry confirmation assertion after artifact/prerequisite gates, free of any independent binding/resource/input failure'
  }
  $failureMessage=$trxResult.message
 }
 $runArchive=Join-Path $workspacePath ('run\'+$RunId)
 New-Item -ItemType Directory -Path $runArchive -Force|Out-Null
 $oracleFiles=@(Get-ChildItem -LiteralPath $temp -File -Filter 'giga-vs1-oracle-*.json' -ErrorAction SilentlyContinue)
 $launcherOut=@(Get-ChildItem -LiteralPath $temp -File -Filter 'giga-launcher-*.out' -ErrorAction SilentlyContinue)
 $launcherErr=@(Get-ChildItem -LiteralPath $temp -File -Filter 'giga-launcher-*.err' -ErrorAction SilentlyContinue)
 $pinFiles=@(Get-ChildItem -LiteralPath $temp -File -Filter 'giga-pin-head-*.out*' -ErrorAction SilentlyContinue)
 # Keep the case and its evidence siblings. The temporary runtime stage is a launch input.
 $tempArchive=Join-Path $runArchive 'giga-temp'
 New-Item -ItemType Directory -Path $tempArchive|Out-Null
 Copy-Item -LiteralPath $caseRoot.FullName -Destination $tempArchive -Recurse
 foreach($file in ($oracleFiles+$launcherOut+$launcherErr+$pinFiles)){
  Copy-Item -LiteralPath $file.FullName -Destination $tempArchive
 }
 foreach($leaf in @('receipt.json','receipt.md','results.trx','stdout.txt','stderr.txt','command.txt','listing.json')){
  $from=Join-Path $source ('runs\'+$runName+'\'+$leaf)
  if(Test-Path -LiteralPath $from -PathType Leaf){$destination=Join-Path $runArchive ('course-'+$leaf);if(Test-Path -LiteralPath $destination){throw 'receipt destination collision'};Copy-Item -LiteralPath $from -Destination $destination}
 }
 # Both mega-giga-run.json and giga-index.html live directly under $runArchive, so every link below is
 # relative to THAT one folder (no 'run/<RunId>/' prefix) -- the same bare-leaf convention the LocalHttp
 # course's own 'course-receipt.json' etc. already use.
 $caseFolderRelative='giga-temp/'+$caseRoot.Name
 function GigaLeafLink([string]$name){ if(Test-Path -LiteralPath (Join-Path $caseRoot.FullName $name) -PathType Leaf){ $caseFolderRelative+'/'+$name } else { $null } }
 # -Include with -Recurse silently matches every file (not just the given extensions) under Windows
 # PowerShell 5.1's literal-path provider behavior; filter the real extension explicitly instead.
 $caseFiles=@(Get-ChildItem -LiteralPath $caseRoot.FullName -Recurse -File -ErrorAction SilentlyContinue)
 $stillFiles=@($caseFiles|Where-Object{$_.Extension -ceq '.jpg' -or $_.Extension -ceq '.jpeg' -or $_.Extension -ceq '.png'})
 function CaseMediaLink($Files){ if(@($Files).Count -ne 1){return $null}; $caseFolderRelative+'/'+$Files[0].FullName.Substring($caseRoot.FullName.Length+1).Replace('\','/') }
 $resourcePages=@(Get-ChildItem -LiteralPath $caseRoot.FullName -File -Filter 'review-series-*.out' |
  Where-Object { $_.Name -cmatch '^review-series-[1-9][0-9]{0,8}\.out$' } |
  Sort-Object { [int]$_.BaseName.Substring('review-series-'.Length) } |
  ForEach-Object { $caseFolderRelative+'/'+$_.Name })
 $links=[ordered]@{
  video=(GigaLeafLink 'soft-failure-video.mp4');still=(CaseMediaLink $stillFiles)
  rows=(GigaLeafLink 'giga-course-rows.txt');overview=(GigaLeafLink 'giga-course-overview.txt')
  resources=(GigaLeafLink 'giga-course-series.txt');resourcePages=$resourcePages
  finalWait=(GigaLeafLink 'giga-course-final.txt');transcript=(GigaLeafLink 'giga-walking-course.txt')
  oracleRecord=if(@($oracleFiles).Count -eq 1){'giga-temp/'+$oracleFiles[0].Name}else{$null}
  launcherStdout=if(@($launcherOut).Count -eq 1){'giga-temp/'+$launcherOut[0].Name}else{$null}
  launcherStderr=if(@($launcherErr).Count -eq 1){'giga-temp/'+$launcherErr[0].Name}else{$null}
  testResult=if(Test-Path -LiteralPath (Join-Path $runArchive 'course-results.trx') -PathType Leaf){'course-results.trx'}else{$null}
  receipt=if(Test-Path -LiteralPath (Join-Path $runArchive 'course-receipt.json') -PathType Leaf){'course-receipt.json'}else{$null}
  rawDiagnostics=$caseFolderRelative
 }
 $record=[ordered]@{
  schema='mega-giga-jenkins-course/v2';campaignId=$CampaignId;controllerId=$ControllerId;runId=$RunId
  stimulus=$Stimulus;case=$case;buildUrl=$buildUri.AbsoluteUri;actualExit=$nativeExit;verdict=$receipt.verdict
  failureMessage=$failureMessage;gigaCheckoutRoot=$giga;gigaOracleSha256=(Sha $oracle)
  caseRoot=$caseFolderRelative;links=$links;humanEntry='giga-index.html'
 }
 [IO.File]::Copy((Join-Path $PSScriptRoot 'mega-viewer.css'), (Join-Path $runArchive 'mega-viewer.css'), $false)
 [IO.File]::WriteAllText((Join-Path $runArchive 'mega-giga-run.json'), ($record|ConvertTo-Json -Depth 6), [Text.UTF8Encoding]::new($false))
 function HtmlText([string]$Value){ [Net.WebUtility]::HtmlEncode($Value) }
 function EvidenceLine([string]$Label,$Relative){
  if($Relative){'<li><a href="'+(HtmlText $Relative)+'">'+(HtmlText $Label)+'</a></li>'}else{'<li>'+(HtmlText $Label)+': not available</li>'}
 }
 function GigaFootageLines([string]$Relative,[bool]$VideoLinked){
  try {
   $overview=Get-Content -LiteralPath (Join-Path $runArchive $Relative) -Raw -Encoding UTF8 | ConvertFrom-Json
   if($overview.schema -cne 'mega.offline-review' -or $overview.schemaVersion -cne 2 -or
      $overview.view -cne 'overview' -or $overview.answer.status -cne 'Found' -or
      $overview.answer.overview.completeness.items -isnot [array]){throw 'No recognized Review overview'}
   $lines=@(
    foreach($item in $overview.answer.overview.completeness.items){
     if($item.source -cne 'FailureVideo'){continue}
     $present=if($item.PSObject.Properties['present']){$item.present}else{$null}
     $presentCount=0L
     # Match native ReviewOutput.WriteOverviewText for a produced video with no stated shortage.
     $reason=if($item.reason -is [string] -and -not [string]::IsNullOrWhiteSpace($item.reason)){$item.reason}
         elseif($null -eq $item.reason -and $item.standing -ceq 'Complete' -and
             $present -is [string] -and $present -cmatch '^[1-9][0-9]{0,18}\z' -and
             [long]::TryParse($present,[ref]$presentCount)){
          'Requested footage: no uncovered intervals recorded.'
         }
         else{'No requested footage coverage statement was recorded.'}
     $standing=if($item.standing -cne 'Complete'){'recorded standing '+(HtmlText $item.standing)+'. '}else{''}
     '<p>Failure video ('+(HtmlText $item.triggerClass)+'): '+$standing+(HtmlText $reason)+'</p>'
    }
   )
  } catch {
   if($VideoLinked){'<p>The archived overview could not be read for a coverage statement.</p>'}
   return
  }
  if($lines.Count){$lines}
  elseif($VideoLinked){'<p>The archived overview lists no failure video item. Requested footage coverage is unestablished.</p>'}
 }
 function GigaFailureCard {
  try {
   if(!$links.overview){return}
   $overview=Get-Content -LiteralPath (Join-Path $runArchive $links.overview) -Raw -Encoding UTF8 | ConvertFrom-Json
   if($overview.schema -cne 'mega.offline-review' -or $overview.schemaVersion -cne 2 -or
      $overview.view -cne 'overview' -or $overview.answer.failureItems.status -cne 'Found'){return}
   $failures=@($overview.answer.failureItems.items | Where-Object {$_.command})
   if($failures.Count -ne 1 -or $overview.answer.failureItems.total -cne '1'){return}
   $ref=$failures[0].command
   foreach($file in (Get-ChildItem -LiteralPath $caseRoot.FullName -File -Filter 'review-rows-*.out')){
    $page=Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    if($page.schema -cne 'mega.offline-review' -or $page.schemaVersion -cne 2 -or $page.view -cne 'rows' -or
       $page.request.binding.executionId -cne $ref.executionId -or $page.answer.status -cnotin @('Found','Partial')){continue}
    foreach($event in $page.answer.timeline){
     $row=$event.command
     if($null -eq $row -or $row.stage -cne 'Completed' -or
        $row.admission.reference.admissionId -cne $ref.admissionId -or
        $row.admission.reference.sequence -cne $ref.sequence){continue}
     $cells=@(foreach($detail in $row.result.observations.details){
      foreach($cell in $detail.cells){
       if($cell.matched -is [bool] -and !$cell.matched -and
          $cell.protectedExpected -is [string] -and $cell.protectedObserved -is [string]){$cell}
      }
     })
     if($cells.Count -ne 1){return}
     $heading=if($row.admission.meaning.originalTarget -ceq "[data-testid='save-toast']" -and
         $cells[0].protectedExpected -ceq 'Quick Entry saved'){'Quick Entry confirmation did not appear'}
         else{'Expected result did not match'}
     return [pscustomobject]@{
      Heading=$heading; Expected=$cells[0].protectedExpected; Observed=$cells[0].protectedObserved
     }
    }
   }
  } catch {
   # Keep the test's archived failure detail when the public row cannot be read.
   return
  }
 }
 $html=New-Object Text.StringBuilder
 [void]$html.Append('<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>GIGA walking course '+(HtmlText $RunId)+'</title>'+
  '<link rel="stylesheet" href="mega-viewer.css"><input hidden class="viewer-theme" id="dark-theme" type="checkbox" aria-label="Dark theme">'+
  '<div class="viewer-shell"><div class="viewer-window"><header class="viewer-title"><label class="viewer-logo" for="dark-theme"><span aria-hidden="true"></span></label> <span class="viewer-word">MEGA</span></header><main>')
 $outcome=switch -CaseSensitive ($receipt.verdict){
  'FAIL' {'<strong class="viewer-failed">Failed</strong>'}
  'PASS' {'<strong>Passed</strong>'}
  default {throw 'unrecognized GIGA report verdict'}
 }
 $failure=if($receipt.verdict -ceq 'FAIL'){GigaFailureCard}
 $heading=if($failure){$failure.Heading}else{'GIGA walking course'}
 [void]$html.Append('<p class="viewer-run"><span>GIGA walking course &middot; <a href="'+(HtmlText $buildUri.AbsoluteUri)+'">Build #'+(HtmlText $env:BUILD_NUMBER)+'</a></span>'+$outcome+'</p>')
 [void]$html.Append('<h1>'+(HtmlText $heading)+'</h1>')
 $summary=if($failureMessage){($failureMessage -split '\r?\n',2)[0].Trim()}else{''}
 if($summary.Length -gt 512){$summary=$summary.Substring(0,512)+'...'}
 if($failure){
  [void]$html.Append('<dl class="viewer-results"><div><dt>Expected</dt><dd>'+(HtmlText $failure.Expected)+
   '</dd></div><div><dt>Observed</dt><dd>'+(HtmlText $failure.Observed)+'</dd></div></dl>')
 }elseif($summary){
  [void]$html.Append('<h2>Test failure</h2><p>'+(HtmlText $summary)+'</p>')
 }
 if($links.video){
  [IO.File]::Copy((Join-Path $PSScriptRoot 'mega-offline-player.js'), (Join-Path $runArchive 'mega-offline-player.js'), $false)
  [void]$html.Append('<section class="viewer-recording"><div class="viewer-media-heading"><h2>Failure video</h2><a class="viewer-video-link" href="'+(HtmlText $links.video)+'">Open video <span aria-hidden="true">&#8599;</span></a></div>')
  [void]$html.Append('<video class="viewer-media" hidden controls playsinline aria-label="Failure video"></video>')
  [void]$html.Append('<div class="viewer-recording-fallback">')
  if(!$links.still){[void]$html.Append('<div class="viewer-media"><p>Archived recording (MP4)</p></div>')}
  [void]$html.Append('<p>Download video; if Jenkins blocks playback, save it and open locally.</p></div></section>')
 }
 if($links.still){
  [void]$html.Append('<figure class="viewer-media"><img src="'+(HtmlText $links.still)+'" alt="Archived still image"><figcaption><a href="'+(HtmlText $links.still)+'">Still image</a></figcaption></figure>')
 }
 if(!$links.video){[void]$html.Append('<p>Failure video: not available</p>')}
 foreach($line in (GigaFootageLines $links.overview ([bool]$links.video))){[void]$html.Append($line)}
 [void]$html.Append('<details><summary>Recorded steps</summary><ul>')
 [void]$html.Append((EvidenceLine 'Public timeline and browser diagnostics (session and observation times)' $links.rows))
 [void]$html.Append((EvidenceLine 'Overview' $links.overview))
 # Resource samples have their own public series view, separate from rows and overview.
 [void]$html.Append((EvidenceLine 'Resource observations (all returned pages as text)' $links.resources))
 if($links.resourcePages.Count){
  [void]$html.Append('<li>Resource read outputs, in read order. Follow all pages. An empty page alone does not establish that no samples were recorded.<ol>')
  foreach($page in $links.resourcePages){
   [void]$html.Append((EvidenceLine (Split-Path $page -Leaf) $page))
  }
  [void]$html.Append('</ol></li>')
 }
 [void]$html.Append('</ul></details><details><summary>Technical details</summary>')
 if($failure -and $summary){[void]$html.Append('<p>'+(HtmlText $summary)+'</p>')}
 [void]$html.Append('<p>Test '+(HtmlText $case)+'<br>Job '+(HtmlText $env:JOB_NAME)+' / run '+(HtmlText $RunId)+'<br>')
 [void]$html.Append('Declared stimulus: '+(HtmlText $Stimulus)+'<br>Observed outcome: exit code '+$nativeExit+', VSTest verdict '+(HtmlText $receipt.verdict)+'</p>')
 if($links.video){
  $video=Join-Path $runArchive $links.video
  $length=(Get-Item -LiteralPath $video).Length
  [void]$html.Append('<p>Video SHA256 '+(HtmlText (Sha $video))+', '+$length+' bytes. Not a decode/container check.</p>')
 }
 if(!$links.still){[void]$html.Append('<p>Still image: not available</p>')}
 [void]$html.Append('<ul>')
 [void]$html.Append((EvidenceLine 'GIGA business oracle record' $links.oracleRecord))
 [void]$html.Append((EvidenceLine 'Actual test result (TRX)' $links.testResult))
 [void]$html.Append((EvidenceLine 'Acceptance receipt' $links.receipt))
 [void]$html.Append((EvidenceLine 'Course transcript' $links.transcript))
 [void]$html.Append((EvidenceLine 'Final-wait read' $links.finalWait))
 [void]$html.Append((EvidenceLine 'Giga launcher stdout' $links.launcherStdout))
 [void]$html.Append((EvidenceLine 'Giga launcher stderr' $links.launcherStderr))
 [void]$html.Append('<li><a href="'+(HtmlText $links.rawDiagnostics)+'/">Raw diagnostic directory (whole case root)</a></li></ul></details></main></div></div>')
 if($links.video){[void]$html.Append('<script defer src="mega-offline-player.js"></script>')}
 Set-Content -LiteralPath (Join-Path $runArchive 'giga-index.html') -Value $html.ToString() -Encoding utf8 -NoNewline
 Write-Output ('MEGA_GIGA_HUMAN '+$buildUri.AbsoluteUri+'artifact/run/'+$RunId+'/giga-index.html')
 Write-Output ('MEGA_GIGA_FRONT_DOOR '+$buildUri.AbsoluteUri+'artifact/run/'+$RunId+'/mega-giga-run.json')
}
# $nativeExit is the independently observed native VSTest root exit for the one declared case; every
# prerequisite/launch/artifact gap above already threw before this line, so a genuine business failure
# is never relabeled or hidden here. $wrapperExit (the aggregate acceptance command's own PASS/FAIL exit)
# remains this script's control-flow result, so Jenkins still fails on any aggregate problem, not only
# a classified business red.
Write-Output ('MEGA_COURSE_NATIVE_EXIT '+$nativeExit+'; source-qualified media; post-course decode still owed')
exit $wrapperExit
