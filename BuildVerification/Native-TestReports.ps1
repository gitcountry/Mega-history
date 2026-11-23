# Native catalogue export from this invocation's own TRX identities and verified declarations.
# No display-name splitting, result guessing, test execution or change to an acceptance verdict.
function Write-MegaNativeTestReport(
  [xml]$Trx, [string]$BuildFolder, [string]$TrxPath, [string]$ReportPath,
  [string]$RunName, [hashtable]$AssemblyPaths
) {
  $definitionsPath = Join-Path $BuildFolder 'test-definitions.xml'
  [xml]$definitions = [IO.File]::ReadAllText($definitionsPath)
  $declared = [Collections.Generic.Dictionary[string,Xml.XmlElement]]::new([StringComparer]::Ordinal)
  foreach ($suite in $definitions.testsuites.testsuite) {
    foreach ($case in $suite.testcase) {
      $key = [string]$suite.name + "`0" + [string]$case.classname + "`0" + [string]$case.name
      if ($declared.ContainsKey($key)) { throw 'native declaration identity is duplicated' }
      $declared.Add($key, $case)
    }
  }
  $ns = [Xml.XmlNamespaceManager]::new($Trx.NameTable)
  $ns.AddNamespace('t', $Trx.DocumentElement.NamespaceURI)
  $tests = [Collections.Generic.Dictionary[string,Xml.XmlElement]]::new([StringComparer]::Ordinal)
  foreach ($test in $Trx.SelectNodes('/t:TestRun/t:TestDefinitions/t:UnitTest', $ns)) {
    if ($tests.ContainsKey([string]$test.id)) { throw 'TRX testId is duplicated' }
    $tests.Add([string]$test.id, $test)
  }
  $report = [Xml.XmlDocument]::new()
  $top = $report.CreateElement('testsuites'); [void]$report.AppendChild($top)
  $top.SetAttribute('format', 'mega-native-results-v1')
  $top.SetAttribute('scope', 'selected-executions')
  $top.SetAttribute('run', $RunName)
  $top.SetAttribute('sourceVersion', [string]$definitions.testsuites.sourceVersion)
  $top.SetAttribute('trxSha256', (Get-MegaHash $TrxPath))
  $top.SetAttribute('definitionsSha256', (Get-MegaHash $definitionsPath))
  $top.SetAttribute('buildProvenanceSha256', (Get-MegaHash (Join-Path $BuildFolder 'provenance.json')))
  $time = $Trx.SelectSingleNode('/t:TestRun/t:Times', $ns)
  if ($time -and $time.HasAttribute('finish')) { $top.SetAttribute('observedAt', [string]$time.finish) }
  $suites = @{}
  $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
  foreach ($result in $Trx.SelectNodes('/t:TestRun/t:Results/t:UnitTestResult', $ns)) {
    [Xml.XmlElement]$test = $null
    if (-not $tests.TryGetValue([string]$result.testId, [ref]$test)) { throw 'TRX result has no matching testId declaration' }
    $method = $test.SelectSingleNode('t:TestMethod', $ns)
    if (-not $method) { throw 'TRX test has no method identity' }
    $matches = @($AssemblyPaths.Keys | Where-Object {
      [string]::Equals([IO.Path]::GetFullPath([string]$AssemblyPaths[$_]),
        [IO.Path]::GetFullPath([string]$method.codeBase), [StringComparison]::OrdinalIgnoreCase)
    })
    if ($matches.Count -ne 1) { throw 'TRX method does not name one selected assembly output' }
    $assembly = [string]$matches[0]
    $key = $assembly + "`0" + [string]$method.className + "`0" + [string]$method.name
    [Xml.XmlElement]$definition = $null
    if (-not $declared.TryGetValue($key, [ref]$definition)) { throw 'TRX method is not a declaration in this verified build' }
    if (-not $seen.Add($key)) { throw 'more than one TRX result names the same declaration' }
    if (-not $suites.ContainsKey($assembly)) {
      $suite = $report.CreateElement('testsuite'); $suite.SetAttribute('name', $assembly)
      [void]$top.AppendChild($suite); $suites[$assembly] = $suite
    }
    $case = $report.ImportNode($definition, $true)
    $case.SetAttribute('outcome', [string]$result.outcome)
    $case.SetAttribute('testId', [string]$result.testId)
    foreach ($attribute in 'startTime','endTime','duration') {
      if ($result.HasAttribute($attribute)) { $case.SetAttribute($attribute, $result.GetAttribute($attribute)) }
    }
    $message = $result.SelectSingleNode('t:Output/t:ErrorInfo/t:Message', $ns)
    if ($message) { $case.SetAttribute('message', $message.InnerText) }
    [void]$suites[$assembly].AppendChild($case)
  }
  $settings = [Xml.XmlWriterSettings]::new(); $settings.Indent = $true; $settings.Encoding = [Text.UTF8Encoding]::new($false)
  # Publish the qualified file only after the writer closes and the whole file hashes.
  $pending = $ReportPath + '.' + [Guid]::NewGuid().ToString('N')
  try {
    $writer = [Xml.XmlWriter]::Create($pending, $settings)
    try { $report.Save($writer) } finally { $writer.Dispose() }
    $sha256 = Get-MegaHash $pending
    [IO.File]::Move($pending, $ReportPath)
  } catch [IO.IOException], [UnauthorizedAccessException] {
    $reason = $_.Exception.Message
    if ([IO.File]::Exists($pending)) {
      try { [IO.File]::Delete($pending) }
      catch [IO.IOException], [UnauthorizedAccessException] { $reason += ' Temporary output cleanup failed: ' + $_.Exception.Message }
    }
    return [ordered]@{ export = $null; failure = $reason }
  }
  $export = [ordered]@{ path = $ReportPath; sha256 = $sha256; cases = $seen.Count
    trxSha256 = $top.GetAttribute('trxSha256'); definitionsSha256 = $top.GetAttribute('definitionsSha256')
    buildProvenanceSha256 = $top.GetAttribute('buildProvenanceSha256'); sourceVersion = $top.GetAttribute('sourceVersion') }
  return [ordered]@{ export = $export; failure = $null }
}
