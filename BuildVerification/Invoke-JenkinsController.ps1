# Runs one prepared finite Jenkins controller from the portable pinned Java/WAR in an owned kill-on-close Job.
# The packet's startup hook queues its builds, serves a finite read window and exits the JVM; nothing is installed.
# [Constraint] Only the pinned java.exe is started; javaw.exe is never launched (the JVM keeps this Job's console and its
#   BatchFile steps start no JVM), so javaw is not pinned. Every process of the Job is in its completion accounting.
param(
 [Parameter(Mandatory=$true)][string]$PreparedDirectory,
 # prepared.json's SHA-256, carried apart from the packet; prepared.json pins every other packet file.
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{64}$')][string]$PreparedSha256,
 # The named launch profile (receiving-v1) whose settings every build step, stock runner and runtime host inherits.
 [Parameter(Mandatory=$true)][string]$LaunchProfile,
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{64}$')][string]$LaunchProfileSha256,
 # Its runner-side companion (runner-v1): the stock runner's fixture budgets, delivered the same way.
 [Parameter(Mandatory=$true)][string]$RunnerProfile,
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{64}$')][string]$RunnerProfileSha256,
 [Parameter(Mandatory=$true)][string]$EvidenceDirectory,
 [Parameter(Mandatory=$true)][string]$JavaExecutable,
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{64}$')][string]$JavaSha256,
 [Parameter(Mandatory=$true)][string]$War,
 [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{64}$')][string]$WarSha256,
 [ValidateRange(120,2700)][int]$BoundSeconds=2700,
 [switch]$ValidateOnly
)
$ErrorActionPreference='Stop'; Set-StrictMode -Version Latest
function Sha([string]$p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function SaveNew([string]$p,$v){$b=[Text.UTF8Encoding]::new($false).GetBytes(($v|ConvertTo-Json -Depth 8));$s=[IO.FileStream]::new($p,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read);try{$s.Write($b,0,$b.Length)}finally{$s.Dispose()}}
$packet=[IO.Path]::GetFullPath($PreparedDirectory); $evidence=[IO.Path]::GetFullPath($EvidenceDirectory)
if((Sha (Join-Path $packet 'prepared.json')) -cne $PreparedSha256){throw 'prepared.json differs from its separately carried hash'}
$prepared=Get-Content -LiteralPath (Join-Path $packet 'prepared.json') -Raw -Encoding UTF8|ConvertFrom-Json
function Read-Profile([string]$Path,[string]$Sha,[string]$Name){
 if((Sha $Path) -cne $Sha){throw ('launch profile differs from its pin: '+$Name)}
 $p=Get-Content -LiteralPath $Path -Raw -Encoding UTF8|ConvertFrom-Json
 if($p.schema -cne 'mega.runtime-launch-profile' -or $p.version -ne 1 -or $p.name -cne $Name -or $null -eq $p.environment){throw ('not version 1 of launch profile '+$Name)}
 $values=[ordered]@{}
 foreach($e in $p.environment.PSObject.Properties){if($e.Name -cnotmatch '^MEGA_[A-Z0-9_]+$' -or -not ($e.Value -is [string]) -or $e.Value -notmatch '^[1-9][0-9]{0,18}$'){throw ('unsupported launch profile entry '+$e.Name)};$values[$e.Name]=$e.Value}
 if($values.Count -eq 0){throw ('launch profile names no settings: '+$Name)}
 return $values
}
$profileValues=Read-Profile $LaunchProfile $LaunchProfileSha256 'receiving-v1'
$runnerValues=Read-Profile $RunnerProfile $RunnerProfileSha256 'runner-v1'
foreach($pin in @(@('job-config.xml',$prepared.jobConfigSha256),@('startup.groovy',$prepared.startupSha256),@('controller-config.xml',$prepared.controllerConfigSha256))){if((Sha (Join-Path $packet $pin[0])) -cne $pin[1]){throw ('prepared file differs from prepared.json: '+$pin[0])}}
if((Sha $JavaExecutable) -cne $JavaSha256 -or (Sha $War) -cne $WarSha256){throw 'portable Java or WAR differs from its pin'}
if($prepared.listen -cne '127.0.0.1:4179'){throw 'only the loopback 127.0.0.1:4179 profile is supported'}
$home_=[IO.Path]::GetFullPath($prepared.home).TrimEnd('\')
$parent=Split-Path $home_ -Parent
if(-not(Test-Path -LiteralPath $parent -PathType Container) -or ((Get-Item -LiteralPath $parent -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'plain existing owned parent of the controller home required'}
# [Constraint] Temp, Java user.home and the extracted webroot are fresh siblings of the home; a reused one refuses.
$temporary=$home_+'-tmp'; $userHome=$home_+'-user'; $webRoot=$home_+'-web'
foreach($p in @($home_,$temporary,$userHome,$webRoot)){if(Test-Path -LiteralPath $p){throw ('refusing existing owned path: '+$p)}}
$stdout=Join-Path $evidence 'controller.stdout.log'; $stderr=Join-Path $evidence 'controller.stderr.log'
$launchPath=Join-Path $evidence 'controller-launch.json'; $completionPath=Join-Path $evidence 'controller-completion.json'
foreach($p in @($stdout,$stderr,$launchPath,$completionPath,(Join-Path $packet 'controller-results.json'),(Join-Path $packet 'controller-exit.json'))){if(Test-Path -LiteralPath $p){throw ('refusing existing output: '+$p)}}
$listening=@(Get-NetTCPConnection -LocalPort 4179 -State Listen -ErrorAction SilentlyContinue)
if($listening.Count){throw ('port 4179 already has a listener: PID '+(($listening|ForEach-Object{$_.OwningProcess})-join ','))}
$jre=Split-Path (Split-Path $JavaExecutable -Parent) -Parent
$javaRelease=@{}; foreach($l in @(Get-Content -LiteralPath (Join-Path $jre 'release'))){if($l -match '^(\w+)="(.*)"$'){$javaRelease[$matches[1]]=$matches[2]}}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead($War); try{$reader=[IO.StreamReader]::new($zip.GetEntry('META-INF/MANIFEST.MF').Open());try{$manifest=$reader.ReadToEnd()}finally{$reader.Dispose()}}finally{$zip.Dispose()}
if($manifest -notmatch '(?m)^Jenkins-Version: (\S+)'){throw 'WAR manifest names no Jenkins-Version'}; $jenkinsVersion=$matches[1]
$command='"'+$JavaExecutable+'" -DJENKINS_HOME='+$home_+' -Djava.io.tmpdir='+$temporary+' -Duser.home='+$userHome+' -Djenkins.install.runSetupWizard=false -Djenkins.model.Jenkins.slaveAgentPort=-1 -Djenkins.model.Jenkins.slaveAgentPortEnforce=true -jar "'+$War+'" --httpListenAddress=127.0.0.1 --httpPort=4179 --webroot='+$webRoot
foreach($p in @($home_,$temporary,$userHome,$webRoot,$War,$JavaExecutable)){if($p -match '[" ]'){throw ('unsupported path quoting: '+$p)}}
# [Constraint] Builds inherit this environment. USERPROFILE stays the operator's: the acceptance route resolves the
#   pinned SDK and package cache from it. Java's own user.home is the fresh owned sibling.
$environment=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($name in @('SystemRoot','windir','SystemDrive','ComSpec','PATHEXT','OS','PROCESSOR_ARCHITECTURE','NUMBER_OF_PROCESSORS','USERNAME','USERPROFILE','APPDATA','LOCALAPPDATA','ProgramData','ProgramFiles','ProgramFiles(x86)','CommonProgramFiles')){$v=[Environment]::GetEnvironmentVariable($name);if($v){$environment[$name]=$v}}
$environment['PATH']=$env:SystemRoot+'\System32;'+$env:SystemRoot+'\System32\WindowsPowerShell\v1.0'
$environment['TEMP']=$temporary; $environment['TMP']=$temporary; $environment['JENKINS_HOME']=$home_
# [Constraint] Jenkins build steps inherit the controller environment, and the stock runners and runtime hosts inherit theirs;
#   the profile is delivered once here, never overriding an allowlisted name.
foreach($values in @($profileValues,$runnerValues)){foreach($k in $values.Keys){if($environment.ContainsKey($k)){throw ('launch profile setting collides: '+$k)};$environment[$k]=$values[$k]}}
$launch=[ordered]@{schema='mega-jenkins-controller-launch/v1';packet=$packet;preparedSha256=(Sha (Join-Path $packet 'prepared.json'));command=$command;boundSeconds=$BoundSeconds
 java=[ordered]@{path=$JavaExecutable;sha256=$JavaSha256;version=$javaRelease['JAVA_RUNTIME_VERSION'];implementor=$javaRelease['IMPLEMENTOR_VERSION']}
 war=[ordered]@{path=$War;sha256=$WarSha256;jenkinsVersion=$jenkinsVersion}
 launchProfile=[ordered]@{name='receiving-v1';path=$LaunchProfile;sha256=$LaunchProfileSha256;values=$profileValues}
 runnerProfile=[ordered]@{name='runner-v1';path=$RunnerProfile;sha256=$RunnerProfileSha256;values=$runnerValues}
 home=$home_;temp=$temporary;userHome=$userHome;webRoot=$webRoot;listen='127.0.0.1:4179';inboundAgentPort=-1;environmentNames=@($environment.Keys|Sort-Object)
 noServiceInstallerAccountOrGlobalChange=$true}
if($ValidateOnly){$launch['validatedOnly']=$true;$launch|ConvertTo-Json -Depth 6;exit 0}
[IO.Directory]::CreateDirectory($evidence)|Out-Null
foreach($p in @($home_,$temporary,$userHome)){[IO.Directory]::CreateDirectory($p)|Out-Null}
[IO.Directory]::CreateDirectory((Join-Path $home_ 'init.groovy.d'))|Out-Null
Copy-Item -LiteralPath (Join-Path $packet 'controller-config.xml') -Destination (Join-Path $home_ 'config.xml')
Copy-Item -LiteralPath (Join-Path $packet 'startup.groovy') -Destination (Join-Path $home_ 'init.groovy.d\mega-course.groovy')
Add-Type -Path (Join-Path (Split-Path $PSScriptRoot -Parent) 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs')
$launch['launchIntentUtc']=[DateTime]::UtcNow.ToString('o'); SaveNew $launchPath $launch
try{$job=[Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::RunWithEnvironment($command,$parent,$environment,$stdout,$stderr,$BoundSeconds*1000)}
catch{SaveNew $completionPath ([ordered]@{normalCompletion=$false;launchError=$_.Exception.ToString();observedUtc=[DateTime]::UtcNow.ToString('o')});exit 2}
$remaining=@(Get-NetTCPConnection -LocalPort 4179 -State Listen -ErrorAction SilentlyContinue)
$exitReceiptPath=Join-Path $packet 'controller-exit.json'
$exitReceipt=if(Test-Path -LiteralPath $exitReceiptPath){Get-Content -LiteralPath $exitReceiptPath -Raw|ConvertFrom-Json}else{$null}
$result=[ordered]@{normalCompletion=$job.NormalCompletion;rootExitEstablished=$job.RootExitEstablished;exitCode=$(if($job.RootExitEstablished){$job.ExitCode}else{$null});timedOut=$job.TimedOut;launcherConsoleAttached=$job.LauncherConsoleAttached
 rootPid=$job.ChildPid;rootCreatedUtc=$(if($null -ne $job.ChildCreatedUtc){$job.ChildCreatedUtc.ToString('o')}else{$null});rootExitedUtc=$(if($job.RootExitEstablished){$job.ChildExitedUtc.ToString('o')}else{$null})
 totalProcesses=$job.TotalProcesses;accountedActive=$job.AccountedActive;liveMembers=$job.LiveMembers;membershipChanged=$job.MembershipChanged;members=@($job.Members|ForEach-Object{$_.Describe()})
 unestablished=$job.Unestablished;forcedCleanup=$job.ForcedCleanup;cleanupConfirmed=$job.CleanupConfirmed;elapsedMs=$job.ElapsedMs
 listenersAfterExit=@($remaining|ForEach-Object{[ordered]@{address=$_.LocalAddress;pid=$_.OwningProcess}});controllerExit=$exitReceipt;controllerExitSha256=$(if($exitReceipt){Sha $exitReceiptPath}else{$null})}
SaveNew $completionPath $result
$clean=$job.NormalCompletion -and $job.RootExitEstablished -and $job.ExitCode -eq 0 -and -not $job.TimedOut -and -not $job.ForcedCleanup -and $job.CleanupConfirmed -and $job.LiveMembers -eq 0 -and $remaining.Count -eq 0
if(-not $clean -or $null -eq $exitReceipt -or $exitReceipt.exit -ne 0 -or $null -ne $exitReceipt.error -or $exitReceipt.cleanup -cne 'Jenkins.cleanUp returned' -or $exitReceipt.contextClose -cne 'ACL context close returned'){Write-Output ('CONTROLLER_NOT_CLEAN '+$completionPath);exit 1}
Write-Output ('CONTROLLER_NORMAL_EXIT '+$completionPath)
exit 0
