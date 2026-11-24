# Data-only catalogue validation and static pages; uses the companion's bounded JSON, HTML and fresh-file primitives.
function Catalogue-Html($Value) { Html (Display-Text $Value) }
function Catalogue-Token($Value,[string[]]$Allowed) { if(-not (In-Tokens $Value $Allowed)){Fail 'unknown-catalogue-value'} }
function Catalogue-Identity($Value) {
 Keys $Value @('home','container','className','member','file')
 foreach($key in @('home','container','className','member','file')){[void](Text $Value[$key] -Nullable)}
}
function Catalogue-LocatedText($Value) {
 Keys $Value @('value','origin','standing','file','firstLine','lastLine')
 [void](Text $Value['value'] -Nullable);[void](Text $Value['file'] -Nullable)
 Catalogue-Token $Value['origin'] @('None','Test','File')
 Catalogue-Token $Value['standing'] @('Present','Missing','Malformed','Unavailable','Ambiguous','Changed')
 [void](Number $Value['firstLine']);[void](Number $Value['lastLine'])
}
function Catalogue-Check($Envelope) {
 Keys $Envelope @('schema','schemaVersion','view','request','entryExit','answer')
 if(-not (Is-Token $Envelope['schema'] 'mega.offline-review') -or (Number $Envelope['schemaVersion']) -ne 2 -or -not (Is-Token $Envelope['view'] 'catalogue')){Fail 'unsupported-catalogue-envelope'}
 $request=$Envelope['request'];Keys $request @('homesFile','home','maximumTests','maximumFiles','maximumBytes')
 [void](Text $request['homesFile']);[void](Text $request['home'] -Nullable)
 [void](Number $request['maximumTests'] 1);[void](Number $request['maximumFiles'] 1)
 if([long](Decimal-Text $request['maximumBytes']) -lt 1){Fail 'invalid-catalogue-byte-bound'}
 $answer=$Envelope['answer'];Keys $answer @('status','reason','document')
 Catalogue-Token $answer['status'] @('Established','Refused','Unavailable','Expired','Cancelled')
 [void](Text $answer['reason'] -Nullable)
 $established=Is-Token $answer['status'] 'Established'
 if((Number $Envelope['entryExit']) -ne $(if($established){0}else{2}) -or ($established -eq ($null -eq $answer['document']))){Fail 'catalogue-envelope-standing-mismatch'}
 if(-not $established){return}
 $doc=$answer['document'];Keys $doc @('homes','tests','findings','inputs') @('authoring')
 if($doc.ContainsKey('authoring')){Catalogue-CheckAuthoring $doc['authoring']}
 $homes=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 foreach($catalogueHome in (Array-Value $doc['homes'])){
  Keys $catalogueHome @('name','inventory','reason');$name=Text $catalogueHome['name'];if(-not $homes.Add($name)){Fail 'duplicate-catalogue-home'}
  Catalogue-Token $catalogueHome['inventory'] @('Definitions','PartialDefinitions','ResultsOnly','Unavailable');[void](Text $catalogueHome['reason'] -Nullable)
 }
 $tests=Array-Value $doc['tests'];if($tests.Length -gt 10000 -or $tests.Length -gt $request['maximumTests']){Fail 'catalogue-viewer-test-bound'}
 foreach($test in $tests){
  Keys $test @('identity','metadata','standing','filters','result');Catalogue-Identity $test['identity']
  if(-not $homes.Contains((Text $test['identity']['home']))){Fail 'undeclared-catalogue-home'}
  $metadata=$test['metadata'];Keys $metadata @('rule','level','scope','source','skeleton','costReason')
  foreach($key in @('rule','level','costReason')){[void](Text $metadata[$key] -Nullable)}
  Catalogue-LocatedText $metadata['scope'];Catalogue-LocatedText $metadata['source'];[void](Flag $metadata['skeleton'])
  Catalogue-Token $test['standing'] @('Established','NoResult','Unmapped','Contradictory','Incomplete');[void](Number $test['filters'] 0 15)
  $result=$test['result'];if($null -eq $result){if($test['standing'] -cne 'NoResult' -and $test['standing'] -cne 'Contradictory'){Fail 'catalogue-result-missing'};continue}
  Keys $result @('run','observedAt','rawOutcome','outcome','message','attemptLabel','nativeTerminal','attempts','evidence','reportedPageElapsedMilliseconds')
  if($null -ne $result['reportedPageElapsedMilliseconds']){
   if($test['standing'] -ceq 'Contradictory'){Fail 'catalogue-page-time-contradictory'}
   [void](Number $result['reportedPageElapsedMilliseconds'] 0 ([int]::MaxValue))
  }
  foreach($key in @('run','rawOutcome','message','attemptLabel')){[void](Text $result[$key] -Nullable)}
  if($null -ne $result['observedAt']){[void](Text $result['observedAt'])}
  Catalogue-Token $result['outcome'] @('None','Pass','Fail','Skip','Skeleton','Flaky','Broken')
  if($test['standing'] -cne 'Established' -and $result['outcome'] -cne 'None'){Fail 'unestablished-catalogue-outcome'}
  foreach($attempt in (Array-Value $result['attempts'])){Keys $attempt @('ordinal','rawOutcome','message');[void](Number $attempt['ordinal'] 1);[void](Text $attempt['rawOutcome']);[void](Text $attempt['message'] -Nullable)}
  if($null -ne $result['nativeTerminal']){Check-Object $result['nativeTerminal']}
  if($null -ne $result['evidence']){
   $e=$result['evidence'];Keys $e @('nativeBinding','externalUri');[void](Text $e['externalUri'] -Nullable)
   if($null -ne $e['nativeBinding']){Keys $e['nativeBinding'] @('root','executionId','activationId');Keys $e['nativeBinding']['root'] @('identity');foreach($key in @('executionId','activationId')){[void](Text $e['nativeBinding'][$key])};[void](Text $e['nativeBinding']['root']['identity'])}
  }
 }
 foreach($finding in (Array-Value $doc['findings'])){
  Keys $finding @('kind','home','test','file','line','message');foreach($key in @('kind','home','file','message')){[void](Text $finding[$key] -Nullable)}
  [void](Number $finding['line']);if($null -ne $finding['test']){Catalogue-Identity $finding['test']}
 }
 foreach($catalogueInput in (Array-Value $doc['inputs'])){
  Keys $catalogueInput @('home','role','path','length','sha256','sourceVersion','observedAt','note')
  foreach($key in @('home','role','path','sourceVersion','observedAt','note')){[void](Text $catalogueInput[$key] -Nullable)}
  if($null -ne $catalogueInput['length']){[void](Decimal-Text $catalogueInput['length'])};if($null -ne $catalogueInput['sha256']){Check-Hash $catalogueInput['sha256']}
 }
}
function Catalogue-CheckAuthoring($Authoring) {
 Keys $Authoring @('dimensionPages','scenarios')
 foreach($page in (Array-Value $Authoring['dimensionPages'])){
  Keys $page @('home','page','file','sourceSha256','reason','rows')
  foreach($key in @('home','page','file')){[void](Text $page[$key])}
  Check-Hash $page['sourceSha256'];[void](Text $page['reason'] -Nullable)
  $rows=Array-Value $page['rows']
  if(($null -ne $page['reason']) -eq ($rows.Length -ne 0)){Fail 'catalogue-case-page-standing-mismatch'}
  $last=0
  foreach($row in $rows){
   Keys $row @('line','dimensions','selection')
   $last=Number $row['line'] ($last+1)
   if($null -ne $row['selection']){Catalogue-Token $row['selection'] @('Selected','NotRun')}
   $names=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
   foreach($dimension in (Array-Value $row['dimensions'])){
    Keys $dimension @('name','value')
    $name=Text $dimension['name']; $value=Text $dimension['value']
    if($name -cnotmatch '^[A-Za-z][A-Za-z0-9_-]{0,63}\z' -or $value.Length -lt 1 -or
       $value.Length -gt 128 -or -not $names.Add($name)){Fail 'invalid-catalogue-dimension'}
   }
   if($names.Count -eq 0){Fail 'catalogue-case-row-has-no-dimensions'}
  }
 }
 foreach($scenario in (Array-Value $Authoring['scenarios'])){
  Keys $scenario @('home','page','file','line','depth','name','inputs','outputs','bodySha256')
  foreach($key in @('home','page','file','name')){[void](Text $scenario[$key])}
  [void](Number $scenario['line'] 1);[void](Number $scenario['depth'] 1)
  foreach($key in @('inputs','outputs')){foreach($parameter in (Array-Value $scenario[$key])){[void](Text $parameter)}}
  Check-Hash $scenario['bodySha256']
 }
}
function Catalogue-PageKey([string]$HomeName,[string]$PageName) {
 return $HomeName.Length.ToString() + ':' + $HomeName + $PageName
}
function Catalogue-DimensionCoverage($Rows) {
 $cells=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
 foreach($row in $Rows){
  $key=if($null -eq $row.rule){'-:'+$row.value}else{$row.rule.Length.ToString()+':'+$row.rule+$row.value}
  if(-not $cells.Contains($key)){
   $cells.Add($key,@{rule=$row.rule;value=$row.value;rows=[Collections.Generic.List[object]]::new()
     selected=0;unknownSelection=0;pages=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
     outcomes=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal);first=0})
  }
  $cell=$cells[$key]
  $cell.rows.Add($row)
  if(Is-Token $row.selection 'Selected'){$cell.selected++}
  if($null -eq $row.selection){$cell.unknownSelection++}
  if(Is-Token $row.selection 'NotRun'){continue}
  if(-not $cell.pages.Add((Catalogue-PageKey $row.home $row.page))){continue}
  if(-not $cell.outcomes.Contains($row.standing)){$cell.outcomes.Add($row.standing,0)}
  $cell.outcomes[$row.standing]++
 }
 $details=[Collections.Generic.List[object]]::new()
 foreach($cell in $cells.Values){
  $cell.first=$details.Count
  $details.AddRange($cell.rows)
 }
 return @{cells=@($cells.Values);rows=$details.ToArray()}
}
function Catalogue-CoveragePages($Cells,[string]$Dimension,[string]$Key,[string]$Stage,[bool]$HasSkeletons) {
 $prefix='coverage-'+$Key
 $pages=[int][Math]::Ceiling($Cells.Length/40.0)
 for($page=1;$page -le $pages;$page++){
  $body=(Page-Start ('Coverage: '+$Dimension))+(Catalogue-Nav)
  $body+='<p><a href="dimension-'+$Key+'-1.html">Case rows</a>'
  if($HasSkeletons){$body+=' &middot; <a href="coverage-unassigned-1.html">Unassigned skeletons</a>'}
  $body+='</p><p>Written and selected counts describe case rows. Outcomes describe distinct FitNesse pages.</p>'
  $body+='<div class="catalogue-scroll" role="region" aria-label="Rule by dimension" tabindex="0"><table class="catalogue-matrix catalogue-coverage"><thead><tr><th scope="col">Rule</th><th scope="col">Dimension value</th><th scope="col">Written rows</th><th scope="col">Selected rows</th><th scope="col">Page outcomes</th></tr></thead><tbody>'
  for($at=($page-1)*40;$at -lt [Math]::Min($page*40,$Cells.Length);$at++){
   $cell=$Cells[$at];$casePage=[int][Math]::Floor($cell.first/40.0)+1
   $selection=if($cell.unknownSelection -eq $cell.rows.Count){'Selection not established'}
     elseif($cell.unknownSelection -ne 0){$cell.selected.ToString()+' selected, '+$cell.unknownSelection+' unknown'}
     else{$cell.selected.ToString()}
   $states=@(foreach($state in $cell.outcomes.Keys){$cell.outcomes[$state].ToString()+' '+(Html $state)})
   $outcome=if($states.Length){$states -join ', '}else{'No eligible page'}
   $ruleLabel=if($null -eq $cell.rule){'[unresolved rule]'}else{Html $cell.rule}
   $body+='<tr><th scope="row">'+$ruleLabel+'</th><td>'+(Html $cell.value)+'</td><td><a href="dimension-'+$Key+'-'+$casePage+'.html#case-'+$cell.first+'">'+$cell.rows.Count+'</a></td><td>'+$selection+'</td><td>'+$outcome+'</td></tr>'
  }
  $body+='</tbody></table></div>'+(Catalogue-AuthoringNav $prefix $page $pages)
  Catalogue-Write $Stage ($prefix+'-'+$page+'.html') ($body+(Catalogue-PageEnd))
 }
}
function Catalogue-AuthoringPages($Authoring,$Tests,[string]$Stage) {
 $links=''
 $lookup=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
 for($i=0;$i -lt $Tests.Length;$i++){
  $test=$Tests[$i];$id=$test['identity']
  $key=Catalogue-PageKey (Text $id['home']) (Text $id['member'])
  $rule=Text $test['metadata']['rule'] -Nullable
  if($lookup.ContainsKey($key)){
   $binding=$lookup[$key];$binding.index=-1;$binding.standing='Conflicting catalogue entries'
   if(-not [StringComparer]::Ordinal.Equals($binding.rule,$rule)){$binding.rule=$null}
  }else{
   $standing=if($test['standing'] -ceq 'Established'){$test['result']['outcome']}else{$test['standing']}
   $lookup.Add($key,@{index=$i;rule=$rule;standing=$standing})
  }
 }
 $dimensions=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
 $withDimensions=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 foreach($page in $Authoring['dimensionPages']){
  $homeName=Text $page['home'];$name=Text $page['page'];$key=Catalogue-PageKey $homeName $name
  $binding=$lookup[$key]
  if($null -eq $binding){$binding=@{index=-1;rule=$null;standing='Unbound page'}}
  if($page['rows'].Length -gt 0){[void]$withDimensions.Add($key)}
  foreach($row in $page['rows']){
   foreach($value in $row['dimensions']){
    $dimension=Text $value['name']
    if(-not $dimensions.Contains($dimension)){$dimensions.Add($dimension,[Collections.Generic.List[object]]::new())}
    $dimensions[$dimension].Add(@{value=(Text $value['value']);home=$homeName;page=$name;line=$row['line'];selection=$row['selection'];test=$binding.index;rule=$binding.rule;standing=$binding.standing})
   }
  }
 }
 $skeletons=@(for($index=0;$index -lt $Tests.Length;$index++){
  $test=$Tests[$index];$id=$test['identity']
  if($test['metadata']['skeleton'] -and -not $withDimensions.Contains((Catalogue-PageKey (Text $id['home']) (Text $id['member'])))){$index}
 })
 if($dimensions.Count -gt 0 -or $skeletons.Length -gt 0){$links+='<h2>Dimensions</h2><ul>'}
 if($skeletons.Length -gt 0){
  Catalogue-Matrix $Tests $skeletons 'Unassigned skeletons' 'coverage-unassigned' $Stage
  $links+='<li><a href="coverage-unassigned-1.html">Unassigned skeletons</a></li>'
 }
 foreach($dimension in $dimensions.Keys){
  $key=Name-Key $dimension; $prefix='dimension-'+$key
  $links+='<li><a href="coverage-'+$key+'-1.html">'+(Html $dimension)+'</a></li>'
  $rows=@($dimensions[$dimension]|Sort-Object -CaseSensitive -Property @{Expression={$_.value}},@{Expression={$_.home}},@{Expression={$_.page}},@{Expression={$_.line}})
  $coverage=Catalogue-DimensionCoverage $rows
  Catalogue-CoveragePages $coverage.cells $dimension $key $Stage ($skeletons.Length -gt 0)
  $rows=$coverage.rows
  $pages=[int][Math]::Ceiling($rows.Length/40.0)
  for($page=1;$page -le $pages;$page++){
   $body=(Page-Start ('Dimension: '+$dimension))+(Catalogue-Nav)
   $body+='<p><a href="coverage-'+$key+'-1.html">Coverage summary</a></p>'
   $body+='<p>Selection describes which case rows were included. The verdict belongs to the FitNesse page.</p>'
   $body+='<div class="catalogue-scroll" role="region" aria-label="Dimension cases" tabindex="0"><table class="catalogue-matrix"><thead><tr><th scope="col">Value</th><th scope="col">Case</th><th scope="col">Slice selection</th><th scope="col">Page result</th></tr></thead><tbody>'
   for($i=($page-1)*40;$i -lt [Math]::Min($page*40,$rows.Length);$i++){
    $row=$rows[$i]
    $label=(Html $row.home)+' &middot; '+(Html $row.page)
    if($row.test -ge 0){$label='<a href="test-'+$row.test.ToString('00000')+'.html">'+$label+'</a>'}
    $selection='Selection not established';$standing=''
    if(Is-Token $row.selection 'NotRun'){$selection='Not Run'}
    else{
     if(Is-Token $row.selection 'Selected'){$selection='Selected'}
     $standing=if($row.test -ge 0){Html (Catalogue-Standing $Tests[$row.test])}else{Html $row.standing}
    }
    $body+='<tr><th scope="row">'+(Html $row.value)+'</th><td id="case-'+$i+'">'+$label+' &middot; row '+$row.line+'</td><td>'+$selection+'</td><td>'+$standing+'</td></tr>'
   }
   $body+='</tbody></table></div>'+(Catalogue-AuthoringNav $prefix $page $pages)
   Catalogue-Write $Stage ($prefix+'-'+$page+'.html') ($body+(Catalogue-PageEnd))
  }
 }
 if($dimensions.Count -gt 0 -or $skeletons.Length -gt 0){$links+='</ul>'}
 $scenarios=$Authoring['scenarios']
 if($scenarios.Length -gt 0){
  $links+='<h2>Scenarios</h2><p><a href="scenarios-1.html">Scenario index</a></p>'
  $pages=[int][Math]::Ceiling($scenarios.Length/40.0)
  for($page=1;$page -le $pages;$page++){
   $body=(Page-Start 'Scenario index')+(Catalogue-Nav)+'<p>Authored definitions by page. See Authoring findings for repeated definitions.</p><ul class="viewer-assets">'
   for($i=($page-1)*40;$i -lt [Math]::Min($page*40,$scenarios.Length);$i++){
    $item=$scenarios[$i]
    $body+='<li><strong>'+(Catalogue-Html $item['name'])+'</strong><p>'+(Catalogue-Html $item['home'])+' &middot; '+(Catalogue-Html $item['page'])+' &middot; depth '+$item['depth']+'</p>'
    $body+='<p>'+(Catalogue-Html $item['file'])+':'+$item['line']+'</p>'
    $body+='<p>Inputs: '+(Html (($item['inputs']|ForEach-Object {Display-Text $_}) -join ', '))+' &middot; Outputs: '+(Html (($item['outputs']|ForEach-Object {Display-Text $_}) -join ', '))+'</p>'
    $body+='<p>Body SHA-256: <code>'+(Html $item['bodySha256'])+'</code></p></li>'
   }
   $body+='</ul>'+(Catalogue-AuthoringNav 'scenarios' $page $pages)
   Catalogue-Write $Stage ('scenarios-'+$page+'.html') ($body+(Catalogue-PageEnd))
  }
 }
 return $links
}
function Catalogue-AuthoringNav([string]$Prefix,[int]$Page,[int]$Pages) {
 $nav='<nav class="viewer-page-nav" aria-label="Pages">'
 if($Page -gt 1){$nav+='<a href="'+$Prefix+'-'+($Page-1)+'.html">Previous</a>'}
 if($Page -lt $Pages){$nav+='<a href="'+$Prefix+'-'+($Page+1)+'.html">Next</a>'}
 return $nav+'</nav>'
}
function Catalogue-Write([string]$Root,[string]$Name,[string]$Body) {
 $script:CataloguePages++;$script:CatalogueBytes+=$Utf8.GetByteCount($Body)
 if($script:CataloguePages -gt 20000 -or $script:CatalogueBytes -gt $MaxJsonBytes){Fail 'catalogue-viewer-output-bound'}
 Write-New (Join-Path $Root $Name) $Body
}
function Catalogue-Nav {
 return '<nav class="viewer-page-nav" aria-label="Catalogue"><a href="index.html">Overview</a><a href="all-1.html">Rule matrix</a><a href="skeleton-1.html">Skeleton</a><a href="unsourced-1.html">Unsourced</a><a href="failing-1.html">Failing</a><a href="multiple-1.html">Multiple levels</a><a href="findings-1.html">Authoring findings</a></nav>'
}
function Catalogue-Label($Test) {
 $i=$Test['identity'];$name=Display-Text $i['member'];if((Text $i['className'] -Nullable)){$name=(Display-Text $i['className'])+'.'+$name};return $name
}
function Catalogue-Standing($Test) {
 if($null -eq $Test['result']){return $Test['standing']}
 if($Test['standing'] -cne 'Established'){return $Test['standing']+' (raw: '+(Display-Text $Test['result']['rawOutcome'])+')'}
 return $Test['result']['outcome']+' (raw: '+(Display-Text $Test['result']['rawOutcome'])+')'
}
function Catalogue-PageEnd { return '</main></div></div></html>' }
function Catalogue-TestPage($Test) {
 $m=$Test['metadata'];$r=$Test['result'];$body=(Page-Start (Catalogue-Label $Test))+(Catalogue-Nav)
 $body+='<p class="viewer-run">Home: '+(Catalogue-Html $Test['identity']['home'])+' &middot; Level: '+(Catalogue-Html $m['level'])+'</p>'
 $body+='<h2>'+ (Html (Catalogue-Standing $Test))+'</h2><p>Rule: '+(Catalogue-Html $m['rule'])+'</p>'
 if($null -ne $r -and $r['outcome'] -ceq 'Broken'){$body+="<p>Broken means the report recorded an error for this test and no failure. A runner or fixture may report a failed check this way. This is the report's classification, not a diagnosis.</p>"}
 if($m['skeleton']){$body+='<p>Declared skeleton; this is independent of the selected execution outcome.</p>'}
 if($null -ne $r){
  $body+='<p>Selected run: '+(Catalogue-Html $r['run'])+' &middot; Observed time: '+(Catalogue-Html $r['observedAt'])+'</p>'
  if($null -ne $r['reportedPageElapsedMilliseconds']){$body+='<p>Reported page time: '+$r['reportedPageElapsedMilliseconds']+' ms</p>'}
  if($null -ne $r['message']){$body+='<pre class="catalogue-message">'+(Catalogue-Html $r['message'])+'</pre>'}
  if($null -ne $r['attemptLabel']){$body+='<p>Native attempt label: '+(Catalogue-Html $r['attemptLabel'])+' (no order inferred).</p>'}
  if($r['attempts'].Length -gt 0){$body+='<h2>Reported attempts</h2><ol>';foreach($a in $r['attempts']){$body+='<li>'+(Catalogue-Html $a['rawOutcome'])+'<pre class="catalogue-message">'+(Catalogue-Html $a['message'])+'</pre></li>'};$body+='</ol>'}
  if($null -ne $r['evidence']){
   $e=$r['evidence'];if($null -ne $e['nativeBinding']){$body+='<h2>Native review reference</h2><p>This pointer does not establish available or qualified artifacts.</p><pre class="catalogue-message">'+(Html (Json-Text $e['nativeBinding']))+'</pre>'}
   if($null -ne $e['externalUri']){
    $uri=$null;$address=Text $e['externalUri'];if([Uri]::TryCreate($address,[UriKind]::Absolute,[ref]$uri) -and $uri.Scheme -cin @('http','https') -and $uri.UserInfo -eq ''){$body+='<p><a rel="noreferrer" href="'+(Html $uri.AbsoluteUri)+'">External evidence pointer</a> (unverified).</p>'}else{$body+='<p>External pointer unavailable: unsupported address.</p>'}
   }
  }
 }
 foreach($key in @('scope','source')){
  $v=$m[$key];$body+='<h2>'+$(if($key -ceq 'scope'){'Scope'}else{'Source'})+'</h2><p>'+(Html $v['standing'])+' &middot; '+(Html $v['origin'])+'</p>'
  if($null -ne $v['value']){$body+='<p>'+(Catalogue-Html $v['value'])+'</p>'}
  if($null -ne $v['file']){
   $body+='<p class="catalogue-location">'+(Catalogue-Html $v['file'])
   if($v['firstLine'] -gt 0){$body+=':'+$v['firstLine']+'&ndash;'+$v['lastLine']}else{$body+=' (marker line not recorded)'}
   $body+='</p>'
  }
 }
 if($null -ne $m['costReason']){$body+='<p>Cost reason: '+(Catalogue-Html $m['costReason'])+'</p>'}
 $body+='<details><summary>Technical details</summary><pre class="catalogue-message">'+(Html (Json-Text $Test))+'</pre></details>'
 return $body+(Catalogue-PageEnd)
}
function Catalogue-Matrix($Tests,[int[]]$Indexes,[string]$Title,[string]$Prefix,[string]$Stage) {
 $rules=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
 $levels=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 foreach($index in $Indexes){$test=$Tests[$index];$rule=Text $test['metadata']['rule'] -Nullable;if($null -eq $rule){$rule='[unresolved rule]'};if(-not $rules.Contains($rule)){$rules.Add($rule,[Collections.Generic.List[int]]::new())};$rules[$rule].Add($index);$level=Text $test['metadata']['level'] -Nullable;if($null -eq $level){$level='[unmapped level]'};[void]$levels.Add($level)}
 $keys=@($rules.Keys);$columns=@($levels|Sort-Object);$pages=[Math]::Max(1,[int][Math]::Ceiling($keys.Length/20.0))
 for($page=1;$page -le $pages;$page++){
  $body=(Page-Start $Title)+(Catalogue-Nav)+'<p>Catalogue entries and page or test results. All matching siblings are retained.</p>'
  $body+='<p>'+ $Indexes.Length+' catalogue entries &middot; '+$keys.Length+' rules &middot; page '+$page+' of '+$pages+'</p>'
  $body+='<p>Cell links open all entries for that rule.</p><div class="catalogue-scroll" role="region" aria-label="Rule by level" tabindex="0"><table class="catalogue-matrix"><caption>Rule by declared level</caption><thead><tr><th scope="col">Rule</th>'
  foreach($level in $columns){$body+='<th scope="col">'+(Html $level)+'</th>'};$body+='</tr></thead><tbody>'
  for($at=($page-1)*20;$at -lt [Math]::Min($page*20,$keys.Length);$at++){
   $rule=$keys[$at];$body+='<tr><th scope="row">'+(Html $rule)+'</th>'
   foreach($level in $columns){
    $body+='<td>';$count=0;$states=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
    foreach($index in $rules[$rule]){$test=$Tests[$index];$actual=Text $test['metadata']['level'] -Nullable;if($null -eq $actual){$actual='[unmapped level]'};if($actual -cne $level){continue};$count++;$state=$test['standing'];if($state -ceq 'Established'){$state=$test['result']['outcome']};if(-not $states.Contains($state)){$states.Add($state,0)};$states[$state]++}
    if($count -gt 0){$label=if($count -eq 1){'test'}else{'tests'};$body+='<a href="rule-'+(Name-Key $rule)+'-1.html">'+$count+' '+$label+'</a><p>'; $parts=@(foreach($state in $states.Keys){$states[$state].ToString()+' '+(Html $state)});$body+=($parts -join '; ')+'</p>'};$body+='</td>'
   };$body+='</tr>'
  }
  $body+='</tbody></table></div><nav class="viewer-page-nav" aria-label="Pages">'
  if($page -gt 1){$body+='<a href="'+$Prefix+'-'+($page-1)+'.html">Previous</a>'};if($page -lt $pages){$body+='<a href="'+$Prefix+'-'+($page+1)+'.html">Next</a>'};$body+='</nav>'
  Catalogue-Write $Stage ($Prefix+'-'+$page+'.html') ($body+(Catalogue-PageEnd))
 }
}
function Catalogue-RulePages($Tests,[string]$Stage) {
 $rules=[Collections.Specialized.OrderedDictionary]::new([StringComparer]::Ordinal)
 for($index=0;$index -lt $Tests.Length;$index++){$rule=Text $Tests[$index]['metadata']['rule'] -Nullable;if($null -eq $rule){$rule='[unresolved rule]'};if(-not $rules.Contains($rule)){$rules.Add($rule,[Collections.Generic.List[int]]::new())};$rules[$rule].Add($index)}
 foreach($rule in $rules.Keys){
  $items=$rules[$rule];$key=Name-Key $rule;$pages=[Math]::Max(1,[int][Math]::Ceiling($items.Count/40.0))
  for($page=1;$page -le $pages;$page++){
   $body=(Page-Start $rule)+(Catalogue-Nav)+'<p>All selected tests for this rule, across homes and levels. Page '+$page+' of '+$pages+'. Each result keeps its own identity and standing.</p><ul class="viewer-assets">'
   for($at=($page-1)*40;$at -lt [Math]::Min($page*40,$items.Count);$at++){$index=$items[$at];$test=$Tests[$index];$body+='<li><a href="test-'+$index.ToString('00000')+'.html">'+(Html (Catalogue-Label $test))+'</a><p>'+(Catalogue-Html $test['identity']['home'])+' &middot; '+(Catalogue-Html $test['metadata']['level'])+' &middot; '+(Html (Catalogue-Standing $test))+'</p></li>'};$body+='</ul><nav class="viewer-page-nav" aria-label="Rule pages">'
   if($page -gt 1){$body+='<a href="rule-'+$key+'-'+($page-1)+'.html">Previous</a>'};if($page -lt $pages){$body+='<a href="rule-'+$key+'-'+($page+1)+'.html">Next</a>'};$body+='</nav>';Catalogue-Write $Stage ('rule-'+$key+'-'+$page+'.html') ($body+(Catalogue-PageEnd))
  }
 }
}
function Catalogue-Report($Envelope,[byte[]]$Captured) {
 Catalogue-Check $Envelope
 if($BuildUrl -ne '' -or $FactsFile -ne '' -or $BaselineFactsFile -ne '' -or $ExpectedRunId -ne ''){Fail 'catalogue-input-does-not-accept-occurrence-context'}
 $out=[IO.Path]::GetFullPath($OutputDirectory);Check-Ordinary $out
 [void][IO.Directory]::CreateDirectory($out)
 $target=Join-Path $out 'catalogue';if(Test-Path -LiteralPath $target){Fail 'catalogue-output-already-exists'}
 $stage=[IO.Path]::GetFullPath((Join-Path $out ('.catalogue-'+[Guid]::NewGuid().ToString('N')+'.stage')))
 [void][IO.Directory]::CreateDirectory($stage)
 $script:CatalogueBytes=$Captured.Length;$script:CataloguePages=0;$primary=$null
 try{
  $body=Page-Start 'Rules and tests'
  $answer=$Envelope['answer'];if($null -eq $answer['document']){$body+='<p>Catalogue unavailable: '+(Html $answer['status'])+'</p>'}
  if($null -ne $answer['reason']){$body+='<p>'+(Catalogue-Html $answer['reason'])+'</p>'}
  if($null -ne $answer['document']){
   $body+=(Catalogue-Nav)
   $doc=$answer['document'];$tests=$doc['tests'];$body+='<p>'+$tests.Length+' tests &middot; '+$doc['homes'].Length+' homes. Selected inventory and reported results; this map does not measure code coverage.</p><h2>Selected homes</h2><ul>'
   foreach($catalogueHome in $doc['homes']){
    $name=Text $catalogueHome['name'];$key=Name-Key $name
    $inventory=switch($catalogueHome['inventory']){'Definitions'{'Definitions found'}'PartialDefinitions'{'Partial definitions'}'ResultsOnly'{'Results only'}'Unavailable'{'Inventory unavailable'}}
    $body+='<li><a href="home-'+$key+'-1.html">'+(Html $name)+'</a>: '+(Html $inventory)
    if($null -ne $catalogueHome['reason']){$body+=' &middot; '+(Catalogue-Html $catalogueHome['reason'])}
    $indexes=@(for($i=0;$i -lt $tests.Length;$i++){if(Same-Text $tests[$i]['identity']['home'] $catalogueHome['name']){$i}})
    $runs=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal);$versions=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach($i in $indexes){if($null -ne $tests[$i]['result'] -and $null -ne $tests[$i]['result']['run']){[void]$runs.Add((Text $tests[$i]['result']['run']))}}
    foreach($source in $doc['inputs']){if((Same-Text $source['home'] $catalogueHome['name']) -and $null -ne $source['sourceVersion']){[void]$versions.Add((Text $source['sourceVersion']))}}
    if($runs.Count -gt 0){$body+='<p>Reported runs: '+(Html (($runs|Sort-Object) -join ', '))+'</p>'};if($versions.Count -gt 0){$body+='<p>Source versions: '+(Html (($versions|Sort-Object) -join ', '))+'</p>'}
    $body+='</li>';Catalogue-Matrix $tests $indexes ('Home: '+$name) ('home-'+$key) $stage
   };$body+='</ul>'
   $all=@(for($i=0;$i -lt $tests.Length;$i++){$i});Catalogue-Matrix $tests $all 'All rules and tests' 'all' $stage
   foreach($filter in @(@('skeleton',1),@('unsourced',2),@('failing',4),@('multiple',8))){$indexes=@(for($i=0;$i -lt $tests.Length;$i++){if(($tests[$i]['filters'] -band $filter[1]) -ne 0){$i}});Catalogue-Matrix $tests $indexes ('Across all homes: '+$filter[0]) $filter[0] $stage}
   for($i=0;$i -lt $tests.Length;$i++){Catalogue-Write $stage ('test-'+$i.ToString('00000')+'.html') (Catalogue-TestPage $tests[$i])}
   Catalogue-RulePages $tests $stage
   if($doc.ContainsKey('authoring')){$body+=Catalogue-AuthoringPages $doc['authoring'] $tests $stage}
   $findings=$doc['findings'];$pages=[Math]::Max(1,[int][Math]::Ceiling($findings.Length/40.0))
   for($page=1;$page -le $pages;$page++){
    $fbody=(Page-Start 'Authoring findings')+(Catalogue-Nav)+'<p>Authoring findings are independent of the test outcome.</p><ol start="'+(($page-1)*40+1)+'">'
    for($i=($page-1)*40;$i -lt [Math]::Min($page*40,$findings.Length);$i++){$f=$findings[$i];$fbody+='<li><strong>'+(Catalogue-Html $f['kind'])+'</strong> &middot; '+(Catalogue-Html $f['home'])+'<p>'+(Catalogue-Html $f['message'])+'</p><p>'+(Catalogue-Html $f['file'])+':'+$f['line']+'</p></li>'};$fbody+='</ol><nav class="viewer-page-nav" aria-label="Finding pages">';if($page -gt 1){$fbody+='<a href="findings-'+($page-1)+'.html">Previous</a>'};if($page -lt $pages){$fbody+='<a href="findings-'+($page+1)+'.html">Next</a>'};$fbody+='</nav>';Catalogue-Write $stage ('findings-'+$page+'.html') ($fbody+(Catalogue-PageEnd))
   }
   $body+='<details><summary>Input provenance and limits</summary><p>These are observations at separate times, not a global snapshot. Native pointers do not qualify artifacts.</p><pre class="catalogue-message">'+(Html (Json-Text $doc['inputs']))+'</pre></details>'
  }
  $body+='<p><a href="catalogue.json">Original public export</a></p>';Catalogue-Write $stage 'index.html' ($body+(Catalogue-PageEnd))
  Write-New (Join-Path $stage 'catalogue.json') ($Utf8.GetString($Captured))
  [IO.File]::Copy((Join-Path $PSScriptRoot 'mega-viewer.css'),(Join-Path $stage 'mega-viewer.css'),$false)
  [IO.Directory]::Move($stage,$target)
  return [ordered]@{generated=$true;kind='Catalogue';humanPath='catalogue/index.html';exportSha256=(Sha (Join-Path $target 'catalogue.json'));status=$answer['status'];pages=$script:CataloguePages}
 }catch{$primary=$_;throw}finally{
  try{
   if(Test-Path -LiteralPath $stage){
    $parent=[IO.Path]::GetDirectoryName($stage);if($parent -cne $out -or [IO.Path]::GetFileName($stage) -cnotmatch '^\.catalogue-[0-9a-f]{32}\.stage$'){Fail 'catalogue-stage-cleanup-refused'}
    Check-Ordinary $stage;[IO.Directory]::Delete($stage,$true)
   }
  }catch{if($null -ne $primary){throw [AggregateException]::new('catalogue report and stage cleanup failed',[Exception[]]@($primary.Exception,$_.Exception))};throw}
 }
}
