# Rehearsal 87 tooling: the Fact identities a compiled test assembly declares (compiler facts, read from metadata in this separate
# short-lived process so nothing stays locked). Prints one JSON object: facts (Namespace.Class.Method), theories, assembly.
# SDK route (round 97): -Paths names each selected assembly's own output; its dependencies resolve from that same folder only.
param([string]$Bin = '', [string[]]$Assemblies = @(), [string[]]$Paths = @())
$ErrorActionPreference = 'Stop'
$Assemblies = @($Assemblies | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$Paths = @($Paths | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
if (-not $Paths.Count) { $Paths = @($Assemblies | ForEach-Object { Join-Path $Bin "$_.dll" }) }
$script:folder = ''
[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve({ param($s, $e)
  $name = (New-Object Reflection.AssemblyName($e.Name)).Name
  $p = Join-Path $script:folder "$name.dll"; if (Test-Path $p) { return [Reflection.Assembly]::ReflectionOnlyLoadFrom($p) }
  return [Reflection.Assembly]::ReflectionOnlyLoad($e.Name) })
$facts = New-Object System.Collections.Generic.List[string]
$theories = New-Object System.Collections.Generic.List[string]
foreach ($path in $Paths) {
  $script:folder = Split-Path $path -Parent
  $asm = [Reflection.Assembly]::ReflectionOnlyLoadFrom($path)
  foreach ($t in $asm.GetTypes()) {
    foreach ($m in $t.GetMethods([Reflection.BindingFlags]'Public, Instance, Static, DeclaredOnly')) {
      foreach ($d in [Reflection.CustomAttributeData]::GetCustomAttributes($m)) {
        $n = $d.AttributeType.FullName
        if ($n -eq 'Xunit.FactAttribute') { $facts.Add("$($t.FullName).$($m.Name)") }
        elseif ($n -eq 'Xunit.TheoryAttribute') { $theories.Add("$($t.FullName).$($m.Name)") }
        elseif ($n -like 'Xunit.*Attribute' -and $d.AttributeType.BaseType -and $d.AttributeType.BaseType.FullName -in 'Xunit.FactAttribute', 'Xunit.TheoryAttribute') { $theories.Add("$($t.FullName).$($m.Name) (derived $n)") }
      }
    }
  }
}
[pscustomobject]@{ facts = @($facts | Sort-Object); theories = @($theories | Sort-Object) } | ConvertTo-Json -Depth 3 -Compress
