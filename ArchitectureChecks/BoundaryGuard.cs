//◆ Checks assembly ownership, received contracts and project boundaries.
//◆ Best-known arts: information hiding; capability boundaries.
//◇ Minimal sufficiency: compiler visibility handles ordinary access; this guard adds cross-assembly fences.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Mega.ArchitectureChecks
{
    //◆ Test roles, one per test arrangement: TestUnit is a unit's test assembly (Assertion.Unit), TestBox a box's
    //◆ (Assertion.Box and Assertion.Pair); each other test role is one reserved arrangement (TestFacility:
    //◆ TestFacilities).
    internal enum Role { SharedPrimitives, Api, Composition, Unit, Entry, TestBox, TestUnit, TestSharedPrimitives, TestCooperationGuarantees, TestProductGoals, TestProviderAssumptions, TestFacility, External, Unknown }

    //◆ One assembly's place in the two governed levels: Box is "<Domain>/<Box>" for box, unit and test roles; Unit
    //◆ names the unit.
    internal sealed class Place
    {
        internal Place(Role role, string box, string unit) { Role = role; Box = box; Unit = unit; }
        internal Role Role { get; }
        internal string Box { get; }
        internal string Unit { get; }
        internal bool IsTest { get { return Role >= Role.TestBox && Role <= Role.TestFacility; } }
        internal bool IsProduction { get { return Role == Role.SharedPrimitives || Role == Role.Api || Role == Role.Composition || Role == Role.Unit || Role == Role.Entry; } }
        public override string ToString() { return Role + (Box == null ? "" : " " + Box) + (Unit == null ? "" : "/" + Unit); }
    }

    //◆ Every fact it uses is derived, never listed: a compilation's identity from its own source paths under the
    //◆ skeleton source root, a referenced assembly's identity from its name (which this guard verified when that
    //◆ assembly was compiled), and the dependency itself from the references the compiler actually received. It holds
    //◆ no box, unit or edge list.
    //◆ It covers only what C# visibility cannot express; privacy, cycles and missing references stay with the compiler.
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BoundaryGuard : DiagnosticAnalyzer
    {
        //◆ The one naming exception: FitNesse loads the fixture by this pinned assembly name.
        private const string PinnedFixtureAssembly = "Mega.Automation.RunnerIntegration";
        private const string GuardAssembly = "Mega.ArchitectureChecks";
        private const string PinnedFixtureFolder = "TestRunnerIntegration/Exposes_FitSharpFixture";

        //◆ Every rule is a hard boundary: NotConfigurable keeps NoWarn, rule sets, editorconfig severities, pragmas and
        //◆ suppression attributes from turning it off. Disabling the guard altogether is refused by
        //◆ Mega.Skeleton.targets.
        private static DiagnosticDescriptor Rule(string id, string title, string format)
        {
            return new DiagnosticDescriptor(id, title, format, "Mega.Boundary", DiagnosticSeverity.Error, isEnabledByDefault: true, customTags: WellKnownDiagnosticTags.NotConfigurable);
        }

        internal static readonly DiagnosticDescriptor Unclassified = Rule("MEGA001", "Compilation is not one skeleton node", "{0}");
        internal static readonly DiagnosticDescriptor ForbiddenReference = Rule("MEGA002", "Reference crosses a governed boundary", "{0} may not reference {1} ({2})");
        internal static readonly DiagnosticDescriptor ConstructionOutsideComposition = Rule("MEGA003", "Construction surface used outside its composer", "{0} is the construction surface of {1}; only {2} may use it, not {3}");
        internal static readonly DiagnosticDescriptor UnitTypeOnBoxSurface = Rule("MEGA004", "Box public surface exposes a unit type", "Public box surface {0} exposes unit type {1}");
        internal static readonly DiagnosticDescriptor SurfacePlacement = Rule("MEGA005", "Public surface or source file outside its role", "{0}");
        internal static readonly DiagnosticDescriptor ForbiddenFriendship = Rule("MEGA006", "Friendship other than the unit's own test assembly", "{0}");
        internal static readonly DiagnosticDescriptor UnreceivedContract = Rule("MEGA007", "Unit uses a Contract it neither receives nor offers", "{0} uses {1}, which {2} neither receives through its UnitFactory nor offers; a unit may use only the Contracts its construction and offer signatures declare");
        internal static readonly DiagnosticDescriptor TestMarker = Rule("MEGA008", "Test file marker disagrees with its arrangement", "{0}");
        internal static readonly DiagnosticDescriptor ExportLeak = Rule("MEGA009", "Unit-test export can carry private authority", "Public {0} in {1} exposes {2}; a unit test's exported helpers offer only box Contracts, Data and closed values to its box's tests");
        internal static readonly DiagnosticDescriptor AssertionReuse = Rule("MEGA010", "Another assertion class used as a helper", "{0} uses {1} from {2}, another assertion class (it declares test methods); a class may use its own helpers, otherwise use Setup, Substitute or TestData");
        internal static readonly DiagnosticDescriptor CommentForm = Rule("MEGA017", "Comment or header outside the shared grammar", "{0} breaks the whole-line comment or role-dependent header grammar");

        //◆ Derived facts, not boundaries: Info results in the compiler's error log, collected by build.ps1. Their ids
        //◆ do not start with MEGA, so the suppression checks (which look for MEGA and AD0001 results) keep treating
        //◆ every MEGA result as a failure.
        private static DiagnosticDescriptor Fact(string id, string title)
        {
            return new DiagnosticDescriptor(id, title, "{0}", "Mega.Facts", DiagnosticSeverity.Info, isEnabledByDefault: true, customTags: WellKnownDiagnosticTags.NotConfigurable);
        }
        internal static readonly DiagnosticDescriptor LinkFact = Fact("LINK001", "Test method subject");
        internal static readonly DiagnosticDescriptor EdgeFact = Fact("EDGE001", "Unit construction edge");

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        {
            get { return ImmutableArray.Create(Unclassified, ForbiddenReference, ConstructionOutsideComposition, UnitTypeOnBoxSurface, SurfacePlacement, ForbiddenFriendship, UnreceivedContract, TestMarker, ExportLeak, AssertionReuse, CommentForm, LinkFact, EdgeFact); }
        }

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(Start);
        }

        private static void Start(CompilationStartAnalysisContext context)
        {
            string root, testRoot;
            context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.MegaSourceRoot", out root);
            context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.MegaTestRoot", out testRoot);
            string problem;
            string toolingRoot;
            context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.MegaToolingRoot", out toolingRoot);
            if (!string.IsNullOrEmpty(toolingRoot) && string.IsNullOrEmpty(root) && string.IsNullOrEmpty(testRoot))
            {
                string fragment;
                context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.TargetFrameworkMonikerAssemblyAttributesPath", out fragment);
                problem = ToolingProblem(context.Compilation, toolingRoot, fragment);
                if (problem != null)
                {
                    context.RegisterCompilationEndAction(end => end.ReportDiagnostic(Diagnostic.Create(Unclassified, Location.None, problem)));
                    return;
                }
                context.RegisterSyntaxTreeAction(tree => { if (IsUnder(tree.Tree, toolingRoot)) CheckCommentForm(tree, HeaderRequirement.Engineering); });
                context.RegisterCompilationEndAction(CheckSpecimenComments);
                return;
            }
            Place self = Identify(context.Compilation, root, testRoot, out problem);
            if (self == null)
            {
                context.RegisterCompilationEndAction(end => end.ReportDiagnostic(Diagnostic.Create(Unclassified, Location.None, problem)));
                return;
            }

            //◆ MEGA017 reads every tree under the two roots, an authored assembly-attribute file included. Only a tree
            //◆ outside them is skipped: Identify admits there only the attribute shape, and build.ps1 admits only the
            //◆ build's own generated fragments, at their exact paths. build.ps1 also refuses a project whose analyzer
            //◆ configs give the compiler other roots; a project-added Target stays with project-file review.
            context.RegisterSyntaxTreeAction(tree => { if (IsUnder(tree.Tree, root) || IsUnder(tree.Tree, testRoot)) CheckCommentForm(tree, HeaderFor(tree.Tree)); });

            var places = new Dictionary<IAssemblySymbol, Place>();
            foreach (IAssemblySymbol referenced in context.Compilation.SourceModule.ReferencedAssemblySymbols) places[referenced] = Classify(referenced.Name);
            context.RegisterCompilationEndAction(end =>
            {
                foreach (KeyValuePair<IAssemblySymbol, Place> pair in places)
                {
                    string reason = Forbidden(self, pair.Value);
                    if (reason != null) end.ReportDiagnostic(Diagnostic.Create(ForbiddenReference, Location.None, end.Compilation.AssemblyName + " (" + self + ")", pair.Key.Name + " (" + pair.Value + ")", reason));
                }
                CheckFriendship(end, self);
            });

            HashSet<INamedTypeSymbol> received = self.Role == Role.Unit ? ReceivedContracts(context.Compilation) : null;
            context.RegisterSyntaxNodeAction(node =>
            {
                CheckConstructionUse(node, self, places);
                if (received != null) CheckReceivedContract(node, self, places, received);
            }, SyntaxKind.IdentifierName, SyntaxKind.GenericName);
            if (self.Role == Role.Composition) context.RegisterSymbolAction(symbol => CheckBoxSurface(symbol, places), SymbolKind.NamedType, SymbolKind.Method, SymbolKind.Property, SymbolKind.Field, SymbolKind.Event);
            if (self.Role == Role.Api || self.Role == Role.Composition) context.RegisterSyntaxTreeAction(tree => CheckFileRole(tree, self, root));
            if (self.Role == Role.Unit)
            {
                context.RegisterSymbolAction(CheckSurfacePlacement, SymbolKind.NamedType);
                context.RegisterCompilationEndAction(end => ReportEdges(end, self, places));
            }
            if (self.IsTest)
            {
                context.RegisterSyntaxTreeAction(tree => CheckMarker(tree, self));
                context.RegisterSymbolAction(symbol => CheckTestMethodPlacement(symbol), SymbolKind.Method);
                context.RegisterSyntaxNodeAction(node => CheckAssertionReuse(node, places), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
                context.RegisterSyntaxNodeAction(node => ReportLinks(node, self, places, testRoot), SyntaxKind.MethodDeclaration);
                context.RegisterSymbolAction(symbol => ReportArtifactLinks(symbol, places, testRoot), SymbolKind.NamedType, SymbolKind.Method, SymbolKind.Property, SymbolKind.Field);
                if (self.Role == Role.TestUnit) context.RegisterSymbolAction(symbol => CheckExport(symbol, places), SymbolKind.NamedType, SymbolKind.Method, SymbolKind.Property, SymbolKind.Field, SymbolKind.Event);
            }
        }

        //◆ Test arrangements: a test file is <Marker>___<Concept>.<ext>; which markers an arrangement may hold is fixed
        //◆ per role. Assertion markers carry a scope; helper markers only a contribution.
        private static readonly string[] AssertionMarkers = { "Assertion.Unit", "Assertion.Box", "Assertion.Pair", "Assertion.Cooperation", "Assertion.Product", "Assertion.Assumption", "Assertion.Tool" };
        private static readonly string[] HelperMarkers = { "Arrangement.Setup", "Arrangement.Substitute", "Arrangement.TestData" };

        private static string[] AllowedAssertionMarkers(Role role)
        {
            switch (role)
            {
                case Role.TestUnit: case Role.TestSharedPrimitives: return new[] { "Assertion.Unit", "Assertion.Tool" };
                case Role.TestBox: return new[] { "Assertion.Box", "Assertion.Pair", "Assertion.Tool" };
                case Role.TestCooperationGuarantees: return new[] { "Assertion.Cooperation", "Assertion.Tool" };
                case Role.TestProductGoals: return new[] { "Assertion.Product", "Assertion.Tool" };
                case Role.TestProviderAssumptions: return new[] { "Assertion.Assumption", "Assertion.Tool" };
                case Role.TestFacility: return new[] { "Assertion.Tool" };
            }
            return new string[0];
        }

        private static string MarkerOf(string path)
        {
            string file = Path.GetFileName(path ?? "");
            int at = file.IndexOf("___", StringComparison.Ordinal);
            return at > 0 ? file.Substring(0, at) : null;
        }

        private static bool IsAssertionFile(SyntaxTree tree) { return AssertionMarkers.Contains(MarkerOf(tree?.FilePath)); }

        private static void CheckMarker(SyntaxTreeAnalysisContext context, Place self)
        {
            if (IsAttributeFragment(context.Tree)) return;
            string marker = MarkerOf(context.Tree.FilePath);
            string file = Path.GetFileName(context.Tree.FilePath ?? "");
            Location at = Location.Create(context.Tree, default(Microsoft.CodeAnalysis.Text.TextSpan));
            if (marker == null || (!HelperMarkers.Contains(marker) && !AllowedAssertionMarkers(self.Role).Contains(marker)))
            {
                context.ReportDiagnostic(Diagnostic.Create(TestMarker, at, file + " in " + self + ": the marker " + (marker ?? "(none)") + " is not one this arrangement holds (" + string.Join(", ", AllowedAssertionMarkers(self.Role).Concat(HelperMarkers)) + ")"));
                return;
            }
            if (marker == "Assertion.Pair")
            {
                string concept = Path.GetFileNameWithoutExtension(file).Substring("Assertion.Pair___".Length);
                if (!IsActionObject(concept) || self.Box.EndsWith("/" + concept, StringComparison.Ordinal))
                    context.ReportDiagnostic(Diagnostic.Create(TestMarker, at, file + " in " + self + ": an Assertion.Pair names the provider box of one used edge, never its own box or a free word"));
            }
        }

        //◆ A test method is [Fact], [Theory] or any Xunit.FactAttribute subclass. Internal: ComponentGuard's OWED001
        //◆ test-scope sentinel reuses this exact resolved identity rather than a second copy
        //◆ (Guide.Rules___SourceAndTests.md OWED001).
        internal static bool IsTestMethod(IMethodSymbol method)
        {
            foreach (AttributeData attribute in method.GetAttributes())
                for (INamedTypeSymbol t = attribute.AttributeClass; t != null; t = t.BaseType)
                    if (t.ToDisplayString() == "Xunit.FactAttribute") return true;
            return false;
        }

        private static void CheckTestMethodPlacement(SymbolAnalysisContext context)
        {
            var method = (IMethodSymbol)context.Symbol;
            if (!IsTestMethod(method)) return;
            foreach (Location location in method.Locations)
                if (location.IsInSource && !IsAssertionFile(location.SourceTree))
                    context.ReportDiagnostic(Diagnostic.Create(TestMarker, location, "Test method " + method.ToDisplayString() + " is declared in " + Path.GetFileName(location.SourceTree.FilePath) + "; test methods are Assertions and live only in assertion-marker files"));
        }

        private static bool DeclaresTestMethods(INamedTypeSymbol type)
        {
            for (INamedTypeSymbol t = type; t != null; t = t.BaseType)
                if (t.GetMembers().OfType<IMethodSymbol>().Any(IsTestMethod)) return true;
            return false;
        }

        //◆ Assertion classes exist for the test framework, never as another class's helper API, even in one
        //◆ compilation.
        private static void CheckAssertionReuse(SyntaxNodeAnalysisContext context, Dictionary<IAssemblySymbol, Place> places)
        {
            ISymbol symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
            INamedTypeSymbol type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
            Place owner;
            if (type == null || type.ContainingAssembly == null) return;
            bool sameAssembly = SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, context.SemanticModel.Compilation.Assembly);
            if (sameAssembly)
            {
                //◆ Non-test lexical helpers belong to the nearest assertion owner; a nested assertion starts another.
                INamedTypeSymbol assertion = context.ContainingSymbol as INamedTypeSymbol ?? context.ContainingSymbol?.ContainingType;
                while (assertion != null && !DeclaresTestMethods(assertion.OriginalDefinition)) assertion = assertion.ContainingType;
                if (SymbolEqualityComparer.Default.Equals(assertion?.OriginalDefinition, type.OriginalDefinition)) return;
            }
            else if (!places.TryGetValue(type.ContainingAssembly, out owner) || !owner.IsTest) return;
            if (DeclaresTestMethods(type.OriginalDefinition))
                context.ReportDiagnostic(Diagnostic.Create(AssertionReuse, context.Node.GetLocation(), context.SemanticModel.Compilation.AssemblyName, type.ToDisplayString(), type.ContainingAssembly.Name));
        }

        //◆ A unit test may export Setup/Substitute/TestData helpers to its own box's tests. Their public signatures are
        //◆ checked recursively: no unit type, no object, Type, reflection, expression, delegate or dynamic, and no type
        //◆ parameter (a generic export lets its caller pick object and carry a private instance out). Assertion classes
        //◆ are not exports (MEGA010).
        private static void CheckExport(SymbolAnalysisContext context, Dictionary<IAssemblySymbol, Place> places)
        {
            ISymbol symbol = context.Symbol;
            if (!IsPubliclyVisible(symbol) || symbol.Locations.Length == 0 || !symbol.Locations.All(l => l.IsInSource)) return;
            INamedTypeSymbol declaring = symbol as INamedTypeSymbol ?? symbol.ContainingType;
            if (declaring != null && DeclaresTestMethods(declaring)) return;
            var type = symbol as INamedTypeSymbol;
            if (type != null && (type.TypeKind == TypeKind.Delegate || type.TypeParameters.Length > 0)) { Leak(context, symbol, type.TypeKind == TypeKind.Delegate ? "a delegate type" : "type parameters"); return; }
            var method = symbol as IMethodSymbol;
            if (method != null && method.TypeParameters.Length > 0) { Leak(context, symbol, "type parameters"); return; }
            foreach (ITypeSymbol exposed in SignatureTypes(symbol))
            {
                //◆ A class's implicit object base is not an exposed object.
                if (type != null && exposed.SpecialType == SpecialType.System_Object) continue;
                string why = LeakOf(exposed, places);
                if (why != null) { Leak(context, symbol, why); return; }
            }
        }

        private static string LeakOf(ITypeSymbol exposed, Dictionary<IAssemblySymbol, Place> places)
        {
            if (exposed.TypeKind == TypeKind.Dynamic) return "dynamic";
            if (exposed.TypeKind == TypeKind.Pointer || TypeArgumentsDeep(exposed).Any(t => t.TypeKind == TypeKind.Pointer)) return "pointer";
            foreach (INamedTypeSymbol part in Parts(exposed))
            {
                string name = part.ToDisplayString();
                if (part.SpecialType == SpecialType.System_Object) return "object";
                if (part.TypeKind == TypeKind.Delegate || name == "System.Delegate" || name == "System.MulticastDelegate") return "delegate " + name;
                string ns = part.ContainingNamespace?.ToDisplayString() ?? "";
                if (name == "System.Type" || ns == "System.Reflection" || ns.StartsWith("System.Reflection.", StringComparison.Ordinal) || ns.StartsWith("System.Linq.Expressions", StringComparison.Ordinal)) return name;
                Place owner;
                if (part.ContainingAssembly != null && places.TryGetValue(part.ContainingAssembly, out owner) && owner.Role == Role.Unit) return "unit type " + name;
                if (part.ContainingAssembly != null && places.TryGetValue(part.ContainingAssembly, out owner) && (owner.Role == Role.Api || owner.Role == Role.SharedPrimitives)) continue;
                if (part.TypeKind == TypeKind.Enum) continue;
                if (new[] { SpecialType.System_Void, SpecialType.System_Boolean, SpecialType.System_Char, SpecialType.System_SByte, SpecialType.System_Byte, SpecialType.System_Int16, SpecialType.System_UInt16, SpecialType.System_Int32, SpecialType.System_UInt32, SpecialType.System_Int64, SpecialType.System_UInt64, SpecialType.System_Decimal, SpecialType.System_Single, SpecialType.System_Double, SpecialType.System_String }.Contains(part.SpecialType)) continue;
                if (ns == "System" && new[] { "DateTime", "DateTimeOffset", "TimeSpan", "Guid" }.Contains(part.Name)) continue;
                if (ns == "System.Threading" && part.Name == "CancellationToken") continue;
                if (ns == "System.Collections.Generic" && new[] { "IEnumerable`1", "IReadOnlyCollection`1", "IReadOnlyList`1", "IReadOnlyDictionary`2", "KeyValuePair`2", "List`1", "Dictionary`2" }.Contains(part.MetadataName)) continue;
                if (ns == "System" && part.OriginalDefinition.MetadataName == "Nullable`1") continue;
                return "unapproved output or signature type " + name;
            }
            foreach (ITypeSymbol argument in TypeArgumentsDeep(exposed)) if (argument.TypeKind == TypeKind.TypeParameter || argument.TypeKind == TypeKind.Dynamic) return "an open or dynamic type argument";
            return null;
        }

        private static IEnumerable<ITypeSymbol> TypeArgumentsDeep(ITypeSymbol type)
        {
            var array = type as IArrayTypeSymbol;
            if (array != null) { foreach (ITypeSymbol t in TypeArgumentsDeep(array.ElementType)) yield return t; yield break; }
            var named = type as INamedTypeSymbol;
            if (named == null) { yield return type; yield break; }
            foreach (ITypeSymbol a in named.TypeArguments) { yield return a; foreach (ITypeSymbol t in TypeArgumentsDeep(a)) yield return t; }
        }

        private static void Leak(SymbolAnalysisContext context, ISymbol symbol, string why)
        {
            context.ReportDiagnostic(Diagnostic.Create(ExportLeak, symbol.Locations.FirstOrDefault() ?? Location.None, symbol.ToDisplayString(), context.Compilation.AssemblyName, why));
        }

        //◆ Derived link facts. For each test method in an assertion file: every production symbol its body names. A
        //◆ nameof operand is a declared subject; any other resolved use is a static use. Neither is execution. A method
        //◆ naming no production symbol is reported unbound (provider, facility and tool checks have external or
        //◆ test-owned subjects).
        private static void ReportLinks(SyntaxNodeAnalysisContext context, Place self, Dictionary<IAssemblySymbol, Place> places, string testRoot)
        {
            var declaration = (MethodDeclarationSyntax)context.Node;
            string marker = MarkerOf(declaration.SyntaxTree.FilePath);
            bool helper = HelperMarkers.Contains(marker);
            if (!IsAssertionFile(declaration.SyntaxTree) && !helper) return;
            IMethodSymbol method = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
            if (method == null || (!helper && !IsTestMethod(method))) return;
            string file = RelativeTo(declaration.SyntaxTree.FilePath, testRoot);
            string head = "test=" + context.SemanticModel.Compilation.AssemblyName + "|file=" + file + "|method=" + method.ContainingType.Name + "." + method.Name + "|contribution=" + (helper ? marker : "assertion");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            SyntaxNode body = (SyntaxNode)declaration.Body ?? declaration.ExpressionBody;
            if (body != null)
            {
                var nameofArguments = new HashSet<SyntaxNode>();
                foreach (InvocationExpressionSyntax call in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    var id = call.Expression as IdentifierNameSyntax;
                    if (id == null || id.Identifier.ValueText != "nameof" || call.ArgumentList.Arguments.Count != 1) continue;
                    ExpressionSyntax argument = call.ArgumentList.Arguments[0].Expression;
                    nameofArguments.Add(argument);
                    SymbolInfo info = context.SemanticModel.GetSymbolInfo(argument, context.CancellationToken);
                    if (info.Symbol != null) Link(context, head, "declared", info.Symbol, places, seen);
                    else foreach (ISymbol candidate in info.CandidateSymbols) Link(context, head, "declared", candidate, places, seen);
                }
                foreach (TypeOfExpressionSyntax expression in body.DescendantNodes().OfType<TypeOfExpressionSyntax>())
                {
                    nameofArguments.Add(expression.Type);
                    Link(context, head, "declared", context.SemanticModel.GetSymbolInfo(expression.Type, context.CancellationToken).Symbol, places, seen);
                }
                foreach (TypeOfExpressionSyntax typeOf in body.DescendantNodes().OfType<TypeOfExpressionSyntax>())
                {
                    //◆ typeof names a declared subject type too: an open generic has no nameof form.
                    nameofArguments.Add(typeOf.Type);
                    Link(context, head, "declared", context.SemanticModel.GetSymbolInfo(typeOf.Type, context.CancellationToken).Symbol, places, seen);
                }
                foreach (SyntaxNode node in body.DescendantNodes().Where(n => n is IdentifierNameSyntax || n is GenericNameSyntax))
                {
                    if (node.AncestorsAndSelf().Any(nameofArguments.Contains)) continue;
                    //◆ A member access counts its member, not its qualifier.
                    if (node.Parent is MemberAccessExpressionSyntax && ((MemberAccessExpressionSyntax)node.Parent).Expression == node) continue;
                    SymbolInfo info = context.SemanticModel.GetSymbolInfo(node, context.CancellationToken);
                    Link(context, head, "static-use", info.Symbol, places, seen);
                }
            }
            if (seen.Count == 0 && !helper) context.ReportDiagnostic(Diagnostic.Create(LinkFact, declaration.Identifier.GetLocation(), head + "|strength=unbound|symbol=|symbolId=|owner=|arrangement=" + self));
        }

        private static void Link(SyntaxNodeAnalysisContext context, string head, string strength, ISymbol symbol, Dictionary<IAssemblySymbol, Place> places, HashSet<string> seen)
        {
            if (symbol == null || symbol.ContainingAssembly == null) return;
            Place owner;
            if (!places.TryGetValue(symbol.ContainingAssembly, out owner) || !owner.IsProduction) return;
            string display = symbol.OriginalDefinition.ToDisplayString();
            if (!seen.Add(strength + " " + display)) return;
            context.ReportDiagnostic(Diagnostic.Create(LinkFact, context.Node.GetLocation(), head + "|strength=" + strength + "|symbol=" + display + "|symbolId=" + symbol.OriginalDefinition.GetDocumentationCommentId() + "|owner=" + symbol.ContainingAssembly.Name + "|arrangement="));
        }

        private static void ReportArtifactLinks(SymbolAnalysisContext context, Dictionary<IAssemblySymbol, Place> places, string testRoot)
        {
            ISymbol subject = context.Symbol;
            Location location = subject.Locations.FirstOrDefault(l => l.IsInSource && HelperMarkers.Contains(MarkerOf(l.SourceTree.FilePath)));
            if (location == null) return;
            string marker = MarkerOf(location.SourceTree.FilePath);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ITypeSymbol signature in SignatureTypes(subject))
                foreach (INamedTypeSymbol part in Parts(signature))
                {
                    Place owner;
                    if (part.ContainingAssembly == null || !places.TryGetValue(part.ContainingAssembly, out owner) || !owner.IsProduction) continue;
                    string id = part.OriginalDefinition.GetDocumentationCommentId();
                    if (!seen.Add(part.ContainingAssembly.Name + " " + id)) continue;
                    string fact = "test=" + context.Compilation.AssemblyName + "|file=" + RelativeTo(location.SourceTree.FilePath, testRoot) + "|method=" + subject.Name + "|contribution=" + marker + "|strength=signature|symbol=" + part.OriginalDefinition.ToDisplayString() + "|symbolId=" + id + "|owner=" + part.ContainingAssembly.Name + "|arrangement=";
                    context.ReportDiagnostic(Diagnostic.Create(LinkFact, location, fact));
                }
        }

        private static string RelativeTo(string path, string root)
        {
            string full = string.IsNullOrEmpty(path) ? "" : Path.GetFullPath(path);
            string normalized = string.IsNullOrEmpty(root) ? null : Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return (normalized != null && full.StartsWith(normalized, StringComparison.OrdinalIgnoreCase) ? full.Substring(normalized.Length) : Path.GetFileName(full)).Replace('\\', '/');
        }

        //◆ Derived edge facts. A unit's UnitFactory signatures declare what it receives (parameters) and offers (out
        //◆ parameters and results). A received interface from another box's API is a designed collaboration with that
        //◆ box (a Pair candidate); it is not an executed call. A Data-only reference produces no edge.
        private static void ReportEdges(CompilationAnalysisContext context, Place self, Dictionary<IAssemblySymbol, Place> places)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (INamedTypeSymbol type in AllTypes(context.Compilation.Assembly.GlobalNamespace))
            {
                if (!type.IsStatic || !InCompositionFile(type) || !IsPubliclyVisible(type)) continue;
                foreach (IMethodSymbol method in type.GetMembers().OfType<IMethodSymbol>().Where(m => m.DeclaredAccessibility == Accessibility.Public))
                {
                    foreach (IParameterSymbol p in method.Parameters) Edge(context, self, p.RefKind == RefKind.Out ? "offers" : "receives", p.Type, places, seen);
                    Edge(context, self, "offers", method.ReturnType, places, seen);
                }
            }
        }

        private static void Edge(CompilationAnalysisContext context, Place self, string kind, ITypeSymbol type, Dictionary<IAssemblySymbol, Place> places, HashSet<string> seen)
        {
            foreach (INamedTypeSymbol part in Parts(type))
            {
                if (part.TypeKind != TypeKind.Interface) continue;
                Place owner;
                string ownerName;
                if (SymbolEqualityComparer.Default.Equals(part.ContainingAssembly, context.Compilation.Assembly)) { owner = self; ownerName = context.Compilation.AssemblyName; }
                else if (part.ContainingAssembly == null || !places.TryGetValue(part.ContainingAssembly, out owner)) continue;
                else ownerName = part.ContainingAssembly.Name;
                if (owner.Role != Role.Api && owner.Role != Role.Unit) continue;
                string scope = owner.Box != self.Box ? "foreign-box" : owner.Role == Role.Api ? "own-box-api" : owner.Unit == self.Unit ? "own-unit" : "sibling-unit";
                string fact = "unit=" + context.Compilation.AssemblyName + "|box=" + self.Box + "|kind=" + kind + "|contract=" + part.OriginalDefinition.ToDisplayString() + "|owner=" + ownerName + "|ownerBox=" + owner.Box + "|scope=" + scope;
                if (seen.Add(fact)) context.ReportDiagnostic(Diagnostic.Create(EdgeFact, Location.None, fact));
            }
        }

        //◆ The Contracts a unit may use originate only in its deliberate public declarations: the interface types of
        //◆ its UnitFactory signatures (what it receives and what it offers) and the Contracts it offers (public
        //◆ interfaces in its Surface.Offered___ files), closed over base interfaces and the interface types in those
        //◆ Contracts' member signatures (operation-supplied callbacks). Private code grants nothing: an internal or
        //◆ nested interface, or an interface an implementation type adds to its base list, is not an input or an offer;
        //◆ such a base-list name is itself checked like any other use.
        private static HashSet<INamedTypeSymbol> ReceivedContracts(Compilation compilation)
        {
            var seeds = new List<ITypeSymbol>();
            foreach (INamedTypeSymbol type in AllTypes(compilation.Assembly.GlobalNamespace))
            {
                if (!IsPubliclyVisible(type)) continue;
                if (type.TypeKind == TypeKind.Interface && InRoleFile(type, "Surface.Offered")) seeds.Add(type);
                if (!type.IsStatic || !InCompositionFile(type)) continue;
                foreach (IMethodSymbol method in type.GetMembers().OfType<IMethodSymbol>())
                {
                    if (method.DeclaredAccessibility != Accessibility.Public) continue;
                    seeds.Add(method.ReturnType);
                    foreach (IParameterSymbol p in method.Parameters) seeds.Add(p.Type);
                }
            }
            var allowed = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var queue = new Queue<INamedTypeSymbol>();
            Action<ITypeSymbol> add = t => { foreach (INamedTypeSymbol part in Parts(t)) if (part.TypeKind == TypeKind.Interface && allowed.Add(part.OriginalDefinition)) queue.Enqueue(part.OriginalDefinition); };
            foreach (ITypeSymbol seed in seeds) add(seed);
            while (queue.Count > 0)
            {
                INamedTypeSymbol contract = queue.Dequeue();
                foreach (INamedTypeSymbol baseContract in contract.AllInterfaces) add(baseContract);
                foreach (ISymbol member in contract.GetMembers())
                {
                    var method = member as IMethodSymbol;
                    if (method != null) { add(method.ReturnType); foreach (IParameterSymbol p in method.Parameters) add(p.Type); }
                    var property = member as IPropertySymbol;
                    if (property != null) add(property.Type);
                    var evt = member as IEventSymbol;
                    if (evt != null) add(evt.Type);
                }
            }
            return allowed;
        }

        //◆ Typed authority: in every production file, a unit names a Mega Contract (box API or sibling unit interface)
        //◆ only if it receives or offers it. Resolved symbols, so casts, is/as, aliases, generic arguments and
        //◆ object-mediated casts are all seen.
        private static void CheckReceivedContract(SyntaxNodeAnalysisContext context, Place self, Dictionary<IAssemblySymbol, Place> places, HashSet<INamedTypeSymbol> received)
        {
            ISymbol symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
            INamedTypeSymbol type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
            if (type == null || type.TypeKind != TypeKind.Interface) return;
            Place owner;
            if (type.ContainingAssembly == null || !places.TryGetValue(type.ContainingAssembly, out owner) || (owner.Role != Role.Unit && owner.Role != Role.Api)) return;
            if (!received.Contains(type.OriginalDefinition))
                context.ReportDiagnostic(Diagnostic.Create(UnreceivedContract, context.Node.GetLocation(), context.SemanticModel.Compilation.AssemblyName, type.ToDisplayString(), self.Box + "/" + self.Unit));
        }

        private static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceOrTypeSymbol container)
        {
            foreach (INamedTypeSymbol type in container.GetTypeMembers()) { yield return type; foreach (INamedTypeSymbol nested in AllTypes(type)) yield return nested; }
            var ns = container as INamespaceSymbol;
            if (ns != null) foreach (INamespaceSymbol child in ns.GetNamespaceMembers()) foreach (INamedTypeSymbol type in AllTypes(child)) yield return type;
        }

        private static bool InCompositionFile(SyntaxTree tree) { return Path.GetFileName(tree?.FilePath ?? "").StartsWith("Wiring.Composition___", StringComparison.Ordinal); }
        private static bool InCompositionFile(ISymbol symbol) { return InRoleFile(symbol, "Wiring.Composition"); }
        private static bool InRoleFile(ISymbol symbol, string role) { return symbol.Locations.Length > 0 && symbol.Locations.All(l => l.IsInSource && Path.GetFileName(l.SourceTree?.FilePath ?? "").StartsWith(role + "___", StringComparison.Ordinal)); }

        //◆ Identity of the compilation being built. Production: every authored source lies in one skeleton node and the
        //◆ assembly name is that node's name. Tests: every authored source lies in one arrangement folder under the
        //◆ test root (never in a subfolder, never under TestData, never in the production tree) and the assembly name
        //◆ is that folder's identity. Anything else fails.
        private static Place Identify(Compilation compilation, string root, string testRoot, out string problem)
        {
            problem = null;
            string name = compilation.AssemblyName ?? "";
            bool test = name.StartsWith("Mega.Tests.", StringComparison.Ordinal);
            string normalizedRoot = string.IsNullOrEmpty(root) ? null : Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            string normalizedTestRoot = string.IsNullOrEmpty(testRoot) ? null : Path.GetFullPath(testRoot).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var nodes = new SortedSet<string>(StringComparer.Ordinal);
            var folders = new SortedSet<string>(StringComparer.Ordinal);
            foreach (SyntaxTree tree in compilation.SyntaxTrees)
            {
                string path = string.IsNullOrEmpty(tree.FilePath) ? "" : Path.GetFullPath(tree.FilePath);
                if (normalizedRoot != null && path.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
                {
                    string node = NodeOf(path.Substring(normalizedRoot.Length).Replace('\\', '/'), Classify(name).Role == Role.Entry);
                    if (node == null) { problem = name + ": " + path + " is not at a governed skeleton path"; return null; }
                    nodes.Add(node);
                }
                else if (normalizedTestRoot != null && path.StartsWith(normalizedTestRoot, StringComparison.OrdinalIgnoreCase))
                {
                    string relative = path.Substring(normalizedTestRoot.Length).Replace('\\', '/');
                    if (!test) { problem = name + ": production compiles test-tree source " + relative; return null; }
                    if (relative.Split('/').Contains("TestData")) { problem = name + ": " + relative + " is test data under TestData/, never compiled"; return null; }
                    folders.Add(relative.Contains("/") ? relative.Substring(0, relative.LastIndexOf('/')) : "");
                }
                else if (!IsAttributeFragment(tree))
                {
                    problem = name + ": source " + path + " lies outside the skeleton source root " + (normalizedRoot ?? "(MegaSourceRoot not provided)") + (test ? " and the test root " + (normalizedTestRoot ?? "(MegaTestRoot not provided)") : "") + " and is not an assembly-attribute fragment";
                    return null;
                }
            }
            if (test)
            {
                if (nodes.Count > 0) { problem = name + ": a test assembly compiles skeleton source " + string.Join(", ", nodes); return null; }
                if (folders.Count != 1) { problem = name + ": test sources must lie in exactly one arrangement folder, found " + (folders.Count == 0 ? "none" : string.Join(", ", folders)); return null; }
                string derived = TestIdentityOf(folders.Min);
                if (derived == null) { problem = name + ": " + folders.Min + " is not a test arrangement folder"; return null; }
                if (!string.Equals(derived, name, StringComparison.Ordinal)) { problem = name + ": the sources in " + folders.Min + " compile only as " + derived; return null; }
                Place tested = Classify(name);
                if (!tested.IsTest) { problem = name + ": not a test arrangement name"; return null; }
                if (tested.Role == Role.TestBox || tested.Role == Role.TestUnit)
                {
                    string folder = normalizedRoot == null ? null : Path.Combine(normalizedRoot, tested.Box.Replace('/', Path.DirectorySeparatorChar));
                    if (folder != null && tested.Role == Role.TestUnit) folder = Path.Combine(folder, tested.Unit);
                    string projectName = tested.Role == Role.TestUnit ? tested.Unit : tested.Box.Substring(tested.Box.LastIndexOf('/') + 1);
                    if (folder == null || !File.Exists(Path.Combine(folder, projectName + ".csproj"))) { problem = name + ": mirrored production owner has no project"; return null; }
                }
                if (tested.Role == Role.TestSharedPrimitives && (normalizedRoot == null || !Directory.Exists(Path.Combine(normalizedRoot, "SharedPrimitives", tested.Unit)))) { problem = name + ": mirrored SharedPrimitives area does not exist"; return null; }
                return tested;
            }
            if (normalizedRoot == null) { problem = name + ": MegaSourceRoot not provided; the guard cannot place this compilation"; return null; }
            if (nodes.Count != 1) { problem = name + ": sources must belong to exactly one skeleton node, found " + (nodes.Count == 0 ? "none" : string.Join(", ", nodes)); return null; }
            string only = nodes.Min;
            if (only != "SharedPrimitives")
            {
                string[] owner = only.Split('/');
                string folder = Path.Combine(normalizedRoot, owner[0], owner[1]);
                bool entry = Classify(name).Role == Role.Entry;
                if (entry)
                {
                    string[] projects = Directory.GetFiles(folder, "*.csproj", SearchOption.AllDirectories);
                    if (projects.Length != 1 || Path.GetFileName(projects[0]) != owner[1] + ".Entry.csproj")
                    { problem = name + ": an entry owner contains only its own <Owner>.Entry.csproj, with no box or unit projects"; return null; }
                }
                else if (Directory.GetFiles(folder, "*.Entry.csproj", SearchOption.TopDirectoryOnly).Length != 0)
                { problem = name + ": an entry owner cannot also contain box or unit projects"; return null; }
            }
            string expected = AssemblyNameOf(only);
            if (!string.Equals(expected, name, StringComparison.Ordinal)) { problem = name + ": the sources of " + only + " compile only as " + expected; return null; }
            Place place = Classify(name);
            if (!place.IsProduction) { problem = name + ": not a production role"; return null; }
            return place;
        }

        //◆ The only production source allowed outside the tree: the build's own fragments (the target-framework
        //◆ attribute and the unit friend), which declare assembly attributes and nothing else. A comment does not
        //◆ qualify a file; its content does. Their attributes are still checked (MEGA006 for friendship).
        private static bool IsAttributeFragment(SyntaxTree tree)
        {
            var unit = tree.GetRoot() as CompilationUnitSyntax;
            return unit != null && unit.Members.Count == 0 && unit.AttributeLists.Count > 0 && unit.AttributeLists.All(list => list.Target != null && list.Target.Identifier.IsKind(SyntaxKind.AssemblyKeyword));
        }

        //◆ The guard's self-check compilation of its own sources, which build.ps1 runs. It compiles as the guard's own
        //◆ assembly, carries neither skeleton root, and holds only sources under the tooling root plus the compiler's
        //◆ one generated target-framework fragment at its exact path. Anything else fails as an unplaced compilation.
        //◆ This placement cannot tell a skeleton project that claims it: build.ps1 refuses that project from the
        //◆ identity of its output and the roots its compiler received.
        private static string ToolingProblem(Compilation compilation, string toolingRoot, string fragment)
        {
            string name = compilation.AssemblyName ?? "";
            if (!string.Equals(name, GuardAssembly, StringComparison.Ordinal)) return name + ": only " + GuardAssembly + " may compile under the tooling root";
            string exactFragment = string.IsNullOrEmpty(fragment) ? null : Path.GetFullPath(fragment);
            foreach (SyntaxTree tree in compilation.SyntaxTrees)
            {
                if (IsUnder(tree, toolingRoot)) continue;
                string path = string.IsNullOrEmpty(tree.FilePath) ? "" : Path.GetFullPath(tree.FilePath);
                if (!string.Equals(path, exactFragment, StringComparison.OrdinalIgnoreCase) || !IsAttributeFragment(tree)) return name + ": source " + path + " lies outside the tooling root " + toolingRoot + " and is not the compiler's generated target-framework fragment";
            }
            return null;
        }

        private static bool IsUnder(SyntaxTree tree, string folder)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(tree.FilePath)) return false;
            return Path.GetFullPath(tree.FilePath).StartsWith(Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static HeaderRequirement HeaderFor(SyntaxTree tree)
        {
            string marker = MarkerOf(tree.FilePath);
            string kind = ComponentGuard.KindForMarker(marker);
            if (kind != "Unknown") return kind == "Value" ? HeaderRequirement.PurposeOnly : HeaderRequirement.Engineering;
            if (AssertionMarkers.Contains(marker)) return HeaderRequirement.Engineering;
            if (HelperMarkers.Contains(marker)) return marker == "Arrangement.TestData" ? HeaderRequirement.PurposeOnly : HeaderRequirement.Engineering;
            return HeaderRequirement.None;
        }

        private static void CheckCommentForm(SyntaxTreeAnalysisContext context, HeaderRequirement header)
        {
            foreach (KeyValuePair<Microsoft.CodeAnalysis.Text.TextSpan, string> violation in CommentGrammar.Violations(context.Tree, header))
                context.ReportDiagnostic(Diagnostic.Create(CommentForm, context.Tree.GetLocation(violation.Key), violation.Value));
        }

        //◆ A specimen is read here, never compiled: its code is test input, and its comments follow the grammar. A
        //◆ specimen's own diagnostics stay outside the compilation, so each violation names its file by path.
        private static void CheckSpecimenComments(CompilationAnalysisContext context)
        {
            foreach (AdditionalText specimen in context.Options.AdditionalFiles)
            {
                Microsoft.CodeAnalysis.Text.SourceText text = specimen.GetText(context.CancellationToken);
                if (text == null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(Unclassified, Location.None, "specimen " + specimen.Path + " could not be read"));
                    continue;
                }
                SyntaxTree tree = CSharpSyntaxTree.ParseText(text, path: specimen.Path, cancellationToken: context.CancellationToken);
                foreach (KeyValuePair<Microsoft.CodeAnalysis.Text.TextSpan, string> violation in CommentGrammar.Violations(tree))
                    context.ReportDiagnostic(Diagnostic.Create(CommentForm, Location.Create(specimen.Path, violation.Key, text.Lines.GetLinePositionSpan(violation.Key)), violation.Value));
            }
        }

        private static string NodeOf(string relative, bool entry)
        {
            string[] parts = relative.Split('/');
            if (parts[0] == "SharedPrimitives") return parts.Length == 3 && IsActionObject(parts[1]) ? "SharedPrimitives" : null;
            if (entry) return parts.Length == 3 && IsActionObject(parts[1]) ? parts[0] + "/" + parts[1] + "/$Entry" : null;
            if (parts.Length == 3 && IsActionObject(parts[1])) return parts[0] + "/" + parts[1] + (parts[2].StartsWith("Wiring.Composition___", StringComparison.Ordinal) ? "/$Composition" : "/$Api");
            if (parts.Length == 4 && IsActionObject(parts[1]) && IsActionObject(parts[2])) return parts[0] + "/" + parts[1] + "/" + parts[2];
            return null;
        }

        private static string AssemblyNameOf(string node)
        {
            if (node == "SharedPrimitives") return "Mega.SharedPrimitives";
            if (node == PinnedFixtureFolder + "/$Entry") return PinnedFixtureAssembly;
            if (node.EndsWith("/$Entry", StringComparison.Ordinal)) return "Mega." + node.Substring(0, node.Length - 7).Replace('/', '.') + ".Entry";
            if (node.EndsWith("/$Api", StringComparison.Ordinal)) return "Mega." + node.Substring(0, node.Length - 5).Replace('/', '.');
            if (node.EndsWith("/$Composition", StringComparison.Ordinal)) return "Mega." + node.Substring(0, node.Length - 13).Replace('/', '.') + ".Composition";
            return "Mega." + node.Replace('/', '.');
        }

        //◆ Each test arrangement folder (relative to the test root) has exactly one identity.
        private static readonly string[] ReservedTestRoots = { "SharedPrimitives", "CooperationGuarantees", "ProductGoals", "ProviderAssumptions", "TestFacilities" };

        private static string TestIdentityOf(string folder)
        {
            string[] parts = folder.Split('/');
            if (parts.Any(p => !IsIdentifier(p))) return null;
            if (parts.Length == 1 && (parts[0] == "CooperationGuarantees" || parts[0] == "ProductGoals")) return "Mega.Tests." + parts[0];
            if (parts.Length == 2 && IsActionObject(parts[1]) && (parts[0] == "SharedPrimitives" || parts[0] == "ProviderAssumptions" || parts[0] == "TestFacilities")) return "Mega.Tests." + parts[0] + "." + parts[1];
            if (ReservedTestRoots.Contains(parts[0])) return null;
            if (parts.Length == 2 && IsActionObject(parts[1])) return "Mega.Tests." + parts[0] + "." + parts[1];
            if (parts.Length == 3 && IsActionObject(parts[1]) && IsActionObject(parts[2])) return "Mega.Tests." + parts[0] + "." + parts[1] + "." + parts[2];
            return null;
        }

        private static bool IsIdentifier(string segment)
        {
            return segment.Length > 0 && (char.IsLetter(segment[0]) || segment[0] == '_') && segment.All(c => char.IsLetterOrDigit(c) || c == '_');
        }

        private static bool IsActionObject(string segment)
        {
            int at = segment.IndexOf('_');
            return at > 0 && at < segment.Length - 1 && segment.IndexOf('_', at + 1) < 0
                && char.IsUpper(segment[0]) && char.IsUpper(segment[at + 1])
                && segment.All(c => char.IsLetterOrDigit(c) || c == '_');
        }

        //◆ Classification is by name alone.
        //◇ A skeleton assembly's name can be trusted: Identify verified it when that assembly was compiled.
        internal static Place Classify(string name)
        {
            if (name == "Mega.SharedPrimitives") return new Place(Role.SharedPrimitives, null, null);
            if (name == PinnedFixtureAssembly) return new Place(Role.Entry, PinnedFixtureFolder, null);
            if (!name.StartsWith("Mega.", StringComparison.Ordinal)) return new Place(Role.External, null, null);
            string[] parts = name.Split('.');
            if (parts[1] == "Tests")
            {
                if (parts.Length < 3) return new Place(Role.Unknown, null, null);
                if (parts.Length == 3 && parts[2] == "CooperationGuarantees") return new Place(Role.TestCooperationGuarantees, null, null);
                if (parts.Length == 3 && parts[2] == "ProductGoals") return new Place(Role.TestProductGoals, null, null);
                if (parts.Length == 4 && parts[2] == "SharedPrimitives" && IsActionObject(parts[3])) return new Place(Role.TestSharedPrimitives, null, parts[3]);
                if (parts.Length == 4 && parts[2] == "ProviderAssumptions" && IsActionObject(parts[3])) return new Place(Role.TestProviderAssumptions, null, parts[3]);
                if (parts.Length == 4 && parts[2] == "TestFacilities" && IsActionObject(parts[3])) return new Place(Role.TestFacility, null, parts[3]);
                if (ReservedTestRoots.Contains(parts[2])) return new Place(Role.Unknown, null, null);
                if (parts.Length == 4 && IsActionObject(parts[3])) return new Place(Role.TestBox, parts[2] + "/" + parts[3], null);
                if (parts.Length == 5 && IsActionObject(parts[3]) && IsActionObject(parts[4])) return new Place(Role.TestUnit, parts[2] + "/" + parts[3], parts[4]);
                return new Place(Role.Unknown, null, null);
            }
            if (parts.Length == 4 && IsActionObject(parts[2]) && parts[3] == "Entry") return new Place(Role.Entry, parts[1] + "/" + parts[2], null);
            if (parts.Length == 3 && IsActionObject(parts[2])) return new Place(Role.Api, parts[1] + "/" + parts[2], null);
            if (parts.Length == 4 && IsActionObject(parts[2]) && parts[3] == "Composition") return new Place(Role.Composition, parts[1] + "/" + parts[2], null);
            if (parts.Length == 4 && IsActionObject(parts[2]) && IsActionObject(parts[3])) return new Place(Role.Unit, parts[1] + "/" + parts[2], parts[3]);
            return new Place(Role.Unknown, null, null);
        }

        //◆ The allowed reference shapes. Which boxes a project uses is declared by its project references; this checks
        //◆ only that no reference crosses a governed boundary: units stay inside their box, tests never feed
        //◆ production, test code stays per box.
        internal static string Forbidden(Place self, Place target)
        {
            if (target.Role == Role.External) return null;
            if (target.Role == Role.Unknown) return "an unclassified Mega assembly";
            if (self.IsProduction && target.IsTest) return "production never depends on test code";
            bool sameBox = self.Box != null && self.Box == target.Box;
            switch (self.Role)
            {
                case Role.SharedPrimitives:
                    return "SharedPrimitives holds product-neutral values only";
                case Role.Api:
                    return target.Role == Role.SharedPrimitives || (target.Role == Role.Api && !sameBox) ? null : "a box API references only SharedPrimitives and other box APIs";
                case Role.Unit:
                    if (target.Role == Role.SharedPrimitives || target.Role == Role.Api) return null;
                    return target.Role == Role.Unit && sameBox ? null : "a unit references only its own box's units, SharedPrimitives and box APIs";
                case Role.Composition:
                    if (target.Role == Role.SharedPrimitives || target.Role == Role.Api) return null;
                    if (target.Role == Role.Unit) return sameBox ? null : "another box's units are reached only through that box's API";
                    return target.Role == Role.Composition && !sameBox ? null : "a box composition references only SharedPrimitives, APIs, its own units and other box compositions";
                case Role.Entry:
                    return target.Role == Role.SharedPrimitives || target.Role == Role.Api || target.Role == Role.Composition ? null : "an entry composes boxes through their APIs and compositions only";
                case Role.TestBox:
                    if (target.Role == Role.SharedPrimitives || target.Role == Role.Api || target.Role == Role.Composition || target.Role == Role.TestFacility) return null;
                    if (target.Role == Role.TestUnit) return sameBox ? null : "no cross-box test fixture imports";
                    return target.Role == Role.Unit ? "a box test uses the public box surface, never unit assemblies" : "not a box test dependency";
                case Role.TestUnit:
                    if (target.Role == Role.SharedPrimitives || target.Role == Role.Api || target.Role == Role.TestFacility) return null;
                    if (target.Role == Role.Unit) return sameBox ? null : "another box's units are reached only through that box's API";
                    if (target.Role == Role.TestUnit) return sameBox ? "test assemblies are not a reuse mechanism between units; a consumer owns its own Substitutes" : "no cross-box test fixture imports";
                    return "a unit test references its box's units, SharedPrimitives, APIs and facilities only";
                case Role.TestSharedPrimitives:
                    return target.Role == Role.SharedPrimitives || target.Role == Role.TestFacility ? null : "a SharedPrimitives test references Mega.SharedPrimitives and facilities only";
                case Role.TestCooperationGuarantees:
                    return target.Role == Role.SharedPrimitives || target.Role == Role.Api || target.Role == Role.Composition || target.Role == Role.TestFacility ? null : "a cooperation test uses public box surfaces and facilities only";
                case Role.TestProductGoals:
                    return target.Role == Role.SharedPrimitives || target.Role == Role.Api || target.Role == Role.Composition || target.Role == Role.Entry || target.Role == Role.TestFacility ? null : "a product test goes through shipping entries and public surfaces only";
                case Role.TestProviderAssumptions:
                    return target.Role == Role.TestFacility ? null : "an external-provider test has no Mega production dependency";
                case Role.TestFacility:
                    return "a facility is neutral: no Mega production or test dependency";
            }
            return "unclassified compilation";
        }

        //◆ Construction surfaces are public static classes. A unit's (MEGA005 keeps it in the Wiring.Composition___
        //◆ file) may be used only by its own box's composition, or by that unit's own unit test. A box's (the <Box>Box
        //◆ factory in its composition) may be used by entries and public-box arrangements in box, cooperation
        //◆ or product tests: production boxes are composed at entry roots, never by another box.
        private static void CheckConstructionUse(SyntaxNodeAnalysisContext context, Place self, Dictionary<IAssemblySymbol, Place> places)
        {
            ISymbol symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
            INamedTypeSymbol type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
            if (type == null || !type.IsStatic || type.DeclaredAccessibility != Accessibility.Public) return;
            string name = context.SemanticModel.Compilation.AssemblyName;
            //◆ A unit's own construction surface, in the same compilation: only the surface's own type may use it.
            if (self.Role == Role.Unit && SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, context.SemanticModel.Compilation.Assembly))
            {
                if (InCompositionFile(type) && !Within(context.ContainingSymbol, type))
                    context.ReportDiagnostic(Diagnostic.Create(ConstructionOutsideComposition, context.Node.GetLocation(), type.ToDisplayString(), "unit " + self.Box + "/" + self.Unit, "the composition of " + self.Box + " (or that unit's own unit test)", Path.GetFileName(context.Node.SyntaxTree.FilePath) + " in " + name));
                return;
            }
            Place owner;
            if (type.ContainingAssembly == null || !places.TryGetValue(type.ContainingAssembly, out owner)) return;
            if (owner.Role == Role.Unit)
            {
                bool allowed = (self.Role == Role.Composition && self.Box == owner.Box) || (self.Role == Role.TestUnit && self.Box == owner.Box && self.Unit == owner.Unit);
                if (!allowed) context.ReportDiagnostic(Diagnostic.Create(ConstructionOutsideComposition, context.Node.GetLocation(), type.ToDisplayString(), "unit " + owner.Box + "/" + owner.Unit, "the composition of " + owner.Box + " (or that unit's own unit test)", name));
            }
            else if (owner.Role == Role.Composition)
            {
                if (self.Role != Role.Entry && self.Role != Role.TestBox && self.Role != Role.TestCooperationGuarantees && self.Role != Role.TestProductGoals) context.ReportDiagnostic(Diagnostic.Create(ConstructionOutsideComposition, context.Node.GetLocation(), type.ToDisplayString(), "box " + owner.Box, "an entry or a public-box test arrangement", name));
            }
        }

        private static bool Within(ISymbol symbol, INamedTypeSymbol owner)
        {
            for (ISymbol current = symbol; current != null; current = current.ContainingSymbol)
                if (SymbolEqualityComparer.Default.Equals(current, owner)) return true;
            return false;
        }

        private static void CheckBoxSurface(SymbolAnalysisContext context, Dictionary<IAssemblySymbol, Place> places)
        {
            ISymbol symbol = context.Symbol;
            if (!IsPubliclyVisible(symbol)) return;
            foreach (ITypeSymbol exposed in SignatureTypes(symbol))
            {
                foreach (INamedTypeSymbol part in Parts(exposed))
                {
                    Place owner;
                    if (part.ContainingAssembly != null && places.TryGetValue(part.ContainingAssembly, out owner) && owner.Role == Role.Unit)
                        context.ReportDiagnostic(Diagnostic.Create(UnitTypeOnBoxSurface, symbol.Locations.FirstOrDefault() ?? Location.None, symbol.ToDisplayString(), part.ToDisplayString()));
                }
            }
        }

        private static bool IsPubliclyVisible(ISymbol symbol)
        {
            for (ISymbol s = symbol; s != null && !(s is INamespaceSymbol); s = s.ContainingSymbol)
            {
                if (s.DeclaredAccessibility != Accessibility.Public && s.DeclaredAccessibility != Accessibility.Protected && s.DeclaredAccessibility != Accessibility.ProtectedOrInternal) return false;
            }
            return !symbol.IsImplicitlyDeclared;
        }

        private static IEnumerable<ITypeSymbol> SignatureTypes(ISymbol symbol)
        {
            var type = symbol as INamedTypeSymbol;
            if (type != null)
            {
                if (type.BaseType != null) yield return type.BaseType;
                foreach (INamedTypeSymbol i in type.Interfaces) yield return i;
                foreach (ITypeParameterSymbol t in type.TypeParameters) foreach (ITypeSymbol c in t.ConstraintTypes) yield return c;
                //◆ A delegate's signature is its implicit Invoke.
                IMethodSymbol invoke = type.DelegateInvokeMethod;
                if (invoke != null) { yield return invoke.ReturnType; foreach (IParameterSymbol p in invoke.Parameters) yield return p.Type; }
                yield break;
            }
            var method = symbol as IMethodSymbol;
            if (method != null)
            {
                //◆ Accessors are covered by their property or event.
                if (method.AssociatedSymbol != null) yield break;
                yield return method.ReturnType;
                foreach (IParameterSymbol p in method.Parameters) yield return p.Type;
                foreach (ITypeParameterSymbol t in method.TypeParameters) foreach (ITypeSymbol c in t.ConstraintTypes) yield return c;
                yield break;
            }
            var property = symbol as IPropertySymbol;
            if (property != null) { yield return property.Type; foreach (IParameterSymbol p in property.Parameters) yield return p.Type; yield break; }
            var field = symbol as IFieldSymbol;
            if (field != null) { yield return field.Type; yield break; }
            var evt = symbol as IEventSymbol;
            if (evt != null) yield return evt.Type;
        }

        private static IEnumerable<INamedTypeSymbol> Parts(ITypeSymbol type)
        {
            var array = type as IArrayTypeSymbol;
            if (array != null) { foreach (INamedTypeSymbol p in Parts(array.ElementType)) yield return p; yield break; }
            var named = type as INamedTypeSymbol;
            if (named == null) yield break;
            yield return named;
            foreach (ITypeSymbol argument in named.TypeArguments) foreach (INamedTypeSymbol p in Parts(argument)) yield return p;
        }

        //◆ A box API compiles only Surface.Offered and Value.Data files, a box composition only Wiring.Composition
        //◆ files. Consumers derive a metadata type's kind from its producer's role (ComponentGuard.Kind); this keeps
        //◆ that premise true whatever the project's Compile items say. Files outside the source root (the generated
        //◆ attribute fragments) are membership's concern (build.ps1).
        private static void CheckFileRole(SyntaxTreeAnalysisContext context, Place self, string root)
        {
            string path = context.Tree.FilePath;
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root) || !Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;
            string file = Path.GetFileName(path);
            int at = file.IndexOf("___", StringComparison.Ordinal);
            string marker = at > 0 ? file.Substring(0, at) : "(none)";
            bool allowed = self.Role == Role.Api ? marker == "Surface.Offered" || marker == "Value.Data" : marker == "Wiring.Composition";
            if (!allowed) context.ReportDiagnostic(Diagnostic.Create(SurfacePlacement, Location.Create(context.Tree, default(Microsoft.CodeAnalysis.Text.TextSpan)), file + " (" + marker + ") is compiled into " + self + "; a box API compiles only Surface.Offered___ and Value.Data___ files and a box composition only Wiring.Composition___ files"));
        }

        //◆ A unit's public surface comes only from its offered roles: Contracts and values from Surface.Offered___ and
        //◆ Value.Data___ files, its one construction surface (a static class) from its Wiring.Composition___ file.
        //◆ Every Component.* type and every Surface.Required port stay internal however the split is wired; no type is
        //◆ exempt.
        private static void CheckSurfacePlacement(SymbolAnalysisContext context)
        {
            var type = (INamedTypeSymbol)context.Symbol;
            if (!IsPubliclyVisible(type)) return;
            foreach (Location location in type.Locations)
            {
                string file = Path.GetFileName(location.SourceTree?.FilePath ?? "");
                string role = file.IndexOf("___", StringComparison.Ordinal) > 0 ? file.Substring(0, file.IndexOf("___", StringComparison.Ordinal)) : file;
                bool allowed = type.IsStatic ? role == "Wiring.Composition" : role == "Surface.Offered" || role == "Value.Data";
                if (!allowed)
                    context.ReportDiagnostic(Diagnostic.Create(SurfacePlacement, location, "Public " + (type.IsStatic ? "static class " : "type ") + type.ToDisplayString() + " is declared in a " + role + " file; a unit makes public only offered surfaces and values (in Surface.Offered___ and Value.Data___ files) and its construction surface (a static class in its Wiring.Composition___ file)"));
            }
        }

        //◆ Friendship: only a unit grants it, exactly once, to its own unit test assembly
        //◆ Mega.Tests.<Domain>.<Box>.<Unit>.
        private static void CheckFriendship(CompilationAnalysisContext context, Place self)
        {
            string name = context.Compilation.AssemblyName;
            int grants = 0;
            foreach (AttributeData attribute in context.Compilation.Assembly.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() != "System.Runtime.CompilerServices.InternalsVisibleToAttribute") continue;
                grants++;
                string friend = attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as string : null;
                string own = self.Role == Role.Unit ? "Mega.Tests." + name.Substring("Mega.".Length) : null;
                if (own == null || friend != own)
                    context.ReportDiagnostic(Diagnostic.Create(ForbiddenFriendship, attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? Location.None,
                        name + " (" + self + ") may not grant internals to " + (friend ?? "(unreadable)") + (own == null ? "; only units grant friendship" : "; its only friend is " + own)));
            }
            if (grants > 1) context.ReportDiagnostic(Diagnostic.Create(ForbiddenFriendship, Location.None, name + " grants friendship " + grants + " times; a unit has exactly one friend"));
        }
    }
}
