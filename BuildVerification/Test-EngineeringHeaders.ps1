#◆ Exercises the actual boundary/component analyzers against isolated header and specimen controls.
#◆ Best-known arts: differential positive/negative controls; isolated compiler inputs.
#◇ Minimal sufficiency: one small compiler harness; no test framework or product process.
param([string]$OutName = 'out-engineering-headers', [string]$Dotnet = $(if ($env:DOTNET_ROOT) { Join-Path $env:DOTNET_ROOT 'dotnet.exe' } else { Join-Path $env:USERPROFILE '.dotnet/dotnet.exe' }))
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
if ($OutName -notmatch '^out-[A-Za-z0-9-]+$') { throw 'Use a fresh out- name without path separators' }
$out = [IO.Path]::GetFullPath((Join-Path $root $OutName))
if (-not $out.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Output escaped the assigned root' }
if (Test-Path -LiteralPath $out) { throw 'Output exists; choose a fresh name' }
[void][IO.Directory]::CreateDirectory($out)
$guardOut = Join-Path $out 'guard'
& $Dotnet build (Join-Path $root 'ArchitectureChecks/ArchitectureChecks.csproj') "-p:MegaOut=$guardOut/" -v:minimal 2>&1 | Tee-Object -FilePath (Join-Path $out 'guard-build.log')
if ($LASTEXITCODE -ne 0) { throw 'Guard build failed' }
$guard = Join-Path $guardOut 'ArchitectureChecks/Mega.ArchitectureChecks.dll'
$sdk = (Get-Content -Raw -LiteralPath (Join-Path $root 'global.json') | ConvertFrom-Json).sdk.version
$roslyn = Join-Path (Split-Path $Dotnet -Parent) "sdk/$sdk/Roslyn/bincore"
$harness = Join-Path $out 'harness'
[void][IO.Directory]::CreateDirectory($harness)
$escape = { param($value) [Security.SecurityElement]::Escape($value) }
$project = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>7.3</LangVersion>
    <ImplicitUsings>disable</ImplicitUsings><Nullable>disable</Nullable><UseSharedCompilation>false</UseSharedCompilation>
    <RestoreSources>$(& $escape (Join-Path $env:USERPROFILE '.nuget/packages'))</RestoreSources><NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="Mega.ArchitectureChecks"><HintPath>$(& $escape $guard)</HintPath></Reference>
    <Reference Include="Microsoft.CodeAnalysis"><HintPath>$(& $escape (Join-Path $roslyn 'Microsoft.CodeAnalysis.dll'))</HintPath></Reference>
    <Reference Include="Microsoft.CodeAnalysis.CSharp"><HintPath>$(& $escape (Join-Path $roslyn 'Microsoft.CodeAnalysis.CSharp.dll'))</HintPath></Reference>
  </ItemGroup>
</Project>
"@
[IO.File]::WriteAllText((Join-Path $harness 'HeaderControls.csproj'), $project)
$source = @'
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Mega.ArchitectureChecks;

internal static class HeaderControls
{
    private const string Purpose = "//◆ Checks one supplied value.\n";
    private const string Arts = "//◆ Best-known arts: pure function; deterministic inputs.\n";
    private const string Minimal = "//◇ Minimal sufficiency: direct calculation; no state owner.\n";
    private const string Header = Purpose + Arts + Minimal;
    private const string Body = "\ninternal static class Probe { internal static int Read() { return 1; } }\n";

    private sealed class Options : AnalyzerConfigOptions
    {
        private readonly Dictionary<string, string> _values;
        internal Options(Dictionary<string, string> values) { _values = values; }
        public override bool TryGetValue(string key, out string value) { return _values.TryGetValue(key, out value); }
    }
    private sealed class Provider : AnalyzerConfigOptionsProvider
    {
        private readonly AnalyzerConfigOptions _global;
        private readonly AnalyzerConfigOptions _empty = new Options(new Dictionary<string, string>());
        internal Provider(Dictionary<string, string> values) { _global = new Options(values); }
        public override AnalyzerConfigOptions GlobalOptions { get { return _global; } }
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) { return _empty; }
        public override AnalyzerConfigOptions GetOptions(AdditionalText text) { return _empty; }
    }
    private sealed class Specimen : AdditionalText
    {
        private readonly string _path, _text;
        internal Specimen(string path, string text) { _path = path; _text = text; }
        public override string Path { get { return _path; } }
        public override SourceText GetText(System.Threading.CancellationToken cancellationToken = default(System.Threading.CancellationToken)) { return SourceText.From(_text); }
    }
    private sealed class Result
    {
        public string Name { get; set; }
        public string[] ExpectedIds { get; set; }
        public string[] ActualIds { get; set; }
        public string[] Messages { get; set; }
        public bool Passed { get; set; }
    }
    private static readonly List<Result> Results = new List<Result>();
    private static string Root;

    private static void Check(string name, string assembly, string relative, string text, bool rejected,
        bool tooling = false, string specimen = null)
    {
        string production = Path.Combine(Root, "ProductionRealization");
        string tests = Path.Combine(Root, "VerificationClaims");
        string tools = Path.Combine(Root, "ArchitectureChecks");
        var values = tooling ? new Dictionary<string, string> { { "build_property.MegaToolingRoot", tools } }
            : new Dictionary<string, string> { { "build_property.MegaSourceRoot", production }, { "build_property.MegaTestRoot", tests } };
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.CSharp7_3), path);
        var compilation = CSharpCompilation.Create(assembly, new[] { tree },
            new[] { MetadataReference.CreateFromFile(@"C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2\mscorlib.dll") },
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var compileErrors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        ImmutableArray<AdditionalText> extras = specimen == null ? ImmutableArray<AdditionalText>.Empty
            : ImmutableArray.Create<AdditionalText>(new Specimen(Path.Combine(Root, "VerificationClaims/TestFacilities/Checks_HeaderRules/TestData/Component.Mechanism___Specimen.cs"), specimen));
        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new BoundaryGuard(), new ComponentGuard());
        var options = new AnalyzerOptions(extras, new Provider(values));
        var errors = compilation.WithAnalyzers(analyzers, options).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult()
            .Where(d => d.Severity == DiagnosticSeverity.Error || d.Id == "AD0001").ToArray();
        string[] expected = rejected ? new[] { "MEGA017" } : new string[0];
        string[] actual = errors.Select(d => d.Id).Distinct().OrderBy(id => id).ToArray();
        Results.Add(new Result { Name = name, ExpectedIds = expected, ActualIds = actual,
            Messages = compileErrors.Concat(errors).Select(d => d.ToString()).ToArray(),
            Passed = compileErrors.Length == 0 && expected.SequenceEqual(actual) });
    }

    private static int Main(string[] args)
    {
        Root = args[0];
        string unit = "ProductionRealization/Area/Owns_Value/Calculates_Value/";
        string assembly = "Mega.Area.Owns_Value.Calculates_Value";
        foreach (string marker in new[] { "Component.Computation", "Component.State", "Component.Protocol", "Component.Lifetime", "Component.Mechanism", "Component.Entry", "Wiring.Composition", "Surface.Offered", "Surface.Required" })
        {
            string body = marker.StartsWith("Surface.", StringComparison.Ordinal) ? "\ninternal interface Probe { }\n" : Body;
            Check("Valid-" + marker, assembly, unit + marker + "___Probe.cs", Header + body, false);
        }
        string file = unit + "Component.Computation___Probe.cs";
        string purpose120 = "//◆ " + new string('x', 116) + "\n";
        string purpose121 = "//◆ " + new string('x', 117) + "\n";
        string indented120 = "    //◇ " + new string('x', 112) + "\n";
        string indented121 = "    //◇ " + new string('x', 113) + "\n";
        Check("HeaderWidth120", assembly, file, purpose120 + Arts + Minimal + Body, false);
        Check("HeaderWidth121", assembly, file, purpose121 + Arts + Minimal + Body, true);
        Check("IndentedCommentWidth120", assembly, file, Header + Body + indented120, false);
        Check("IndentedCommentWidth121", assembly, file, Header + Body + indented121, true);
        Check("PassiveWidth120", assembly, unit + "Value.Data___Probe.cs", purpose120 + "\npublic enum Probe { One }", false);
        Check("PassiveWidth121", assembly, unit + "Value.Data___Probe.cs", purpose121 + "\npublic enum Probe { One }", true);
        Check("ToolingWidth121", "Mega.ArchitectureChecks", "ArchitectureChecks/Probe.cs", purpose121 + Arts + Minimal + Body, true, true);
        Check("InertSpecimenWidth121", "Mega.ArchitectureChecks", "ArchitectureChecks/Probe.cs", Header + Body, true, true, Purpose + Body + indented121);
        Check("MissingEngineering", assembly, file, Purpose + Body, true);
        Check("MissingPurpose", assembly, file, Arts + Minimal + Body, true);
        Check("SwappedFields", assembly, file, Purpose + Minimal + Arts + Body, true);
        Check("EmptyArts", assembly, file, Purpose + "//◆ Best-known arts: \t\n" + Minimal + Body, true);
        Check("EmptyMinimality", assembly, file, Purpose + Arts + "//◇ Minimal sufficiency: \t\n" + Body, true);
        Check("FourthHeaderLine", assembly, file, Header + "//◆ Extra header narration.\n" + Body, true);
        Check("BlankSeparatedDuplicateHeader", assembly, file, Header + "\n" + Arts + Body, true);
        Check("BlankSeparatedExtraHeader", assembly, file, Header + "\n\n//◇ Extra rationale.\n" + Body, true);
        Check("HeaderBlankThenCode", assembly, file, Header + "\n\nusing System;\n" + Body, false);
        Check("MethodCommentAfterCode", assembly, file, Header + "\ninternal static class Probe {\n//◇ The supplied constant keeps this control independent.\ninternal static int Read() { return 1; } }\n", false);
        Check("BlankBetweenFields", assembly, file, Purpose + "\n" + Arts + Minimal + Body, true);
        Check("PassivePurposeOnly", assembly, unit + "Value.Data___Probe.cs", Purpose + "\npublic enum Probe { One }", false);
        Check("PassiveMissingPurpose", assembly, unit + "Value.Data___Probe.cs", "public enum Probe { One }", true);
        Check("PassiveExtraEngineering", assembly, unit + "Value.Data___Probe.cs", Purpose + "\n" + Arts + "\npublic enum Probe { One }", true);
        string facility = "VerificationClaims/TestFacilities/Checks_HeaderRules/";
        foreach (string marker in new[] { "Assertion.Tool", "Arrangement.Setup", "Arrangement.Substitute" })
            Check("Valid-" + marker, "Mega.Tests.TestFacilities.Checks_HeaderRules", facility + marker + "___Probe.cs", Header + Body, false);
        File.WriteAllText(Path.Combine(Root, unit, "Calculates_Value.csproj"), "<Project />");
        File.WriteAllText(Path.Combine(Root, "ProductionRealization/Area/Owns_Value/Owns_Value.csproj"), "<Project />");
        string[,] assertions = {
            { "Assertion.Unit", "Area/Owns_Value/Calculates_Value", "Area.Owns_Value.Calculates_Value" },
            { "Assertion.Box", "Area/Owns_Value", "Area.Owns_Value" },
            { "Assertion.Pair", "Area/Owns_Value", "Area.Owns_Value" },
            { "Assertion.Cooperation", "CooperationGuarantees", "CooperationGuarantees" },
            { "Assertion.Product", "ProductGoals", "ProductGoals" },
            { "Assertion.Assumption", "ProviderAssumptions/Checks_HeaderRules", "ProviderAssumptions.Checks_HeaderRules" }
        };
        for (int i = 0; i < assertions.GetLength(0); i++)
        {
            string concept = assertions[i, 0] == "Assertion.Pair" ? "Offers_Input" : "Probe";
            string testFile = "VerificationClaims/" + assertions[i, 1] + "/" + assertions[i, 0] + "___" + concept + ".cs";
            string testAssembly = "Mega.Tests." + assertions[i, 2];
            Check("Valid-" + assertions[i, 0], testAssembly, testFile, Header + Body, false);
            Check("MissingEngineering-" + assertions[i, 0], testAssembly, testFile, Purpose + Body, true);
        }
        Check("TestDataPurposeOnly", "Mega.Tests.TestFacilities.Checks_HeaderRules", facility + "Arrangement.TestData___Probe.cs", Purpose + Body, false);
        Check("SetupMissingEngineering", "Mega.Tests.TestFacilities.Checks_HeaderRules", facility + "Arrangement.Setup___Probe.cs", Purpose + Body, true);
        Check("ToolingHeader", "Mega.ArchitectureChecks", "ArchitectureChecks/Probe.cs", Header + Body, false, true);
        Check("ToolingMissingEngineering", "Mega.ArchitectureChecks", "ArchitectureChecks/Probe.cs", Purpose + Body, true, true);
        Check("ToolingIgnoresPassiveFilenameExemption", "Mega.ArchitectureChecks", "ArchitectureChecks/Value.Data___Probe.cs", Purpose + Body, true, true);
        Check("InertSpecimenNeedsNoEngineering", "Mega.ArchitectureChecks", "ArchitectureChecks/Probe.cs", Header + Body, false, true, Purpose + Body);
        Check("InertUnmarkedStillRejected", "Mega.ArchitectureChecks", "ArchitectureChecks/Probe.cs", Header + Body, true, true, "// unmarked\n" + Body);
        Check("ExistingBlockCommentRejected", assembly, file, Header + Body + "/* bad */\n", true);
        Check("ExistingXmlCommentRejected", assembly, file, Header + Body + "\n/// <summary>bad</summary>\ninternal class Other { }\n", true);
        Check("ExistingTrailingCommentRejected", assembly, file, Header + "\ninternal class Probe { } //◆ trailing\n", true);
        Check("ExistingUnmarkedCommentRejected", assembly, file, Header + Body + "\n// unmarked\n", true);
        File.WriteAllText(args[1], JsonSerializer.Serialize(Results, new JsonSerializerOptions { WriteIndented = true }));
        foreach (Result result in Results) Console.WriteLine((result.Passed ? "PASS " : "FAIL ") + result.Name);
        Console.WriteLine("Expected=" + Results.Count + " Passed=" + Results.Count(r => r.Passed));
        return Results.All(r => r.Passed) ? 0 : 1;
    }
}
'@
[IO.File]::WriteAllText((Join-Path $harness 'HeaderControls.cs'), $source)
& $Dotnet build (Join-Path $harness 'HeaderControls.csproj') -v:minimal 2>&1 | Tee-Object -FilePath (Join-Path $out 'controls-build.log')
if ($LASTEXITCODE -ne 0) { throw 'Control harness build failed' }
$results = Join-Path $out 'results.json'
& $Dotnet (Join-Path $harness 'bin/Debug/net10.0/HeaderControls.dll') $out $results 2>&1 | Tee-Object -FilePath (Join-Path $out 'controls.log')
$exit = $LASTEXITCODE
if ($exit -ne 0) { throw "Header controls failed; inspect $results" }
$cases = @((Get-Content -Raw -LiteralPath $results | ConvertFrom-Json))
if ($cases.Count -ne 57 -or @($cases | Where-Object {-not $_.Passed}).Count) { throw 'Missing or failed control result' }
Write-Output "PASS $($cases.Count) actual-analyzer controls; $results"
