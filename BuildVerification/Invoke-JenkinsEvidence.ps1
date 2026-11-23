# Data-only operator companion. Public JSON/exported bytes are its only Mega inputs.
# Report writes one canonical model; Query and Compare read that model. No test assembly is loaded.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][ValidateSet('Report','Query','Compare')][string]$Mode,
 [string]$InputFile='', [string]$OutputDirectory='', [string]$FactsFile='',
 [string]$BaselineFactsFile='', [string]$BuildUrl='', [string]$ExpectedRunId='',
 [AllowEmptyString()][string]$TestName='', [AllowEmptyString()][string]$TestNameUtf16Base64='',
 [ValidateRange(0,599)][int]$HttpStatus=0, [switch]$Http5xx, [string]$Endpoint='',
 [string]$JsonLibraryDirectory='', [string]$UnsafeCompatibilityFile=''
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2
$MaxJsonBytes=67108864L
$StillsPerPage=4
$Utf8=[Text.UTF8Encoding]::new($false,$true)

function Fail([string]$Reason) { throw [IO.InvalidDataException]::new($Reason) }
function Is-Token($Value,[string]$Expected) { return $Value -is [string] -and [string]::Equals($Value,$Expected,[StringComparison]::Ordinal) }
function In-Tokens($Value,[string[]]$Expected) { foreach($token in $Expected){if(Is-Token $Value $token){return $true}};return $false }
function Same-Text($First,$Second) {
 if($null -eq $First -or $null -eq $Second){return $null -eq $First -and $null -eq $Second}
 return [string]::Equals((Text $First),(Text $Second),[StringComparison]::Ordinal)
}
function Sha([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
function Check-Hash($Value) { if($Value -isnot [string] -or $Value -cnotmatch '^[0-9a-f]{64}\z'){Fail 'invalid-sha256'} }
function Check-Id($Value) { if($Value -isnot [string] -or $Value -cnotmatch '^[A-Za-z0-9][A-Za-z0-9_-]{0,79}\z'){Fail 'invalid-bounded-identity'} }
function Check-Object($Value) { if($Value -isnot [Collections.IDictionary]){Fail 'expected-object'} }
function Keys($Value,[string[]]$Required,[string[]]$Optional=@()) {
 Check-Object $Value
 foreach($key in $Required){if(-not $Value.ContainsKey($key)){Fail ('missing-property:'+ $key)}}
 foreach($key in $Value.Keys){if(-not (In-Tokens $key $Required) -and -not (In-Tokens $key $Optional)){Fail ('unknown-property:'+ $key)}}
}
function Number($Value,[long]$Minimum=0,[long]$Maximum=[long]::MaxValue) {
 if($Value -isnot [long] -or $Value -lt $Minimum -or $Value -gt $Maximum){Fail 'invalid-integer'}
 return $Value
}
function Flag($Value) { if($Value -isnot [bool]){Fail 'invalid-boolean'}; return $Value }
function Decimal-Text($Value) {
 if($Value -isnot [string] -or $Value -cnotmatch '^(0|-?[1-9][0-9]*)\z'){Fail 'invalid-int64-text'}
 $parsed=0L
 if(-not [long]::TryParse($Value,[Globalization.NumberStyles]::AllowLeadingSign,[Globalization.CultureInfo]::InvariantCulture,[ref]$parsed)){Fail 'int64-text-out-of-range'}
 return $Value
}
function Array-Value($Value) { if($Value -isnot [object[]]){Fail 'expected-array'}; return ,$Value }
function Text($Value,[switch]$Nullable) {
 if($null -eq $Value){if($Nullable){return $null};Fail 'missing-text'}
 if($Value -is [string]){return $Value}
 Keys $Value @('encoding','data')
 if(-not (Is-Token $Value['encoding'] 'utf16le-base64') -or $Value['data'] -isnot [string]){Fail 'invalid-text-tag'}
 try{$bytes=[Convert]::FromBase64String($Value['data'])}catch{Fail 'invalid-text-base64'}
 if(($bytes.Length % 2) -ne 0 -or [Convert]::ToBase64String($bytes) -cne $Value['data']){Fail 'invalid-code-unit-bytes'}
 $chars=New-Object char[] ($bytes.Length/2)
 for($i=0;$i -lt $chars.Length;$i++){$chars[$i]=[char]([int]$bytes[2*$i]+256*[int]$bytes[2*$i+1])}
 return [string]::new($chars)
}
function Name-Key($Value) {
 $original=Text $Value
 $bytes=New-Object byte[] (2*$original.Length)
 for($i=0;$i -lt $original.Length;$i++){$unit=[int]$original[$i];$bytes[2*$i]=[byte]($unit -band 255);$bytes[2*$i+1]=[byte]($unit -shr 8)}
 $hash=[Security.Cryptography.SHA256]::Create()
 try{return ([BitConverter]::ToString($hash.ComputeHash($bytes))).Replace('-','').ToLowerInvariant()}finally{$hash.Dispose()}
}
function Command-Key($Reference,$ExecutionId) {
 Keys $Reference @('executionId','admissionId','sequence')
 if(-not (Same-Text $Reference['executionId'] $ExecutionId)){Fail 'command-execution-mismatch'}
 [void](Decimal-Text $Reference['sequence'])
 return Name-Key (Json-Text @((Name-Key $Reference['executionId']),(Name-Key $Reference['admissionId']),$Reference['sequence']))
}
function Comparison-Key($NameKey,$Profile,$Context) {
 return Name-Key (Json-Text @($NameKey,$Profile['variantId'],$Profile['oracleSha256'],$Profile['parametersSha256'],$Context['profileId'],$Context['policySha256'],$Context['provenance']))
}
function Display-Text($Value) {
 if($null -eq $Value){return '[not observed]'}
 if($Value -is [string]){return $Value}
 [void](Text $Value)
 return ('[exact UTF16LE code units: '+$Value['data']+']')
}
function Html($Value) { [Net.WebUtility]::HtmlEncode([string]$Value) }
function Same-JsonValue($First,$Second) {
 if($null -eq $First -or $null -eq $Second){return $null -eq $First -and $null -eq $Second}
 if($First -is [Collections.IDictionary]){
  if($Second -isnot [Collections.IDictionary] -or $First.Count -ne $Second.Count){return $false}
  foreach($key in $First.Keys){if(-not $Second.ContainsKey($key) -or -not (Same-JsonValue $First[$key] $Second[$key])){return $false}}
  return $true
 }
 if($First -is [object[]]){
  if($Second -isnot [object[]] -or $First.Length -ne $Second.Length){return $false}
  for($i=0;$i -lt $First.Length;$i++){if(-not (Same-JsonValue $First[$i] $Second[$i])){return $false}}
  return $true
 }
 if($First -is [string]){return $Second -is [string] -and [string]::Equals($First,$Second,[StringComparison]::Ordinal)}
 return $First.GetType() -eq $Second.GetType() -and $First -ceq $Second
}

function Convert-Element($Element) {
 switch($Element.ValueKind.ToString()){
  'Object' {
   $map=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
   foreach($property in $Element.EnumerateObject()){
    if($map.ContainsKey($property.Name)){Fail ('duplicate-property:'+ $property.Name)}
    $map.Add($property.Name,(Convert-Element $property.Value))
   }
   return $map
  }
  'Array' { $items=[Collections.Generic.List[object]]::new();foreach($item in $Element.EnumerateArray()){$items.Add((Convert-Element $item))};return ,$items.ToArray() }
  'String' { return $Element.GetString() }
  'Number' { $number=0L;if(-not $Element.TryGetInt64([ref]$number)){Fail 'non-int64-json-number'};return $number }
  'True' { return $true }
  'False' { return $false }
  'Null' { return $null }
  default { Fail 'unsupported-json-token' }
 }
}
function Parse-Json([string]$Body) {
 $options=[System.Text.Json.JsonDocumentOptions]::new();$options.MaxDepth=128
 $document=[System.Text.Json.JsonDocument]::Parse($Body,$options)
 try{return Convert-Element $document.RootElement}finally{$document.Dispose()}
}
function Read-Json([string]$Path,$CapturedBytes=$null) {
 Check-Ordinary $Path
 if((Get-Item -LiteralPath $Path).Length -gt $MaxJsonBytes){Fail 'json-file-too-large'}
 $bytes=[IO.File]::ReadAllBytes($Path)
 if($bytes.Length -gt $MaxJsonBytes){Fail 'json-file-too-large'}
 if($null -ne $CapturedBytes){$CapturedBytes.Value=$bytes}
 return Parse-Json $Utf8.GetString($bytes)
}
function Write-Value($Writer,$Value) {
 if($null -eq $Value){$Writer.WriteNullValue();return}
 if($Value -is [Collections.IDictionary]){
  $Writer.WriteStartObject();foreach($key in $Value.Keys){$Writer.WritePropertyName([string]$key);Write-Value $Writer $Value[$key]};$Writer.WriteEndObject();return
 }
 if($Value -is [object[]]){$Writer.WriteStartArray();foreach($item in $Value){Write-Value $Writer $item};$Writer.WriteEndArray();return}
 if($Value -is [string]){$Writer.WriteStringValue([string]$Value);return}
 if($Value -is [bool]){$Writer.WriteBooleanValue([bool]$Value);return}
 if($Value -is [int] -or $Value -is [long]){$Writer.WriteNumberValue([long]$Value);return}
 Fail 'unsupported-generated-value'
}
function Json-Text($Value) {
 $stream=[IO.MemoryStream]::new()
 try{
  $writer=[System.Text.Json.Utf8JsonWriter]::new($stream,[System.Text.Json.JsonWriterOptions]::new())
  try{Write-Value $writer $Value;$writer.Flush()}finally{$writer.Dispose()}
  return $Utf8.GetString($stream.ToArray())
 }finally{$stream.Dispose()}
}
function Write-New([string]$Path,[string]$Body) {
 $stream=[IO.FileStream]::new($Path,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
 try{$bytes=$Utf8.GetBytes($Body);$stream.Write($bytes,0,$bytes.Length);$stream.Flush($true)}finally{$stream.Dispose()}
}
function Check-Ordinary([string]$Path) {
 $full=[IO.Path]::GetFullPath($Path)
 $cursor=$full
 while(-not [string]::IsNullOrEmpty($cursor)){
  if(Test-Path -LiteralPath $cursor){if(((Get-Item -Force -LiteralPath $cursor).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){Fail 'reparse-path-refused'}}
  $parent=[IO.Path]::GetDirectoryName($cursor)
  if($parent -ceq $cursor){break};$cursor=$parent
 }
}
function Relative-Path([string]$Root,$Relative) {
 if($Relative -isnot [string] -or $Relative.Length -gt 500 -or $Relative -cnotmatch '^[A-Za-z0-9_-][A-Za-z0-9_.-]*(/[A-Za-z0-9_-][A-Za-z0-9_.-]*)*\z'){Fail 'unsafe-relative-path'}
 foreach($part in $Relative.Split('/')){if($part.EndsWith('.') -or $part -match '^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)'){Fail 'unsafe-path-segment'}}
 $full=[IO.Path]::GetFullPath((Join-Path $Root $Relative.Replace('/','\')))
 $prefix=[IO.Path]::GetFullPath($Root).TrimEnd('\')+'\'
 if(-not $full.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){Fail 'foreign-path'}
 Check-Ordinary $full
 return $full
}
function Build-Uri($Value) {
 if($Value -isnot [string]){Fail 'invalid-build-url'}
 $uri=$null
 if(-not [Uri]::TryCreate($Value,[UriKind]::Absolute,[ref]$uri) -or $uri.Scheme -cnotin @('http','https') -or $uri.UserInfo -ne '' -or $uri.Query -ne '' -or $uri.Fragment -ne '' -or $uri.AbsolutePath -cnotmatch '/(job/[^/]+/)+[1-9][0-9]*/$'){Fail 'immutable-build-url-required'}
 return $uri.AbsoluteUri
}
function Artifact-Url([string]$Base,[string]$Relative) {
 $segments=@($Relative.Split('/')|ForEach-Object{[Uri]::EscapeDataString($_)})
 return $Base+'artifact/'+($segments -join '/')
}

function Check-Time($Value) {
 if($null -eq $Value){return}
 Keys $Value @('clockDomain','sourceKnown','sourceTick','receiptTick','utcDisposition','utcBefore','utcAfter','shape','precisionTicks')
 [void](Text $Value['clockDomain'] -Nullable);[void](Flag $Value['sourceKnown'])
 foreach($key in @('sourceTick','receiptTick','precisionTicks')){[void](Decimal-Text $Value[$key])}
 foreach($key in @('utcDisposition','shape')){if($Value[$key] -isnot [string]){Fail 'invalid-time-enum'}}
 foreach($key in @('utcBefore','utcAfter')){if($null -ne $Value[$key] -and $Value[$key] -isnot [string]){Fail 'invalid-time-coordinate'}}
}
function Check-Http($Diagnostic,$Session,$MeaningSession) {
 Keys $Diagnostic @('kind','message','omittedBytes','observed')
 if((Number $Diagnostic['omittedBytes']) -ne 0){Fail 'outer-message-truncated'}
 Check-Time $Diagnostic['observed']
 if($Diagnostic['message'] -isnot [string] -or $Utf8.GetByteCount($Diagnostic['message']) -gt 4096 -or $Diagnostic['message'] -cmatch '[^\x00-\x7f]'){Fail 'invalid-machine-message'}
 $payload=Parse-Json $Diagnostic['message']
 $common=@('version','sessionId','sessionOccurrence','windowOrdinal','association')
 if(Is-Token $Diagnostic['kind'] 'mega.http.response.v1'){
  Keys $payload ($common+@('responseOrdinal','status','endpoint','endpointOmittedBytes','endpointComplete','method','methodOmittedBytes','resourceType','resourceTypeOmittedBytes','requestId','requestIdOmittedBytes'))
  if($Utf8.GetByteCount($Diagnostic['message']) -gt 2048){Fail 'response-message-too-large'}
  [void](Number $payload['responseOrdinal'] 1);[void](Number $payload['status'] 500 599)
  [void](Flag $payload['endpointComplete'])
  foreach($field in @('endpoint','method','resourceType','requestId')){
   if($null -ne $payload[$field] -and $payload[$field] -isnot [string]){Fail 'invalid-http-text'}
   [void](Number $payload[$field+'OmittedBytes'])
   $limit=16;if($field -ceq 'endpoint'){$limit=160}elseif($field -ceq 'requestId'){$limit=32}
   if($null -ne $payload[$field] -and $payload[$field].Length -gt $limit){Fail 'http-field-too-large'}
   if($null -eq $payload[$field] -and $payload[$field+'OmittedBytes'] -ne 0){Fail 'unavailable-field-has-omission'}
  }
  if($payload['endpointComplete']){
   $uri=$null
   if($null -eq $payload['endpoint'] -or $payload['endpointOmittedBytes'] -ne 0 -or -not [Uri]::TryCreate($payload['endpoint'],[UriKind]::Absolute,[ref]$uri) -or $uri.Scheme -cnotin @('http','https') -or $uri.UserInfo -ne '' -or $uri.Query -ne '' -or $uri.Fragment -ne ''){Fail 'invalid-complete-endpoint'}
  }elseif($null -ne $payload['endpoint'] -and $payload['endpointOmittedBytes'] -eq 0){Fail 'inconsistent-endpoint-completeness'}
 }elseif(Is-Token $Diagnostic['kind'] 'mega.http.collection.v1'){
  Check-Object $payload
  if(-not $payload.ContainsKey('phase') -or -not (In-Tokens $payload['phase'] @('begin','end'))){Fail 'invalid-collection-phase'}
  $fields=$common+@('phase','previousWindowOrdinal','limitResponses','limitBytes','byteUnit','reservedMarkerBytes','attached')
  if($payload['phase'] -ceq 'end'){$fields+=@('receivedCallbacks','retained','dropped','malformed','excludedNonHttp','excludedByStatus','retainedBytes','lastResponseOrdinal','callbacksAtCut','countsExact','interrupted','timeKnown','closeReason')}
  Keys $payload $fields
  if((Number $payload['limitResponses']) -ne 128 -or (Number $payload['limitBytes']) -ne 131072 -or (Number $payload['reservedMarkerBytes']) -ne 8192 -or -not (Is-Token $payload['byteUnit'] 'utf8')){Fail 'unknown-http-bounds'}
  [void](Flag $payload['attached']);[void](Number $payload['previousWindowOrdinal'])
  if($payload['phase'] -ceq 'end'){
   foreach($field in @('receivedCallbacks','retained','dropped','malformed','excludedNonHttp','excludedByStatus','retainedBytes','lastResponseOrdinal','callbacksAtCut')){[void](Number $payload[$field])}
   foreach($field in @('countsExact','interrupted','timeKnown')){[void](Flag $payload[$field])}
   if($payload['retained'] -gt 128 -or $payload['retainedBytes'] -gt 122880 -or -not (In-Tokens $payload['closeReason'] @('returned-snapshot','next-operation'))){Fail 'invalid-collection-bound-or-close'}
   $sum=[decimal]$payload['retained']+[decimal]$payload['dropped']+[decimal]$payload['malformed']+[decimal]$payload['excludedNonHttp']+[decimal]$payload['excludedByStatus']
   if($payload['countsExact'] -and ($sum -ne [decimal]$payload['receivedCallbacks'] -or $payload['callbacksAtCut'] -ne 0)){Fail 'invalid-count-partition'}
   if($payload['timeKnown'] -ne ($null -ne $Diagnostic['observed'])){Fail 'inconsistent-time-standing'}
  }
 }else{Fail 'unknown-http-kind'}
 if((Number $payload['version']) -ne 1 -or $payload['sessionId'] -isnot [string] -or $payload['sessionId'].Length -eq 0 -or -not (In-Tokens $payload['association'] @('establish','operation','idle'))){Fail 'invalid-http-identity'}
 [void](Number $payload['sessionOccurrence'] 1);[void](Number $payload['windowOrdinal'] 1)
 if($Diagnostic['kind'] -ceq 'mega.http.collection.v1' -and $payload['previousWindowOrdinal'] -ne $payload['windowOrdinal']-1){Fail 'invalid-window-chain'}
 if($null -ne $Session){
  Keys $Session @('sessionId','occurrence');[void](Number $Session['occurrence'] 1 ([int]::MaxValue))
  if(-not (Same-Text $Session['sessionId'] $payload['sessionId']) -or $Session['occurrence'] -ne $payload['sessionOccurrence']){Fail 'carrier-session-mismatch'}
 }elseif($null -ne $MeaningSession -and (Text $MeaningSession) -ne '' -and -not (Same-Text $MeaningSession $payload['sessionId'])){Fail 'meaning-session-mismatch'}
 return $payload
}
function Observation-Slots($Command) {
 $slots=[Collections.Generic.List[object]]::new()
 if($null -ne $Command['result'] -and $null -ne $Command['result']['observations']){$slots.Add([ordered]@{path='result.observations';value=$Command['result']['observations']})}
 if($null -ne $Command['observations']){$slots.Add([ordered]@{path='observations';value=$Command['observations']})}
 return ,$slots.ToArray()
}
function Effective-Observations($Command) {
 # A Completed result owns its observations; the separate slot is an Uncertain response fragment.
 if($null -ne $Command['result']){return $Command['result']['observations']}
 return $Command['observations']
}
# Summarize only the status and schema cells that the authored server commands own.
function Server-RowSummary($Intent,$Details) {
 if(-not (In-Tokens $Intent @('SendRequest','CheckAnswer'))){return ''}
 $answers=@($Details | Where-Object {
  $null -ne $_ -and $_['identity'] -is [string] -and $_['identity'] -cmatch '\Aserver-answer(?::[^\r\n]+)?\z'
 })
 if($answers.Count -ne 1){return ''}
 $answer=$answers[0]
 $status=@($answer['cells'] | Where-Object { $null -ne $_ -and (Is-Token $_['column'] 'httpStatus') })
 if($status.Count -ne 1){return ''}
 $cell=$status[0]
 $expected=$cell['protectedExpected'];$observed=$cell['protectedObserved']
 $expectedText=if($Intent -ceq 'CheckAnswer' -and $expected -is [string] -and $expected -cmatch '\A[1-5][0-9]{2}\z'){
  'Expected '+$expected+' &middot; '
 }else{''}
 $statusText=if((Is-Token $cell['observation'] 'Observed') -and $observed -is [string] -and $observed -cmatch '\A[1-5][0-9]{2}\z'){
  'Observed '+$observed
 }else{'Status unavailable'}
 $summary='<p>HTTP answer &middot; '+$expectedText+$statusText+'.</p>'
 if($Intent -ceq 'SendRequest'){return $summary}
 $schemas=@($Details | Where-Object {
  $null -ne $_ -and (Is-Token $_['parentIdentity'] $answer['identity']) -and
  $_['identity'] -is [string] -and $_['identity'].StartsWith('answer-schema:',[StringComparison]::Ordinal)
 })
 if($schemas.Count -ne 1 -or $schemas[0]['identity'] -cnotmatch '\Aanswer-schema:([A-Za-z0-9_-]{1,64})(?::sha256:[0-9a-f]{64})?\z'){
  return $summary
 }
 $name=$Matches[1];$schema=$schemas[0]
 $comparison=@($schema['cells'] | Where-Object { $null -ne $_ -and (Is-Token $_['column'] 'answerSchema') })
 if($schema['stage'] -isnot [string] -or $comparison.Count -ne 1 -or
  -not (Is-Token $comparison[0]['matcher'] 'answer-schema/2020-12')){return $summary}
 $found=$comparison[0]['protectedObserved']
 $seen=Is-Token $comparison[0]['observation'] 'Observed'
 $outcome=switch -CaseSensitive ($schema['stage']){
  'schema-matches' { if($seen -and (Is-Token $found 'conforms')){'conforms'} }
  'schema-mismatch' {
   if($seen -and $found -is [string]){
    $known=@('missing required property','incorrect type','disallowed value','unexpected property','other schema violation')
    $findings=$found -csplit ', ',6
    if($findings.Count -le 5 -and @($findings | Where-Object {$_ -cnotin $known}).Count -eq 0){$found}
   }
  }
  'schema-body-invalid' { if($seen){'invalid or ambiguous JSON'} }
  'schema-no-answer' {'no answer available'}
  'schema-contract-unavailable' {'schema file unavailable'}
  'schema-contract-invalid' {'unsupported or invalid schema file'}
  'schema-body-unavailable' {'answer body unavailable'}
  'schema-body-too-large' {'answer body exceeds the supported size'}
  'schema-evaluation-unavailable' {'comparison unavailable'}
 }
 if($outcome){$summary+='<p>Schema <code>'+(Html $name)+'</code> &middot; '+(Html $outcome)+'.</p>'}
 return $summary
}

# Human origin summaries use only a kept result. Uncertain fragments remain in the raw row.
function Response-RowSummary($Command) {
 if($null -eq $Command['result'] -or $null -eq $Command['result']['observations']){return ''}
 $observations=$Command['result']['observations'];$summary=[Text.StringBuilder]::new()
 $meaning=$Command['admission']['meaning']
 if($null -ne $meaning){[void]$summary.Append((Server-RowSummary $meaning['intent'] $observations['details']))}
 foreach($detail in $observations['details']){
  if($null -eq $detail){continue};$identity=$detail['identity'];$stage=$detail['stage']
  if($identity -isnot [string]){continue}
  if($identity.StartsWith('response-profile:',[StringComparison]::Ordinal)){
   $label=$null
   if($stage -is [string]){$label=switch -CaseSensitive ($stage){
    'frozen' {'Response profile selected for this session'}
    'mock-status-observed' {"The status came from the profile's fake"}
    'permitted-live-status-observed' {'The status came from a permitted live request'}
    'configured-mock-status-observed' {"The profile's rule for this request is a fake. A status was observed"}
    'configured-mock-no-status' {"The profile's rule for this request is a fake. No status was observed"}
    'configured-permitted-live-status-observed' {'The profile permits this request to go live. A status was observed'}
    'configured-permitted-live-no-status' {'The profile permits this request to go live. No status was observed'}
    'configured-denied-no-status' {'The profile denies this request. No status was observed'}
    'status-observed-despite-denied-configuration' {'A status was observed although the profile denies this request'}
    'unattributed' {'Response-profile origin was not established'}
   }}
   $stageText=if($stage -is [string]){$stage}else{Json-Text $stage}
   [void]$summary.Append('<p>')
   if($label){[void]$summary.Append((Html $label)+' &middot; ')}
   [void]$summary.Append((Html $identity)+' ['+(Html $stageText)+']</p>')
   if($label -and $stage -is [string] -and $stage.StartsWith('configured-',[StringComparison]::Ordinal)){
    [void]$summary.Append('<p>Configured describes the profile rule for this address; it does not show that the request was sent or answered by that rule.</p>')
   }
  }elseif($identity.StartsWith('api-request:GET ',[StringComparison]::Ordinal) -or $identity.StartsWith('observed-request:',[StringComparison]::Ordinal)){
   foreach($cell in $detail['cells']){
    if($null -eq $cell -or -not (Is-Token $cell['column'] 'httpStatus')){continue}
    [void]$summary.Append('<p>'+(Html $identity)+' ['+(Html $stage)+'] &middot; Expected status '+(Html $cell['protectedExpected'])+'. ')
    if((Is-Token $cell['observation'] 'Observed') -and $null -ne $cell['protectedObserved']){
     [void]$summary.Append('Observed '+(Html $cell['protectedObserved'])+'.</p>')
    }else{
     [void]$summary.Append('Observed: '+(Html $cell['observation']))
     if(Is-Token $cell['observation'] 'Observed'){[void]$summary.Append(' (value unavailable)')}
     [void]$summary.Append('.</p>')
    }
   }
  }
 }
 $code=$observations['providerCode']
 if($code -is [string] -and $code.StartsWith('response-profile:',[StringComparison]::Ordinal)){
  [void]$summary.Append('<p>Recorded provider code: '+(Html $code)+'</p>')
 }
 return $summary.ToString()
}

function Initialize-Json {
 if($PSVersionTable.PSVersion.Major -ne 5 -or $PSVersionTable.PSEdition -ne 'Desktop'){Fail 'requires-windows-powershell5'}
 $pins=[ordered]@{
  'System.Runtime.CompilerServices.Unsafe.dll'='37768488e8ef45729bc7d9a2677633c6450042975bb96516e186da6cb9cd0dcf'
  'System.Numerics.Vectors.dll'='1d3ef8698281e7cf7371d1554afef5872b39f96c26da772210a33da041ba1183'
  'System.Buffers.dll'='accccfbe45d9f08ffeed9916e37b33e98c65be012cfff6e7fa7b67210ce1fefb'
  'System.Memory.dll'='bf3fb84664f4097f1a8a9bc71a51dcf8cf1a905d4080a4d290da1730866e856f'
  'System.Threading.Tasks.Extensions.dll'='4f81ffd0dc7204db75afc35ea4291769b07c440592f28894260eea76626a23c6'
  'Microsoft.Bcl.AsyncInterfaces.dll'='80678203bd0203a6594f4e330b22543c0de5059382bb1c9334b7868b8f31b1bc'
  'System.Text.Encodings.Web.dll'='e9c4f5eed186cb129c527c4b8d67d163ea2f2396e9d8b96e30b5e7c12203ce84'
  'System.Text.Json.dll'='86c3f263ae9b4469ab1266c80471087082447eb4a38e6b97bf5e84de15c07a1d'
 }
 $assets=[Collections.Generic.List[object]]::new()
 if([string]::IsNullOrEmpty($UnsafeCompatibilityFile) -or [string]::IsNullOrEmpty($JsonLibraryDirectory)){Fail 'explicit-json-library-profile-required'}
 Check-Ordinary $UnsafeCompatibilityFile
 if((Sha $UnsafeCompatibilityFile) -cne '66409f670315afe8610f17a4d3a1ee52d72b6a46c544cec97544e8385f90ad74'){Fail 'compatibility-asset-hash-mismatch'}
 # Both strong-named versions are dependencies of the cached closure. No resolver or binding-policy edit.
 Add-Type -Path $UnsafeCompatibilityFile
 $assets.Add([ordered]@{path=[IO.Path]::GetFullPath($UnsafeCompatibilityFile);sha256=(Sha $UnsafeCompatibilityFile);identity=[Reflection.AssemblyName]::GetAssemblyName($UnsafeCompatibilityFile).FullName})
 foreach($name in $pins.Keys){
  $path=Join-Path $JsonLibraryDirectory $name;Check-Ordinary $path
  if((Sha $path) -cne $pins[$name]){Fail ('json-asset-hash-mismatch:'+ $name)}
  Add-Type -Path $path
  $assets.Add([ordered]@{path=[IO.Path]::GetFullPath($path);sha256=$pins[$name];identity=[Reflection.AssemblyName]::GetAssemblyName($path).FullName})
 }
 return ,$assets.ToArray()
}
function Check-Context($Value,[switch]$AllowLocal) {
 Keys $Value @('campaignId','controllerId','runId','jobFullName','buildNumber','buildUrl','sourceCommit','profileId','policySha256','provenance','stimulusId')
 foreach($field in @('campaignId','runId','profileId','stimulusId')){Check-Id $Value[$field]}
 if($Value['provenance'] -isnot [string] -or $Value['provenance'].Length -eq 0){Fail 'missing-context-text'}
 Check-Hash $Value['policySha256']
 if($Value['sourceCommit'] -isnot [string] -or $Value['sourceCommit'] -cnotmatch '^[0-9a-f]{40}\z'){Fail 'invalid-source-commit'}
 $hasBuild=$null -ne $Value['buildUrl'] -or $null -ne $Value['buildNumber'] -or $null -ne $Value['jobFullName'] -or $null -ne $Value['controllerId']
 if(-not $hasBuild){if($AllowLocal){return};Fail 'report-build-context-required'}
 Check-Id $Value['controllerId']
 if($Value['jobFullName'] -isnot [string] -or $Value['jobFullName'].Length -eq 0){Fail 'missing-context-text'}
 [void](Decimal-Text $Value['buildNumber'])
 if([long]$Value['buildNumber'] -le 0){Fail 'invalid-build-number'}
 $url=Build-Uri $Value['buildUrl']
 if(-not [string]::Equals($url,$Value['buildUrl'],[StringComparison]::Ordinal) -or -not $url.EndsWith('/'+$Value['buildNumber']+'/',[StringComparison]::Ordinal)){Fail 'build-identity-mismatch'}
 $jobParts=@([Regex]::Matches(([Uri]$url).AbsolutePath,'/job/([^/]+)')|ForEach-Object{[Uri]::UnescapeDataString($_.Groups[1].Value)})
 if(-not [string]::Equals(($jobParts -join '/'),$Value['jobFullName'],[StringComparison]::Ordinal)){Fail 'job-name-url-mismatch'}
}
function Check-Completion($Value) {
 Keys $Value @('normalCompletion','exitKnown','exitCode','timedOut','forcedCleanup','cleanupConfirmed','liveMembers','launcherConsoleAttached')
 foreach($field in @('normalCompletion','exitKnown','timedOut','forcedCleanup','cleanupConfirmed','launcherConsoleAttached')){[void](Flag $Value[$field])}
 [void](Decimal-Text $Value['liveMembers'])
 if([long]$Value['liveMembers'] -lt 0){Fail 'negative-live-members'}
 if($Value['exitKnown']){[void](Number $Value['exitCode'] ([int]::MinValue) ([int]::MaxValue))}elseif($null -ne $Value['exitCode']){Fail 'unknown-exit-has-code'}
}
function Completion-Ready($Value) {
 return $Value['normalCompletion'] -and $Value['exitKnown'] -and -not $Value['timedOut'] -and -not $Value['forcedCleanup'] -and $Value['cleanupConfirmed'] -and $Value['liveMembers'] -ceq '0'
}
function Check-References($Value,$Occurrence) {
 Keys $Value @('run','test','attempt')
 $test=if($Occurrence.ContainsKey('externalTest')){$Occurrence['externalTest']}else{$Occurrence['testName']}
 if(-not (Same-Text $Value['run'] $Occurrence['externalRun']) -or -not (Same-Text $Value['test'] $test) -or -not (Same-Text $Value['attempt'] $Occurrence['externalAttempt'])){Fail 'external-reference-mismatch'}
}
function Check-Binding($Value,$Occurrence) {
 Check-Object $Value
 if(-not $Value.ContainsKey('executionId') -or -not $Value.ContainsKey('activationId') -or -not (Same-Text $Value['executionId'] $Occurrence['executionId']) -or -not (Same-Text $Value['activationId'] $Occurrence['activationId'])){Fail 'execution-binding-mismatch'}
}
function Check-Envelope($Value,$Occurrence,$Completion,[ref]$OriginalRoot) {
 Keys $Value @('schema','schemaVersion','view','request','entryExit','answer') @('output','error')
 if(-not (Is-Token $Value['schema'] 'mega.offline-review') -or (Number $Value['schemaVersion']) -ne 2 -or -not (In-Tokens $Value['view'] @('locate','overview','rows','series','evidence'))){Fail 'unsupported-public-export'}
 [void](Number $Value['entryExit'] 0 2)
 if(-not $Completion['exitKnown'] -or $Completion['exitCode'] -ne $Value['entryExit']){Fail 'read-exit-mismatch'}
 if($null -eq $Value['request'] -or $null -eq $Value['answer']){return $false}
 if($Value['view'] -ceq 'evidence'){
  Check-Object $Value['request']['artifact']
  Check-Binding $Value['request']['artifact']['binding'] $Occurrence
 }elseif($Value['view'] -cne 'locate'){Check-Binding $Value['request']['binding'] $Occurrence}
 elseif($null -ne $Value['request']['selector']['externalReferences']){Check-References $Value['request']['selector']['externalReferences'] $Occurrence}
 $qualified=(Completion-Ready $Completion) -and $Value['entryExit'] -eq 0
 # Successful reads name the Record's original logical root. Unresolved copied-root reads may instead
 # name their physical lookup location; keep their own refusal without joining their unavailable content.
 if($qualified -and $Value['view'] -cne 'locate'){
  $binding=if($Value['view'] -ceq 'evidence'){$Value['request']['artifact']['binding']}else{$Value['request']['binding']}
  if(-not $binding.ContainsKey('root') -or $null -eq $binding['root']){Fail 'execution-root-unknown'}
  Keys $binding['root'] @('identity');$identity=Text $binding['root']['identity'] -Nullable
  if([string]::IsNullOrEmpty($identity)){Fail 'execution-root-unknown'}
  if($null -ne $OriginalRoot.Value -and -not [string]::Equals($OriginalRoot.Value,$identity,[StringComparison]::Ordinal)){Fail 'execution-root-mismatch'}
  $OriginalRoot.Value=$identity
 }
 return $qualified
}
function Get-WholeIndexedArtifact($Read,$Reads,$Role) {
 $envelope=$Read['envelope']
 if(-not $Read['qualified'] -or $envelope['view'] -cne 'evidence'){Fail 'evidence-not-whole-qualified-export'}
 $request=$envelope['request'];$answer=$envelope['answer'];$reference=$request['artifact']
 Keys $request @('artifact','offset','maximumBytes')
 Keys $reference @('binding','role','identity','representation','qualificationRule','content')
 Keys $reference['binding'] @('root','executionId','activationId')
 if([string]::IsNullOrEmpty((Text $reference['binding']['executionId'] -Nullable)) -or [string]::IsNullOrEmpty((Text $reference['binding']['activationId'] -Nullable))){Fail 'evidence-binding-unknown'}
 Keys $reference['binding']['root'] @('identity')
 if((Text $reference['binding']['root']['identity']).Length -eq 0){Fail 'evidence-reference-mismatch'}
 if(-not (In-Tokens $reference['role'] @('AdmittedStill','VideoOutput')) -or -not (Is-Token $reference['role'] $Role)){Fail 'evidence-role-mismatch'}
 foreach($field in @('identity','representation','qualificationRule')){if((Text $reference[$field]).Length -eq 0){Fail 'evidence-reference-mismatch'}}
 Keys $reference['content'] @('length','sha256')
 $content=$reference['content'];Check-Hash $content['sha256'];$length=[long](Decimal-Text $content['length'])
 $maximum=[long](Decimal-Text $request['maximumBytes'])
 Keys $answer @('status','fault','reason','content','offset','byteCount','wholeDigestMatched','output')
 Keys $answer['output'] @('requestedPath','writeStatus')
 if(-not (Is-Token $answer['status'] 'Read') -or -not (Is-Token $answer['fault'] 'None') -or -not (Is-Token $answer['output']['writeStatus'] 'Written') -or -not (Flag $answer['wholeDigestMatched']) -or -not (Is-Token $request['offset'] '0') -or -not (Is-Token $answer['offset'] '0') -or $length -le 0 -or $maximum -lt $length -or -not (Is-Token $answer['byteCount'] $content['length'])){Fail 'evidence-not-whole-qualified-export'}
 if(-not (Same-JsonValue $answer['content'] $content)){Fail 'evidence-reference-mismatch'}
 foreach($candidate in $Reads){
  $rows=$candidate['envelope']
  if(-not $candidate['qualified'] -or $rows['view'] -cne 'rows' -or -not (In-Tokens $rows['answer']['status'] @('Found','Partial')) -or -not (Same-JsonValue $rows['request']['binding'] $reference['binding']) -or $null -eq $rows['answer']['index']){continue}
  foreach($entry in (Array-Value $rows['answer']['index'])){
   if($null -eq $entry -or -not (Is-Token $entry['role'] $Role) -or -not (Same-Text $entry['identity'] $reference['identity'])){continue}
   $artifact=$entry['artifact']
   if($null -ne $artifact -and (Same-Text $artifact['artifactId'] $reference['identity']) -and (Same-Text $artifact['representation'] $reference['representation']) -and (Same-Text $artifact['qualificationRule'] $reference['qualificationRule']) -and (Same-JsonValue $artifact['content'] $content)){
    $qualified=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    foreach($key in $reference.Keys){$qualified.Add($key,$reference[$key])}
    if($artifact.ContainsKey('command')){
     if($null -ne $artifact['command']){[void](Command-Key $artifact['command'] $reference['binding']['executionId'])}
     $qualified['command']=$artifact['command']
    }
    return $qualified
   }
  }
 }
 Fail 'evidence-reference-not-in-public-index'
}
function Check-Occurrence($Value) {
 Keys $Value @('occurrenceId','testName','caseProfile','runnerId','iteration','attemptId','invocationId','externalRun','externalAttempt','executionId','activationId','assertion','fitSharp','process','reads','evidence') @('externalTest')
 foreach($field in @('occurrenceId','runnerId','attemptId','invocationId')){Check-Id $Value[$field]}
 [void](Text $Value['testName']);[void](Text $Value['externalRun'] -Nullable);[void](Text $Value['externalAttempt'] -Nullable);if($Value.ContainsKey('externalTest')){[void](Text $Value['externalTest'])};[void](Decimal-Text $Value['iteration'])
 foreach($field in @('executionId','activationId')){if($null -ne $Value[$field] -and ($Value[$field] -isnot [string] -or $Value[$field].Length -eq 0)){Fail 'invalid-execution-identity'}}
 Keys $Value['caseProfile'] @('variantId','oracleSha256','parametersSha256')
 Check-Id $Value['caseProfile']['variantId'];Check-Hash $Value['caseProfile']['oracleSha256'];Check-Hash $Value['caseProfile']['parametersSha256']
 Keys $Value['assertion'] @('status','failures')
 if(-not (In-Tokens $Value['assertion']['status'] @('Passed','Failed','Unknown'))){Fail 'invalid-assertion-status'}
 foreach($failure in (Array-Value $Value['assertion']['failures'])){
  Keys $failure @('code','rowSequence','expected','actual')
  if($failure['code'] -isnot [string] -or $failure['code'].Length -eq 0){Fail 'invalid-failure-code'}
  if($null -ne $failure['rowSequence']){[void](Decimal-Text $failure['rowSequence'])}
  [void](Text $failure['expected'] -Nullable);[void](Text $failure['actual'] -Nullable)
 }
 if($Value['assertion']['status'] -ceq 'Passed' -and $Value['assertion']['failures'].Length -ne 0){Fail 'passed-assertion-has-failures'}
 Keys $Value['fitSharp'] @('exitKnown','exitCode');[void](Flag $Value['fitSharp']['exitKnown'])
 if($Value['fitSharp']['exitKnown']){[void](Number $Value['fitSharp']['exitCode'] ([int]::MinValue) ([int]::MaxValue))}elseif($null -ne $Value['fitSharp']['exitCode']){Fail 'unknown-fitsharp-exit-has-code'}
 Check-Completion $Value['process'];[void](Array-Value $Value['reads']);[void](Array-Value $Value['evidence'])
 if($Value['reads'].Length -gt 256 -or $Value['evidence'].Length -gt 256){Fail 'too-many-occurrence-inputs'}
}
function Copy-Checked([string]$From,[string]$To,[string]$Expected) {
 Check-Hash $Expected;Check-Ordinary $From
 if((Sha $From) -cne $Expected){Fail 'source-hash-mismatch'}
 [IO.File]::Copy($From,$To,$false)
 if((Sha $To) -cne $Expected){Fail 'copied-hash-mismatch'}
}
# One command reference can retain Uncertain and a later Completed result.
# Keep one accepted value per stage and summarize the highest reached phase.
function Command-PhaseRank($Stage) {
 if(Is-Token $Stage 'Admitted'){return 0};if(Is-Token $Stage 'Issued'){return 1}
 if(Is-Token $Stage 'Uncertain'){return 2};if(Is-Token $Stage 'Completed'){return 3}
 return -1
}
# Admission (reference/meaning/classification/started) is immutable once written, and issuance
# (issuer identity: attemptId/reason/justification/issuedRevision), where more than one phase names
# one, must agree. Each stage is checked against its OWN prior occurrence, independent of which
# stage currently represents the row, so an earlier-phase duplicate arriving after a later phase is
# still caught (never silently ignored by arrival order). The highest-rank phase is the one kept as
# this row's single "command" for failure lookup; every accepted phase, Uncertain included, stays in
# "phases" as its own raw snapshot, so a retained unknown beside a later observed result is never
# discarded, only not elected as the representative.
function Admit-CommandPhase($Row,$Command) {
 if($Row['phases'].Count -gt 0){
  $named=$false
  foreach($phase in $Row['phases'].Values){
   if(-not $named){if(-not (Same-JsonValue $phase['admission'] $Command['admission'])){return $false};$named=$true}
   if($null -ne $phase['issuance'] -and $null -ne $Command['issuance'] -and -not (Same-JsonValue $phase['issuance'] $Command['issuance'])){return $false}
  }
 }
 $stage=$Command['stage'];$rank=Command-PhaseRank $stage
 if($rank -lt 0){return $false}
 if($Row['phases'].Contains($stage)){
  if(-not (Same-JsonValue $Row['phases'][$stage] $Command)){return $false}
  return $true
 }
 $Row['phases'].Add($stage,$Command)
 $bestRank=-1
 foreach($key in $Row['phases'].Keys){
  $keyRank=Command-PhaseRank $key
  if($keyRank -gt $bestRank){$bestRank=$keyRank;$Row['command']=$Row['phases'][$key]}
 }
 return $true
}
function Http-Projection($Reads,$Occurrence) {
 $responses=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
 $markers=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
 $raw=[Collections.Generic.List[object]]::new();$rejected=[Collections.Generic.List[object]]::new();$rows=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal);$hasRows=$false;$unreadRows=$false
 # A V2 row carries its diagnostics either on its command's own observations or, when no command
 # owns it, on the row's own sibling unassigned-diagnostics record (Contract.Format___OfflineReviewJson.md); both share
 # this one admission path so an orphaned HTTP diagnostic is never silently skipped.
 function Record-Diagnostics($Diagnostics,$Session,$DiagnosticsCollection,$Carrier,$CommandStage,$Uncertainty,$MeaningSession,$SlotPath,$Read,$Index) {
  if($null -eq $Diagnostics){return}
  $diagnosticIndex=-1
  foreach($diagnostic in $Diagnostics){
   $diagnosticIndex++;if($null -eq $diagnostic){continue}
   $source=[ordered]@{exportPath=$Read['path'];exportSha256=$Read['sha256'];timelineIndex=[long]$Index;diagnosticIndex=[long]$diagnosticIndex;observationSlot=$SlotPath;carrier=$Carrier;commandStage=$CommandStage;uncertainty=$Uncertainty;carrierSession=$Session;meaningSession=$MeaningSession;diagnosticsCollection=$DiagnosticsCollection}
   $raw.Add([ordered]@{source=$source;diagnostic=$diagnostic})
   if(-not (In-Tokens $diagnostic['kind'] @('mega.http.response.v1','mega.http.collection.v1'))){
    if($diagnostic['kind'] -is [string] -and $diagnostic['kind'].StartsWith('mega.http.',[StringComparison]::Ordinal)){$rejected.Add([ordered]@{source=$source;diagnostic=$diagnostic;reason='unsupported-http-kind'})}
    continue
   }
   try{
    $payload=Check-Http $diagnostic $Session $MeaningSession
    $windowKey=Name-Key (Json-Text @($Occurrence['executionId'],$Occurrence['activationId'],$payload['sessionId'],$payload['sessionOccurrence'],$payload['windowOrdinal']))
    $identity=$windowKey
    $target=$markers
    if($diagnostic['kind'] -ceq 'mega.http.response.v1'){$identity+=':'+ $payload['responseOrdinal'];$target=$responses}else{$identity+=':'+ $payload['phase']}
    if($target.ContainsKey($identity)){
     if($target[$identity]['rawMessage'] -cne $diagnostic['message'] -or (Json-Text $target[$identity]['observed']) -cne (Json-Text $diagnostic['observed'])){Fail 'conflicting-duplicate-occurrence'}
     $target[$identity]['sources']+=@($source)
    }else{
     $target.Add($identity,[ordered]@{identity=$identity;windowKey=$windowKey;payload=$payload;observed=$diagnostic['observed'];rawMessage=$diagnostic['message'];sources=@($source)})
    }
   }catch{$rejected.Add([ordered]@{source=$source;diagnostic=$diagnostic;reason=$_.Exception.Message})}
  }
 }
 foreach($read in $Reads){
  if($read['envelope']['view'] -cne 'rows'){continue}
  if(-not $read['qualified']){$unreadRows=$true;continue};$hasRows=$true
  $slice=$read['envelope']['answer']
  if($null -eq $slice['timeline']){continue}
  $index=-1
  foreach($entry in $slice['timeline']){
   $index++;if($null -eq $entry){continue}
   if($null -ne $entry['command']){
    $command=$entry['command'];$reference=$command['admission']['reference']
    $rowKey=Command-Key $reference $Occurrence['executionId']
    $rowSource=[ordered]@{exportPath=$read['path'];exportSha256=$read['sha256'];timelineIndex=[long]$index}
    if(-not $rows.Contains($rowKey)){
     $rows.Add($rowKey,[ordered]@{key=$rowKey;command=$null;phases=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal);sources=@()})
    }
    if(-not (Admit-CommandPhase $rows[$rowKey] $command)){Fail 'conflicting-command-reference'}
    $rows[$rowKey]['sources']+=@($rowSource)
    $meaningSession=$null;if($null -ne $command['admission']['meaning']){$meaningSession=$command['admission']['meaning']['sessionId']}
    foreach($slot in (Observation-Slots $command)){
     $observations=$slot['value']
     Record-Diagnostics $observations['diagnostics'] $observations['session'] $observations['diagnosticsCollection'] $reference $command['stage'] $command['uncertainty'] $meaningSession $slot['path'] $read $index
    }
   }
   if($null -ne $entry['diagnostics']){
    $unassigned=$entry['diagnostics']
    Record-Diagnostics $unassigned['diagnostics'] $unassigned['session'] $unassigned['collection'] $unassigned['identity'] $null $null $null 'diagnostics' $read $index
   }
  }
 }
 $windows=[Collections.Generic.List[object]]::new()
 $windowKeys=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 foreach($item in $responses.Values){[void]$windowKeys.Add($item['windowKey'])};foreach($item in $markers.Values){[void]$windowKeys.Add($item['windowKey'])}
 foreach($key in @($windowKeys|Sort-Object)){
  $begin=$null;$end=$null
  if($markers.ContainsKey($key+':begin')){$begin=$markers[$key+':begin']};if($markers.ContainsKey($key+':end')){$end=$markers[$key+':end']}
  $retained=@($responses.Values|Where-Object{$_['windowKey'] -ceq $key})
  $limits=[Collections.Generic.List[object]]::new()
  if($null -eq $begin){$limits.Add('missing-begin-marker')};if($null -eq $end){$limits.Add('missing-end-marker')}
  if($null -ne $begin -and -not $begin['payload']['attached']){$limits.Add('late-or-missing-attachment')}
  if($null -ne $end){
   $p=$end['payload']
   if(-not $p['attached'] -or $p['interrupted']){$limits.Add('interrupted-window')}
   if(-not $p['countsExact']){$limits.Add('inexact-counts')}
   if($p['callbacksAtCut'] -ne 0){$limits.Add('callbacks-unresolved-at-cut')}
   if($p['dropped'] -ne 0 -or $p['malformed'] -ne 0){$limits.Add('retention-loss-or-malformed-observation')}
   if($p['retained'] -ne $retained.Length){$limits.Add('retained-row-count-disagrees')}
   $retainedBytes=0L
   foreach($response in $retained){$retainedBytes+=$Utf8.GetByteCount('mega.http.response.v1')+$Utf8.GetByteCount($response['rawMessage']);if($response['payload']['responseOrdinal'] -gt $p['lastResponseOrdinal']){$limits.Add('response-after-declared-last-ordinal')}}
   if($p['retainedBytes'] -ne $retainedBytes){$limits.Add('retained-byte-count-disagrees')}
   if($p['previousWindowOrdinal'] -gt 0){
    $previousKey=Name-Key (Json-Text @($Occurrence['executionId'],$Occurrence['activationId'],$p['sessionId'],$p['sessionOccurrence'],$p['previousWindowOrdinal']))
    if(-not $markers.ContainsKey($previousKey+':end')){$limits.Add('preceding-window-not-in-export')}
   }
   if($null -ne $begin -and ($begin['payload']['association'] -cne $p['association'] -or $begin['payload']['attached'] -ne $p['attached'])){$limits.Add('begin-end-disagreement')}
  }
  $windows.Add([ordered]@{key=$key;begin=$begin;end=$end;retainedRows=$retained.Length.ToString([Globalization.CultureInfo]::InvariantCulture);standing=$(if($limits.Count -eq 0){'ObservedWindow'}else{'Partial'});limits=$limits.ToArray()})
 }
 $standing='NotCollected'
 if($windowKeys.Count -gt 0){$standing='ObservedWindows';if($rejected.Count -gt 0 -or @($windows.ToArray()|Where-Object{$_['standing'] -ceq 'Partial'}).Length -gt 0){$standing='Partial'}}elseif($rejected.Count -gt 0){$standing='Unknown'}
 if(-not $hasRows -or $unreadRows){if($windowKeys.Count -gt 0){$standing='Partial'}else{$standing='Unknown'}}
 return [ordered]@{standing=$standing;scope='Retained response notifications in exported windows only; final unpersisted idle/crash/unanswered tail unknown';responses=@($responses.Values|Sort-Object identity);windows=$windows.ToArray();rejections=$rejected.ToArray();rawDiagnostics=$raw.ToArray();commands=@($rows.Values)}
}

function Source-Order($First,$Second) {
 if($null -eq $First -or $null -eq $Second){return 'Unordered'}
 Check-Time $First;Check-Time $Second
 if($First['sourceKnown'] -and $Second['sourceKnown'] -and $null -ne $First['clockDomain'] -and (Text $First['clockDomain']) -ne '' -and (Same-Text $First['clockDomain'] $Second['clockDomain'])){
  $precision=[decimal]$First['precisionTicks']+[decimal]$Second['precisionTicks'];$gap=[decimal]$Second['sourceTick']-[decimal]$First['sourceTick']
  if([long]$First['precisionTicks'] -ge 1 -and [long]$Second['precisionTicks'] -ge 1 -and [Math]::Abs($gap) -gt $precision){if($gap -gt 0){return 'Before'}else{return 'After'}}
 }
 if((Is-Token $First['utcDisposition'] 'Observed') -and (Is-Token $Second['utcDisposition'] 'Observed')){
  $a0=[DateTimeOffset]::MinValue;$a1=$a0;$b0=$a0;$b1=$a0;$valid=$true
  foreach($pair in @(@($First['utcBefore'],[ref]$a0),@($First['utcAfter'],[ref]$a1),@($Second['utcBefore'],[ref]$b0),@($Second['utcAfter'],[ref]$b1))){if(-not [DateTimeOffset]::TryParseExact($pair[0],'o',[Globalization.CultureInfo]::InvariantCulture,[Globalization.DateTimeStyles]::None,$pair[1])){$valid=$false}}
  if($valid -and $a0 -le $a1 -and $b0 -le $b1){if($a1 -lt $b0){return 'Before'};if($b1 -lt $a0){return 'After'}}
 }
 return 'Unordered'
}
function Review-Projection($Reads,$Occurrence,$Commands) {
 $lifecycle=[Collections.Generic.List[object]]::new();$series=[Collections.Generic.List[object]]::new();$gaps=[Collections.Generic.List[object]]::new()
 foreach($read in $Reads){
  if(-not $read['qualified']){continue};$envelope=$read['envelope'];$answer=$envelope['answer']
  if($envelope['view'] -ceq 'rows'){
   $index=-1
   if($null -ne $answer['timeline']){foreach($entry in $answer['timeline']){$index++;if($null -ne $entry -and $null -ne $entry['lifecycle']){$lifecycle.Add([ordered]@{sourcePath=$read['path'];sourceSha256=$read['sha256'];timelineIndex=[long]$index;fact=$entry['lifecycle']})}}}
   if($null -ne $answer['gaps']){foreach($gap in $answer['gaps']){$gaps.Add([ordered]@{sourcePath=$read['path'];sourceSha256=$read['sha256'];gap=$gap})}}
  }
  if($envelope['view'] -ceq 'series'){
   $series.Add([ordered]@{sourcePath=$read['path'];sourceSha256=$read['sha256'];request=$envelope['request'];answer=$answer})
   if($null -ne $answer['samples']){
    foreach($sample in (Array-Value $answer['samples'])){
     if($null -ne $sample){Check-Time $sample['observed']}
    }
   }
  }
 }
 $wholeSeries=$series.Count -gt 0;$seriesPin=$null;$next=$null;$pageNumber=0
 $seenAfters=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 foreach($page in $series){
  $answer=$page['answer'];$request=$page['request'];$pageAfter=Text $answer['after'] -Nullable
  if($pageNumber -gt 0 -and $null -eq $next){$wholeSeries=$false}
  #◇ Capacity qualifies only mid-chain, with a usable after; it is never a valid terminal page. A clean
  #◇ fault on one page proves nothing about a later page -- only the complete chain reaching a true
  #◇ Found/None terminal establishes wholeness.
  $pageOk=((Is-Token $answer['status'] 'Found') -and (Is-Token $answer['fault'] 'None')) -or
   ((Is-Token $answer['status'] 'Partial') -and (Is-Token $answer['fault'] 'Capacity') -and ($null -ne $pageAfter))
  if(-not $pageOk -or $null -eq $answer['samples'] -or $null -eq $answer['source'] -or
    -not (Same-Text $request['after'] $next)){$wholeSeries=$false}
  #◇ Adjacent request/after chaining alone cannot see a cursor reused rather than advanced; a seen-after set
  #◇ catches a stalled/cyclic page both the per-page and adjacency checks would otherwise pass.
  if($null -ne $pageAfter -and -not $seenAfters.Add($pageAfter)){$wholeSeries=$false}
  if($null -ne $answer['source']){
   $pin=Json-Text $answer['source']
   if($null -eq $seriesPin){$seriesPin=$pin}elseif($seriesPin -cne $pin){$wholeSeries=$false}
   if((Json-Text $request['source']) -cne $pin){$wholeSeries=$false}
  }
  $next=$pageAfter
  $pageNumber++
 }
 if($null -ne $next){$wholeSeries=$false}
 $seriesStanding=$(if($wholeSeries){'WholePinnedReturnedSeries'}else{'ReturnedPagesOnlyOrUnavailable'})
 $around=[Collections.Generic.List[object]]::new()
 foreach($failure in $Occurrence['assertion']['failures']){
  $targets=@($Commands|Where-Object{$_['command']['admission']['reference']['sequence'] -ceq $failure['rowSequence']})
  $anchor=$null;$started=$null;$limits=[Collections.Generic.List[object]]::new()
  if($targets.Length -eq 1){$effective=Effective-Observations $targets[0]['command'];if($null -ne $effective){$anchor=$effective['observed']};$started=$targets[0]['command']['admission']['started']}else{$limits.Add('failure-row-missing-or-ambiguous')}
  if($null -eq $anchor){$limits.Add('failure-source-observation-unavailable')}
  if($series.Count -eq 0){$limits.Add('resource-series-not-collected-or-unavailable')}
  if(-not $wholeSeries){$limits.Add('only-requested-series-pages-shown-or-unavailable')}
  if($gaps.Count -gt 0){$limits.Add('public-evidence-gaps-present')}
  $around.Add([ordered]@{rowSequence=$failure['rowSequence'];failureObservation=$anchor;admissionStarted=$started;limits=$limits.ToArray();meaning='Failure anchor only. Sample placement is Unordered unless compatible source domains/precision or disjoint observed UTC brackets establish it; receipt time is not failure time and resource observations do not establish causation'})
 }
 $locators=@($series.ToArray()|ForEach-Object{[ordered]@{sourcePath=$_['sourcePath'];sourceSha256=$_['sourceSha256']}})
 return [ordered]@{lifecycle=$lifecycle.ToArray();gaps=$gaps.ToArray();resourceSeries=$locators;seriesStanding=$seriesStanding;aroundFailures=$around.ToArray();limits='Only returned public pages; path/hash locators bind original raw measured values. Null/default/unavailable retained. No process exit or cause inferred from later FoundAt or resource pressure.'}
}
function Resource-Pages($Occurrence) {
 $pages=[Collections.Generic.List[object]]::new()
 foreach($locator in $Occurrence['review']['resourceSeries']){
  $found=$null
  foreach($read in $Occurrence['reads']){
   if($read['qualified'] -and (Same-Text $read['path'] $locator['sourcePath']) -and (Same-Text $read['sha256'] $locator['sourceSha256']) -and $read['envelope']['view'] -ceq 'series'){$found=$read;break}
  }
  if($null -eq $found){Fail 'unbound-resource-series-locator'}
  $pages.Add([ordered]@{sourcePath=$found['path'];sourceSha256=$found['sha256'];request=$found['envelope']['request'];answer=$found['envelope']['answer']})
 }
 return ,$pages.ToArray()
}
function First-FailurePlacement($Occurrence,$Pages) {
 if($Occurrence['review']['aroundFailures'].Length -eq 0){return $null}
 $anchor=$Occurrence['review']['aroundFailures'][0];$placed=[Collections.Generic.List[object]]::new();$unordered=$false
 foreach($page in $Pages){
  if($null -eq $page['answer']['samples']){continue};$index=0L
  foreach($sample in $page['answer']['samples']){
   if($null -ne $sample){
    $order=Source-Order $sample['observed'] $anchor['failureObservation'];if($order -ceq 'Unordered'){$unordered=$true}
    $placed.Add([ordered]@{sourcePath=$page['sourcePath'];sourceSha256=$page['sourceSha256'];index=$index.ToString([Globalization.CultureInfo]::InvariantCulture);relativeToFailure=$order})
   }
   $index++
  }
 }
 $limits=@($anchor['limits']);if($unordered){$limits+=@('sample-and-failure-order-not-established')}
 return [ordered]@{rowSequence=$anchor['rowSequence'];failureObservation=$anchor['failureObservation'];samples=$placed.ToArray();limits=$limits;scope='First displayed failure in this export only; not the first failure in the whole execution';meaning=$anchor['meaning']}
}
function Resource-Summary($Occurrence) {
 $fields=@('cpuPercent','memoryInUseBytes','memoryAvailableBytes','freeDiskBytes');$result=[ordered]@{};$pages=Resource-Pages $Occurrence
 foreach($field in $fields){
  $minimum=$null;$maximum=$null;$minNumber=0D;$maxNumber=0D;$observed=0L;$unobserved=0L;$invalid=0L;$unit=$null
  foreach($page in $pages){
   if($null -eq $page['answer']['samples']){continue}
   foreach($sample in $page['answer']['samples']){
    if($null -eq $sample -or $null -eq $sample[$field]){$unobserved++;continue};$measured=$sample[$field]
    Keys $measured @('disposition','unit','recordedValue')
    if($unit -eq $null){$unit=$measured['unit']}elseif($unit -cne $measured['unit']){Fail 'resource-unit-disagreement'}
    if(-not (Is-Token $measured['disposition'] 'Observed')){$unobserved++;continue}
    if($measured['recordedValue'] -isnot [string]){$invalid++;continue}
    if($field -ceq 'cpuPercent'){
     $value=[double]0
     if(-not (Is-Token $measured['unit'] 'percent-of-machine') -or -not [double]::TryParse($measured['recordedValue'],[Globalization.NumberStyles]::Float,[Globalization.CultureInfo]::InvariantCulture,[ref]$value) -or [double]::IsNaN($value) -or [double]::IsInfinity($value)){$invalid++;continue}
    }else{
     $counter=0L
     if(-not (Is-Token $measured['unit'] 'byte') -or -not [long]::TryParse($measured['recordedValue'],[Globalization.NumberStyles]::AllowLeadingSign,[Globalization.CultureInfo]::InvariantCulture,[ref]$counter)){$invalid++;continue}
     $value=[decimal]$counter
    }
    if($observed -eq 0 -or $value -lt $minNumber){$minimum=$measured['recordedValue'];$minNumber=$value};if($observed -eq 0 -or $value -gt $maxNumber){$maximum=$measured['recordedValue'];$maxNumber=$value};$observed++
   }
  }
  $result[$field]=[ordered]@{unit=$unit;observedFiniteMinimum=$minimum;observedFiniteMaximum=$maximum;observedFiniteCount=$observed.ToString([Globalization.CultureInfo]::InvariantCulture);unobservedCount=$unobserved.ToString([Globalization.CultureInfo]::InvariantCulture);unsupportedObservedCount=$invalid.ToString([Globalization.CultureInfo]::InvariantCulture);scope='Returned samples only; originals, own PID/birth/scopes/counters and gaps remain in the bound raw series; never a pressure cause'}
 }
 return $result
}
function Measure-Occurrence($Occurrence) {
 $bytes=[decimal]0
 foreach($asset in $Occurrence['evidence']){if($asset['status'] -ceq 'Available'){[void](Decimal-Text $asset['reference']['length']);$bytes+=[decimal]$asset['reference']['length']}}
 $ticks=[decimal]0;$known=$true;$rows=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
 foreach($row in $Occurrence['http']['commands']){
  $effective=Effective-Observations $row['command'];$raw=$null;if($null -ne $effective){$raw=$effective['elapsedTicks']}
  if($rows.ContainsKey($row['key'])){if($rows[$row['key']] -cne $raw){$known=$false};continue}
  $rows.Add($row['key'],$raw);$value=0L
  if($raw -isnot [string] -or -not [long]::TryParse($raw,[Globalization.NumberStyles]::AllowLeadingSign,[Globalization.CultureInfo]::InvariantCulture,[ref]$value) -or $value -lt 0){$known=$false}else{$ticks+=[decimal]$value}
 }
 if($rows.Count -eq 0){$known=$false}
 return [ordered]@{occurrenceId=$Occurrence['occurrenceId'];exportedPayloadBytes=[ordered]@{standing='ObservedExportedBytes';unit='byte';value=$bytes.ToString([Globalization.CultureInfo]::InvariantCulture);scope='Successfully qualified exported payloads only, not total owed evidence'};commandElapsed=[ordered]@{standing=$(if($known){'ObservedRecordedSum'}else{'Unknown'});unit='tick100ns';value=$(if($known){$ticks.ToString([Globalization.CultureInfo]::InvariantCulture)}else{$null});scope='Sum of distinct recorded command elapsed values only, not end-to-end execution or CPU time'}}
}
function Policy-Causes($Occurrence) {
 $overview=$Occurrence['overview'];if($null -eq $overview){return ''}
 $page=$overview['failureItems'];$body=[Text.StringBuilder]::new()
 if($null -eq $page){return ''}
 foreach($item in $page['items']){
  if($item['kind'] -cne 'response-policy-fault'){continue}
  $session=$null;$ambiguous=$false
  foreach($entry in $Occurrence['review']['lifecycle']){
   $fact=$entry['fact']
   if($fact['identity'] -cne $item['lifecycleIdentity'] -or $null -eq $fact['session']){continue}
   $candidate=$fact['session']
   if($null -eq $session){$session=$candidate}
   elseif(-not (Same-Text $session['sessionId'] $candidate['sessionId']) -or $session['occurrence'] -cne $candidate['occurrence']){$ambiguous=$true}
  }
  $details=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal);$detail=$null;$source=$null
  if($null -ne $session -and -not $ambiguous){
   foreach($read in $Occurrence['reads']){
    if(-not $read['qualified'] -or $read['envelope']['view'] -cne 'rows'){continue}
    foreach($entry in $read['envelope']['answer']['timeline']){
     $diagnostics=$entry['diagnostics'];if($null -eq $diagnostics){continue};$seen=$diagnostics['session']
     if($null -eq $seen -or -not (Same-Text $seen['sessionId'] $session['sessionId']) -or $seen['occurrence'] -cne $session['occurrence']){continue}
     foreach($event in $diagnostics['diagnostics']){
      if($event['kind'] -ceq 'response-profile.denied' -and $details.Add((Json-Text $event))){$detail=$event;$source=$read['path']}
     }
    }
   }
  }
  [void]$body.Append('<section aria-label="Recorded response-policy fault"><h2>Response-policy fault</h2><p>'+(Html $item['reason'])+'</p>')
  [void]$body.Append('<p>Lifecycle '+(Html $item['lifecycleIdentity'])+' &middot; <a href="#lifecycle">Recorded source</a></p>')
  if($details.Count -eq 1){
   [void]$body.Append('<p>Optional request detail: '+(Html (Display-Text $detail['message']))+' &middot; <a href="../../'+(Html $source)+'">Public source export</a></p>')
  }else{
   [void]$body.Append('<p>Request detail not collected'+$(if($details.Count -gt 1 -or $ambiguous){' unambiguously'}else{''})+'. The recorded policy cause does not depend on it.</p>')
  }
  [void]$body.Append('</section>')
 }
 if($null -ne $page['after'] -or $page['status'] -cne 'Found'){
  [void]$body.Append('<p>Only the returned failure page is shown; further or unavailable causes are not ruled out. See the public source exports.</p>')
 }
 return $body.ToString()
}
function Readiness-Standing($Occurrence) {
 $answer=$Occurrence['overview'];$readiness=$null;$final=$null;$completeness=$null;$coverage=$null
 if($null -ne $answer){$readiness=$answer['readiness'];$final=$answer['final'];if($null -ne $answer['overview']){$completeness=$answer['overview']['completeness']['completeness'];$coverage=$answer['overview']['completeness']['items']}}
 $standing=$null
 if($null -ne $readiness){
  $pending=$null;if($null -ne $readiness['pendingJobs']){$pending=@($readiness['pendingJobs']|ForEach-Object{$_['reason']}|Sort-Object)}
  $failureReason=$readiness['reason'];$failureItems=$null
  if($null -ne $answer['failureItems'] -and $null -ne $answer['failureItems']['total']){
   $failureItems=Decimal-Text $answer['failureItems']['total']
  }
  $standing=[ordered]@{kind=$readiness['kind'];unavailable=$readiness['unavailable'];pending=$readiness['pending'];pendingJobReasons=$pending;failureReason=$failureReason;failureItemCount=$failureItems}
 }
 return [ordered]@{readiness=$standing;final=$final;completeness=$completeness;coverageLimits=$coverage}
}

function Report([switch]$InspectOnly) {
 if([string]::IsNullOrEmpty($InputFile) -or (-not $InspectOnly -and [string]::IsNullOrEmpty($OutputDirectory))){Fail 'report-input-and-output-required'}
 $captured=$null;$input=Read-Json $InputFile ([ref]$captured)
 if((Is-Token $input['schema'] 'mega.offline-review') -and (Is-Token $input['view'] 'catalogue')){
  if($InspectOnly){Fail 'catalogue-uses-report-and-static-viewer-not-occurrence-query'}
  . (Join-Path $PSScriptRoot 'Catalogue-Evidence.ps1')
  return Catalogue-Report $input $captured
 }
 Keys $input @('schema','schemaVersion','context','occurrences','course')
 if(-not (Is-Token $input['schema'] 'mega.jenkins-evidence.input') -or (Number $input['schemaVersion']) -ne 1){Fail 'unsupported-input-model'}
 Check-Context $input['context'] -AllowLocal:$InspectOnly;Check-Object $input['course']
 $occurrences=Array-Value $input['occurrences'];if($occurrences.Length -gt 20){Fail 'too-many-occurrences'}
 $inputRoot=[IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($InputFile));$out=$inputRoot;if(-not $InspectOnly){$out=[IO.Path]::GetFullPath($OutputDirectory)};Check-Ordinary $out
 $runRelative='run/'+$input['context']['runId'];$runRoot=Relative-Path $out $runRelative
 if(-not $InspectOnly){
  foreach($reserved in @('mega-run.json','mega-index.html',$runRelative)){if(Test-Path -LiteralPath (Relative-Path $out $reserved)){Fail 'report-output-already-exists'}}
  $styleSource=Join-Path $PSScriptRoot 'mega-viewer.css'
  if(-not (Test-Path -LiteralPath $styleSource -PathType Leaf)){Fail 'report-stylesheet-missing'}
  $playerSource=Join-Path $PSScriptRoot 'mega-offline-player.js'
  if(-not (Test-Path -LiteralPath $playerSource -PathType Leaf)){Fail 'report-player-script-missing'}
  [void][IO.Directory]::CreateDirectory($runRoot);[void][IO.Directory]::CreateDirectory((Join-Path $runRoot 'occurrences'));[void][IO.Directory]::CreateDirectory((Join-Path $runRoot 'tests'))
  [IO.File]::Copy($styleSource, (Relative-Path $runRoot 'mega-viewer.css'), $false)
  [IO.File]::Copy($playerSource, (Relative-Path $runRoot 'mega-offline-player.js'), $false)
 }
 $ids=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal);$nameOriginals=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
 $facts=[Collections.Generic.List[object]]::new();$totalSourceBytes=0L
 foreach($occurrence in $occurrences){
  Check-Occurrence $occurrence
  if(-not $ids.Add($occurrence['occurrenceId'])){Fail 'duplicate-occurrence-id'}
  $nameKey=Name-Key $occurrence['testName'];$original=Text $occurrence['testName']
  if($nameOriginals.ContainsKey($nameKey)){if(-not [string]::Equals($nameOriginals[$nameKey],$original,[StringComparison]::Ordinal)){Fail 'name-key-collision'}}else{$nameOriginals.Add($nameKey,$original)}
  $relative='occurrences/'+$occurrence['occurrenceId'];$caseRoot=Relative-Path $runRoot $relative
  if(-not $InspectOnly){[void][IO.Directory]::CreateDirectory($caseRoot);[void][IO.Directory]::CreateDirectory((Join-Path $caseRoot 'sources'));[void][IO.Directory]::CreateDirectory((Join-Path $caseRoot 'media'))}
  $reads=[Collections.Generic.List[object]]::new();$readNumber=0;$originalRoot=$null
  foreach($read in $occurrence['reads']){
   $readNumber++;Keys $read @('path','sha256','completion');Check-Hash $read['sha256'];Check-Completion $read['completion']
   $source=Relative-Path $inputRoot $read['path'];$totalSourceBytes+=(Get-Item -LiteralPath $source).Length
   if($totalSourceBytes -gt $MaxJsonBytes){Fail 'aggregate-public-exports-too-large'}
   if((Sha $source) -cne $read['sha256']){Fail 'public-export-hash-mismatch'}
   $envelope=Read-Json $source;$qualified=Check-Envelope $envelope $occurrence $read['completion'] ([ref]$originalRoot)
   $exportRelative=$relative+'/sources/read-'+$readNumber.ToString('000')+'.json';$url=$null
   if($InspectOnly){$exportRelative=$read['path']}else{$copy=Relative-Path $runRoot $exportRelative;Copy-Checked $source $copy $read['sha256'];$url=Artifact-Url $input['context']['buildUrl'] ($runRelative+'/'+$exportRelative)}
   $reads.Add([ordered]@{path=$exportRelative;url=$url;sha256=$read['sha256'];completion=$read['completion'];qualified=$qualified;envelope=$envelope})
  }
  $http=Http-Projection $reads.ToArray() $occurrence
  $review=Review-Projection $reads.ToArray() $occurrence $http['commands']
  $evidence=[Collections.Generic.List[object]]::new();$mediaIndex=0
  foreach($asset in $occurrence['evidence']){
   $mediaIndex++;Keys $asset @('role','status','readIndex','path','reason')
   if($asset['role'] -isnot [string] -or -not (In-Tokens $asset['status'] @('Available','Unavailable','Pending'))){Fail 'invalid-evidence-standing'}
   if($asset['status'] -cne 'Available'){
    if($asset['path'] -ne $null -or $asset['reason'] -isnot [string] -or $asset['reason'].Length -eq 0){Fail 'missing-unavailable-reason'}
    $evidence.Add([ordered]@{role=$asset['role'];status=$asset['status'];path=$null;url=$null;reason=$asset['reason'];reference=$null});continue
   }
   $readIndex=Number $asset['readIndex'] 0 ($reads.Count-1);$read=$reads[[int]$readIndex]
   $reference=Get-WholeIndexedArtifact $read $reads.ToArray() $asset['role']
   $ref=[ordered]@{sha256=$reference['content']['sha256'];length=$reference['content']['length'];executionId=$reference['binding']['executionId']}
   if($reference.ContainsKey('command')){$ref['command']=$reference['command']}
   $source=Relative-Path $inputRoot $asset['path']
   if(-not (Same-Text $read['envelope']['answer']['output']['requestedPath'] $source) -or (Get-Item -LiteralPath $source).Length -ne [long]$ref['length']){Fail 'evidence-output-path-or-length-mismatch'}
   $extension=[IO.Path]::GetExtension($source).ToLowerInvariant();if($extension -cnotin @('.jpg','.jpeg','.png','.mp4','.json','.jsonl','.bin')){Fail 'unsupported-evidence-file-extension'}
   $mediaRelative=$relative+'/media/item-'+$mediaIndex.ToString('000')+$extension;$url=$null
   if((Sha $source) -cne $ref['sha256']){Fail 'qualified-payload-hash-mismatch'}
   if($InspectOnly){$mediaRelative=$asset['path']}else{Copy-Checked $source (Relative-Path $runRoot $mediaRelative) $ref['sha256'];$url=Artifact-Url $input['context']['buildUrl'] ($runRelative+'/'+$mediaRelative)}
   $evidence.Add([ordered]@{role=$asset['role'];status='Available';path=$mediaRelative;url=$url;reason=$null;reference=$ref})
  }
  $overview=Overview-Projection $reads.ToArray() $occurrence
  $gate=[Collections.Generic.List[object]]::new()
  if(-not (Completion-Ready $occurrence['process'])){$gate.Add('process-completion-or-cleanup-unproved')}
  if(-not $occurrence['process']['launcherConsoleAttached']){$gate.Add('outside-calibrated-console-profile')}
  if($reads.Count -eq 0 -or @($reads.ToArray()|Where-Object{-not $_['qualified']}).Length -gt 0){$gate.Add('missing-or-nonsuccess-public-reads')}
  if($null -eq $overview -or -not $overview['final']){$gate.Add('final-overview-unproved')}
  $comparisonKey=Comparison-Key $nameKey $occurrence['caseProfile'] $input['context']
  $dossier=$null;$dossierUrl=$null;if(-not $InspectOnly){$dossier=$relative+'/index.html';$dossierUrl=Artifact-Url $input['context']['buildUrl'] ($runRelative+'/'+$dossier)}
  $facts.Add([ordered]@{occurrenceId=$occurrence['occurrenceId'];testName=$occurrence['testName'];testKey=$nameKey;comparisonKey=$comparisonKey;caseProfile=$occurrence['caseProfile'];runnerId=$occurrence['runnerId'];iteration=$occurrence['iteration'];attemptId=$occurrence['attemptId'];invocationId=$occurrence['invocationId'];externalRun=$occurrence['externalRun'];externalTest=$(if($occurrence.ContainsKey('externalTest')){$occurrence['externalTest']}else{$occurrence['testName']});externalAttempt=$occurrence['externalAttempt'];executionId=$occurrence['executionId'];activationId=$occurrence['activationId'];assertion=$occurrence['assertion'];fitSharp=$occurrence['fitSharp'];process=$occurrence['process'];overview=$overview;reads=$reads.ToArray();evidence=$evidence.ToArray();http=$http;review=$review;artifactLimits=$gate.ToArray();dossierPath=$dossier;dossierUrl=$dossierUrl})
 }
 $jenkins=[ordered]@{status='UnboundLocalSource';apiUrl=$null}
 if($null -ne $input['context']['buildUrl']){$jenkins=[ordered]@{status='UnknownUntilCompletedBuildApi';apiUrl=($input['context']['buildUrl']+'api/json')}}
 $model=[ordered]@{schema='mega.jenkins-evidence';schemaVersion=2;context=$input['context'];course=$input['course'];tool=[ordered]@{path=$PSCommandPath;sha256=(Sha $PSCommandPath);powerShell=$PSVersionTable.PSVersion.ToString();jsonAssets=$JsonAssets};jenkinsResult=$jenkins;occurrences=$facts.ToArray()}
 if($InspectOnly){return $model}
 $factsText=(Json-Text $model)+"`n"
 if($Utf8.GetByteCount($factsText) -gt $MaxJsonBytes){Fail 'canonical-facts-too-large'}
 $factsPath=Join-Path $runRoot 'facts.json';Write-New $factsPath $factsText
 # Reopen the canonical UTF8 source before every projection so a changed archive cannot reuse an earlier verdict.
 $canonical=Read-Json $factsPath
 Render $canonical $runRoot
 $front=[ordered]@{schema='mega.jenkins-evidence.front';schemaVersion=1;context=$canonical['context'];factsPath=($runRelative+'/facts.json');factsSha256=(Sha $factsPath);indexPath=($runRelative+'/index.html')}
 Write-New (Join-Path $out 'mega-run.json') ((Json-Text $front)+"`n")
 $build=Build-Label $canonical['context']
 Write-New (Join-Path $out 'mega-index.html') ((Page-Start ('MEGA evidence for '+$build) ($runRelative+'/mega-viewer.css'))+
  '<p><a href="'+(Html $front['indexPath'])+'">Find a test and its attempts</a></p></main></div></div>')
 return [ordered]@{generated=$true;context=$canonical['context'];frontDoorUrl=(Artifact-Url $canonical['context']['buildUrl'] 'mega-run.json');humanUrl=(Artifact-Url $canonical['context']['buildUrl'] 'mega-index.html');factsSha256=$front['factsSha256'];occurrences=$facts.Count.ToString([Globalization.CultureInfo]::InvariantCulture)}
}

function Build-Label($Context) {
 return $Context['jobFullName']+' #'+$Context['buildNumber']
}
function Page-Start([string]$Title,[string]$StylePath='mega-viewer.css') {
 $safe=Html $Title
 return '<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>'+$safe+'</title>'+
  '<link rel="stylesheet" href="'+(Html $StylePath)+'"><input class="viewer-theme" id="dark-theme" type="checkbox" aria-label="Dark theme">'+
  '<div class="viewer-shell"><div class="viewer-window"><header class="viewer-title"><label class="viewer-logo" for="dark-theme"><span aria-hidden="true"></span></label> <label class="viewer-word" for="dark-theme">MEGA</label></header><main><h1>'+$safe+'</h1>'
}
function Still-Pages($Occurrence) {
 $rows=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
 foreach($row in $Occurrence['http']['commands']){$rows.Add($row['key'],$row)}
 $attributed=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
 $unattributed=[Collections.Generic.List[object]]::new();$itemNumber=0;$count=0
 foreach($item in $Occurrence['evidence']){
  $itemNumber++;if($item['role'] -cne 'AdmittedStill' -or $item['status'] -cne 'Available'){continue}
  $count++;$reference=$item['reference'];$command=$null
  if($reference.ContainsKey('command')){$command=$reference['command']}
  if($null -ne $command){
   $key=Command-Key $command $Occurrence['executionId']
   if(-not $attributed.Contains($key)){
    $row=$null;$group=$null
    if($rows.ContainsKey($key)){
     $row=$rows[$key];$meaning=$row['command']['admission']['meaning']
     if($null -ne $meaning){$group=$meaning['group'];if($null -ne $group -and (Text $group).Length -eq 0){$group=$null}}
    }
    $attributed.Add($key,[ordered]@{anchor=('stills-'+$key);command=$command;row=$row;group=$group;items=[Collections.Generic.List[object]]::new();href=$null})
   }
   $attributed[$key]['items'].Add($item)
  }else{
   $unattributed.Add([ordered]@{anchor=('still-item-'+$itemNumber);command=$null;row=$null;group=$null;recorded=$reference.ContainsKey('command');items=@($item);href=$null})
  }
 }
 $units=@($attributed.Values|Sort-Object @{Expression={[long]$_['command']['sequence']}})+$unattributed.ToArray()
 $pages=[Collections.Generic.List[object]]::new();$current=[Collections.Generic.List[object]]::new();$size=0
 foreach($unit in $units){
  if($size -gt 0 -and $size+$unit['items'].Count -gt $StillsPerPage){$pages.Add($current.ToArray());$current=[Collections.Generic.List[object]]::new();$size=0}
  $current.Add($unit);$size+=$unit['items'].Count
 }
 if($current.Count -gt 0){$pages.Add($current.ToArray())}
 $paged=$count -gt $StillsPerPage
 for($i=0;$i -lt $pages.Count;$i++){
  foreach($unit in $pages[$i]){$unit['href']=$(if($paged){'stills-'+($i+1).ToString('000')+'.html'}else{''})+'#'+$unit['anchor']}
 }
 return [ordered]@{units=$units;pages=$pages.ToArray();paged=$paged}
}
function Still-PageLabel($Units) {
 $commands=@($Units|Where-Object{$null -ne $_['command']});$label='Stills without a recorded row association'
 if($commands.Length -gt 0){
  $label='Recorded row '+$commands[0]['command']['sequence']
  if($commands.Length -gt 1){$label+=' to '+$commands[-1]['command']['sequence']}
 }
 $groups=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal);$labels=[Collections.Generic.List[string]]::new()
 foreach($unit in $Units){if($null -ne $unit['group']){$group=Display-Text $unit['group'];if($groups.Add($group)){$labels.Add($group)}}}
 if($labels.Count -gt 0){$label+='; authored group: '+($labels.ToArray() -join ', ')}
 return $label
}
function Render-StillUnits($Units,[switch]$Paged) {
 $body=[Text.StringBuilder]::new();$lastGroup=$null
 foreach($unit in $Units){
  if($null -ne $unit['group'] -and -not (Same-Text $unit['group'] $lastGroup)){
   [void]$body.Append('<h3>Authored group: '+(Html (Display-Text $unit['group']))+'</h3>')
  }
  $lastGroup=$unit['group']
  [void]$body.Append('<section><h3 id="'+$unit['anchor']+'">')
  if($null -ne $unit['command']){
   [void]$body.Append('Recorded row '+(Html $unit['command']['sequence']))
   if($null -ne $unit['row']){
    $main=if($Paged){'index.html'}else{''}
    [void]$body.Append(' &mdash; <a href="'+$main+'#row-'+$unit['row']['key']+'">Open recorded row</a>')
   }else{[void]$body.Append(' &mdash; row details were not exported')}
  }elseif($unit['recorded']){[void]$body.Append('Not attributed to a recorded row')}
  else{[void]$body.Append('Row association was not recorded')}
  [void]$body.Append('</h3><ul class="viewer-assets">')
  foreach($item in $unit['items']){
   $link='../../'+(Html $item['path'])
   if([IO.Path]::GetExtension($item['path']) -cin @('.jpg','.jpeg','.png')){
    [void]$body.Append('<li><figure class="viewer-media"><img src="'+$link+'" alt="Archived verification still"><figcaption><a href="'+$link+'">Verification still</a></figcaption></figure></li>')
   }else{[void]$body.Append('<li><a href="'+$link+'">Verification still</a></li>')}
  }
  [void]$body.Append('</ul></section>')
 }
 return $body.ToString()
}
function Still-PageNavigation($Pages,[int]$Index) {
 $body=[Text.StringBuilder]::new();[void]$body.Append('<nav class="viewer-page-nav" aria-label="Still pages"><a href="index.html">Back to this attempt</a>')
 if($Index -gt 0){[void]$body.Append('<a rel="prev" href="stills-'+$Index.ToString('000')+'.html">Previous: '+(Html (Still-PageLabel $Pages[$Index-1]))+'</a>')}
 if($Index+1 -lt $Pages.Length){[void]$body.Append('<a rel="next" href="stills-'+($Index+2).ToString('000')+'.html">Next: '+(Html (Still-PageLabel $Pages[$Index+1]))+'</a>')}
 [void]$body.Append('</nav>');return $body.ToString()
}
function Render($Model,[string]$Root) {
 $build=Build-Label $Model['context']
 $index=[Text.StringBuilder]::new()
 [void]$index.Append((Page-Start ('Test results for '+$build)))
 $jenkinsResult=$Model['jenkinsResult']
 #◆ The archived facts' own recorded standing, never re-derived from assertion/Mega terminal/cleanup:
 #◆ those are proved separately above and do not establish a completed Jenkins build result. Render's
 #◆ only caller always supplies a bound build context, so UnboundLocalSource never reaches here.
 if(Is-Token $jenkinsResult['status'] 'UnknownUntilCompletedBuildApi'){
  #◇ Written while the build still ran and never rewritten afterward (facts.json/index.html are
  #◇ one-shot), so this names Jenkins' own Build/API page as the current source instead of a result.
  $jenkinsHtml='<p>Archived during the build. <a href="'+(Html $Model['context']['buildUrl'])+'">Build</a> / <a href="'+(Html $jenkinsResult['apiUrl'])+'">API</a> is the authoritative, current source for the final Jenkins result -- separate from automation, evidence and process standing.</p>'
 }else{Fail 'unrecognized-jenkins-result-status'}
 $groups=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
 $testRank=[Collections.Generic.Dictionary[string,int]]::new([StringComparer]::Ordinal)
 $failedCount=0
 $unknownCount=0
 $occurrenceLines=[Collections.Generic.List[string]]::new();$httpLines=[Collections.Generic.List[string]]::new()
 foreach($occurrence in $Model['occurrences']){
  $key=$occurrence['testKey']
  if(-not $groups.ContainsKey($key)){
   $groups.Add($key,[Collections.Generic.List[object]]::new())
   $testRank.Add($key,2)
  }
  $groups[$key].Add($occurrence)
  $status=$occurrence['assertion']['status']
  if($status -ceq 'Failed'){
   $failedCount++
   $testRank[$key]=0
  }elseif($status -ceq 'Unknown'){
   $unknownCount++
   $testRank[$key]=[Math]::Min($testRank[$key],1)
  }
  $occurrenceLines.Add((Json-Text ([ordered]@{context=$Model['context'];occurrence=$occurrence})))
  $prefix=[ordered]@{context=$Model['context'];testName=$occurrence['testName'];testKey=$key;occurrenceId=$occurrence['occurrenceId'];executionId=$occurrence['executionId'];activationId=$occurrence['activationId']}
  foreach($response in $occurrence['http']['responses']){$httpLines.Add((Json-Text ([ordered]@{recordType='response';identity=$prefix;response=$response;standing=$occurrence['http']['standing'];scope=$occurrence['http']['scope']})))}
  foreach($window in $occurrence['http']['windows']){$httpLines.Add((Json-Text ([ordered]@{recordType='collection';identity=$prefix;window=$window;scope=$occurrence['http']['scope']})))}
  foreach($rejection in $occurrence['http']['rejections']){$httpLines.Add((Json-Text ([ordered]@{recordType='rejection';identity=$prefix;rejection=$rejection})))}
  $httpLines.Add((Json-Text ([ordered]@{recordType='coverage';identity=$prefix;standing=$occurrence['http']['standing'];scope=$occurrence['http']['scope']})))
  $stills=Still-Pages $occurrence
  $stillRows=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
  foreach($unit in $stills['units']){if($null -ne $unit['row']){$stillRows.Add($unit['row']['key'],$unit)}}
  $name=Display-Text $occurrence['testName'];$body=[Text.StringBuilder]::new()
  [void]$body.Append((Page-Start $name '../../mega-viewer.css'))
  [void]$body.Append('<p><a href="../../index.html">'+(Html $build)+' &mdash; all tests</a></p>')
  $resultClass=if($status -ceq 'Failed'){' class="viewer-failed"'}else{''}
  $policyCauses=Policy-Causes $occurrence
  [void]$body.Append('<p><strong'+$resultClass+'>'+(Html $status)+'</strong> &middot; Runner '+(Html $occurrence['runnerId'])+' &middot; Iteration '+(Html $occurrence['iteration'])+' &middot; Attempt '+(Html $occurrence['attemptId'])+'</p>')
  if($status -ceq 'Failed'){
   [void]$body.Append('<h2>What failed</h2>')
   if($occurrence['assertion']['failures'].Count -eq 0 -and [string]::IsNullOrEmpty($policyCauses)){[void]$body.Append('<p>No failure detail was recorded.</p>')}
  }elseif($status -ceq 'Unknown'){
   [void]$body.Append('<p>Overall assertion outcome remains unknown.</p>')
   if($occurrence['assertion']['failures'].Count -gt 0){[void]$body.Append('<h2>Recorded failures</h2>')}
  }
  foreach($failure in $occurrence['assertion']['failures']){
   $targets=@($occurrence['http']['commands']|Where-Object{$_['command']['admission']['reference']['sequence'] -ceq $failure['rowSequence']})
   [void]$body.Append('<dl class="viewer-results"><div><dt>Expected</dt><dd>'+(Html (Display-Text $failure['expected']))+'</dd></div><div><dt>Observed</dt><dd>'+(Html (Display-Text $failure['actual'])))
   if($targets.Length -eq 1){
    $rowKey=$targets[0]['key'];[void]$body.Append(' <a href="#row-'+$rowKey+'">Exact recorded row</a>')
    if($stillRows.ContainsKey($rowKey)){[void]$body.Append(' <a href="'+$stillRows[$rowKey]['href']+'">Stills for this recorded row</a>')}
   }else{[void]$body.Append(' (recorded row link unavailable or ambiguous)')};[void]$body.Append('</dd></div></dl>')
  }
  [void]$body.Append($policyCauses)
  [void]$body.Append('<h2>Evidence</h2><ul class="viewer-assets">')
  $hasVideo=$false
  foreach($item in $occurrence['evidence']){
   $label=switch -CaseSensitive ($item['role']){
    'VideoOutput' {'Failure video'}
    'AdmittedStill' {'Verification still'}
    default {Html $item['role']}
   }
   if($item['status'] -ceq 'Available'){
    if($item['role'] -ceq 'AdmittedStill'){continue}
    $link='../../'+(Html $item['path'])
    if($item['role'] -ceq 'VideoOutput'){
     $hasVideo=$true
     [void]$body.Append('<li class="viewer-media viewer-recording"><p><a class="viewer-video-link" href="'+$link+'">'+$label+'</a> &mdash; Download video; if Jenkins blocks playback, save it and open locally.</p><video hidden controls playsinline aria-label="Failure video"></video></li>')
    }else{[void]$body.Append('<li><a href="'+$link+'">'+$label+'</a></li>')}
   }else{[void]$body.Append('<li>'+ $label +': '+(Html $item['status'])+' &mdash; '+(Html $item['reason'])+'</li>')}
  }
  if($occurrence['evidence'].Count -eq 0){[void]$body.Append('<li>No video or still was listed in this archive.</li>')}
  [void]$body.Append('</ul>')
  if($stills['units'].Length -gt 0){
   [void]$body.Append('<h2>Verification stills</h2>')
   if($stills['paged']){
    [void]$body.Append('<nav aria-label="Still pages"><ul>')
    for($i=0;$i -lt $stills['pages'].Length;$i++){
     $pageName='stills-'+($i+1).ToString('000')+'.html';$pageUnits=$stills['pages'][$i]
     [void]$body.Append('<li><a href="'+$pageName+'">'+(Html (Still-PageLabel $pageUnits))+'</a></li>')
     $navigation=Still-PageNavigation $stills['pages'] $i
     $page=(Page-Start ($name+' - stills '+($i+1)+' of '+$stills['pages'].Length) '../../mega-viewer.css')+
      '<p>Runner '+(Html $occurrence['runnerId'])+' &middot; Iteration '+(Html $occurrence['iteration'])+' &middot; Attempt '+(Html $occurrence['attemptId'])+'</p>'+
      $navigation+(Render-StillUnits $pageUnits -Paged)+$navigation+'</main></div></div>'
     Write-New (Relative-Path $Root ('occurrences/'+$occurrence['occurrenceId']+'/'+$pageName)) $page
    }
    [void]$body.Append('</ul></nav>')
   }else{[void]$body.Append((Render-StillUnits $stills['units']))}
  }
  $coverage=(Readiness-Standing $occurrence)['coverageLimits']
  foreach($item in $coverage){
   if($item['source'] -cne 'FailureVideo'){continue}
   [void]$body.Append('<p>Failure video ('+(Html $item['triggerClass'])+'): ')
   if($item['standing'] -cne 'Complete'){
    [void]$body.Append('recorded standing '+(Html $item['standing'])+'. ')
   }
   $present=$item['present']
   $presentCount=0L
   # Match native ReviewOutput.WriteOverviewText for a produced video with no stated shortage.
   if($item['reason']){[void]$body.Append((Html $item['reason']))}
   elseif($null -eq $item['reason'] -and $item['standing'] -ceq 'Complete' -and
      $present -is [string] -and $present -cmatch '^[1-9][0-9]{0,18}\z' -and
      [long]::TryParse($present,[ref]$presentCount)){
    [void]$body.Append('Requested footage: no uncovered intervals recorded.')
   }
   else{[void]$body.Append('No requested footage coverage statement was recorded.')}
   [void]$body.Append('</p>')
  }
  [void]$body.Append('<details><summary>Technical details</summary><p><a href="../../facts.json">Canonical facts</a></p><ul>')
  foreach($item in $occurrence['evidence']){
   if($item['status'] -cne 'Available'){continue}
   [void]$body.Append('<li>'+(Html $item['role'])+' SHA256 '+(Html $item['reference']['sha256'])+', '+(Html $item['reference']['length'])+' bytes.')
   if($item['role'] -ceq 'VideoOutput'){[void]$body.Append(' Not a decode/container check.')}
   [void]$body.Append('</li>')
  }
  [void]$body.Append('</ul><h2>Automation, evidence and cleanup</h2><pre>'+ (Html (Json-Text ([ordered]@{occurrence=$occurrence['occurrenceId'];execution=$occurrence['executionId'];activation=$occurrence['activationId'];assertion=$occurrence['assertion'];fitSharp=$occurrence['fitSharp'];overview=$occurrence['overview'];process=$occurrence['process'];artifactLimits=$occurrence['artifactLimits']})))+'</pre><h2>HTTP observations - '+(Html $occurrence['http']['standing'])+'</h2><p>'+(Html $occurrence['http']['scope'])+'</p><pre>'+(Html (Json-Text ([ordered]@{responses=$occurrence['http']['responses'];windows=$occurrence['http']['windows'];rejections=$occurrence['http']['rejections']})))+'</pre>')
  $resourcePages=Resource-Pages $occurrence
  [void]$body.Append('<h2 id="lifecycle">Process, loss and own-closure observations</h2><p>'+(Html $occurrence['review']['limits'])+'</p><pre>'+(Html (Json-Text $occurrence['review']['lifecycle']))+'</pre><h2 id="resources">Resource series and observation gaps</h2><pre>'+(Html (Json-Text ([ordered]@{series=$resourcePages;failureAnchors=$occurrence['review']['aroundFailures'];gaps=$occurrence['review']['gaps']})))+'</pre>')
  $placement=First-FailurePlacement $occurrence $resourcePages
  if($null -ne $placement){
   $row=if($null -eq $placement['rowSequence']){'unavailable'}else{Html $placement['rowSequence']}
   [void]$body.Append('<p>Resource placement for the first displayed failure in this export, recorded row sequence '+$row+'. This does not establish the first failure in the whole execution.</p><pre>'+(Html (Json-Text $placement))+'</pre>')
  }
  [void]$body.Append('<h2>Public source exports</h2><ul>')
  foreach($read in $occurrence['reads']){[void]$body.Append('<li><a href="../../'+(Html $read['path'])+'">'+(Html $read['envelope']['view'])+'</a> SHA256 '+(Html $read['sha256'])+'; qualified '+(Html $read['qualified'])+'</li>')}
  [void]$body.Append('</ul></details>')
  # Keep exact row anchors visible to native fragment navigation, even with technical details folded.
  if($occurrence['http']['commands'].Count -gt 0){[void]$body.Append('<h2>Recorded rows</h2>')}
  $rowIds=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
  foreach($row in $occurrence['http']['commands']){
   if(-not $rowIds.Add($row['key'])){continue}
   [void]$body.Append('<h3 id="row-'+$row['key']+'">Row '+(Html $row['command']['admission']['reference']['sequence'])+'</h3>'+(Response-RowSummary $row['command'])+'<details><summary>Recorded values and source</summary><pre>'+(Html (Json-Text $row['command']))+'</pre><ul>')
   foreach($source in $row['sources']){[void]$body.Append('<li><a href="../../'+(Html $source['exportPath'])+'">Original public rows export</a> &middot; Timeline index '+(Html $source['timelineIndex'])+' &middot; SHA256 '+(Html $source['exportSha256'])+'</li>')}
   [void]$body.Append('</ul></details>')
  }
  [void]$body.Append('</main></div></div>')
  if($hasVideo){[void]$body.Append('<script defer src="../../mega-offline-player.js"></script>')}
  Write-New (Relative-Path $Root $occurrence['dossierPath']) $body.ToString()
 }
 [void]$index.Append('<p>'+ $Model['occurrences'].Count +' attempts &middot; '+$failedCount+' failed &middot; '+$unknownCount+' unknown</p>')
 $testOrder=@($groups.Keys|Sort-Object @{Expression={$testRank[$_]}},@{Expression={Display-Text $groups[$_][0]['testName']}},@{Expression={$_}})
 foreach($key in $testOrder){
  $group=$groups[$key];$testName=Display-Text $group[0]['testName'];$relative='tests/'+$key+'/index.html';$folder=Join-Path $Root ('tests\'+$key);[void][IO.Directory]::CreateDirectory($folder)
  $body=[Text.StringBuilder]::new();[void]$body.Append((Page-Start $testName '../../mega-viewer.css'))
  [void]$body.Append('<p><a href="../../index.html">'+(Html $build)+' &mdash; all tests</a></p><h2>Attempts</h2><ul>')
  [void]$index.Append('<h2><a href="'+$relative+'">'+(Html $testName)+'</a></h2><ul>')
  foreach($occurrence in $group){
   $label=(Html $occurrence['assertion']['status'])+' &middot; Runner '+(Html $occurrence['runnerId'])+' &middot; Iteration '+(Html $occurrence['iteration'])+' &middot; Attempt '+(Html $occurrence['attemptId'])+' &middot; Result '+(Html $occurrence['occurrenceId'])
   [void]$index.Append('<li><a href="'+(Html $occurrence['dossierPath'])+'">'+$label+'</a></li>')
   [void]$body.Append('<li><a href="../../'+(Html $occurrence['dossierPath'])+'">'+$label+'</a></li>')
  }
  [void]$index.Append('</ul>');[void]$body.Append('</ul></main></div></div>');Write-New (Relative-Path $Root $relative) $body.ToString()
 }
 [void]$index.Append('<details><summary>Technical details</summary><p>Campaign '+(Html $Model['context']['campaignId'])+' &middot; Controller '+(Html $Model['context']['controllerId'])+' &middot; Run '+(Html $Model['context']['runId'])+'. '+(Html $Model['context']['provenance'])+'</p><p><a href="facts.json">Canonical facts</a> | <a href="occurrences.jsonl">Occurrence JSONL</a> | <a href="http.jsonl">HTTP facts and limits JSONL</a></p>'+$jenkinsHtml)
 [void]$index.Append('<h2>Course gates and source context</h2><p>Producer-owned course facts; an intentional failed assertion does not elect artifact or cleanup success.</p><pre>'+(Html (Json-Text $Model['course']))+'</pre></details></main></div></div>')
 Write-New (Join-Path $Root 'index.html') $index.ToString()
 Write-New (Join-Path $Root 'occurrences.jsonl') (($occurrenceLines.ToArray() -join "`n")+"`n")
 Write-New (Join-Path $Root 'http.jsonl') (($httpLines.ToArray() -join "`n")+"`n")
}

function Overview-Projection($Reads,$Occurrence) {
 $overviews=@($Reads|Where-Object{$_['qualified'] -and $_['envelope']['view'] -ceq 'overview'})
 if($overviews.Length -eq 0){return $null}
 $answer=$overviews[$overviews.Length-1]['envelope']['answer']
 if($null -ne $answer -and $null -ne $answer['overview']){
  $activation=$answer['overview']['activation']
  if($null -eq $activation -or $null -eq $activation['binding']){Fail 'overview-activation-binding-missing'}
  Check-Binding $activation['binding'] $Occurrence
  Check-References $activation['externalReferences'] $Occurrence
 }
 return $answer
}
function Check-Model($Model) {
 Keys $Model @('schema','schemaVersion','context','course','tool','jenkinsResult','occurrences')
 if(-not (Is-Token $Model['schema'] 'mega.jenkins-evidence') -or (Number $Model['schemaVersion']) -ne 2){Fail 'unsupported-archived-facts'}
 Check-Context $Model['context'];$seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 foreach($item in (Array-Value $Model['occurrences'])){
  Keys $item @('occurrenceId','testName','testKey','comparisonKey','caseProfile','runnerId','iteration','attemptId','invocationId','externalRun','externalAttempt','executionId','activationId','assertion','fitSharp','process','overview','reads','evidence','http','review','artifactLimits','dossierPath','dossierUrl') @('externalTest')
  if(-not $seen.Add($item['occurrenceId'])){Fail 'duplicate-archived-occurrence'}
  $original=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
  foreach($key in @('occurrenceId','testName','caseProfile','runnerId','iteration','attemptId','invocationId','externalRun','externalAttempt','executionId','activationId','assertion','fitSharp','process')){$original.Add($key,$item[$key])};if($item.ContainsKey('externalTest')){$original.Add('externalTest',$item['externalTest'])};$original.Add('reads',@());$original.Add('evidence',@());Check-Occurrence $original
  if((Name-Key $item['testName']) -cne $item['testKey']){Fail 'archived-name-key-mismatch'}
  $comparison=Comparison-Key $item['testKey'] $item['caseProfile'] $Model['context']
  if($comparison -cne $item['comparisonKey']){Fail 'archived-comparison-key-mismatch'}
  $relative='occurrences/'+$item['occurrenceId']+'/index.html'
  if($item['dossierPath'] -cne $relative -or $item['dossierUrl'] -cne (Artifact-Url $Model['context']['buildUrl'] ('run/'+$Model['context']['runId']+'/'+$relative))){Fail 'foreign-dossier-link'}
  $originalRoot=$null
  foreach($read in (Array-Value $item['reads'])){
   Keys $read @('path','url','sha256','completion','qualified','envelope');Check-Hash $read['sha256'];Check-Completion $read['completion']
   if($read['path'] -cnotmatch ('^occurrences/'+[Regex]::Escape($item['occurrenceId'])+'/sources/read-[0-9]+\.json$') -or $read['url'] -cne (Artifact-Url $Model['context']['buildUrl'] ('run/'+$Model['context']['runId']+'/'+$read['path']))){Fail 'foreign-source-link'}
   if((Check-Envelope $read['envelope'] $item $read['completion'] ([ref]$originalRoot)) -ne $read['qualified']){Fail 'archived-read-qualification-mismatch'}
  }
  $overview=Overview-Projection $item['reads'] $item
  if((Json-Text $overview) -cne (Json-Text $item['overview'])){Fail 'archived-overview-projection-mismatch'}
  $projection=Http-Projection $item['reads'] $item
  if((Json-Text $projection) -cne (Json-Text $item['http'])){Fail 'archived-http-projection-mismatch'}
  $review=Review-Projection $item['reads'] $item $projection['commands']
  if((Json-Text $review) -cne (Json-Text $item['review'])){Fail 'archived-lifecycle-resource-projection-mismatch'}
  foreach($asset in (Array-Value $item['evidence'])){
   Keys $asset @('role','status','path','url','reason','reference')
   if(-not (In-Tokens $asset['status'] @('Available','Unavailable','Pending'))){Fail 'invalid-archived-evidence-standing'}
   if($asset['status'] -ceq 'Available'){
    if($null -eq $item['executionId'] -or $null -eq $item['activationId']){Fail 'evidence-binding-unknown'}
    if($asset['path'] -cnotmatch ('^occurrences/'+[Regex]::Escape($item['occurrenceId'])+'/media/item-[0-9]+\.(jpg|jpeg|png|mp4|json|jsonl|bin)$') -or $asset['url'] -cne (Artifact-Url $Model['context']['buildUrl'] ('run/'+$Model['context']['runId']+'/'+$asset['path']))){Fail 'foreign-media-link'}
    Check-Hash $asset['reference']['sha256'];if($asset['reference']['executionId'] -cne $item['executionId']){Fail 'foreign-media-reference'}
    if($asset['reference'].ContainsKey('command') -and $null -ne $asset['reference']['command']){[void](Command-Key $asset['reference']['command'] $item['executionId'])}
   }elseif($asset['status'] -cnotin @('Unavailable','Pending') -or $null -ne $asset['path'] -or $null -ne $asset['url'] -or $asset['reason'] -isnot [string]){Fail 'invalid-archived-evidence-standing'}
  }
 }
}
function Get-HttpBytes([string]$Url,[long]$Bound) {
 $request=[Net.HttpWebRequest]::Create($Url);$request.AllowAutoRedirect=$false;$request.UseDefaultCredentials=$false;$request.Timeout=10000;$request.ReadWriteTimeout=10000
 $response=$null
 try{
  $response=$request.GetResponse()
  if([int]$response.StatusCode -ne 200 -or $response.ResponseUri.AbsoluteUri -cne $Url){Fail 'direct-get-status-or-uri-mismatch'}
  if($response.ContentLength -gt $Bound){Fail 'direct-get-too-large'}
  $stream=$response.GetResponseStream();$memory=[IO.MemoryStream]::new()
  try{
   $buffer=New-Object byte[] 16384
   while(($count=$stream.Read($buffer,0,$buffer.Length)) -gt 0){if($memory.Length+$count -gt $Bound){Fail 'direct-get-too-large'};$memory.Write($buffer,0,$count)}
   return ,$memory.ToArray()
  }finally{$memory.Dispose();$stream.Dispose()}
 }finally{if($null -ne $response){$response.Dispose()}}
}
function Read-SelectedModel {
 if(-not [string]::IsNullOrEmpty($InputFile)){
  if($BuildUrl -ne '' -or $FactsFile -ne '' -or $Mode -ne 'Query'){Fail 'query-choose-one-public-input-source'}
  $script:QuerySource=[ordered]@{kind='VersionedPublicExportInput';inputFile=[IO.Path]::GetFullPath($InputFile);inputSha256=(Sha $InputFile);links='NotPublished; source paths are relative to the input manifest directory'}
  $model=Report -InspectOnly
  if($ExpectedRunId -ne '' -and -not (Is-Token $model['context']['runId'] $ExpectedRunId)){Fail 'input-run-identity-mismatch'}
  return $model
 }
 if(-not [string]::IsNullOrEmpty($BuildUrl)){
  if(-not [string]::IsNullOrEmpty($FactsFile)){Fail 'choose-build-url-or-facts-file'}
  $base=Build-Uri $BuildUrl;$frontBytes=Get-HttpBytes (Artifact-Url $base 'mega-run.json') 65536
  $front=Parse-Json $Utf8.GetString($frontBytes);Keys $front @('schema','schemaVersion','context','factsPath','factsSha256','indexPath')
  if(-not (Is-Token $front['schema'] 'mega.jenkins-evidence.front') -or (Number $front['schemaVersion']) -ne 1){Fail 'unsupported-front-door'}
  Check-Context $front['context'];Check-Hash $front['factsSha256']
  if($front['context']['buildUrl'] -cne $base -or $front['factsPath'] -cne ('run/'+$front['context']['runId']+'/facts.json') -or $front['indexPath'] -cne ('run/'+$front['context']['runId']+'/index.html')){Fail 'front-door-context-or-path-mismatch'}
  if($ExpectedRunId -ne '' -and $front['context']['runId'] -cne $ExpectedRunId){Fail 'front-door-run-identity-mismatch'}
  $bytes=Get-HttpBytes (Artifact-Url $base $front['factsPath']) $MaxJsonBytes
  $hash=[Security.Cryptography.SHA256]::Create()
  try{$actual=([BitConverter]::ToString($hash.ComputeHash($bytes))).Replace('-','').ToLowerInvariant()}finally{$hash.Dispose()}
  if($actual -cne $front['factsSha256']){Fail 'downloaded-facts-hash-mismatch'}
  $model=Parse-Json $Utf8.GetString($bytes)
  if((Json-Text $model['context']) -cne (Json-Text $front['context'])){Fail 'downloaded-facts-identity-mismatch'}
 }else{
  if([string]::IsNullOrEmpty($FactsFile)){Fail 'facts-file-or-build-url-required'}
  $model=Read-Json $FactsFile
 }
 Check-Model $model
 if($ExpectedRunId -ne '' -and $model['context']['runId'] -cne $ExpectedRunId){Fail 'facts-run-identity-mismatch'}
 return $model
}
function Query($Model) {
 $hasName=$EntryHasName;$hasCodeUnits=$EntryHasCodeUnits
 if($hasName -and $hasCodeUnits){Fail 'choose-one-exact-name-input'}
 $selection=$null
 if($hasCodeUnits){$tag=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal);$tag.Add('encoding','utf16le-base64');$tag.Add('data',$TestNameUtf16Base64);$selection=Text $tag}elseif($hasName){$selection=$TestName}
 if($HttpStatus -ne 0 -and ($HttpStatus -lt 500 -or $Http5xx)){Fail 'choose-exact500-to599-or5xx'}
 $matches=[Collections.Generic.List[object]]::new()
 foreach($occurrence in $Model['occurrences']){
  if($null -ne $selection -and -not (Same-Text $occurrence['testName'] $selection)){continue}
  $responses=[Collections.Generic.List[object]]::new();$unknownEndpoints=[Collections.Generic.List[object]]::new()
  foreach($response in $occurrence['http']['responses']){
   $p=$response['payload'];if($HttpStatus -ne 0 -and $p['status'] -ne $HttpStatus){continue}
   if($Endpoint -ne ''){
    if(-not $p['endpointComplete']){$unknownEndpoints.Add($response);continue}
    if($p['endpoint'] -cne $Endpoint){continue}
   }
   $responses.Add($response)
  }
  $review=[ordered]@{};foreach($key in $occurrence['review'].Keys){$review[$key]=$occurrence['review'][$key]};$review['resourceSeries']=Resource-Pages $occurrence
  $matches.Add([ordered]@{occurrenceId=$occurrence['occurrenceId'];testName=$occurrence['testName'];runnerId=$occurrence['runnerId'];iteration=$occurrence['iteration'];attemptId=$occurrence['attemptId'];executionId=$occurrence['executionId'];activationId=$occurrence['activationId'];assertion=$occurrence['assertion'];dossierPath=$occurrence['dossierPath'];dossierUrl=$occurrence['dossierUrl'];observedMatchingCount=$responses.Count.ToString([Globalization.CultureInfo]::InvariantCulture);responses=$responses.ToArray();unknownEndpointCandidates=$unknownEndpoints.ToArray();collectionStanding=$occurrence['http']['standing'];scope=$occurrence['http']['scope'];windows=$occurrence['http']['windows'];rejections=$occurrence['http']['rejections'];review=$review})
 }
 return [ordered]@{schema='mega.jenkins-evidence.query';schemaVersion=2;context=$Model['context'];source=$QuerySource;course=$Model['course'];selection=[ordered]@{testName=$(if($null -eq $selection){$null}elseif($hasCodeUnits){[ordered]@{encoding='utf16le-base64';data=$TestNameUtf16Base64}}else{$TestName});status=$(if($HttpStatus -eq 0){$null}else{$HttpStatus});http5xx=$Http5xx.IsPresent;endpoint=$(if($Endpoint -eq ''){$null}else{$Endpoint})};matches=$matches.ToArray();zeroMeaning='Only zero retained matching observations in the declared exported scope; never whole-run zero or missing-evidence success'}
}
function Compare-Models($Current,$Prior) {
 $groups=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
 foreach($side in @('prior','current')){
  $model=$Prior;if($side -ceq 'current'){$model=$Current}
  foreach($item in $model['occurrences']){
   if(-not $groups.ContainsKey($item['comparisonKey'])){$groups.Add($item['comparisonKey'],[ordered]@{prior=[Collections.Generic.List[object]]::new();current=[Collections.Generic.List[object]]::new()})}
   $groups[$item['comparisonKey']][$side].Add($item)
  }
 }
 $changes=[Collections.Generic.List[object]]::new()
 foreach($key in @($groups.Keys|Sort-Object)){
  $before=$groups[$key]['prior'].ToArray();$after=$groups[$key]['current'].ToArray()
  $state='MissingOrUnselectedUnknown';$beforeFailed=@($before|Where-Object{$_['assertion']['status'] -ceq 'Failed'}).Length;$afterFailed=@($after|Where-Object{$_['assertion']['status'] -ceq 'Failed'}).Length
  $allKnown=@($before+$after|Where-Object{$_['assertion']['status'] -ceq 'Unknown'}).Length -eq 0
  if($before.Length -gt 0 -and $after.Length -gt 0 -and $before.Length -eq $after.Length -and $allKnown){
   $state='ComparableGroup';if($afterFailed -gt $beforeFailed){$state='NewFailures'}elseif($afterFailed -lt $beforeFailed){$state='ResolvedFailuresWithinSelectedComparableGroup'}
  }
  $priorResources=@($before|ForEach-Object{[ordered]@{occurrenceId=$_['occurrenceId'];summary=(Resource-Summary $_);aroundFailures=$_['review']['aroundFailures']}})
  $currentResources=@($after|ForEach-Object{[ordered]@{occurrenceId=$_['occurrenceId'];summary=(Resource-Summary $_);aroundFailures=$_['review']['aroundFailures']}})
  $priorErrors=@($before|ForEach-Object{$_['assertion']['failures']}|ForEach-Object{Json-Text $_}|Sort-Object)
  $currentErrors=@($after|ForEach-Object{$_['assertion']['failures']}|ForEach-Object{Json-Text $_}|Sort-Object)
  $priorAvailability=@($before|ForEach-Object{$_['evidence']}|ForEach-Object{Json-Text ([ordered]@{role=$_['role'];status=$_['status'];reason=$_['reason']})}|Sort-Object)
  $currentAvailability=@($after|ForEach-Object{$_['evidence']}|ForEach-Object{Json-Text ([ordered]@{role=$_['role'];status=$_['status'];reason=$_['reason']})}|Sort-Object)
  $priorReady=@($before|ForEach-Object{Json-Text (Readiness-Standing $_)}|Sort-Object);$currentReady=@($after|ForEach-Object{Json-Text (Readiness-Standing $_)}|Sort-Object)
  $priorCleanup=@($before|ForEach-Object{Json-Text $_['process']}|Sort-Object);$currentCleanup=@($after|ForEach-Object{Json-Text $_['process']}|Sort-Object)
  $priorMeasures=@($before|ForEach-Object{Measure-Occurrence $_});$currentMeasures=@($after|ForEach-Object{Measure-Occurrence $_});$deltas=[ordered]@{}
  foreach($measure in @('exportedPayloadBytes','commandElapsed')){
   $knownDelta=$before.Length -gt 0 -and $before.Length -eq $after.Length;$priorValue=[decimal]0;$currentValue=[decimal]0;$unit=$(if($measure -ceq 'exportedPayloadBytes'){'byte'}else{'tick100ns'})
   foreach($m in $priorMeasures){if($null -eq $m[$measure]['value']){$knownDelta=$false}else{$priorValue+=[decimal]$m[$measure]['value']}}
   foreach($m in $currentMeasures){if($null -eq $m[$measure]['value']){$knownDelta=$false}else{$currentValue+=[decimal]$m[$measure]['value']}}
   $deltas[$measure]=[ordered]@{standing=$(if($knownDelta){'ObservedSelectedGroupDelta'}else{'Unknown'});unit=$unit;currentMinusPrior=$(if($knownDelta){($currentValue-$priorValue).ToString([Globalization.CultureInfo]::InvariantCulture)}else{$null});scope='Equal selected comparable group cardinality only; no invented attempt pairing or regression threshold'}
  }
  $summary=[ordered]@{comparisonKey=$key;standing=$state;priorOccurrences=$before;currentOccurrences=$after;priorFailed=$beforeFailed.ToString([Globalization.CultureInfo]::InvariantCulture);currentFailed=$afterFailed.ToString([Globalization.CultureInfo]::InvariantCulture);errorSignaturesChanged=((Json-Text $priorErrors) -cne (Json-Text $currentErrors));evidenceAvailabilityChanged=((Json-Text $priorAvailability) -cne (Json-Text $currentAvailability));readinessChanged=((Json-Text $priorReady) -cne (Json-Text $currentReady));cleanupChanged=((Json-Text $priorCleanup) -cne (Json-Text $currentCleanup));priorMeasures=$priorMeasures;currentMeasures=$currentMeasures;deltas=$deltas;priorResources=$priorResources;currentResources=$currentResources;pairing='All occurrences retained; no name-only, ordinal-only or invented attempt pairing; resource observations and gaps do not establish cause'}
  $changes.Add($summary)
 }
 return [ordered]@{schema='mega.jenkins-evidence.compare';schemaVersion=2;priorContext=$Prior['context'];currentContext=$Current['context'];stimulusChanged=($Prior['context']['stimulusId'] -cne $Current['context']['stimulusId']);sourceChanged=($Prior['context']['sourceCommit'] -cne $Current['context']['sourceCommit']);groups=$changes.ToArray();limit='Declared case/oracle/parameter/profile/policy/provenance groups only; missing or unselected occurrences never resolve a failure; source/stimulus differences retained'}
}

try{
 $Mode=$Mode.Substring(0,1).ToUpperInvariant()+$Mode.Substring(1).ToLowerInvariant()
 if(-not (In-Tokens $Mode @('Report','Query','Compare'))){Fail 'unknown-operation'}
 $QuerySource=[ordered]@{kind='ArchivedFacts';factsFile=$FactsFile;buildUrl=$BuildUrl;links='Generated build-qualified artifact references; fetched facts hash-checked when using BuildUrl'}
 $EntryHasName=$PSBoundParameters.ContainsKey('TestName');$EntryHasCodeUnits=$PSBoundParameters.ContainsKey('TestNameUtf16Base64')
 $JsonAssets=Initialize-Json
 switch($Mode){
  'Report' {$result=Report}
  'Query' {$result=Query (Read-SelectedModel)}
  'Compare' {if([string]::IsNullOrEmpty($BaselineFactsFile)){Fail 'baseline-facts-required'};$current=Read-SelectedModel;$prior=Read-Json $BaselineFactsFile;Check-Model $prior;$result=Compare-Models $current $prior}
 }
 if($result -isnot [Collections.IDictionary]){Fail 'missing-operation-result'}
 $operation=[ordered]@{schema='mega.jenkins-evidence.operation';schemaVersion=1;operation=$Mode;status='Completed';result=$result}
 [Console]::OutputEncoding=$Utf8;[Console]::WriteLine((Json-Text $operation));exit 0
}catch{
 [Console]::Error.WriteLine('Jenkins evidence tool refused: '+$_.Exception.Message);exit 2
}
