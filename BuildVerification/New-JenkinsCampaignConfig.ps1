# Prepare one fresh core-only Jenkins course (two builds by default). Data-only: starts no controller/native
# participant. -Course LocalHttp (default) prepares the existing controlled JenkinsCourse job unchanged.
# -Course Giga prepares the real external GIGA walking course instead: it takes
# GigaRoot/GigaGreenCase/GigaRedCase/GigaRepeats in place of Stage/JsonLibrary inputs and never claims the
# LocalHttp course's own three-stock-runner shape. GigaRepeats (default 1) queues that many real green+soft
# pairs, each its own fresh run/workspace, for a small honest regression showcase -- never a new scenario.
# The two courses stay explicitly separate command lines; neither config can start the other's job.
param(
 [Parameter(Mandatory=$true)][string]$OutputDirectory,
 [Parameter(Mandatory=$true)][ValidatePattern('^out-[A-Za-z0-9-]+$')][string]$BuildName,
 [ValidateSet('LocalHttp','Giga')][string]$Course='LocalHttp',
 [string]$StageRoot,
 [string]$StageManifestSha256,
 [Parameter(Mandatory=$true)][ValidatePattern('\A[0-9A-Fa-f]{40}\z')][string]$SourceCommit,
 [string]$JsonLibraryDirectory,
 [string]$UnsafeCompatibilityFile,
 [string]$GigaRoot,
 [string]$GigaGreenCase='Mega.Tests.ProductGoals.GigaWalkingCourseProductTest.GigaDrivenWalkingCourse_PassesEveryTranscribedRowAndReleasesSucceeded_AndTheSealedGigaRecordShowsTheCompletedFinalState',
 [string]$GigaRedCase='Mega.Tests.ProductGoals.GigaWalkingCourseProductTest.GigaDrivenWalkingSoftCourse_CapturesTheRequiredFailureVideoAcrossTheContinuedMissingConfirmation_ThenFailsOnTheRealQuickEntryConfirmation',
 [Parameter(Mandatory=$true)][string]$OwnedRoot,
 [ValidatePattern('^[A-Za-z0-9-]{1,50}$')][string]$JobName='mega-course',
 [ValidateRange(30,7200)][int]$ServeSeconds=120,
 #◇ Giga-only: how many green+red pairs to queue, each its own fresh CourseRunId/workspace/stock-runner
 #◇  process via the existing Fact -- repeated real GIGA profiles, never new scenarios. 1 preserves the
 #◇  existing 2-build route exactly (just with the same descriptive label/ordinal fields added).
 [ValidateRange(1,5)][int]$GigaRepeats=1
)
$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
$SourceCommit=$SourceCommit.ToLowerInvariant()
$out=[IO.Path]::GetFullPath($OutputDirectory);$owned=[IO.Path]::GetFullPath($OwnedRoot).TrimEnd('\')
if(Test-Path -LiteralPath $out){throw 'prepared output exists; refusing overwrite'}
if(-not(Test-Path -LiteralPath $owned -PathType Container) -or ((Get-Item -LiteralPath $owned -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'plain existing owned root required'}
# Each course TEMP is OwnedRoot\c<8 hex> (+10, Invoke-JenkinsCampaign.ps1). Under it the publication parent adds 9
# and the data root 46 (LocalHttp) or 33 (Giga); see the guard there. The runtime refuses more than 44 and 118.
if($owned.Length+10+9 -gt 44 -or $owned.Length+10+$(if($Course -eq 'Giga'){33}else{46}) -gt 118){throw 'owned root cannot fit the runtime producing root limits (publication 44, data 118) of its course TEMP'}
if($Course -eq 'LocalHttp'){
 if(-not $StageRoot -or -not $StageManifestSha256 -or -not $JsonLibraryDirectory -or -not $UnsafeCompatibilityFile){throw 'the LocalHttp course requires StageRoot/StageManifestSha256/JsonLibraryDirectory/UnsafeCompatibilityFile'}
 if($StageManifestSha256 -cnotmatch '\A[0-9A-Fa-f]{64}\z'){throw 'stage manifest SHA-256 must be exactly 64 hexadecimal digits'}
 $StageManifestSha256=$StageManifestSha256.ToLowerInvariant()
 if($GigaRoot -or $PSBoundParameters.ContainsKey('GigaRedCase') -or $PSBoundParameters.ContainsKey('GigaGreenCase') -or $PSBoundParameters.ContainsKey('GigaRepeats')){throw 'the LocalHttp course does not take Giga inputs'}
}else{
 if($StageRoot -or $StageManifestSha256 -or $JsonLibraryDirectory -or $UnsafeCompatibilityFile){throw 'the Giga course does not use Stage/JsonLibrary inputs; its driver uses the whole verified build Entry closure directly'}
 if(-not $GigaRoot){throw 'the Giga course requires GigaRoot (the pinned external GIGA checkout)'}
 if(-not $GigaGreenCase){throw 'GigaGreenCase must not be blank'}
}
foreach($p in @($out,$owned,$StageRoot,$JsonLibraryDirectory,$UnsafeCompatibilityFile,$GigaRoot)){if($p -match '["\r\n]'){throw 'unsupported path quoting'}}
foreach($c in @($GigaGreenCase,$GigaRedCase)){if($c -and $c -notmatch '^[A-Za-z0-9_.]+$'){throw 'unsupported Giga case-name quoting'}}
$sourceRoot=Split-Path $PSScriptRoot -Parent
$commandScript=Join-Path $PSScriptRoot 'Invoke-JenkinsCampaign.ps1'
$campaign='campaign-'+[Guid]::NewGuid().ToString('N');$controller='controller-'+[Guid]::NewGuid().ToString('N')
$green='green-'+[Guid]::NewGuid().ToString('N');$red='red-'+[Guid]::NewGuid().ToString('N')
$controllerHome=Join-Path $owned ('home-'+[Guid]::NewGuid().ToString('N'))
if(Test-Path -LiteralPath $controllerHome){throw 'controller home collision'}
$workspaceTemplate=Join-Path (Join-Path $owned 'workspaces') $(if($Course -eq 'Giga'){'${BUILD_NUMBER}'}else{'${CourseRunId}'})
function Xml([string]$t){[Security.SecurityElement]::Escape($t)}
function Groovy([string]$t){"'"+$t.Replace('\','/').Replace("'","\'")+"'"}
function Save([string]$leaf,[string]$text){[IO.File]::WriteAllText((Join-Path $out $leaf),$text,[Text.UTF8Encoding]::new($false))}
function Sha([string]$p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
#◇ LocalHttp keeps the exact original two-entry literal (no label/ordinal keys at all). Giga repeats the
#◇  same real green/soft Facts GigaRepeats times, each its own fresh run id; a Groovy map access on a
#◇  missing key (stimulus.label on a LocalHttp entry) is null, not an error, so the shared loop body
#◇  below can reference .label/.ordinal unconditionally for both courses.
$stimuliMeta=New-Object System.Collections.Generic.List[object]
if($Course -eq 'LocalHttp'){
 $stimuliLiteral='[[name:'+(Groovy 'green')+',run:'+(Groovy $green)+',result:'+(Groovy 'SUCCESS')+'],[name:'+(Groovy 'red')+',run:'+(Groovy $red)+',result:'+(Groovy 'FAILURE')+']]'
 [void]$stimuliMeta.Add([ordered]@{name='green';runId=$green;result='SUCCESS'})
 [void]$stimuliMeta.Add([ordered]@{name='red';runId=$red;result='FAILURE'})
}else{
 $entries=New-Object System.Collections.Generic.List[string]
 for($repeat=1;$repeat -le $GigaRepeats;$repeat++){
  $greenRun=if($repeat -eq 1){$green}else{'green-'+$repeat+'-'+[Guid]::NewGuid().ToString('N')}
  $redRun=if($repeat -eq 1){$red}else{'red-'+$repeat+'-'+[Guid]::NewGuid().ToString('N')}
  $greenLabel='Walking confirmation / repeat '+$repeat+' of '+$GigaRepeats
  $redLabel='Missing confirmation / repeat '+$repeat+' of '+$GigaRepeats
  [void]$entries.Add('[name:'+(Groovy 'green')+',run:'+(Groovy $greenRun)+',result:'+(Groovy 'SUCCESS')+',label:'+(Groovy $greenLabel)+',ordinal:'+$repeat+']')
  [void]$entries.Add('[name:'+(Groovy 'red')+',run:'+(Groovy $redRun)+',result:'+(Groovy 'FAILURE')+',label:'+(Groovy $redLabel)+',ordinal:'+$repeat+']')
  [void]$stimuliMeta.Add([ordered]@{name='green';runId=$greenRun;result='SUCCESS';label=$greenLabel;ordinal=$repeat})
  [void]$stimuliMeta.Add([ordered]@{name='red';runId=$redRun;result='FAILURE';label=$redLabel;ordinal=$repeat})
 }
 $stimuliLiteral='['+($entries -join ',')+']'
}
$buildCount=$stimuliMeta.Count
[IO.Directory]::CreateDirectory($out)|Out-Null
if($Course -eq 'LocalHttp'){
 $command='@echo off'+"`r`n"+'"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "'+$commandScript+'" -BuildName '+$BuildName+' -Course LocalHttp -StageRoot "'+$StageRoot+'" -StageManifestSha256 '+$StageManifestSha256+' -SourceCommit '+$SourceCommit+' -CampaignId '+$campaign+' -ControllerId '+$controller+' -JsonLibraryDirectory "'+$JsonLibraryDirectory+'" -UnsafeCompatibilityFile "'+$UnsafeCompatibilityFile+'" -OwnedRoot "'+$owned+'"'+"`r`n"+'exit /b %ERRORLEVEL%'
 $description='Root-named finite desktop Mega course: actual18 executions, three stock runners per build.'
}else{
 $redArgument=if($GigaRedCase){' -GigaRedCase '+$GigaRedCase}else{''}
 $command='@echo off'+"`r`n"+'"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "'+$commandScript+'" -BuildName '+$BuildName+' -Course Giga -GigaRoot "'+$GigaRoot+'" -GigaGreenCase '+$GigaGreenCase+$redArgument+' -SourceCommit '+$SourceCommit+' -CampaignId '+$campaign+' -ControllerId '+$controller+' -OwnedRoot "'+$owned+'"'+"`r`n"+'exit /b %ERRORLEVEL%'
 $description='Root-named finite desktop Mega course: real external GIGA walking run against the whole verified build Entry closure, green plus the soft/red Fact once frozen.'
}
$xml=@'
<?xml version="1.0" encoding="UTF-8"?>
<project><actions/><description>__DESCRIPTION__</description><keepDependencies>false</keepDependencies>
<properties><hudson.model.ParametersDefinitionProperty><parameterDefinitions>
<hudson.model.StringParameterDefinition><name>CourseStimulus</name><defaultValue>green</defaultValue><trim>false</trim></hudson.model.StringParameterDefinition>
<hudson.model.StringParameterDefinition><name>CourseRunId</name><defaultValue></defaultValue><trim>false</trim></hudson.model.StringParameterDefinition>
</parameterDefinitions></hudson.model.ParametersDefinitionProperty></properties>
<scm class="hudson.scm.NullSCM"/><canRoam>true</canRoam><disabled>false</disabled><blockBuildWhenDownstreamBuilding>false</blockBuildWhenDownstreamBuilding><blockBuildWhenUpstreamBuilding>false</blockBuildWhenUpstreamBuilding><triggers/><concurrentBuild>false</concurrentBuild>
<customWorkspace>__WORKSPACE__</customWorkspace><builders><hudson.tasks.BatchFile><command>__COMMAND__</command></hudson.tasks.BatchFile></builders>
<publishers><hudson.tasks.ArtifactArchiver><artifacts>mega-run.json,mega-index.html,run/${CourseRunId}/**</artifacts><allowEmptyArchive>false</allowEmptyArchive><onlyIfSuccessful>false</onlyIfSuccessful><fingerprint>false</fingerprint><defaultExcludes>true</defaultExcludes><caseSensitive>true</caseSensitive><followSymlinks>false</followSymlinks></hudson.tasks.ArtifactArchiver></publishers><buildWrappers/></project>
'@
Save 'job-config.xml' $xml.Replace('__WORKSPACE__',(Xml $workspaceTemplate)).Replace('__COMMAND__',(Xml $command)).Replace('__DESCRIPTION__',(Xml $description))
$controllerConfig=@'
<?xml version="1.0" encoding="UTF-8"?><hudson><version>2.580.1</version><numExecutors>1</numExecutors><mode>NORMAL</mode><useSecurity>true</useSecurity><authorizationStrategy class="hudson.security.FullControlOnceLoggedInAuthorizationStrategy"><denyAnonymousReadAccess>false</denyAnonymousReadAccess></authorizationStrategy><securityRealm class="hudson.security.SecurityRealm$None"/><disableRememberMe>true</disableRememberMe></hudson>
'@
Save 'controller-config.xml' $controllerConfig
Save 'api-token-config.xml' '<jenkins.security.apitoken.ApiTokenPropertyConfiguration><tokenGenerationOnCreationEnabled>false</tokenGenerationOnCreationEnabled><creationOfLegacyTokenEnabled>false</creationOfLegacyTokenEnabled><usageStatisticsEnabled>false</usageStatisticsEnabled></jenkins.security.apitoken.ApiTokenPropertyConfiguration>'
$groovy=@'
import jenkins.model.Jenkins
import jenkins.model.JenkinsLocationConfiguration
import hudson.model.*
import hudson.security.SecurityRealm
import hudson.security.HudsonPrivateSecurityRealm
import hudson.security.FullControlOnceLoggedInAuthorizationStrategy
import hudson.security.ACL
import jenkins.security.ApiTokenProperty
import jenkins.security.apitoken.ApiTokenPropertyConfiguration
import groovy.json.JsonOutput
import groovy.json.JsonSlurper
import java.util.concurrent.TimeUnit
import java.nio.file.Files
import java.nio.file.StandardOpenOption

// Root-authorized fresh-home-only startup; never disable security or relax CSP.
def j = Jenkins.get()
def expectedHome = new File(__HOME__).canonicalFile
if (j.rootDir.canonicalFile != expectedHome) { throw new IllegalStateException('foreign Jenkins home') }
if (!j.items.empty || !j.getAllItems().empty) { throw new IllegalStateException('nonempty controller') }
if (j.securityRealm != SecurityRealm.NO_AUTHENTICATION || !(j.authorizationStrategy instanceof FullControlOnceLoggedInAuthorizationStrategy)) { throw new IllegalStateException('restrictive config was not preseeded') }
// User.getAll includes inert in-memory metadata. Only credential/token presence is an account refusal.
def accountSnapshot = {
  def config = ApiTokenPropertyConfiguration.get()
  if (config == null || config.isTokenGenerationOnCreationEnabled() || config.isCreationOfLegacyTokenEnabled()) { throw new IllegalStateException('token creation configuration is unavailable or enabled') }
  def snapshot = [metadataCount:0, privateCredentialCount:0, legacyTokenCount:0, storedTokenCount:0, metadata:[]]
  for (def user : User.getAll()) {
    boolean credential = user.getProperty(HudsonPrivateSecurityRealm.Details.class) != null
    def tokens = user.getProperty(ApiTokenProperty.class)
    boolean legacy = tokens != null && tokens.hasLegacyToken()
    int stored = 0
    if (tokens != null) {
      def store = tokens.getTokenStore()
      if (store == null) { throw new IllegalStateException('token state unavailable for metadata ' + user.id) }
      stored = store.getTokenListSortedByName().size()
    }
    snapshot.metadata.add([id:user.id, privateCredential:credential, legacyToken:legacy, storedTokenCount:stored])
    snapshot.metadataCount++
    if (credential) { snapshot.privateCredentialCount++ }
    if (legacy) { snapshot.legacyTokenCount++ }
    snapshot.storedTokenCount += stored
  }
  println('MEGA_ACCOUNT_METADATA ' + JsonOutput.toJson(snapshot))
  if (snapshot.privateCredentialCount != 0 || snapshot.legacyTokenCount != 0 || snapshot.storedTokenCount != 0) { throw new IllegalStateException('credential or API-token account state is present') }
  return snapshot
}
def accounts = accountSnapshot()
j.setSecurityRealm(SecurityRealm.NO_AUTHENTICATION)
def strategy = new FullControlOnceLoggedInAuthorizationStrategy()
strategy.setAllowAnonymousRead(true)
j.setAuthorizationStrategy(strategy)
def securitySnapshot = { observedAccounts ->
  [useSecurity:j.isUseSecurity(), realm:j.securityRealm.class.name, strategy:j.authorizationStrategy.class.name,
    anonymousRead:j.getACL().hasPermission2(Jenkins.ANONYMOUS2, Jenkins.READ),
    anonymousAdmin:j.getACL().hasPermission2(Jenkins.ANONYMOUS2, Jenkins.ADMINISTER),
    anonymousConfigure:j.getACL().hasPermission2(Jenkins.ANONYMOUS2, Item.CONFIGURE),
    csrf:j.isUseCrumbs(), defaultCsp:System.getProperty('hudson.model.DirectoryBrowserSupport.CSP') == null, signup:j.securityRealm.allowsSignup(), accounts:observedAccounts]
}
def requireSecurity = { snapshot ->
  if (!snapshot.useSecurity || !snapshot.anonymousRead || snapshot.anonymousAdmin || snapshot.anonymousConfigure || !snapshot.csrf || !snapshot.defaultCsp || snapshot.signup || snapshot.realm != SecurityRealm.NO_AUTHENTICATION.class.name || snapshot.strategy != FullControlOnceLoggedInAuthorizationStrategy.class.name) { throw new IllegalStateException('unexpected security profile: ' + snapshot) }
}
def security = securitySnapshot(accounts)
requireSecurity(security)
j.setNumExecutors(1)
JenkinsLocationConfiguration.get().setUrl('http://127.0.0.1:4179/')
def config = new File(__CONFIG__)
def stream = new FileInputStream(config)
def job
try { job = j.createProjectFromXML(__JOB__, stream) } finally { stream.close() }
j.save()
def resultPath = new File(__REPORT__).toPath()
Thread.startDaemon('mega-course') {
  def systemContext = ACL.as2(ACL.SYSTEM2)
  def report = [schema:'mega-jenkins-course-controller/v1', campaignId:__CAMPAIGN__, controllerId:__CONTROLLER__, home:expectedHome.path, security:security, builds:[], error:null, cleanup:null, contextClose:null]
  int serverExit = 0
  try {
    long initCut = System.nanoTime() + TimeUnit.SECONDS.toNanos(60)
    while (j.getInitLevel() != hudson.init.InitMilestone.COMPLETED) {
      if (System.nanoTime() >= initCut) { throw new IllegalStateException('controller initialization deadline') }
      Thread.sleep(100)
    }
    for (def stimulus : __STIMULI__) {
      def cause = new CauseAction(new Cause.RemoteCause('127.0.0.1','Root-authorized finite real Mega course'))
      def parameters = new ParametersAction(new StringParameterValue('CourseStimulus',stimulus.name),new StringParameterValue('CourseRunId',stimulus.run))
      def queued = job.scheduleBuild2(0,cause,parameters)
      if (queued == null) { throw new IllegalStateException('course build was not queued') }
      def build
      try { build = queued.get(960,TimeUnit.SECONDS) } catch(Throwable failure) { queued.cancel(true); throw failure }
      // stimulus.label is only present for the repeated Giga entries; a map access for a missing key is
      // null in Groovy, never an error, so the LocalHttp course's own unlabeled entries are unaffected.
      if (stimulus.label) { build.setDisplayName(stimulus.label) }
      def actual = build.result.toString()
      report.builds.add([stimulus:stimulus.name,runId:stimulus.run,label:stimulus.label,ordinal:stimulus.ordinal,job:job.fullName,number:build.number,url:build.absoluteUrl,result:actual,archive:build.artifacts.collect{it.relativePath}])
      if(actual != stimulus.result) { throw new IllegalStateException('actual Jenkins result differs for '+stimulus.name+': '+actual) }
      if (__COURSE__ == 'LocalHttp' && stimulus.name == 'red') {
        // The campaign archives this receipt only after qualifying the intended assertion failure.
        def receipt = build.artifactManager.root().child('run/' + stimulus.run + '/course-receipt.json')
        if (!receipt.exists()) { throw new IllegalStateException('qualified LocalHttp red receipt missing for ' + stimulus.run) }
        def receiptStream = receipt.open()
        def evidence
        try { evidence = new JsonSlurper().parseText(receiptStream.getText('UTF-8').replaceFirst('^\uFEFF', '')) } finally { receiptStream.close() }
        if (evidence.run != 'jenkins-' + stimulus.run || evidence.verdict != 'FAIL') {
          throw new IllegalStateException('qualified LocalHttp red receipt differs for ' + stimulus.run)
        }
      }
      if (__COURSE__ == 'Giga') {
        def archiveRoot = build.artifactManager.root()
        def prefix = 'run/' + stimulus.run + '/'
        def manifest = archiveRoot.child(prefix + 'mega-giga-run.json')
        if (!manifest.exists()) { throw new IllegalStateException('qualified GIGA artifacts missing for '+stimulus.run) }
        def artifactStream = manifest.open()
        def evidence
        try { evidence = new JsonSlurper().parse(artifactStream, 'UTF-8') } finally { artifactStream.close() }
        if (evidence.schema != 'mega-giga-jenkins-course/v2' || evidence.runId != stimulus.run || evidence.stimulus != stimulus.name || evidence.campaignId != report.campaignId || evidence.controllerId != report.controllerId || evidence.buildUrl != build.absoluteUrl || evidence.actualExit != (stimulus.name == 'red' ? 1 : 0) || evidence.verdict != (stimulus.name == 'red' ? 'FAIL' : 'PASS')) { throw new IllegalStateException('qualified GIGA artifact context differs for '+stimulus.run) }
        if (!archiveRoot.child(prefix + 'giga-index.html').exists()) { throw new IllegalStateException('GIGA human entry missing') }
        if (stimulus.name == 'red' && (!evidence.links.video || !archiveRoot.child(prefix + evidence.links.video).exists())) { throw new IllegalStateException('GIGA failure video missing') }
      }
    }
    report.accountsAfterBuilds = accountSnapshot()
    report.securityAfterBuilds = securitySnapshot(report.accountsAfterBuilds)
    requireSecurity(report.securityAfterBuilds)
    Files.write(resultPath, JsonOutput.prettyPrint(JsonOutput.toJson(report)).getBytes('UTF-8'), StandardOpenOption.CREATE_NEW)
    println('MEGA_COURSE_BUILDS_COMPLETE ' + resultPath)
    // Finite read window for direct URL/hash checks; the same owned thread ends the controller afterward.
    Thread.sleep(__SERVE__L * 1000L)
  } catch (Throwable failure) {
    report.error = failure.toString()
    serverExit = 2
    if (!Files.exists(resultPath)) { Files.write(resultPath, JsonOutput.prettyPrint(JsonOutput.toJson(report)).getBytes('UTF-8'), StandardOpenOption.CREATE_NEW) }
    failure.printStackTrace()
  } finally {
    try {
      try { j.doQuietDown(); j.cleanUp(); report.cleanup = 'Jenkins.cleanUp returned' }
      catch (Throwable failure) {
        report.cleanup = failure.toString()
        if (report.error == null) { report.error = report.cleanup }
        serverExit = 2
      }
      try { systemContext.close(); report.contextClose = 'ACL context close returned' }
      catch (Throwable failure) {
        report.contextClose = failure.toString()
        if (report.error == null) { report.error = report.contextClose }
        serverExit = 2
      }
      try {
        def exitPath = new File(__EXIT_REPORT__).toPath()
        Files.write(exitPath, JsonOutput.prettyPrint(JsonOutput.toJson([exit:serverExit, error:report.error, cleanup:report.cleanup, contextClose:report.contextClose])).getBytes('UTF-8'), StandardOpenOption.CREATE_NEW)
      } catch (Throwable failure) { failure.printStackTrace(); serverExit = 2 }
    } finally { System.exit(serverExit) }
  }
}
'@
$groovy=$groovy.Replace('__HOME__',(Groovy $controllerHome)).Replace('__CONFIG__',(Groovy (Join-Path $out 'job-config.xml'))).Replace('__JOB__',(Groovy $JobName)).Replace('__REPORT__',(Groovy (Join-Path $out 'controller-results.json'))).Replace('__EXIT_REPORT__',(Groovy (Join-Path $out 'controller-exit.json'))).Replace('__CAMPAIGN__',(Groovy $campaign)).Replace('__CONTROLLER__',(Groovy $controller)).Replace('__STIMULI__',$stimuliLiteral).Replace('__SERVE__',[string]$ServeSeconds).Replace('__COURSE__',(Groovy $Course))
Save 'startup.groovy' $groovy
#◇ Finite outer bound scales with the actual queued build count (perJenkinsBuildWaitSeconds each), never a
#◇  fixed 2; GigaRepeats enlarging the loop must not silently starve the controller's own watchdog.
$meta=[ordered]@{schema='mega-jenkins-course-prepared/v1';preparedOnly=$true;course=$Course;sourceRoot=$sourceRoot;sourceCommit=$SourceCommit;build=$BuildName;campaignId=$campaign;controllerId=$controller;home=$controllerHome;workspaceTemplate=$workspaceTemplate;job=$JobName;greenRunId=$green;redRunId=$red;buildCount=$buildCount;stimuli=$stimuliMeta.ToArray();listen='127.0.0.1:4179';serveSeconds=$ServeSeconds;controllerOuterBoundSeconds=($buildCount*960+$ServeSeconds+120);perAcceptanceBoundSeconds=900;perJenkinsBuildWaitSeconds=960;jobConfigSha256=(Sha (Join-Path $out 'job-config.xml'));startupSha256=(Sha (Join-Path $out 'startup.groovy'));controllerConfigSha256=(Sha (Join-Path $out 'controller-config.xml'));campaignScriptSha256=(Sha $commandScript);apiTokenConfigSha256=(Sha (Join-Path $out 'api-token-config.xml'));jenkinsResult='Unobserved';mediaDecode='OwedRootPostCourse'}
if($Course -eq 'LocalHttp'){$meta.stage=$StageRoot;$meta.stageManifestSha256=$StageManifestSha256}else{$meta.giga=$GigaRoot;$meta.gigaGreenCase=$GigaGreenCase;$meta.gigaRedCase=$GigaRedCase;$meta.gigaRepeats=$GigaRepeats}
Save 'prepared.json' ($meta|ConvertTo-Json -Depth 8)
Write-Output ('PREPARED_ONLY '+$out+'; no controller/native process started')
