# Rehearsal 87: real-child calibration of JobLaunch's inheritance. The launcher creates an inheritable event, then starts a real child
# twice: once listing that handle (known-inheriting control: the child must see it open) and once not listing it (the child must not).
# Each child also writes a marker to its redirected stdout (valid redirected-output control). Writes runs\<RunName>\results.md.
param([Parameter(Mandatory = $true)][string]$RunName)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$run = Join-Path $root (Join-Path 'runs' $RunName)
if (Test-Path $run) { throw "run folder exists: $run" }
New-Item -ItemType Directory $run | Out-Null
Add-Type -Path (Join-Path $root 'VerificationClaims\TestFacilities\Controls_TestProcesses\Arrangement.Setup___OwnedJob.cs')
$event = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::CreateInheritableEvent()
$value = $event.ToInt64()
# The child asks the OS whether that handle value is open in its own process (GetHandleInformation), and prints a marker.
# Identity, not just "some handle with that value": the parent signals its event before each launch, the child resets whatever that
# handle value names in the child, and afterwards the parent reads its own event. Only an inherited handle can reset the parent's event.
$probe = "Add-Type -Name H -Namespace P -MemberDefinition '[System.Runtime.InteropServices.DllImport(""kernel32"")] public static extern bool ResetEvent(System.IntPtr h);'; `$reset = [P.H]::ResetEvent([IntPtr]$value); Write-Output ('marker handle=$value childReset=' + `$reset)"
$waiter = New-Object System.Threading.EventWaitHandle($false, [System.Threading.EventResetMode]::ManualReset)
$waiter.SafeWaitHandle = New-Object Microsoft.Win32.SafeHandles.SafeWaitHandle($event, $false)
$encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($probe))
$command = '"' + (Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe') + '" -NoProfile -NonInteractive -EncodedCommand ' + $encoded
$rows = @()
try {
  foreach ($case in @(@{ Id = 'listed'; Extra = $event; Expect = $false }, @{ Id = 'not-listed'; Extra = [IntPtr]::Zero; Expect = $true })) {
    $stdout = Join-Path $run "$($case.Id)-stdout.txt"; $stderr = Join-Path $run "$($case.Id)-stderr.txt"
    [void]$waiter.Set()
    $r = [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::Run($command, $root, $stdout, $stderr, 60000, $case.Extra)
    $text = (Get-Content $stdout -Raw)
    $stillSignaled = $waiter.WaitOne(0)
    $pass = $text -match 'marker' -and $stillSignaled -eq $case.Expect -and $r.NormalCompletion
    $rows += "| $($case.Id) | parent event still signaled = $($case.Expect) | $(($text -replace '\s+', ' ').Trim()); parent event still signaled = $stillSignaled | exit $($r.ExitCode), total $($r.TotalProcesses), live $($r.LiveMembers), cleanup confirmed $($r.CleanupConfirmed) | $(if ($pass) { 'yes' } else { '**NO**' }) |"
  }
}
finally { [Mega.Tests.TestFacilities.Controls_TestProcesses.JobLaunch]::Close($event) }
$md = @('# Inheritance calibration (real child processes)', '', '| Case | Expect | Child stdout | Runner | Pass |', '|---|---|---|---|---|') + $rows
[IO.File]::WriteAllLines((Join-Path $run 'results.md'), [string[]]$md)
$md
