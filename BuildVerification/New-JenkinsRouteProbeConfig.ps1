# Prepare core-only Freestyle XML and a bounded startup hook. No server is started or configured by this command.
param(
  [Parameter(Mandatory = $true)][string]$OutputDirectory,
  [string]$OwnedRoot = 'C:\MW\t\j28',
  [string]$JobName = 'cx28-route-probe',
  [ValidatePattern('^[0-9]{2}$')][string]$RunId = '10',
  [ValidateRange(30,300)][int]$ServeSeconds = 120
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($JobName -notmatch '^[a-zA-Z0-9-]{1,50}$') { throw 'bounded literal job name required' }
$out = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $out) { throw 'output directory already exists; refusing overwrite' }
[IO.Directory]::CreateDirectory($out) | Out-Null
$source = Split-Path $PSScriptRoot -Parent
$probe = Join-Path $PSScriptRoot 'Invoke-JenkinsRouteProbe.ps1'
$workspace = Join-Path $OwnedRoot ('workspaces\route-probe' + $RunId)
$controllerHome = Join-Path $OwnedRoot ('home' + $RunId)
$runnerId = 'route-probe' + $RunId
$report = Join-Path $out 'controller-results.json'
foreach ($path in @($probe,$workspace,$controllerHome,$out)) {
  if ($path -match '["\r\n]') { throw 'unsupported path quoting' }
}
function Xml([string]$Text) { return [Security.SecurityElement]::Escape($Text) }
function Groovy([string]$Text) { return "'" + $Text.Replace('\','/').Replace("'","\'") + "'" }
function Save([string]$Leaf, [string]$Text) { [IO.File]::WriteAllText((Join-Path $out $Leaf), $Text, (New-Object Text.UTF8Encoding($false))) }
$command = '@echo off' + "`r`n" + '"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "' + $probe + '" -ExpectedExit %ExpectedExit% -OwnedRoot "' + $OwnedRoot + '" -RunnerId ' + $runnerId + "`r`n" + 'exit /b %ERRORLEVEL%'
$xml = @'
<?xml version="1.0" encoding="UTF-8"?>
<project>
  <actions/>
  <description>Bounded neutral Jenkins route controls; no Mega behavior claim.</description>
  <keepDependencies>false</keepDependencies>
  <properties><hudson.model.ParametersDefinitionProperty><parameterDefinitions><hudson.model.StringParameterDefinition><name>ExpectedExit</name><description>Startup-owned control0 or23</description><defaultValue>0</defaultValue><trim>false</trim></hudson.model.StringParameterDefinition></parameterDefinitions></hudson.model.ParametersDefinitionProperty></properties>
  <scm class="hudson.scm.NullSCM"/>
  <canRoam>true</canRoam><disabled>false</disabled><blockBuildWhenDownstreamBuilding>false</blockBuildWhenDownstreamBuilding><blockBuildWhenUpstreamBuilding>false</blockBuildWhenUpstreamBuilding><triggers/>
  <concurrentBuild>false</concurrentBuild>
  <customWorkspace>__WORKSPACE__</customWorkspace>
  <builders><hudson.tasks.BatchFile><command>__COMMAND__</command></hudson.tasks.BatchFile></builders>
  <publishers><hudson.tasks.ArtifactArchiver><artifacts>run/${BUILD_NUMBER}/**</artifacts><allowEmptyArchive>false</allowEmptyArchive><onlyIfSuccessful>false</onlyIfSuccessful><fingerprint>false</fingerprint><defaultExcludes>true</defaultExcludes><caseSensitive>true</caseSensitive><followSymlinks>false</followSymlinks></hudson.tasks.ArtifactArchiver></publishers>
  <buildWrappers/>
</project>
'@
$xml = $xml.Replace('__WORKSPACE__',(Xml $workspace)).Replace('__COMMAND__',(Xml $command))
Save 'job-config.xml' $xml
$controllerConfig = @'
<?xml version="1.0" encoding="UTF-8"?>
<hudson>
  <version>2.580.1</version>
  <numExecutors>1</numExecutors><mode>NORMAL</mode>
  <useSecurity>true</useSecurity>
  <authorizationStrategy class="hudson.security.FullControlOnceLoggedInAuthorizationStrategy"><denyAnonymousReadAccess>false</denyAnonymousReadAccess></authorizationStrategy>
  <securityRealm class="hudson.security.SecurityRealm$None"/>
  <disableRememberMe>true</disableRememberMe>
</hudson>
'@
Save 'controller-config.xml' $controllerConfig
$groovy = @'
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
  println('CX28_ACCOUNT_METADATA ' + JsonOutput.toJson(snapshot))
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
Thread.startDaemon('cx28-jenkins-route-probe') {
  def systemContext = ACL.as2(ACL.SYSTEM2)
  def report = [schema:'mega-jenkins-controller-control/v1', kind:'neutral Jenkins route proof only', security:security, builds:[], error:null, cleanup:null, contextClose:null]
  int serverExit = 0
  try {
    long initCut = System.nanoTime() + TimeUnit.SECONDS.toNanos(60)
    while (j.getInitLevel() != hudson.init.InitMilestone.COMPLETED) {
      if (System.nanoTime() >= initCut) { throw new IllegalStateException('controller initialization deadline') }
      Thread.sleep(100)
    }
    for (int expected : [0,23]) {
      def cause = new CauseAction(new Cause.RemoteCause('127.0.0.1','Root-authorized bounded local startup route control'))
      def parameters = new ParametersAction(new StringParameterValue('ExpectedExit', expected.toString()))
      def queued = job.scheduleBuild2(0, cause, parameters)
      if (queued == null) { throw new IllegalStateException('build was not queued') }
      def build
      try { build = queued.get(120, TimeUnit.SECONDS) }
      catch (Throwable failure) { queued.cancel(true); throw failure }
      def observed = build.result.toString()
      report.builds.add([number:build.number, url:build.absoluteUrl, requestedChildExit:expected, result:observed, archive:build.artifacts.collect { it.relativePath }])
      if (observed != (expected == 0 ? 'SUCCESS' : 'FAILURE')) { throw new IllegalStateException('unexpected build result ' + observed) }
    }
    report.accountsAfterBuilds = accountSnapshot()
    report.securityAfterBuilds = securitySnapshot(report.accountsAfterBuilds)
    requireSecurity(report.securityAfterBuilds)
    Files.write(resultPath, JsonOutput.prettyPrint(JsonOutput.toJson(report)).getBytes('UTF-8'), StandardOpenOption.CREATE_NEW)
    println('CX28_ROUTE_PROBE_BUILDS_COMPLETE ' + resultPath)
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
$groovy = $groovy.Replace('__HOME__',(Groovy $controllerHome)).Replace('__CONFIG__',(Groovy (Join-Path $out 'job-config.xml'))).Replace('__JOB__',(Groovy $JobName)).Replace('__REPORT__',(Groovy $report)).Replace('__EXIT_REPORT__',(Groovy (Join-Path $out 'controller-exit.json'))).Replace('__SERVE__',[string]$ServeSeconds)
Save 'startup.groovy' $groovy
$meta = [ordered]@{ schema = 'mega-jenkins-prepared-control/v1'; preparedOnly = $true; sourceRoot = $source; home = $controllerHome; workspace = $workspace; runnerId = $runnerId; runId = $RunId; jobName = $JobName; listen = '127.0.0.1:4179'; serveSeconds = $ServeSeconds
  jobConfigSha256 = (Get-FileHash -LiteralPath (Join-Path $out 'job-config.xml') -Algorithm SHA256).Hash.ToLowerInvariant()
  startupSha256 = (Get-FileHash -LiteralPath (Join-Path $out 'startup.groovy') -Algorithm SHA256).Hash.ToLowerInvariant()
  controllerConfigSha256 = (Get-FileHash -LiteralPath (Join-Path $out 'controller-config.xml') -Algorithm SHA256).Hash.ToLowerInvariant()
  probeSha256 = (Get-FileHash -LiteralPath $probe -Algorithm SHA256).Hash.ToLowerInvariant()
  plannedBuilds = @([ordered]@{ requestedExit = 0; result = 'SUCCESS' }, [ordered]@{ requestedExit = 23; result = 'FAILURE' }) }
Save 'prepared.json' ($meta | ConvertTo-Json -Depth 5)
Write-Output ('PREPARED_ONLY ' + $out)
