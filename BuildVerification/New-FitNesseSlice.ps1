# Prepare one exact dimension slice for the caller's existing FitNesse launcher.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$RuntimeEntry,
 [Parameter(Mandatory=$true)][string]$HomesFile,
 [Parameter(Mandatory=$true)][Alias('Home')][string]$HomeName,
 [Parameter(Mandatory=$true)][string]$WikiRoot,
 [Parameter(Mandatory=$true)][string]$Run,
 [Parameter(Mandatory=$true)][string]$Where,
 [Parameter(Mandatory=$true)][string]$Destination
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2
$utf8=[Text.UTF8Encoding]::new($false,$true)
$separator=[IO.Path]::DirectorySeparatorChar
$comparison=[StringComparison]::OrdinalIgnoreCase

function Ordinary([string]$Path) {
 $current=Get-Item -LiteralPath $Path -Force
 while($null -ne $current){
  if(($current.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw 'A slice path is a reparse point.'}
  $current=if($current -is [IO.DirectoryInfo]){$current.Parent}else{$current.Directory}
 }
}
function Below([string]$Path,[string]$Root){
 return $Path.StartsWith($Root.TrimEnd($separator)+$separator,$comparison)
}
function Digest([byte[]]$Bytes) {
 $hash=[Security.Cryptography.SHA256]::Create()
 try{return ([BitConverter]::ToString($hash.ComputeHash($Bytes))).Replace('-','').ToLowerInvariant()}finally{$hash.Dispose()}
}
function CapturedBytes([string]$Path,[string]$Expected) {
 Ordinary $Path
 if((Get-Item -LiteralPath $Path).Length -gt [long]$envelope.request.maximumBytes){throw 'A catalogue input exceeds the captured byte budget.'}
 $bytes=[IO.File]::ReadAllBytes($Path)
 if((Digest $bytes) -cne $Expected){throw 'A wiki input changed after cataloguing.'}
 return ,$bytes
}
function PrepareWiki([string]$Source,[string]$Target) {
 $pending=[Collections.Generic.Queue[string]]::new()
 $pending.Enqueue($Source)
 $seen=0
 while($pending.Count -gt 0){
  $folder=$pending.Dequeue()
  $relative=$folder.Substring($Source.Length).TrimStart($separator)
  $outFolder=Join-Path $Target $relative
  [void][IO.Directory]::CreateDirectory($outFolder)
  foreach($item in Get-ChildItem -LiteralPath $folder -Force){
   if(++$seen -gt $envelope.request.maximumFiles){throw 'The slice exceeds the catalogue file-count budget.'}
   if(($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw 'A wiki input is a reparse point.'}
   $leaf=Join-Path $outFolder $item.Name
   if($item.PSIsContainer){
    if($relative -ieq 'files' -and $item.Name -iin @('testResults','testHistory')){continue}
    $pending.Enqueue($item.FullName)
    continue
   }
   $full=$item.FullName
   if($projected.ContainsKey($full)){
    [void](CapturedBytes $full $definitions[$full])
    [IO.File]::WriteAllBytes($leaf,$projected[$full])
   } elseif($definitions.ContainsKey($full)){
    [IO.File]::WriteAllBytes($leaf,(CapturedBytes $full $definitions[$full]))
   } else {
    if($item.Extension -ieq '.wiki' -or $item.Name -iin @('content.txt','properties.xml')){
     throw 'A page file was not captured by the declared catalogue.'
    }
    [IO.File]::Copy($full,$leaf)
   }
   [void]$copied.Add($full)
  }
 }
 foreach($page in $definitions.Keys){
  if(-not $copied.Contains($page)){throw 'A captured wiki definition was not copied.'}
 }
}

$parts=$Where.Split([char[]]@('='),2)
if($parts.Length -ne 2 -or $parts[0] -cnotmatch '^[A-Za-z][A-Za-z0-9_-]{0,63}\z' -or
   $parts[1].Length -lt 1 -or $parts[1].Length -gt 128 -or $parts[1] -cne $parts[1].Trim() -or
   $parts[1] -match '[\x00-\x1f\x7f$@|]|!-|\{\{\{|!\{|!\(|!\[|!<'){throw 'Use one exact key=value dimension selector.'}
if($HomeName.Length -gt 128 -or $Run.Length -gt 128 -or $Run -cne $Run.Trim() -or $Run -match '[\x00-\x1f\x7f]'){
 throw 'The slice needs a bounded home and run identity.'
}
$key=$parts[0];$value=$parts[1]
$wiki=(Get-Item -LiteralPath $WikiRoot).FullName.TrimEnd($separator)
$target=[IO.Path]::GetFullPath($Destination).TrimEnd($separator)
if($wiki.Length -le [IO.Path]::GetPathRoot($wiki).Length -or -not [IO.Directory]::Exists($wiki) -or
   (Test-Path -LiteralPath $target) -or $wiki -ieq $target -or (Below $target $wiki) -or (Below $wiki $target)){
 throw 'Use a fresh destination outside the authored wiki root.'
}
Ordinary $wiki
Ordinary ([IO.Path]::GetDirectoryName($target))
$entry=(Get-Item -LiteralPath $RuntimeEntry).FullName
$homes=(Get-Item -LiteralPath $HomesFile).FullName
# Launch the exact executable without depending on the calling shell's file associations.
$arguments=@('--mega-review','catalogue','--homes',$homes,'--home',$HomeName,'--format','json')
$quoted=$arguments|ForEach-Object { '"' + ($_ -replace '(\\*)"','$1$1\"' -replace '(\\+)$','$1$1') + '"' }
$start=[Diagnostics.ProcessStartInfo]::new($entry,($quoted -join ' '))
$start.UseShellExecute=$false
$start.CreateNoWindow=$true
$start.RedirectStandardOutput=$true
$child=[Diagnostics.Process]::Start($start)
try {
 $export=$child.StandardOutput.ReadToEnd()
 $child.WaitForExit()
 if($child.ExitCode -ne 0){throw 'The catalogue did not establish this home.'}
} finally { $child.Dispose() }
$envelope=$export|ConvertFrom-Json
if($envelope.schema -cne 'mega.offline-review' -or $envelope.schemaVersion -ne 2 -or $envelope.view -cne 'catalogue' -or
   $envelope.answer.status -cne 'Established' -or $envelope.request.home -cne $HomeName){
 throw 'The catalogue did not return the expected home.'
}
$document=$envelope.answer.document
if(@($document.homes).Count -ne 1 -or $document.homes[0].name -cne $HomeName -or
   $document.homes[0].inventory -cne 'Definitions'){throw 'A complete FitNesse inventory is required to prepare a slice.'}
if($null -eq $document.PSObject.Properties['authoring']){throw 'The home has no declared dimensions.'}

$definitions=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::OrdinalIgnoreCase)
$projected=[Collections.Generic.Dictionary[string,byte[]]]::new([StringComparer]::OrdinalIgnoreCase)
$copied=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach($captured in $document.inputs){
 if($captured.home -cne $HomeName -or $captured.role -cne 'Definitions'){continue}
 $path=[IO.Path]::GetFullPath($captured.path)
 if(-not (Below $path $wiki) -or $captured.sha256 -cnotmatch '^[0-9a-f]{64}\z'){
  throw 'The wiki root does not own the captured definitions.'
 }
 if($definitions.ContainsKey($path) -and $definitions[$path] -cne $captured.sha256){throw 'A definition has conflicting hashes.'}
 $definitions[$path]=$captured.sha256
}
$wanted=[Collections.Generic.List[string]]::new()
$entries=[Collections.Generic.List[object]]::new()
$known=$false
foreach($page in $document.authoring.dimensionPages){
 if($page.home -cne $HomeName -or $page.page -cnotmatch '^[A-Za-z0-9_]+(\.[A-Za-z0-9_]+)+$|^[A-Za-z0-9_]+$' -or $null -ne $page.reason){
  throw 'The selected home has an unsupported case page.'
 }
 $path=[IO.Path]::GetFullPath((Join-Path $wiki $page.file))
 if(-not (Below $path $wiki) -or -not $definitions.ContainsKey($path) -or $definitions[$path] -cne $page.sourceSha256){
  throw 'A case page lacks an exact captured input.'
 }
 $raw=CapturedBytes $path $page.sourceSha256
 $removed=[Collections.Generic.HashSet[int]]::new()
 $selected=[Collections.Generic.List[int]]::new()
 foreach($row in $page.rows){
  $found=@($row.dimensions|Where-Object name -CEQ $key)
  if($found.Count -gt 0){$known=$true}
  if($found.Count -eq 1 -and $found[0].value -ceq $value){$selected.Add([int]$row.line)}
  else{[void]$removed.Add([int]$row.line)}
 }
 $entries.Add([ordered]@{page=$page.page;sourceSha256=$page.sourceSha256;selected=$selected.ToArray()})
 if($selected.Count -eq 0){continue}
 $lines=$utf8.GetString($raw).Split([char]10)
 if($removed.Count -gt 0){
  $kept=[Collections.Generic.List[string]]::new()
  for($at=0;$at -lt $lines.Length;$at++){if(-not $removed.Contains($at+1)){$kept.Add($lines[$at])}}
  $projected.Add($path,$utf8.GetBytes(($kept -join [char]10)))
 }
 $wanted.Add($page.page)
}
if(-not $known){throw 'The dimension is not declared in this home.'}

[void][IO.Directory]::CreateDirectory($target)
$prepared=Join-Path $target 'FitNesseRoot'
if($wanted.Count -gt 0){PrepareWiki $wiki $prepared}
$receipt=Join-Path $target 'selection.json'
$selection=[ordered]@{version=1;home=$HomeName;run=$Run;key=$key;value=$value;pages=$entries.ToArray()}
$json=$selection|ConvertTo-Json -Depth 6
[IO.File]::WriteAllText($receipt,$json+[Environment]::NewLine,$utf8)
[ordered]@{standing=$(if($wanted.Count -gt 0){'Prepared'}else{'NoTestsRun'});
 wikiRoot=$(if($wanted.Count -gt 0){$prepared}else{$null});pages=$wanted.ToArray();receipt=$receipt} |
 ConvertTo-Json -Depth 5
if($wanted.Count -eq 0){exit 3}
