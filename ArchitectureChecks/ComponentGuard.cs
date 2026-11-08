//◆ Checks component roles and resolved operations against the shared admission catalogue.
//◆ Best-known arts: least authority; closed-world operation admission.
//◇ Minimal sufficiency: one symbol policy covers implicit and explicit calls; no per-file exceptions.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Mega.ArchitectureChecks
{
    //◆ Runs beside BoundaryGuard in every skeleton compilation (same assembly, same attachment and suppression
    //◆ refusal). Its limits are stated in Guide.Rules___SourceAndTests.md: it checks resolved targets and declared
    //◆ shapes, not semantic purity, aliasing, joins or runtime behaviour. Tests share the runtime/declaration
    //◆ restrictions; their arrangement markers and effectful setup remain BoundaryGuard/test-standard concerns.
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class ComponentGuard : DiagnosticAnalyzer
    {
        private const string FrameworkDirectory = @"C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2\";
        //◆ The one admitted collection library, by exact assembly identity; its file bytes are pinned by the targets.
        private const string ImmutableIdentity = "System.Collections.Immutable, Version=1.2.3.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a";

        private static DiagnosticDescriptor Rule(string id, string title) { return new DiagnosticDescriptor(id, title, "{0}", "Mega.Component", DiagnosticSeverity.Error, true, customTags: WellKnownDiagnosticTags.NotConfigurable); }
        internal static readonly DiagnosticDescriptor Marker = Rule("MEGA011", "Production file marker is not in the component catalogue");
        internal static readonly DiagnosticDescriptor Target = Rule("MEGA012", "Target not admitted for this component kind");
        internal static readonly DiagnosticDescriptor Shape = Rule("MEGA013", "Value or constrained-input shape can carry authority");
        internal static readonly DiagnosticDescriptor Escape = Rule("MEGA014", "Scoped memory resource use not admitted");
        internal static readonly DiagnosticDescriptor Partial = Rule("MEGA015", "Partial type has conflicting component kinds");
        internal static readonly DiagnosticDescriptor Capability = Rule("MEGA016", "Capability not received through construction");
        //◆ Derived fact, not a boundary: one per visibly owed member body. Its id does not start with MEGA (see
        //◆ Mega.Skeleton.targets).
        internal static readonly DiagnosticDescriptor Owed = new DiagnosticDescriptor("OWED001", "Owed member body", "{0}", "Mega.Facts", DiagnosticSeverity.Info, true, customTags: WellKnownDiagnosticTags.NotConfigurable);

        //◆ The one marker catalogue (Guide.Rules___SourceAndTests.md). Each marker names one kind;
        //◆ checks below use the kind.
        private static readonly Dictionary<string, string> KindOfMarker = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Component.Computation", "Computation" }, { "Component.State", "State" }, { "Component.Protocol", "Protocol" },
            { "Component.Lifetime", "Lifetime" }, { "Component.Mechanism", "Mechanism" }, { "Component.Entry", "Entry" },
            { "Surface.Offered", "Offered" }, { "Surface.Required", "Required" }, { "Value.Data", "Value" }, { "Wiring.Composition", "Composition" }
        };

        internal static string KindForMarker(string marker)
        {
            string kind;
            return marker != null && KindOfMarker.TryGetValue(marker, out kind) ? kind : "Unknown";
        }

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get { return ImmutableArray.Create(Marker, Target, Shape, Escape, Partial, Capability, Owed); } }

        private static readonly ConditionalWeakTable<IAssemblySymbol, object> TrustedCorlib = new ConditionalWeakTable<IAssemblySymbol, object>();
        private static readonly ConditionalWeakTable<IAssemblySymbol, object> TrustedFrameworkAssembly = new ConditionalWeakTable<IAssemblySymbol, object>();

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                string root;
                start.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.MegaSourceRoot", out root);
                //◇ Returning silently is safe: BoundaryGuard reports an unplaced compilation (MEGA001).
                if (string.IsNullOrEmpty(root)) return;
                string sourceRoot = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                string testRoot;
                start.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.MegaTestRoot", out testRoot);
                testRoot = string.IsNullOrEmpty(testRoot) ? null : Path.GetFullPath(testRoot).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                var corlib = start.Compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
                var corlibReference = corlib == null ? null : start.Compilation.GetMetadataReference(corlib) as PortableExecutableReference;
                if (corlib != null) { TrustedCorlib.Remove(corlib); if (corlibReference != null && corlibReference.FilePath != null && Path.GetFullPath(corlibReference.FilePath).StartsWith(FrameworkDirectory, StringComparison.OrdinalIgnoreCase)) TrustedCorlib.Add(corlib, corlib); }
                //◆ The same pinned targeting-pack anchor for every framework reference (System.dll and the rest, not
                //◆ only corlib), so the shared ambient/activation families are recognised by resolved assembly and
                //◆ file, never by a type name.
                foreach (var reference in start.Compilation.References.OfType<PortableExecutableReference>())
                {
                    var assembly = start.Compilation.GetAssemblyOrModuleSymbol(reference) as IAssemblySymbol;
                    if (assembly == null) continue;
                    TrustedFrameworkAssembly.Remove(assembly);
                    if (reference.FilePath != null && Path.GetFullPath(reference.FilePath).StartsWith(FrameworkDirectory, StringComparison.OrdinalIgnoreCase)) TrustedFrameworkAssembly.Add(assembly, assembly);
                }
                bool sharedPrimitives = start.Compilation.AssemblyName == "Mega.SharedPrimitives";
                var scope = new Scope(sourceRoot, testRoot, sharedPrimitives);
                start.RegisterSyntaxTreeAction(c => scope.CheckMarker(c));
                start.RegisterSyntaxTreeAction(c => scope.CheckNativeSyntax(c));
                start.RegisterSymbolAction(c => scope.CheckType(c), SymbolKind.NamedType);
                start.RegisterSymbolAction(c => scope.CheckMember(c), SymbolKind.Method, SymbolKind.Field, SymbolKind.Property);
                start.RegisterOperationAction(c => scope.CheckOperation(c), OperationKind.Invocation, OperationKind.ObjectCreation, OperationKind.PropertyReference, OperationKind.FieldReference, OperationKind.Conversion, OperationKind.Binary, OperationKind.Unary, OperationKind.Increment, OperationKind.SimpleAssignment, OperationKind.CompoundAssignment, OperationKind.DynamicInvocation, OperationKind.DynamicMemberReference, OperationKind.DynamicObjectCreation, OperationKind.DelegateCreation, OperationKind.Await, OperationKind.EventAssignment, OperationKind.Lock, OperationKind.TypeParameterObjectCreation, OperationKind.MethodReference, OperationKind.Using, OperationKind.IsType, OperationKind.DeclarationPattern, OperationKind.DeconstructionAssignment, OperationKind.VariableDeclarator, OperationKind.Return);
                start.RegisterSyntaxNodeAction(c => scope.CheckResourceReference(c), SyntaxKind.IdentifierName);
                start.RegisterSyntaxNodeAction(c => scope.CheckLocal(c), SyntaxKind.VariableDeclarator);
                start.RegisterSyntaxNodeAction(c => scope.CheckImplicit(c), SyntaxKind.ForEachStatement, SyntaxKind.ForEachVariableStatement, SyntaxKind.SimpleAssignmentExpression);
            });
        }

        private sealed class Scope
        {
            private readonly string root;
            private readonly string testRoot;
            private readonly bool sharedPrimitives;
            internal Scope(string root, string testRoot, bool sharedPrimitives) { this.root = root; this.testRoot = testRoot; this.sharedPrimitives = sharedPrimitives; }

            private bool InScope(SyntaxTree tree) { return tree != null && !string.IsNullOrEmpty(tree.FilePath) && Path.GetFullPath(tree.FilePath).StartsWith(root, StringComparison.OrdinalIgnoreCase); }
            private bool InTests(SyntaxTree tree) { return testRoot != null && tree != null && !string.IsNullOrEmpty(tree.FilePath) && Path.GetFullPath(tree.FilePath).StartsWith(testRoot, StringComparison.OrdinalIgnoreCase); }
            private bool Governed(SyntaxTree tree) { return InScope(tree) || InTests(tree); }
            private bool NativeOwner(SyntaxTree tree) { return InScope(tree) ? KindOf(tree) == "Mechanism" : InTests(tree) && MarkerOf(tree) == "Arrangement.Setup"; }
            private static string MarkerOf(SyntaxTree tree) { string file = Path.GetFileName(tree.FilePath ?? ""); int at = file.IndexOf("___", StringComparison.Ordinal); return at < 0 ? null : file.Substring(0, at); }
            internal static string KindOf(SyntaxTree tree) { return KindForMarker(MarkerOf(tree)); }

            internal void CheckMarker(SyntaxTreeAnalysisContext c)
            {
                if (!InScope(c.Tree)) return;
                string kind = KindOf(c.Tree);
                var at = Location.Create(c.Tree, default(Microsoft.CodeAnalysis.Text.TextSpan));
                if (kind == "Unknown") c.ReportDiagnostic(Diagnostic.Create(Marker, at, Path.GetFileName(c.Tree.FilePath) + ": the marker " + (MarkerOf(c.Tree) ?? "(none)") + " is not one of " + string.Join(", ", KindOfMarker.Keys)));
                else if (sharedPrimitives && kind != "Computation" && kind != "Value") c.ReportDiagnostic(Diagnostic.Create(Marker, at, Path.GetFileName(c.Tree.FilePath) + ": SharedPrimitives holds only Component.Computation and Value.Data declarations"));
            }

            //◆ One native-form placement rule, including safe declarations in an unsafe context. It does not inspect
            //◆ strings or run code.
            internal void CheckNativeSyntax(SyntaxTreeAnalysisContext c)
            {
                if (!Governed(c.Tree) || NativeOwner(c.Tree)) return;
                var syntax = c.Tree.GetRoot(c.CancellationToken);
                var token = syntax.DescendantTokens().FirstOrDefault(t => t.IsKind(SyntaxKind.UnsafeKeyword));
                var node = syntax.DescendantNodes().FirstOrDefault(n => n is PointerTypeSyntax || n is StackAllocArrayCreationExpressionSyntax || n is FixedStatementSyntax);
                if (token.RawKind != 0 || node != null)
                    c.ReportDiagnostic(Diagnostic.Create(Target, token.RawKind != 0 ? token.GetLocation() : node.GetLocation(), "Native syntax belongs to a production Mechanism or an owned test Setup or native Facility"));
            }

            //◆ Kinds of symbols: source by file marker; first-party metadata by its producer's role; everything else
            //◆ External.
            internal static string Kind(ISymbol symbol)
            {
                var type = (symbol as INamedTypeSymbol ?? symbol.ContainingType)?.OriginalDefinition;
                var refs = type == null ? symbol.DeclaringSyntaxReferences : type.DeclaringSyntaxReferences;
                if (refs.Length > 0) return KindOf(refs[0].SyntaxTree);
                if (type == null || type.ContainingAssembly == null) return "External";
                //◇ The producer's role is the placement its own compilation was checked under (BoundaryGuard.Classify),
                //◇ and each role's premise is enforced there: an API compiles only offered-interface and value files, a
                //◇ composition only wiring files (MEGA005 file roles); a unit makes public only offered interfaces,
                //◇ values and its static UnitFactory (MEGA005); SharedPrimitives holds only Computation and Value files
                //◇ (MEGA011).
                //◆ That the referenced image is this build's checked output of that producer is enforced by build.ps1
                //◆ (reference closure), not here.
                switch (BoundaryGuard.Classify(type.ContainingAssembly.Identity.Name).Role)
                {
                    case Role.Api: return type.TypeKind == TypeKind.Interface ? "Offered" : "Value";
                    case Role.Unit: return type.TypeKind == TypeKind.Interface ? "Offered" : type.IsStatic ? "Composition" : "Value";
                    case Role.Composition: return "Composition";
                    case Role.Entry: return "Entry";
                    case Role.SharedPrimitives: return type.IsStatic ? "Computation" : "Value";
                    default: return "External";
                }
            }
            private static bool Pure(string kind) { return kind == "Computation" || kind == "Value"; }

            //◆ Admitted external types and members, by resolved identity.
            private static bool Corlib(ITypeSymbol type) { object trusted; return type != null && type.ContainingAssembly != null && TrustedCorlib.TryGetValue(type.ContainingAssembly, out trusted); }
            private static bool Framework(ITypeSymbol type, string metadataName)
            {
                var t = type == null ? null : type.OriginalDefinition as INamedTypeSymbol;
                return t != null && Corlib(t) && FullName(t) == metadataName;
            }
            //◆ Any reference assembly of the pinned targeting pack (same anchor as corlib), by resolved assembly and
            //◆ full metadata name.
            private static bool FrameworkAny(ITypeSymbol type, string metadataName)
            {
                var t = type == null ? null : type.OriginalDefinition as INamedTypeSymbol;
                object trusted;
                return t != null && t.ContainingAssembly != null && TrustedFrameworkAssembly.TryGetValue(t.ContainingAssembly, out trusted) && FullName(t) == metadataName;
            }
            private static bool FrameworkAssembly(ITypeSymbol type) { object trusted; return type != null && type.ContainingAssembly != null && TrustedFrameworkAssembly.TryGetValue(type.ContainingAssembly, out trusted); }
            private static string FullName(INamedTypeSymbol t) { return (t.ContainingType != null ? FullName(t.ContainingType) + "+" : t.ContainingNamespace.ToDisplayString() + ".") + t.MetadataName; }
            private static bool Immutable(ITypeSymbol type, string metadataName)
            {
                var t = type == null ? null : type.OriginalDefinition as INamedTypeSymbol;
                return t != null && t.ContainingAssembly != null && t.ContainingAssembly.Identity.ToString() == ImmutableIdentity && FullName(t) == metadataName;
            }
            private static bool Special(ITypeSymbol type, SpecialType special) { return type != null && type.SpecialType == special && Corlib(type); }
            //◆ Scoped carriers: in-memory streams, and SHA256Managed (the managed implementation; SHA256.Create
            //◆ resolves one through machine configuration and stays refused). Each lives only as a using local in a
            //◆ pure body.
            private static bool Carrier(ITypeSymbol type) { return Framework(type, "System.IO.MemoryStream") || Framework(type, "System.IO.BinaryReader") || Framework(type, "System.IO.BinaryWriter") || Framework(type, "System.Security.Cryptography.SHA256Managed"); }

            //◆ A closed shape that carries no authority: primitives, strings, enums, the admitted corlib values,
            //◆ Value.Data types and ImmutableArray<T> over those. Raw arrays are allowed only as constrained inputs,
            //◆ never as Value members (MemberShape).
            //◆ Where a shape is used decides whether a Required observation (a transport shape) may appear:
            //◆   Direct    a constrained kind's input or output: the transient view of a port answer; admitted.
            //◆   Transport inside an observation's own members: nested observations and transfer buffers; admitted.
            //◆   Retained  inside a Value (its members or type arguments, through ImmutableArray/Nullable too):
            //◆             refused, so a Value stays recursively closed and cannot launder transfer buffers
            //◆             or capabilities.
            private enum ShapeUse { Direct, Transport, Retained }
            internal static bool SafeType(ITypeSymbol type) { return Reason(type, new HashSet<string>(), true, ShapeUse.Direct) == null; }
            internal static string Why(ITypeSymbol type) { return Reason(type, new HashSet<string>(), true, ShapeUse.Direct); }
            //◆ A shape a pure kind retains in its own field: checked like a Value's member.
            private static string RetainedReason(ITypeSymbol type) { return Reason(type, new HashSet<string>(), false, ShapeUse.Retained); }
            //◆ Null when the type is closed; otherwise the first reason it can carry authority (one implementation for
            //◆ checks and messages).
            private static string Reason(ITypeSymbol type, HashSet<string> seen, bool arrays, ShapeUse use)
            {
                if (type == null || type.TypeKind == TypeKind.Error) return "unresolved type";
                if (type is IPointerTypeSymbol) return "pointer " + type;
                if (!seen.Add(use + "|" + type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))) return null;
                //◆ Type parameter definitions are admitted; closed uses are checked where they occur.
                if (type is ITypeParameterSymbol) return null;
                var array = type as IArrayTypeSymbol;
                if (array != null) return arrays ? Reason(array.ElementType, seen, false, use) : "raw array " + type + " inside a value";
                if (type.TypeKind == TypeKind.Enum) return null;
                if (type.SpecialType == SpecialType.System_IntPtr || type.SpecialType == SpecialType.System_UIntPtr) return "native handle " + type;
                if (type.SpecialType != SpecialType.None && type.SpecialType != SpecialType.System_Object && type.SpecialType != SpecialType.System_Delegate && type.SpecialType != SpecialType.System_MulticastDelegate && Corlib(type)) return null;
                if (Framework(type, "System.TimeSpan") || Framework(type, "System.DateTimeOffset")) return null;
                var named = type as INamedTypeSymbol;
                if (named == null || type.TypeKind == TypeKind.Delegate || type.TypeKind == TypeKind.Interface) return "capability type " + type;
                if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && Corlib(named)) return named.TypeArguments.Select(a => Reason(a, seen, false, use)).FirstOrDefault(r => r != null);
                if (Immutable(named, "System.Collections.Immutable.ImmutableArray`1")) return named.TypeArguments.Select(a => Reason(a, seen, false, use)).FirstOrDefault(r => r != null);
                string kind = Kind(named);
                if (kind == "Required" && named.TypeKind != TypeKind.Interface)
                {
                    if (use == ShapeUse.Retained) return type + " is a Required observation (transport shape) retained in a Value; a Value holds only closed shapes";
                    //◆ The transient answer of a port may hold transfer buffers.
                    return Members(named, seen, true, ShapeUse.Transport);
                }
                if (kind != "Value") return type + " is " + kind + " kind";
                //◆ A first-party Value from another assembly: only its sealedness and closed generic arguments are
                //◆ checked here.
                //◇ Its full closed shape was checked in its own compilation (placement plus this rule), and its members
                //◇ may name types this compilation does not reference.
                if (named.DeclaringSyntaxReferences.Length == 0) return named.TypeKind == TypeKind.Class && !named.IsSealed ? type + " is not sealed" : named.TypeArguments.Select(a => Reason(a, seen, false, ShapeUse.Retained)).FirstOrDefault(r => r != null);
                if (named.TypeKind == TypeKind.Class && (!named.IsSealed || named.BaseType == null || named.BaseType.SpecialType != SpecialType.System_Object)) return type + " is not a sealed class over object";
                string inner = named.TypeArguments.Select(a => Reason(a, seen, false, ShapeUse.Retained)).FirstOrDefault(r => r != null);
                return inner ?? Members(named, seen, false, ShapeUse.Retained);
            }
            private static string Members(INamedTypeSymbol named, HashSet<string> seen, bool transferBuffers, ShapeUse use)
            {
                if (named.TypeKind == TypeKind.Class && !named.IsSealed) return named + " is not sealed";
                foreach (var member in named.GetMembers())
                {
                    var field = member as IFieldSymbol;
                    if (field != null && !field.IsStatic)
                    {
                        if (!field.IsReadOnly) return named + "." + field.Name + " is not readonly";
                        string r = Reason(field.Type, seen, transferBuffers, use);
                        if (r != null) return named + "." + field.Name + ": " + r;
                    }
                    var property = member as IPropertySymbol;
                    if (property != null && !property.IsStatic)
                    {
                        if (property.IsVirtual || property.SetMethod != null && property.SetMethod.DeclaredAccessibility != Accessibility.Private) return named + "." + property.Name + " is virtual or settable";
                        string r = Reason(property.Type, seen, transferBuffers, use);
                        if (r != null) return named + "." + property.Name + ": " + r;
                    }
                }
                return null;
            }
            //◆ Any Value-kind type used anywhere, at any depth of generic arguments or arrays, must itself be a closed
            //◆ shape.
            private static string ValueMisuse(ITypeSymbol type) { return ValueMisuse(type, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default)); }
            private static string ValueMisuse(ITypeSymbol type, HashSet<ITypeSymbol> seen)
            {
                if (type == null || !seen.Add(type)) return null;
                var array = type as IArrayTypeSymbol;
                if (array != null) return ValueMisuse(array.ElementType, seen);
                var named = type as INamedTypeSymbol;
                if (named == null) return null;
                if (Kind(named) == "Value" && !SafeType(named)) return named.ToDisplayString();
                foreach (var argument in named.TypeArguments) { string inner = ValueMisuse(argument, seen); if (inner != null) return inner; }
                return null;
            }

            //◆ The one owed-sentinel shape: a member whose whole body is a single `throw` of a `new` corlib
            //◆ `System.NotImplementedException`, with no object initializer. Shared by the production and test forms
            //◆ below; they differ only in which constructor arguments and which declared member each admits.
            private static ObjectCreationExpressionSyntax SentinelCreation(SyntaxNode body)
            {
                ExpressionSyntax thrown = null;
                var block = body as BlockSyntax;
                if (block != null && block.Statements.Count == 1) { var statement = block.Statements[0] as ThrowStatementSyntax; thrown = statement == null ? null : statement.Expression; }
                var arrow = body as ArrowExpressionClauseSyntax;
                if (arrow != null) { var expression = arrow.Expression as ThrowExpressionSyntax; thrown = expression == null ? null : expression.Expression; }
                var creation = thrown as ObjectCreationExpressionSyntax;
                return creation != null && creation.Initializer == null ? creation : null;
            }
            //◆ The production owed sentinel: no constructor arguments (Guide.Rules___SourceAndTests.md, Owed bodies).
            private static bool IsSentinel(SyntaxNode body, SemanticModel model)
            {
                var creation = SentinelCreation(body);
                if (creation == null || (creation.ArgumentList != null && creation.ArgumentList.Arguments.Count > 0)) return false;
                return Framework(model.GetTypeInfo(creation).Type, "System.NotImplementedException");
            }
            //◆ The test owed sentinel: a declared [Fact]/[Theory] whole body is the same sentinel, admitting its one
            //◆ prescribed string message argument (`NotImplementedException("owed: ...")`) as well as the bare form,
            //◆ judged by the actual resolved constructor overload (never the argument expression's own static or
            //◆ converted type); BoundaryGuard.IsTestMethod's own resolved identity gates which declared member ever
            //◆ reaches this, so a private helper, substitute or non-Fact method's identical throw never qualifies.
            private static bool IsTestSentinel(SyntaxNode body, SemanticModel model)
            {
                var creation = SentinelCreation(body);
                if (creation == null) return false;
                if (!Framework(model.GetTypeInfo(creation).Type, "System.NotImplementedException")) return false;
                var ctor = model.GetSymbolInfo(creation).Symbol as IMethodSymbol;
                int arguments = creation.ArgumentList == null ? 0 : creation.ArgumentList.Arguments.Count;
                if (arguments == 0) return true;
                return ctor != null && ctor.Parameters.Length == 1 && ctor.Parameters[0].Type.SpecialType == SpecialType.System_String;
            }
            private static SyntaxNode BodyOf(SyntaxNode member)
            {
                var method = member as BaseMethodDeclarationSyntax;
                if (method != null) return (SyntaxNode)method.Body ?? method.ExpressionBody;
                var accessor = member as AccessorDeclarationSyntax;
                if (accessor != null) return (SyntaxNode)accessor.Body ?? accessor.ExpressionBody;
                var property = member as BasePropertyDeclarationSyntax;
                var indexer = member as IndexerDeclarationSyntax;
                if (property is PropertyDeclarationSyntax) return ((PropertyDeclarationSyntax)property).ExpressionBody;
                if (indexer != null) return indexer.ExpressionBody;
                return null;
            }
            private static bool InSentinel(IOperation operation)
            {
                var node = operation.Syntax;
                var body = node.AncestorsAndSelf().FirstOrDefault(n => n is BlockSyntax && (n.Parent is BaseMethodDeclarationSyntax || n.Parent is AccessorDeclarationSyntax) || n is ArrowExpressionClauseSyntax);
                if (body == null || operation.SemanticModel == null) return false;
                return IsSentinel(body, operation.SemanticModel);
            }

            internal void CheckType(SymbolAnalysisContext c)
            {
                var t = (INamedTypeSymbol)c.Symbol;
                var governed = t.DeclaringSyntaxReferences.Select(r => r.SyntaxTree).Where(Governed).ToList();
                if (governed.Count == 0) return;
                var layout = t.GetAttributes().FirstOrDefault(a => FrameworkAny(a.AttributeClass, "System.Runtime.InteropServices.StructLayoutAttribute"));
                bool explicitLayout = layout != null && layout.ConstructorArguments.Length > 0 && layout.ConstructorArguments[0].Value is int && (int)layout.ConstructorArguments[0].Value == 2;
                if (explicitLayout)
                {
                    if (governed.Any(tree => !NativeOwner(tree)))
                        c.ReportDiagnostic(Diagnostic.Create(Target, t.Locations.FirstOrDefault(), "Explicit native layout belongs to a production Mechanism or an owned test Setup or native Facility"));
                    foreach (var field in t.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic && !f.Type.IsUnmanagedType))
                        c.ReportDiagnostic(Diagnostic.Create(Shape, field.Locations.FirstOrDefault(), "An explicit native-layout field must be unmanaged: " + field.Name));
                }
                string sharedKind = InScope(governed[0]) ? Kind(t) : NativeOwner(governed[0]) ? "NativeTest" : "Test";
                if (t.TypeKind == TypeKind.Class && t.BaseType != null && t.BaseType.SpecialType != SpecialType.System_Object)
                {
                    bool implicitBase = t.InstanceConstructors.Any(ctor => ctor.IsImplicitlyDeclared || ctor.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<ConstructorDeclarationSyntax>().Any(d => d.Initializer == null));
                    var baseConstructor = t.BaseType.InstanceConstructors.FirstOrDefault(b => b.Parameters.Length == 0);
                    string problem = implicitBase && baseConstructor != null ? TargetProblem(baseConstructor, sharedKind, t, null) : null;
                    if (problem != null) c.ReportDiagnostic(Diagnostic.Create(Target, t.Locations.FirstOrDefault(), sharedKind + " cannot use implicit base construction " + problem));
                }
                var trees = t.DeclaringSyntaxReferences.Select(r => r.SyntaxTree).Where(InScope).ToList();
                if (trees.Count == 0) return;
                var kinds = trees.Select(KindOf).Distinct().ToList();
                if (kinds.Count > 1) c.ReportDiagnostic(Diagnostic.Create(Partial, t.Locations.FirstOrDefault(), t.Name + " has conflicting component kinds: " + string.Join(", ", kinds)));
                string kind = Kind(t);
                if (kind == "Value" && !SafeType(t)) c.ReportDiagnostic(Diagnostic.Create(Shape, t.Locations.FirstOrDefault(), t.ToDisplayString() + " is not a closed Value: sealed class or struct, readonly fields, non-virtual get-only members, closed member types (no raw arrays, services, delegates, handles or object); first reason: " + Why(t)));
                if (kind == "Offered" && t.ContainingType == null && t.TypeKind != TypeKind.Interface) c.ReportDiagnostic(Diagnostic.Create(Shape, t.Locations.FirstOrDefault(), t.ToDisplayString() + " is a value or implementation in a Surface.Offered file; an offered surface file declares interfaces only (values go to a Value.Data family file)"));

            }

            internal void CheckMember(SymbolAnalysisContext c)
            {
                var symbol = c.Symbol;
                var location = symbol.Locations.FirstOrDefault();
                if (location == null || !location.IsInSource || !Governed(location.SourceTree)) return;
                var m = symbol as IMethodSymbol;
                if (m != null && (m.IsExtern || m.GetDllImportData() != null) && !NativeOwner(location.SourceTree))
                    c.ReportDiagnostic(Diagnostic.Create(Target, location, "Native entry " + m.Name + " belongs to a production Mechanism or an owned test Setup or native Facility"));
                if (!InScope(location.SourceTree))
                {
                    //◆ A test-owed fact names a declared [Fact]/[Theory] whose whole body is the owed sentinel
                    //◆ (bare or its prescribed message form), separately scoped and kinded from a production owed
                    //◆ member so existing production consumers of OWED001/owed.json are unaffected
                    //◆ (Guide.Rules___SourceAndTests.md).
                    if (m != null && InTests(location.SourceTree) && BoundaryGuard.IsTestMethod(m))
                        foreach (var reference in m.DeclaringSyntaxReferences)
                        {
                            var body = BodyOf(reference.GetSyntax());
                            if (body != null && IsTestSentinel(body, c.Compilation.GetSemanticModel(body.SyntaxTree))) c.ReportDiagnostic(Diagnostic.Create(Owed, body.GetLocation(), "owed=" + m.ToDisplayString() + "|kind=TestFact|scope=Test|file=" + Path.GetFileName(body.SyntaxTree.FilePath)));
                        }
                    return;
                }
                string kind = Kind(symbol);
                if (m != null)
                {
                    foreach (var reference in m.DeclaringSyntaxReferences)
                    {
                        var body = BodyOf(reference.GetSyntax());
                        if (body != null && IsSentinel(body, c.Compilation.GetSemanticModel(body.SyntaxTree))) c.ReportDiagnostic(Diagnostic.Create(Owed, body.GetLocation(), "owed=" + m.ToDisplayString() + "|kind=" + kind + "|scope=Production|file=" + Path.GetFileName(body.SyntaxTree.FilePath)));
                    }
                }
                var used = m != null ? new[] { m.ReturnType }.Concat(m.Parameters.Select(p => p.Type)) : symbol is IFieldSymbol ? new[] { ((IFieldSymbol)symbol).Type } : symbol is IPropertySymbol ? new[] { ((IPropertySymbol)symbol).Type } : Enumerable.Empty<ITypeSymbol>();
                if (!Pure(kind))
                {
                    foreach (var type in used) { string misuse = ValueMisuse(type); if (misuse != null) c.ReportDiagnostic(Diagnostic.Create(Shape, location, kind + " member " + symbol.Name + " uses non-closed Value shape " + misuse + " (" + Why(type) + ")")); }
                    //◆ R6: representation fields are private or belong to a private nested representation type.
                    //◇ C# lexical access still admits a nonprivate nested type's enclosing-field access, so the common
                    //◇ representation read/write judgments below enforce the declared component boundary as well.
                    var representation = symbol as IFieldSymbol;
                    if (representation != null && !representation.IsImplicitlyDeclared && !representation.IsConst && (kind == "State" || kind == "Protocol" || kind == "Mechanism" || kind == "Lifetime") && representation.DeclaredAccessibility != Accessibility.Private && !(representation.ContainingType.ContainingType != null && representation.ContainingType.DeclaredAccessibility == Accessibility.Private))
                        c.ReportDiagnostic(Diagnostic.Create(Shape, location, kind + " representation field " + symbol.Name + " must be private to its component (private, or in a private nested representation type)"));
                    if (kind == "Protocol" && used.Any(t => Bcl(t, "System.Threading.ITimer"))) c.ReportDiagnostic(Diagnostic.Create(Escape, location, "Protocol's scoped timer cannot be retained, returned or supplied as a member"));
                    var observedField = symbol as IFieldSymbol;
                    if (kind == "Required" && observedField != null && !observedField.IsImplicitlyDeclared && !observedField.IsReadOnly && !observedField.IsConst) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "Required observation fields are readonly transfer descriptions, not mutable services"));
                    var observedProperty = symbol as IPropertySymbol;
                    if (kind == "Required" && observedProperty != null && (observedProperty.SetMethod != null || observedProperty.IsVirtual || observedProperty.IsOverride)) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "Required observation properties are get-only and nonvirtual"));
                    return;
                }
                if (m != null)
                {
                    if (!SafeType(m.ReturnType)) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "Return carries non-value: " + m.ReturnType));
                    foreach (var p in m.Parameters)
                    {
                        bool helper = Carrier(p.Type) && m.DeclaredAccessibility == Accessibility.Private && !Deferred(m);
                        if (!helper && !SafeType(p.Type)) c.ReportDiagnostic(Diagnostic.Create(Shape, p.Locations.FirstOrDefault() ?? location, "Input carries non-value: " + p.Type));
                    }
                }
                var f = symbol as IFieldSymbol;
                if (f != null && !f.IsImplicitlyDeclared && !f.IsReadOnly && !f.IsConst) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "Pure kinds retain no mutable field: " + f));
                if (f != null && !f.IsImplicitlyDeclared && (!SafeType(f.Type) || RetainedReason(f.Type) != null)) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "Field carries non-value: " + f.Type + " (" + (Why(f.Type) ?? RetainedReason(f.Type)) + ")"));
                var property = symbol as IPropertySymbol;
                if (property != null && !SafeType(property.Type)) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "Property carries non-value: " + property.Type));
                //◆ An auto-property's compiler backing field is retained storage like an explicit field; a computed
                //◆ property has none and keeps the direct shape.
                bool autoStored = property != null && kind != "Value" && property.ContainingType.GetMembers().OfType<IFieldSymbol>().Any(b => SymbolEqualityComparer.Default.Equals(b.AssociatedSymbol, property));
                if (autoStored && SafeType(property.Type) && RetainedReason(property.Type) != null) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "Auto-property storage carries non-value: " + property.Type + " (" + RetainedReason(property.Type) + ")"));
                if (kind == "Value" && (f != null && !f.IsStatic && f.Type is IArrayTypeSymbol || property != null && !property.IsStatic && property.Type is IArrayTypeSymbol)) c.ReportDiagnostic(Diagnostic.Create(Shape, location, "A Value holds no raw array; use ImmutableArray<T> (" + symbol.Name + ")"));
            }

            private static bool Deferred(IMethodSymbol method)
            {
                if (method.IsAsync) return true;
                return method.DeclaringSyntaxReferences.Any(r => r.GetSyntax().DescendantNodes(n => !(n is AnonymousFunctionExpressionSyntax) && !(n is LocalFunctionStatementSyntax)).OfType<YieldStatementSyntax>().Any());
            }
            private static IOperation Unwrap(IOperation op) { while (op is IConversionOperation) op = ((IConversionOperation)op).Operand; return op; }
            //◇ ITimer declares no Dispose of its own, so an explicit timer.Dispose() binds to IDisposable.Dispose.
            //◆ With a receiver statically the pinned ITimer, that call is the same disposal the using row admits
            //◆ implicitly; no other IDisposable gains it.
            private static bool TimerDisposal(IMethodSymbol m, IOperation operation)
            {
                var invocation = operation as IInvocationOperation;
                return invocation != null && m.Name == "Dispose" && m.Parameters.Length == 0 && m.ContainingType != null && m.ContainingType.SpecialType == SpecialType.System_IDisposable
                    && invocation.Instance != null && Bcl(Unwrap(invocation.Instance).Type, "System.Threading.ITimer");
            }
            private static bool LocalCarrier(IOperation op)
            {
                op = Unwrap(op);
                var local = op as ILocalReferenceOperation;
                if (local != null) return Carrier(local.Local.Type) && local.Local.DeclaringSyntaxReferences.Any(r => r.GetSyntax().Ancestors().OfType<UsingStatementSyntax>().Any());
                var parameter = op as IParameterReferenceOperation;
                return parameter != null && Carrier(parameter.Parameter.Type) && parameter.Parameter.ContainingSymbol is IMethodSymbol && ((IMethodSymbol)parameter.Parameter.ContainingSymbol).DeclaredAccessibility == Accessibility.Private;
            }
            private static bool AdmittedMemory(IMethodSymbol m, IOperation operation)
            {
                var t = m.ContainingType;
                var invocation = operation as IInvocationOperation;
                if (m.MethodKind == MethodKind.Constructor)
                {
                    var creation = operation as IObjectCreationOperation;
                    if (Framework(t, "System.IO.MemoryStream"))
                    {
                        //◆ A buffer-backed stream must be explicitly read-only; an empty or capacity-allocated stream
                        //◆ owns writable storage.
                        //◇ A buffer-backed stream borrows its array, and local wrapper lifetime alone does not prevent
                        //◇ a writer mutating caller input.
                        bool owned = m.Parameters.Length == 0 || m.Parameters.Length == 1 && m.Parameters[0].RefKind == RefKind.None && Special(m.Parameters[0].Type, SpecialType.System_Int32);
                        int writable = ReadOnlyBufferOrdinal(m);
                        bool readOnly = owned || writable >= 0 && creation != null && creation.Arguments.Any(a => a.Parameter.Ordinal == writable && a.Value.ConstantValue.HasValue && object.Equals(a.Value.ConstantValue.Value, false));
                        return creation != null && readOnly && creation.Arguments.All(a => a.Value.Type != null && SafeType(a.Value.Type));
                    }
                    if (Framework(t, "System.Security.Cryptography.SHA256Managed")) return creation != null && creation.Arguments.Length == 0;
                    if (Framework(t, "System.Text.UTF8Encoding")) return creation != null && creation.Arguments.Length == 2 && creation.Arguments.All(a => a.Value.ConstantValue.HasValue);
                    if (Framework(t, "System.IO.BinaryReader") || Framework(t, "System.IO.BinaryWriter")) return creation != null && creation.Arguments.Length == 3 && LocalCarrier(creation.Arguments[0].Value) && !Framework(creation.Arguments[0].Value.Type, "System.IO.BinaryReader") && Unwrap(creation.Arguments[1].Value) is IObjectCreationOperation && Framework(Unwrap(creation.Arguments[1].Value).Type, "System.Text.UTF8Encoding");
                }
                var property = operation as IPropertyReferenceOperation;
                IOperation receiver = invocation != null ? invocation.Instance : property != null ? property.Instance : null;
                if (receiver == null || !LocalCarrier(receiver)) return false;
                //◆ Owned-memory observation: a getter declared on MemoryStream itself and returning a closed corlib
                //◆ value (its position, size and capability flags) observes the scoped stream over its own or read-only
                //◆ borrowed buffer. Setters and other carriers' getters stay outside; CheckResourceReference judges a
                //◆ property use through this same predicate, passing the setter for a write.
                if (property != null) return Framework(t, "System.IO.MemoryStream") && m.MethodKind == MethodKind.PropertyGet && SymbolEqualityComparer.Default.Equals(m, property.Property.GetMethod) && m.ReturnType.SpecialType != SpecialType.None && SafeType(m.ReturnType);
                if (Framework(t, "System.IO.MemoryStream")) return m.Name == "ToArray" || m.Name == "Dispose";
                //◆ The scoped reader mirrors the writer: its parameterless Read members returning a closed corlib value
                //◆ decode bytes the owner already holds. Members with parameters (caller-buffer fills, sized reads),
                //◆ PeekChar and BaseStream stay outside; receiver, construction, escape and kind scope are the carrier
                //◆ rules above.
                if (Framework(t, "System.IO.BinaryReader")) return m.Name == "Dispose" || !m.IsStatic && m.Parameters.Length == 0 && m.Name.StartsWith("Read", StringComparison.Ordinal) && m.ReturnType.SpecialType != SpecialType.None && SafeType(m.ReturnType);
                if (Framework(t, "System.IO.BinaryWriter")) return m.Name == "Write" || m.Name == "Flush" || m.Name == "Dispose";
                if (Framework(t, "System.Security.Cryptography.HashAlgorithm") && Framework(Unwrap(invocation.Instance).Type, "System.Security.Cryptography.SHA256Managed"))
                    return m.Name == "ComputeHash" && m.Parameters.Length >= 1 && m.Parameters[0].Type is IArrayTypeSymbol && (m.Parameters.Length == 1 || m.Parameters.Length == 3) || m.Name == "Dispose";
                return false;
            }
            //◆ The pinned MemoryStream buffer constructors: writable is ordinal 1, or 3 after index/count; the optional
            //◆ fifth Boolean controls visibility, never writability. Metadata parameter spelling is irrelevant.
            private static int ReadOnlyBufferOrdinal(IMethodSymbol m)
            {
                var p = m.Parameters;
                if (p.Length != 2 && p.Length != 4 && p.Length != 5 || p.Any(x => x.RefKind != RefKind.None || x.IsParams || x.IsOptional)) return -1;
                var bytes = p[0].Type as IArrayTypeSymbol;
                if (bytes == null || bytes.Rank != 1 || !Special(bytes.ElementType, SpecialType.System_Byte)) return -1;
                if (p.Length == 2) return Special(p[1].Type, SpecialType.System_Boolean) ? 1 : -1;
                return Special(p[1].Type, SpecialType.System_Int32) && Special(p[2].Type, SpecialType.System_Int32) && Special(p[3].Type, SpecialType.System_Boolean)
                    && (p.Length == 4 || Special(p[4].Type, SpecialType.System_Boolean)) ? 3 : -1;
            }
            private static bool AdmittedOrdinal(IMethodSymbol m, IOperation operation)
            {
                if (!Special(m.ContainingType, SpecialType.System_String)) return false;
                if (m.Name == "op_Equality" || m.Name == "op_Inequality") return true;
                if (m.Name != "StartsWith" && m.Name != "EndsWith" && m.Name != "Equals" && m.Name != "IndexOf" && m.Name != "Compare") return false;
                var invocation = operation as IInvocationOperation;
                if (invocation == null || !m.Parameters.Any(p => Framework(p.Type, "System.StringComparison"))) return false;
                return invocation.Arguments.Where(a => Framework(a.Parameter.Type, "System.StringComparison")).All(a => a.Value.ConstantValue.HasValue && (Convert.ToInt32(a.Value.ConstantValue.Value) == (int)StringComparison.Ordinal || Convert.ToInt32(a.Value.ConstantValue.Value) == (int)StringComparison.OrdinalIgnoreCase))
                    && m.Parameters.All(p => p.Type.SpecialType == SpecialType.System_String || p.Type.SpecialType == SpecialType.System_Char || p.Type.SpecialType == SpecialType.System_Int32 || Framework(p.Type, "System.StringComparison"));
            }
            //◆ Invariant integral text: an integral primitive's ToString(IFormatProvider) whose one argument is exactly
            //◆ the framework CultureInfo.InvariantCulture, reached through implicit non-user conversions only, and that
            //◆ inert static getter. Corlib identity is checked. Pure kinds and Lifetime gain this narrow form; their
            //◆ default, other-provider, format-string, provider-variable/helper, concatenation and non-integral forms
            //◆ remain refused. Entry gains the inert getter while retaining its broader primitive startup profile;
            //◆ Mechanism already admits external technology. Protocol and State stay unchanged: MEGA016 refuses their
            //◆ CultureInfo acquisition; a real need can use an existing pure Computation.
            private static bool AdmittedInvariantText(IMethodSymbol m, IOperation operation)
            {
                if (m.IsStatic && m.Name == "get_InvariantCulture" && Framework(m.ContainingType, "System.Globalization.CultureInfo")) return true;
                if (m.IsStatic || m.Name != "ToString" || m.Parameters.Length != 1 || !Framework(m.Parameters[0].Type, "System.IFormatProvider") || !IntegralPrimitive(m.ContainingType)) return false;
                var invocation = operation as IInvocationOperation;
                if (invocation == null || invocation.Arguments.Length != 1) return false;
                IOperation value = invocation.Arguments[0].Value;
                while (value is IConversionOperation && ((IConversionOperation)value).IsImplicit && ((IConversionOperation)value).OperatorMethod == null) value = ((IConversionOperation)value).Operand;
                var property = value as IPropertyReferenceOperation;
                return property != null && property.Instance == null && property.Property.Name == "InvariantCulture" && Framework(property.Property.ContainingType, "System.Globalization.CultureInfo");
            }
            private static bool IntegralPrimitive(ITypeSymbol type)
            {
                if (type == null || !Corlib(type)) return false;
                switch (type.SpecialType)
                {
                    case SpecialType.System_SByte: case SpecialType.System_Byte: case SpecialType.System_Int16: case SpecialType.System_UInt16:
                    case SpecialType.System_Int32: case SpecialType.System_UInt32: case SpecialType.System_Int64: case SpecialType.System_UInt64:
                        return true;
                    default:
                        return false;
                }
            }
            private static bool AdmittedDuration(IMethodSymbol m)
            {
                if (!Framework(m.ContainingType, "System.TimeSpan") && !Framework(m.ContainingType, "System.DateTimeOffset")) return false;
                if (Framework(m.ContainingType, "System.DateTimeOffset") && (m.Name == "get_Now" || m.Name == "get_UtcNow" || m.Name.StartsWith("Parse", StringComparison.Ordinal) || m.Name.StartsWith("TryParse", StringComparison.Ordinal) || m.Name == "ToLocalTime" || m.Name == "get_LocalDateTime")) return false;
                if (m.MethodKind == MethodKind.UserDefinedOperator || m.MethodKind == MethodKind.Constructor || m.MethodKind == MethodKind.PropertyGet) return true;
                return m.Name.StartsWith("From", StringComparison.Ordinal) || m.Name == "Add" || m.Name == "Subtract" || m.Name == "Negate" || m.Name == "Duration" || m.Name == "CompareTo" || m.Name == "Equals" && m.Parameters.All(p => Framework(p.Type, "System.TimeSpan") || Framework(p.Type, "System.DateTimeOffset"));
            }
            //◆ ImmutableArray<T>: read members and the copying factory only; never CreateRange/ToImmutableArray over
            //◆ arbitrary sequences.
            private static bool AdmittedImmutable(IMethodSymbol m)
            {
                var t = m.ContainingType;
                if (Immutable(t, "System.Collections.Immutable.ImmutableArray`1") || Immutable(t, "System.Collections.Immutable.ImmutableArray`1+Enumerator"))
                    return m.Name == "get_Length" || m.Name == "get_IsDefault" || m.Name == "get_IsDefaultOrEmpty" || m.Name == "get_Item" || m.Name == "GetEnumerator" || m.Name == "MoveNext" || m.Name == "get_Current";
                //◆ Create over element values only: the fixed-arity overloads and Create(params T[]), which copies the
                //◆ array it is given.
                if (Immutable(t, "System.Collections.Immutable.ImmutableArray")) { var d = m.OriginalDefinition; return d.Name == "Create" && d.TypeParameters.Length == 1 && d.Parameters.All(p => p.IsParams ? p.Type is IArrayTypeSymbol && SymbolEqualityComparer.Default.Equals(((IArrayTypeSymbol)p.Type).ElementType, d.TypeParameters[0]) : SymbolEqualityComparer.Default.Equals(p.Type, d.TypeParameters[0])); }
                return false;
            }
            private static bool AdmittedOwnedCollection(IMethodSymbol m, IOperation operation, ISymbol owner)
            {
                var type = m.ContainingType;
                //◆ Enumerating: the framework's struct enumerators and a dictionary entry's Key/Value read stored slots
                //◆ and dispatch nothing on an element; GetEnumerator itself is checked below like any other member.
                if (Framework(type, "System.Collections.Generic.List`1+Enumerator") || Framework(type, "System.Collections.Generic.Dictionary`2+Enumerator"))
                    return m.Name == "MoveNext" || m.Name == "get_Current" || m.Name == "Dispose";
                if (Framework(type, "System.Collections.Generic.KeyValuePair`2")) return m.Name == "get_Key" || m.Name == "get_Value";
                if (!Framework(type, "System.Collections.Generic.List`1") && !Framework(type, "System.Collections.Generic.Dictionary`2")) return false;
                if (!(new[] { ".ctor", "Add", "Remove", "RemoveAt", "Contains", "ContainsKey", "TryGetValue", "Clear", "get_Count", "get_Item", "set_Item", "ToArray", "GetEnumerator" }).Contains(m.Name)) return false;
                //◆ Admission follows the behavior actually dispatched: a Dictionary key is compared by every keyed
                //◆ member, and a List element by Contains/Remove (Equals/GetHashCode run on them), so those must be
                //◆ pure arguments. A value only stored and handed back (Dictionary values; List elements for Add,
                //◆ indexer, Count, Clear, ToArray) is opaque: its members are never called by the collection, and
                //◆ calling them stays governed by the owner's own rules.
                bool dictionary = Framework(type, "System.Collections.Generic.Dictionary`2");
                bool dispatchesElement = dictionary || m.Name == "Contains" || m.Name == "Remove";
                if (dispatchesElement && !PureArgument(type.TypeArguments[0])) return false;
                if (m.MethodKind == MethodKind.Constructor) return m.Parameters.All(p => p.Type.SpecialType == SpecialType.System_Int32);
                IOperation instance = operation is IInvocationOperation ? ((IInvocationOperation)operation).Instance : operation is IPropertyReferenceOperation ? ((IPropertyReferenceOperation)operation).Instance : operation is IForEachLoopOperation ? ((IForEachLoopOperation)operation).Collection : null;
                instance = instance == null ? null : Unwrap(instance);
                var field = instance as IFieldReferenceOperation;
                if (field != null) return !field.Field.IsStatic && field.Field.DeclaredAccessibility == Accessibility.Private && SameComponent(field.Field.ContainingType, owner);
                return instance is ILocalReferenceOperation;
            }
            private static bool Covers(ITypeSymbol received, INamedTypeSymbol target)
            {
                //◆ A type parameter covers what its compiler-declared constraints cover: `T work where T : IWork` holds
                //◆ IWork.
                var parameter = received as ITypeParameterSymbol;
                if (parameter != null) return parameter.ConstraintTypes.Any(constraint => Covers(constraint, target));
                var named = received as INamedTypeSymbol;
                return named != null && (SymbolEqualityComparer.Default.Equals(named, target) || named.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, target)));
            }
            private static bool Received(IMethodSymbol target, ISymbol owner)
            {
                var type = owner as INamedTypeSymbol ?? owner.ContainingType;
                if (type == null) return false;
                if (ComponentContexts(type).Any(t => t.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, target.ContainingType)) || t.InstanceConstructors.SelectMany(m => m.Parameters).Any(p => Covers(p.Type, target.ContainingType)))) return true;
                return DerivedCapabilities(type).Any(d => Covers(d, target.ContainingType));
            }
            //◆ The declared capability graph: starting from the interfaces the owner receives through construction, or
            //◆ as an input of its own implemented offered operation, an Offered or Required interface that a member of
            //◆ a reached interface returns, or hands back through an out/ref parameter, is reached too
            //◆ (IChromeProvider.Open gives IProviderPage; IEncoder.Begin gives IEncodeSession). Another received
            //◆ interface's inputs grant nothing. This is a type graph, not runtime instance provenance.
            private static IEnumerable<INamedTypeSymbol> DerivedCapabilities(INamedTypeSymbol owner)
            {
                return Derive(ComponentContexts(owner).SelectMany(t => t.InstanceConstructors.SelectMany(m => m.Parameters).SelectMany(p => Declared(p.Type)).Concat(ImplementedOperationInputs(t))));
            }
            //◆ A caller supplies a capability as an input of an offered operation the owner implements
            //◆ (IRunControl.Activate's IScriptStop, IFrameStreamControl.StartFrames's IFrameSink): it is received, as a
            //◆ constructor input is. Only the implemented offered interfaces' own member signatures count (inherited
            //◆ ones included), never a private helper's parameters; an out parameter is produced, not received.
            //◆ Type-level only: how long it may be held is the offered contract's declared lifetime.
            private static IEnumerable<INamedTypeSymbol> ImplementedOperationInputs(INamedTypeSymbol owner)
            {
                return owner.AllInterfaces.Where(i => Kind(i) == "Offered")
                    .SelectMany(i => i.GetMembers().OfType<IMethodSymbol>())
                    .SelectMany(m => m.Parameters.Where(p => p.RefKind != RefKind.Out))
                    .SelectMany(p => Declared(p.Type));
            }
            //◆ The named types a received type declares: itself, or a type parameter's compiler-declared constraints.
            private static IEnumerable<INamedTypeSymbol> Declared(ITypeSymbol type)
            {
                var parameter = type as ITypeParameterSymbol;
                if (parameter != null) return parameter.ConstraintTypes.SelectMany(Declared);
                var named = type as INamedTypeSymbol;
                return named == null ? Enumerable.Empty<INamedTypeSymbol>() : new[] { named };
            }
            private static IEnumerable<INamedTypeSymbol> Derive(IEnumerable<INamedTypeSymbol> seeds)
            {
                var reached = new List<INamedTypeSymbol>();
                var pending = new Queue<INamedTypeSymbol>(seeds.Where(t => t.TypeKind == TypeKind.Interface));
                while (pending.Count > 0)
                {
                    var current = pending.Dequeue();
                    if (reached.Any(r => SymbolEqualityComparer.Default.Equals(r, current))) continue;
                    reached.Add(current);
                    foreach (var member in current.GetMembers().Concat(current.AllInterfaces.SelectMany(i => i.GetMembers())).OfType<IMethodSymbol>())
                    {
                        var outputs = new[] { member.ReturnType }.Concat(member.Parameters.Where(p => p.RefKind == RefKind.Out || p.RefKind == RefKind.Ref).Select(p => p.Type));
                        foreach (var output in outputs.OfType<INamedTypeSymbol>())
                        {
                            string kind = Kind(output);
                            if (output.TypeKind == TypeKind.Interface && (kind == "Offered" || kind == "Required")) pending.Enqueue(output);
                        }
                    }
                }
                return reached;
            }
            //◆ Inert corlib reads shared by pure kinds, State/Protocol, Lifetime/Entry and Composition: string/array
            //◆ length, static equality and Math.Min/Max read inputs and dispatch nothing. Corlib identity is checked.
            private static bool AdmittedInert(IMethodSymbol m)
            {
                //◆ Corlib Nullable<T> copies/reads an already evaluated closed value; these members dispatch nothing on
                //◆ T. Equals/GetHashCode/ToString are deliberately outside this family. Argument operations are checked
                //◆ separately.
                var nullable = m.ContainingType;
                if (!m.IsStatic && Special(nullable.OriginalDefinition, SpecialType.System_Nullable_T) && nullable.TypeArguments.All(SafeType))
                {
                    bool copyParameters = m.Parameters.Length <= 1 && m.Parameters.All(p => p.RefKind == RefKind.None && SymbolEqualityComparer.Default.Equals(p.Type, nullable.TypeArguments[0]));
                    if (m.MethodKind == MethodKind.PropertyGet && m.Parameters.Length == 0 && (m.Name == "get_HasValue" || m.Name == "get_Value")) return true;
                    if (copyParameters && (m.MethodKind == MethodKind.Constructor || m.MethodKind == MethodKind.Ordinary && m.Name == "GetValueOrDefault")) return true;
                }
                if (Special(m.ContainingType, SpecialType.System_Object) && m.Name == "ReferenceEquals") return true;
                if (Special(m.ContainingType, SpecialType.System_String) && (m.Name == "get_Length" || m.Name == "Equals" && m.IsStatic && m.Parameters.All(p => p.Type.SpecialType == SpecialType.System_String))) return true;
                if (Special(m.ContainingType, SpecialType.System_Array) && m.Name == "get_Length") return true;
                return Framework(m.ContainingType, "System.Math") && (m.Name == "Min" || m.Name == "Max");
            }
            //◆ Closed text, for the operation kinds (pure, Lifetime, Entry, Protocol, State; Mechanism already admits
            //◆ external technology; Composition wires and creates no text): corlib String's code-unit indexer read,
            //◆ static IsNullOrEmpty(String), and constructors whose every parameter is closed Char, Int32 or Char[]
            //◆ data (whole array, range, or repeated character). These copy or read existing UTF-16 code units: no
            //◆ culture, encoding, pointer, interning or dispatch. Other String members stay with their own named
            //◆ predicates (AdmittedInert, AdmittedOrdinal) or refused. Corlib identity is checked.
            private static bool AdmittedClosedText(IMethodSymbol m)
            {
                if (!Special(m.ContainingType, SpecialType.System_String)) return false;
                if (m.MethodKind == MethodKind.Constructor) return m.Parameters.Length > 0 && m.Parameters.All(p => Special(p.Type, SpecialType.System_Char) || Special(p.Type, SpecialType.System_Int32) || p.Type is IArrayTypeSymbol && ((IArrayTypeSymbol)p.Type).Rank == 1 && Special(((IArrayTypeSymbol)p.Type).ElementType, SpecialType.System_Char));
                if (!m.IsStatic && m.Name == "get_Chars") return m.Parameters.Length == 1 && Special(m.Parameters[0].Type, SpecialType.System_Int32) && Special(m.ReturnType, SpecialType.System_Char);
                return m.IsStatic && m.Name == "IsNullOrEmpty" && m.Parameters.Length == 1 && Special(m.Parameters[0].Type, SpecialType.System_String);
            }
            //◆ Pure kinds may decode supplied base64 with this exact trusted corlib member only.
            private static bool AdmittedBase64(IMethodSymbol m)
            {
                var result = m.ReturnType as IArrayTypeSymbol;
                return m.IsStatic && !m.IsGenericMethod && m.Name == "FromBase64String"
                    && Framework(m.ContainingType, "System.Convert")
                    && m.Parameters.Length == 1 && m.Parameters[0].RefKind == RefKind.None
                    && Special(m.Parameters[0].Type, SpecialType.System_String)
                    && result != null && result.Rank == 1 && Special(result.ElementType, SpecialType.System_Byte);
            }
            //◆ An inert static field: a constant, exact corlib String.Empty (the known literal-equivalent readonly
            //◆ field, not a general string field), or a static readonly TimeSpan or ImmutableArray of pure elements
            //◆ whose declaring type's initializer is already governed: corlib, the pinned immutable-collections
            //◆ identity, a first-party pure kind (its initializers pass the pure rules, judged in this compilation by
            //◆ file marker and from a referenced image by its producer's checked role), or the reader's own type.
            //◇ Reading a static runs its declaring type's initializer, so an inert field type alone grants nothing.
            private static bool InertStatic(IFieldSymbol f, ISymbol owner)
            {
                if (f.IsConst) return true;
                if (f.IsStatic && f.IsReadOnly && f.Name == "Empty" && Special(f.ContainingType, SpecialType.System_String) && Special(f.Type, SpecialType.System_String)) return true;
                if (!f.IsReadOnly || !(Framework(f.Type, "System.TimeSpan") || Immutable(f.Type, "System.Collections.Immutable.ImmutableArray`1") && PureArgument(f.Type))) return false;
                var declaring = f.ContainingType.OriginalDefinition;
                var reader = owner == null ? null : (owner as INamedTypeSymbol ?? owner.ContainingType);
                bool immutablePackage = declaring.ContainingAssembly != null && declaring.ContainingAssembly.Identity.ToString() == ImmutableIdentity;
                return Corlib(declaring) || immutablePackage || Pure(Kind(declaring)) || reader != null && SymbolEqualityComparer.Default.Equals(declaring, reader.OriginalDefinition);
            }
            //◆ One lexical component may represent its own private entries with nested helper types. Their bodies are
            //◆ checked with the same component kind. This grants no access to another component, even in the same unit
            //◆ or source file.
            private static INamedTypeSymbol ComponentOwner(INamedTypeSymbol type)
            {
                while (type != null && type.ContainingType != null && type.DeclaredAccessibility == Accessibility.Private)
                    type = type.ContainingType;
                return type;
            }
            private static string TargetProblem(IMethodSymbol m, string kind, ISymbol owner, IOperation operation)
            {
                if (m == null) return null;
                string tk = Kind(m);
                bool test = kind == "Test" || kind == "NativeTest";
                if (m.MethodKind == MethodKind.Constructor && (Framework(m.ContainingType, "System.ArgumentException") || Framework(m.ContainingType, "System.ArgumentNullException") || FrameworkAny(m.ContainingType, "System.IO.InvalidDataException")) && m.Parameters.All(p => SafeType(p.Type))) return null;
                //◆ Shared runtime construction restrictions apply to both roots. Product decisions use supplied time;
                //◆ test watchdogs keep OS time.
                if (UnsupportedRuntimeTarget(m) && !OwnPackageAnchor(m, kind, owner, operation) || !test && AmbientTimeTarget(m) && !RootClock(m, owner)) return "unsupported runtime construction/discovery or ambient time: " + m.ToDisplayString();
                if (NativeBridge(m) && kind != "Mechanism" && kind != "NativeTest") return "native bridge belongs to a Mechanism or owned test Setup or native Facility: " + m.ToDisplayString();
                if (test) return null;
                //◆ R2: naming an operating-system object makes it interprocess technology, which only a Mechanism owns.
                if (kind != "Mechanism" && NamedKernelObject(m)) return "a named operating-system object is interprocess technology (Mechanism only): " + m.ToDisplayString();
                if (Pure(kind))
                {
                    if (Pure(tk)) return null;
                    if (AdmittedMemory(m, operation) || AdmittedOrdinal(m, operation) || AdmittedInvariantText(m, operation) || AdmittedDuration(m) || AdmittedImmutable(m) || AdmittedBase64(m)) return null;
                    if (AdmittedInert(m) || AdmittedClosedText(m)) return null;
                    if (Special(m.ContainingType, SpecialType.System_Object) && m.MethodKind == MethodKind.Constructor) return null;
                    //◆ A pure body reads the observation it was given: an auto-implemented getter runs no user code.
                    if (tk == "Required" && AutoGetter(m)) return null;
                    return m.ToDisplayString();
                }
                if (kind == "Required")
                    return m.MethodKind == MethodKind.Constructor && Special(m.ContainingType, SpecialType.System_Object) || AutoGetter(m) ? null : m.ToDisplayString();
                if (kind == "Composition")
                {
                    //◆ Construction and wiring do not call product operations. Constructor inertness remains an owning
                    //◆ promise.
                    if (m.MethodKind == MethodKind.Constructor && (Pure(tk) || tk == "State" || tk == "Protocol" || tk == "Lifetime" || tk == "Mechanism" || tk == "Composition" || Special(m.ContainingType, SpecialType.System_Object))) return null;
                    if (tk == "Composition") return null;
                    if (tk == "Value" && AutoGetter(m) || AdmittedImmutable(m) || AdmittedInert(m) || RootClock(m, owner)) return null;
                    return m.ToDisplayString();
                }
                if (kind == "Mechanism" || kind == "Lifetime" || kind == "Entry")
                {
                    if (Pure(tk) || SameComponent(m.ContainingType, owner)) return null;
                    if (Special(m.ContainingType, SpecialType.System_Object) && m.MethodKind == MethodKind.Constructor) return null;
                    if (tk == "Required" && m.ContainingType.TypeKind != TypeKind.Interface && SymbolEqualityComparer.Default.Equals(m.ContainingAssembly, owner.ContainingAssembly)) return null;
                    if ((tk == "Offered" || tk == "Required") && OperationalReceived(m, owner)) return null;
                    if (tk == "State" && kind != "Entry" && SymbolEqualityComparer.Default.Equals(m.ContainingAssembly, owner.ContainingAssembly) && (m.MethodKind != MethodKind.Constructor || ConstructionSite(owner))) return null;
                    if (kind == "Entry" && tk == "Composition") return null;
                    if (SuppliedTime(m) && OperationalReceived(m, owner) || RootClock(m, owner)) return null;
                    if (tk != "External") return m.ToDisplayString();
                    //◆ Technology is isolated in Mechanism; it still cannot construct/call a first-party implementation
                    //◆ above.
                    if (kind == "Mechanism") return null;
                    if (AdmittedOrdinal(m, operation) || AdmittedInvariantText(m, operation) || AdmittedDuration(m) || AdmittedImmutable(m) || AdmittedInert(m) || AdmittedClosedText(m)) return null;
                    if (kind == "Lifetime" && AdmittedOwnedCollection(m, operation, owner)) return null;
                    if (kind == "Lifetime" && Framework(m.ContainingType, "System.Threading.CancellationToken") || PassiveCancellation(m)) return null;
                    if (kind == "Lifetime" && (ActivityTarget(m, owner) || TimerDisposal(m, operation))) return null;
                    if (kind == "Entry" && StartupTarget(m, operation)) return null;
                    return m.ToDisplayString();
                }
                if (kind == "Offered") return m.MethodKind == MethodKind.Constructor && Special(m.ContainingType, SpecialType.System_Object) ? null : m.ToDisplayString();
                if (kind == "Protocol" || kind == "State")
                {
                    if (m.MethodKind == MethodKind.Constructor && Special(m.ContainingType, SpecialType.System_Object)) return null;
                    if (PassiveCancellation(m)) return null;
                    if (tk == "Computation" || tk == "Value" || SameComponent(m.ContainingType, owner)) return null;
                    //◆ A Protocol uses the surfaces it receives through construction or implements: offered (a box or
                    //◆ sibling Contract) or required (its unit's own port). The admitted time rows follow below; the
                    //◆ rest stays owed (Guide.Rules___SourceAndTests.md). The observation a unit's own port returned:
                    //◆ its auto-implemented getters run no user code (as in the pure kinds).
                    if (tk == "Required" && AutoGetter(m) && SymbolEqualityComparer.Default.Equals(m.ContainingAssembly, owner.ContainingAssembly)) return null;
                    if ((tk == "Offered" || tk == "Required") && kind == "Protocol" && Received(m, owner)) return null;
                    //◆ A Protocol uses its own unit's invariant owner (State types are internal), whether received or
                    //◆ owned; it creates one only while constructing itself.
                    if (tk == "State" && kind == "Protocol" && SymbolEqualityComparer.Default.Equals(m.ContainingAssembly, owner.ContainingAssembly) && (m.MethodKind != MethodKind.Constructor || ConstructionSite(owner))) return null;
                    if (kind == "State" && Framework(m.ContainingType, "System.Threading.Interlocked")) return null;
                    var monitorCall = operation as IInvocationOperation;
                    if (kind == "State" && Framework(m.ContainingType, "System.Threading.Monitor") && (m.Name == "Enter" || m.Name == "TryEnter" || m.Name == "Exit") && monitorCall != null && monitorCall.Arguments.Length > 0 && OwnLock(monitorCall.Arguments[0].Value, owner)) return null;
                    //◆ Supplied time and cancellation: reads of the TimeProvider received through construction; the
                    //◆ operation-scoped timer (Protocol only); cancellation token reads. TimeProvider.System stays an
                    //◆ ambient capability.
                    if (SuppliedTime(m) && Received(m, owner)) return null;
                    if (kind == "Protocol" && ScopedTimer(m, operation, owner)) return null;
                    if (AdmittedOwnedCollection(m, operation, owner) || AdmittedOrdinal(m, operation) || AdmittedDuration(m) || AdmittedImmutable(m) || AdmittedInert(m) || AdmittedClosedText(m)) return null;
                    return m.ToDisplayString();
                }
                return m.ToDisplayString();
            }
            //◆ One passive token family for Entry and State/Protocol, resolved against corlib and exact shapes.
            //◆ Lifetime/Mechanism retain their separate activity/technology permission; this grants no registration or
            //◆ handle.
            private static bool PassiveCancellation(IMethodSymbol m)
            {
                if (!Framework(m.ContainingType, "System.Threading.CancellationToken") || m.Arity != 0 || m.Parameters.Length != 0 || m.ReturnsByRef || m.ReturnsByRefReadonly) return false;
                if (m.MethodKind == MethodKind.PropertyGet)
                    return m.IsStatic ? m.Name == "get_None" && Framework(m.ReturnType, "System.Threading.CancellationToken")
                        : (m.Name == "get_IsCancellationRequested" || m.Name == "get_CanBeCanceled") && Special(m.ReturnType, SpecialType.System_Boolean);
                return !m.IsStatic && m.MethodKind == MethodKind.Ordinary && m.Name == "ThrowIfCancellationRequested" && m.ReturnsVoid;
            }
            //◆ The one admitted exception to that family: a deployed assembly asking which file it is running
            //◆ from, so its own staged package can name the sibling package beside it. Exactly two resolved pinned
            //◆ corlib members, GetExecutingAssembly() (static, nongeneric, no arguments) and get_Location, and
            //◆ get_Location only on that same admitted call, never on a stored, received or foreign Assembly.
            //◆ GetExecutingAssembly answers about its own call site, so the site is the control: one named
            //◆ Mechanism type in the one assembly that answer is about. Another kind, type, assembly or reflection
            //◆ member stays refused here, tests included, because this is decided before any kind dispatch.
            private static bool OwnPackageAnchor(IMethodSymbol m, string kind, ISymbol owner, IOperation operation)
            {
                if (kind != "Mechanism" || owner == null) return false;
                INamedTypeSymbol site = owner.ContainingType;
                if (site == null || site.ToDisplayString() != "Mega.Automation.RunnerIntegration.FixtureDeployment") return false;
                if (site.ContainingAssembly == null || site.ContainingAssembly.Name != "Mega.Automation.RunnerIntegration") return false;
                if (!Framework(m.ContainingType, "System.Reflection.Assembly")) return false;
                if (m.IsStatic) return OwnAssemblyCall(m);
                if (m.Name != "get_Location" || m.Parameters.Length != 0) return false;
                var read = operation as IPropertyReferenceOperation;
                if (read == null || read.Instance == null) return false;
                var receiver = Unwrap(read.Instance) as IInvocationOperation;
                return receiver != null && OwnAssemblyCall(receiver.TargetMethod)
                    && Framework(receiver.TargetMethod.ContainingType, "System.Reflection.Assembly");
            }
            private static bool OwnAssemblyCall(IMethodSymbol m)
            {
                return m != null && m.IsStatic && m.MethodKind == MethodKind.Ordinary && m.Name == "GetExecutingAssembly"
                    && m.Parameters.Length == 0 && !m.IsGenericMethod && m.TypeArguments.Length == 0;
            }
            //◆ One supported runtime-construction family for both governed roots. External library internals remain
            //◆ adoption evidence.
            private static bool UnsupportedRuntimeTarget(IMethodSymbol m)
            {
                string ns = m.ContainingNamespace == null ? "" : m.ContainingNamespace.ToDisplayString();
                if (FrameworkAssembly(m.ContainingType) && (ns == "System.Reflection" || ns.StartsWith("System.Reflection.", StringComparison.Ordinal) || ns == "System.Linq.Expressions" || ns.StartsWith("System.Linq.Expressions.", StringComparison.Ordinal) || ns == "System.Runtime.Serialization.Formatters" || ns.StartsWith("System.Runtime.Serialization.Formatters.", StringComparison.Ordinal))) return true;
                if (Framework(m.ContainingType, "System.Type") || Framework(m.ContainingType, "System.Activator") || Framework(m.ContainingType, "System.Object") && m.Name == "GetType") return true;
                if (Framework(m.ContainingType, "System.Delegate") && (m.Name == "DynamicInvoke" || m.Name == "CreateDelegate")) return true;
                if (Framework(m.ContainingType, "System.Runtime.CompilerServices.RuntimeHelpers") && m.Name == "RunClassConstructor") return true;
                if (Framework(m.ContainingType, "System.AppDomain") && (m.Name.StartsWith("CreateInstance", StringComparison.Ordinal) || m.Name == "Load" || m.Name.StartsWith("ExecuteAssembly", StringComparison.Ordinal) || m.Name == "DefineDynamicAssembly" || m.Name == "CreateDomain")) return true;
                if (FrameworkAny(m.ContainingType, "System.ComponentModel.TypeDescriptor") && m.Name == "CreateInstance") return true;
                if (AutomaticObjectGraphFamily(m.ContainingType)) return true;
                //◆ A default CLR factory may construct only a recursively closed retained value. Explicit factories are
                //◆ checked at their own bodies.
                if (Framework(m.ContainingType, "System.Lazy`1") && m.MethodKind == MethodKind.Constructor && !m.Parameters.Any(p => p.Type.TypeKind == TypeKind.Delegate))
                    return m.ContainingType.TypeArguments.Any(t => RetainedReason(t) != null);
                if (Framework(m.ContainingType, "System.Threading.LazyInitializer") && m.Name == "EnsureInitialized" && !m.Parameters.Any(p => p.Type.TypeKind == TypeKind.Delegate))
                    return m.TypeArguments.Any(t => RetainedReason(t) != null);
                return false;
            }
            //◆ Classify the resolved family once, including inherited implementations and overrides. The family anchors
            //◆ must come from the pinned framework references; a same-named source type is no authority.
            private static bool AutomaticObjectGraphFamily(INamedTypeSymbol type)
            {
                for (var current = type; current != null; current = current.BaseType)
                    if (FrameworkAny(current, "System.Runtime.Serialization.FormatterServices") || FrameworkAny(current, "System.Runtime.Serialization.ObjectManager") || FrameworkAny(current, "System.Runtime.Serialization.XmlObjectSerializer") || FrameworkAny(current, "System.Xml.Serialization.XmlSerializer")) return true;
                return type != null && (FrameworkAny(type, "System.Runtime.Serialization.IFormatter") || type.AllInterfaces.Any(i => FrameworkAny(i, "System.Runtime.Serialization.IFormatter")));
            }
            //◆ Real OS test arrangements keep independent clocks/watchdogs; product decisions use their supplied clock.
            private static bool AmbientTimeTarget(IMethodSymbol m)
            {
                if (Framework(m.ContainingType, "System.DateTime") || Framework(m.ContainingType, "System.DateTimeOffset")) return m.Name == "get_Now" || m.Name == "get_UtcNow" || m.Name == "get_Today";
                if (Framework(m.ContainingType, "System.Environment")) return m.Name == "get_TickCount" || m.Name == "get_TickCount64";
                if (Framework(m.ContainingType, "System.Threading.Thread") && m.Name == "Sleep") return true;
                if (Framework(m.ContainingType, "System.Threading.Timer") && m.MethodKind == MethodKind.Constructor) return true;
                if (Framework(m.ContainingType, "System.Threading.Tasks.Task") && m.Name == "Delay") return true;
                if (Framework(m.ContainingType, "System.Threading.CancellationTokenSource") && (m.Name == "CancelAfter" || m.MethodKind == MethodKind.Constructor && m.Parameters.Length > 0)) return true;
                if (FrameworkAny(m.ContainingType, "System.Diagnostics.Stopwatch")) return true;
                if (Bcl(m.ContainingType, "System.TimeProvider") && m.Name == "get_System") return true;
                if (FrameworkAny(m.ContainingType, "System.Timers.Timer") && m.MethodKind == MethodKind.Constructor) return true;
                if (Framework(m.ContainingType, "System.Threading.ThreadPool") && (m.Name == "RegisterWaitForSingleObject" || m.Name == "UnsafeRegisterWaitForSingleObject")) return true;
                return false;
            }
            private static bool NativeBridge(IMethodSymbol m)
            {
                if (FrameworkAny(m.ContainingType, "System.Runtime.InteropServices.Marshal") || FrameworkAny(m.ContainingType, "System.Runtime.InteropServices.GCHandle")) return true;
                //◆ These package identities are supplied only by the verified build's approved reference closure, not
                //◆ arbitrary DLLs.
                var t = m.ContainingType;
                return t != null && t.DeclaringSyntaxReferences.Length == 0 &&
                    (FullName(t.OriginalDefinition) == "System.Runtime.CompilerServices.Unsafe" && t.ContainingAssembly.Identity.Name == "System.Runtime.CompilerServices.Unsafe" ||
                     FullName(t.OriginalDefinition) == "System.Runtime.InteropServices.MemoryMarshal" && t.ContainingAssembly.Identity.Name == "System.Memory");
            }
            //◆ Pinned named WaitHandle operations by resolved framework signature, never parameter spelling. Semaphore
            //◆ lives in System.dll; FrameworkAny keeps the targeting-pack anchor for all three families.
            private static bool NamedKernelObject(IMethodSymbol m)
            {
                var type = m.ContainingType;
                bool mutex = FrameworkAny(type, "System.Threading.Mutex");
                bool semaphore = FrameworkAny(type, "System.Threading.Semaphore");
                bool signal = FrameworkAny(type, "System.Threading.EventWaitHandle");
                if ((!mutex && !semaphore && !signal) || m.Arity != 0 || m.Parameters.Any(parameter => parameter.IsParams || parameter.IsOptional)) return false;
                var p = m.Parameters;
                string access = "System.Security.AccessControl." + (mutex ? "Mutex" : semaphore ? "Semaphore" : "EventWaitHandle");
                if (m.MethodKind == MethodKind.Constructor && !m.IsStatic)
                {
                    int name = mutex ? 1 : 2;
                    if (p.Length < name + 1 || p.Length > name + 3 || !Special(p[name].Type, SpecialType.System_String)) return false;
                    bool prefix = mutex ? Special(p[0].Type, SpecialType.System_Boolean)
                        : semaphore ? Special(p[0].Type, SpecialType.System_Int32) && Special(p[1].Type, SpecialType.System_Int32)
                        : Special(p[0].Type, SpecialType.System_Boolean) && FrameworkAny(p[1].Type, "System.Threading.EventResetMode");
                    if (!prefix || p.Take(name + 1).Any(x => x.RefKind != RefKind.None)) return false;
                    if (p.Length == name + 1) return true;
                    if (p[name + 1].RefKind != RefKind.Out || !Special(p[name + 1].Type, SpecialType.System_Boolean)) return false;
                    return p.Length == name + 2 || p[name + 2].RefKind == RefKind.None && FrameworkAny(p[name + 2].Type, access + "Security");
                }
                if (!m.IsStatic || m.MethodKind != MethodKind.Ordinary || p.Length == 0 || p[0].RefKind != RefKind.None || !Special(p[0].Type, SpecialType.System_String)) return false;
                if (m.Name == "OpenExisting" && SymbolEqualityComparer.Default.Equals(m.ReturnType, type))
                    return p.Length == 1 || p.Length == 2 && p[1].RefKind == RefKind.None && FrameworkAny(p[1].Type, access + "Rights");
                if (m.Name != "TryOpenExisting" || !Special(m.ReturnType, SpecialType.System_Boolean) || p.Length != 2 && p.Length != 3) return false;
                int result = p.Length - 1;
                return p[result].RefKind == RefKind.Out && SymbolEqualityComparer.Default.Equals(p[result].Type, type)
                    && (p.Length == 2 || p[1].RefKind == RefKind.None && FrameworkAny(p[1].Type, access + "Rights"));
            }
            //◆ Private containment is representation; the first nonprivate type is its own component boundary. That
            //◆ boundary is reflexive and contributes no enclosing component's received inputs.
            private static IEnumerable<INamedTypeSymbol> ComponentContexts(INamedTypeSymbol type)
            {
                var component = ComponentOwner(type);
                for (var current = type; current != null; current = current.ContainingType)
                {
                    yield return current;
                    if (SymbolEqualityComparer.Default.Equals(current, component)) yield break;
                }
            }
            private static bool DeclaredOperation(IMethodSymbol method)
            {
                if (method == null || method.MethodKind != MethodKind.Ordinary) return false;
                var type = method.ContainingType;
                if (method.ExplicitInterfaceImplementations.Length != 0) return true;
                if (type.AllInterfaces.SelectMany(i => i.GetMembers()).OfType<IMethodSymbol>().Any(m => SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(m), method))) return true;
                return method.DeclaredAccessibility != Accessibility.Private && SymbolEqualityComparer.Default.Equals(type, ComponentOwner(type));
            }
            private static bool SameComponent(INamedTypeSymbol target, ISymbol owner)
            {
                var a = ComponentOwner(target);
                var b = ComponentOwner(owner as INamedTypeSymbol ?? owner.ContainingType);
                return a != null && b != null && SymbolEqualityComparer.Default.Equals(a, b);
            }
            private static bool OwnLock(IOperation expression, ISymbol owner)
            {
                var field = Unwrap(expression) as IFieldReferenceOperation;
                return field != null && field.Field.DeclaredAccessibility == Accessibility.Private && SameComponent(field.Field.ContainingType, owner);
            }
            private static bool OperationalReceived(IMethodSymbol target, ISymbol owner)
            {
                return Received(target, owner) || OperationalReceivedType(target.ContainingType, owner);
            }
            //◆ The declared supply of a capability type: construction, the calling operation's own parameters,
            //◆ Lifetime's declared operations, and (R4) for an Entry the offers its own assembly's composition
            //◆ factories deliberately return. A parameter only supplies what callers already hold typed: R3 refuses
            //◆ manufacturing a capability by conversion.
            private static bool OperationalReceivedType(INamedTypeSymbol type, ISymbol owner)
            {
                if (type == null) return false;
                var self = owner as INamedTypeSymbol ?? owner.ContainingType;
                if (self != null && (self.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, type)) || DerivedCapabilities(self).Any(d => Covers(d, type)))) return true;
                var method = owner as IMethodSymbol;
                if (DeclaredOperation(method) && method.Parameters.Any(p => Covers(p.Type, type))) return true;
                foreach (var t in ComponentContexts(self))
                {
                    if (t.InstanceConstructors.SelectMany(c => c.Parameters).Any(p => Covers(p.Type, type))) return true;
                    //◆ Lifetime's declared operations may supply callbacks retained until retirement. This is declared
                    //◆ type provenance, not proof of instance origin, capture safety or a completed join.
                    if (Kind(owner) == "Lifetime" && t.GetMembers().OfType<IMethodSymbol>().Where(DeclaredOperation).SelectMany(c => c.Parameters).Any(p => Covers(p.Type, type))) return true;
                }
                if (Kind(owner) == "Entry" && owner.ContainingAssembly != null && Derive(ComposedSeeds(owner.ContainingAssembly)).Any(d => Covers(d, type))) return true;
                return false;
            }
            //◆ R4: what the Entry's own assembly's Composition-kind factories return: an offered/required interface, or
            //◆ the interface properties of a returned offer class declared in a wiring file.
            private static IEnumerable<INamedTypeSymbol> ComposedSeeds(IAssemblySymbol assembly)
            {
                foreach (var type in AllTypes(assembly.GlobalNamespace))
                {
                    if (Kind(type) != "Composition") continue;
                    foreach (var factory in type.GetMembers().OfType<IMethodSymbol>().Where(f => f.IsStatic && f.MethodKind == MethodKind.Ordinary))
                    {
                        var returned = factory.ReturnType as INamedTypeSymbol;
                        if (returned == null) continue;
                        if (returned.TypeKind == TypeKind.Interface) yield return returned;
                        else if (returned.TypeKind == TypeKind.Class && Kind(returned) == "Composition")
                            foreach (var offered in returned.GetMembers().OfType<IPropertySymbol>().Select(p => p.Type).OfType<INamedTypeSymbol>().Where(p => p.TypeKind == TypeKind.Interface)) yield return offered;
                    }
                }
            }
            private static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceSymbol space)
            {
                foreach (var type in space.GetTypeMembers()) yield return type;
                foreach (var inner in space.GetNamespaceMembers()) foreach (var type in AllTypes(inner)) yield return type;
            }
            private static bool RootClock(IMethodSymbol m, ISymbol owner)
            {
                string kind = Kind(owner);
                return (kind == "Entry" || kind == "Composition") && Bcl(m.ContainingType, "System.TimeProvider") && m.Name == "get_System" && BoundaryGuard.Classify(owner.ContainingAssembly.Identity.Name).Role == Role.Entry;
            }
            private static bool ActivityTarget(IMethodSymbol m, ISymbol owner)
            {
                if (m.ContainingType.TypeKind == TypeKind.Delegate) return OperationalReceived(m, owner);
                //◆ R1/R5: the received clock's instance members, and the standard provider-aware helpers over it; the
                //◆ static ambient System clock is refused before any kind admission.
                if (Bcl(m.ContainingType, "System.TimeProvider")) return !m.IsStatic && OperationalReceived(m, owner);
                if (Bcl(m.ContainingType, "System.Threading.Tasks.TimeProviderTaskExtensions")) return m.Parameters.Length > 0 && OperationalReceivedType(m.Parameters[0].Type as INamedTypeSymbol, owner);
                if (Bcl(m.ContainingType, "System.Threading.ITimer")) return true;
                if (TrustedAsyncType(m.ContainingType)) return true;
                if (!Corlib(m.ContainingType)) return false;
                string ns = m.ContainingNamespace.ToDisplayString();
                //◆ The bounded native join/capture semantics of these activity primitives remain unit behavioral
                //◆ obligations.
                return ns == "System.Threading" || ns == "System.Threading.Tasks";
            }
            private static bool TrustedAsyncType(ITypeSymbol type)
            {
                var t = type as INamedTypeSymbol;
                if (t == null || t.ContainingAssembly == null) return false;
                string identity = t.ContainingAssembly.Identity.ToString();
                string name = FullName(t.OriginalDefinition);
                return identity == "Microsoft.Bcl.AsyncInterfaces, Version=9.0.0.20, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51" && name == "System.IAsyncDisposable" ||
                    identity == "System.Threading.Tasks.Extensions, Version=4.2.0.1, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51" && (name == "System.Threading.Tasks.ValueTask" || name == "System.Threading.Tasks.ValueTask`1" || name == "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable" || name == "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1");
            }
            private static bool StartupTarget(IMethodSymbol m, IOperation operation)
            {
                if (Framework(m.ContainingType, "System.Environment")) return m.Name == "GetEnvironmentVariable" || m.Name == "GetCommandLineArgs";
                if (Framework(m.ContainingType, "System.Console")) return m.Name == "Write" || m.Name == "WriteLine" || StandardErrorReceiver(m, operation);
                if (Framework(m.ContainingType, "System.IO.TextWriter")) return StandardErrorLine(m) && StandardErrorRead(Receiver(operation));
                if (Framework(m.ContainingType, "System.ArgumentException")) return CaughtRefusalText(m, operation);
                if (Framework(m.ContainingType, "System.Lazy`1")) return true;
                return Corlib(m.ContainingType) && (m.ContainingType.SpecialType == SpecialType.System_String || m.ContainingType.SpecialType != SpecialType.None && m.ContainingType.SpecialType != SpecialType.System_Object && m.ContainingType.SpecialType != SpecialType.System_Delegate && m.ContainingType.SpecialType != SpecialType.System_MulticastDelegate);
            }
            //◆ The startup/CLI boundary's one admitted standard-error presentation, for explaining its own refusal:
            //◆  exactly `Console.Error.WriteLine(TEXT)` written as one expression. The write is admitted only where
            //◆  its own direct receiver is that property read, and the read only where it is that write's own direct
            //◆  receiver, so Console.Out, every other Console and TextWriter member, and a stored, received,
            //◆  field-held or foreign writer all stay refused. Console.Write/WriteLine policy is unchanged.
            //◇ Decided on the resolved operation, like the own-package anchor above, because the receiver and not the
            //◇  member name is what holds this to the one stream a refusal may be explained on; a general TextWriter
            //◇  or Console capability would also reach the machine-readable stdout this boundary must leave alone.
            private static bool StandardErrorLine(IMethodSymbol m)
            {
                return m != null && !m.IsStatic && m.MethodKind == MethodKind.Ordinary && m.Name == "WriteLine"
                    && !m.IsGenericMethod && m.TypeArguments.Length == 0 && m.ReturnsVoid
                    && m.Parameters.Length == 1 && m.Parameters[0].RefKind == RefKind.None
                    && Special(m.Parameters[0].Type, SpecialType.System_String)
                    && Framework(m.ContainingType, "System.IO.TextWriter");
            }
            private static bool StandardErrorRead(IOperation operation)
            {
                var read = operation == null ? null : Unwrap(operation) as IPropertyReferenceOperation;
                return read != null && read.Instance == null && read.Property != null && read.Property.IsStatic
                    && read.Property.Name == "Error" && Framework(read.Property.ContainingType, "System.Console");
            }
            private static bool StandardErrorReceiver(IMethodSymbol m, IOperation operation)
            {
                if (m.MethodKind != MethodKind.PropertyGet || !m.IsStatic || m.Name != "get_Error" || m.Parameters.Length != 0) return false;
                if (!StandardErrorRead(operation)) return false;
                var write = Holder(operation) as IInvocationOperation;
                return write != null && StandardErrorLine(write.TargetMethod) && StandardErrorRead(write.Instance);
            }
            private static IOperation Receiver(IOperation operation)
            {
                var call = operation as IInvocationOperation;
                return call == null ? null : call.Instance;
            }
            private static IOperation Holder(IOperation operation)
            {
                var parent = operation == null ? null : operation.Parent;
                while (parent is IConversionOperation) parent = parent.Parent;
                return parent;
            }
            //◆ The refusal text of the exception a catch clause actually caught, as exactly System.ArgumentException's
            //◆  own Message override read on that catch variable. A stored, received, field-held or rethrown
            //◆  exception, a System.Exception.Message read (including from a derived catch that does not override
            //◆  it), and every other exception member stay refused, here and in every other role: no general
            //◆  exception access, reflection or message capability is granted anywhere by this rule.
            //◇ The catch origin does survive in the operation tree: the receiver is a local whose single declaration
            //◇  is the catch clause's own declaration syntax, which no ordinary local, parameter or field presents.
            private static bool CaughtRefusalText(IMethodSymbol m, IOperation operation)
            {
                if (m.MethodKind != MethodKind.PropertyGet || m.IsStatic || m.Name != "get_Message" || m.Parameters.Length != 0) return false;
                var read = operation as IPropertyReferenceOperation;
                var caught = read == null || read.Instance == null ? null : Unwrap(read.Instance) as ILocalReferenceOperation;
                if (caught == null || caught.Local == null || !Framework(caught.Local.Type, "System.ArgumentException")) return false;
                ImmutableArray<SyntaxReference> declarations = caught.Local.DeclaringSyntaxReferences;
                return declarations.Length == 1 && (declarations[0].GetSyntax() as CatchDeclarationSyntax) != null;
            }
            private const string TimeIdentity = "Microsoft.Bcl.TimeProvider, Version=9.0.0.20, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51";
            private static bool Bcl(ITypeSymbol type, string metadataName)
            {
                var t = type == null ? null : type.OriginalDefinition as INamedTypeSymbol;
                return t != null && t.ContainingAssembly != null && t.ContainingAssembly.Identity.ToString() == TimeIdentity && FullName(t) == metadataName;
            }
            private static bool SuppliedTime(IMethodSymbol m)
            {
                return !m.IsStatic && Bcl(m.ContainingType, "System.TimeProvider") && (m.Name == "GetUtcNow" || m.Name == "GetTimestamp" || m.Name == "GetElapsedTime" || m.Name == "get_TimestampFrequency");
            }
            //◆ CreateTimer on the received provider only as a using declaration's initializer; Change and Dispose only
            //◆ on such a local.
            private static bool ScopedTimer(IMethodSymbol m, IOperation operation, ISymbol owner)
            {
                var invocation = operation as IInvocationOperation;
                if (invocation == null) return false;
                if (Bcl(m.ContainingType, "System.TimeProvider") && m.Name == "CreateTimer") return Received(m, owner) && UsingInitializer(invocation.Syntax);
                if (!(Bcl(m.ContainingType, "System.Threading.ITimer") && (m.Name == "Change" || m.Name == "Dispose")) && !TimerDisposal(m, invocation)) return false;
                var local = Unwrap(invocation.Instance) as ILocalReferenceOperation;
                return local != null && local.Local.DeclaringSyntaxReferences.Any(r => r.GetSyntax().Ancestors().OfType<UsingStatementSyntax>().Any());
            }
            private static bool ConstructionSite(ISymbol owner)
            {
                var method = owner as IMethodSymbol;
                return method != null && method.MethodKind == MethodKind.Constructor && !method.IsStatic || owner is IFieldSymbol && !owner.IsStatic;
            }
            private static bool AutoGetter(IMethodSymbol m)
            {
                if (m.MethodKind != MethodKind.PropertyGet || m.IsStatic || m.IsVirtual || m.IsAbstract || m.IsOverride || m.ContainingType.TypeKind == TypeKind.Interface) return false;
                var refs = m.DeclaringSyntaxReferences;
                return refs.Length > 0 && refs.All(r => { var accessor = r.GetSyntax() as AccessorDeclarationSyntax; return accessor != null && accessor.Body == null && accessor.ExpressionBody == null; });
            }
            private static bool InAttribute(IOperation operation) { return operation.Syntax.AncestorsAndSelf().Any(n => n is AttributeSyntax); }
            private static bool IsWriteTarget(IOperation operation)
            {
                var parent = operation.Parent;
                var assignment = parent as IAssignmentOperation; if (assignment != null) return assignment.Target == operation;
                var step = parent as IIncrementOrDecrementOperation; if (step != null) return step.Target == operation;
                var argument = parent as IArgumentOperation;
                return argument != null && argument.Parameter != null && (argument.Parameter.RefKind == RefKind.Ref || argument.Parameter.RefKind == RefKind.Out);
            }
            //◆ One write-location judgement. Write sites: simple, compound and deconstruction assignment, ++/--, ref
            //◆ and out arguments, and taking a writable reference (a ref local's initializer, ref reassignment, return
            //◆ ref). Each site's destination is resolved to its leaves (tuple elements, declaration expressions, both
            //◆ arms of a conditional ref). Type-level and member-local: no inter-procedural alias, escape or instance
            //◆ analysis.
            private static IEnumerable<KeyValuePair<IOperation, bool>> WriteSites(IOperation operation, ISymbol owner, IInvocationOperation invocation, IObjectCreationOperation creation)
            {
                var assignment = operation as IAssignmentOperation;
                var simple = operation as ISimpleAssignmentOperation;
                if (simple != null && simple.IsRef) { foreach (var leaf in Leaves(simple.Value)) yield return new KeyValuePair<IOperation, bool>(leaf, true); }
                else if (assignment != null) foreach (var leaf in Leaves(assignment.Target)) yield return new KeyValuePair<IOperation, bool>(leaf, false);
                var step = operation as IIncrementOrDecrementOperation;
                if (step != null) foreach (var leaf in Leaves(step.Target)) yield return new KeyValuePair<IOperation, bool>(leaf, false);
                var arguments = invocation != null ? invocation.Arguments : creation != null ? creation.Arguments : ImmutableArray<IArgumentOperation>.Empty;
                foreach (var argument in arguments)
                    if (argument.Parameter != null && (argument.Parameter.RefKind == RefKind.Ref || argument.Parameter.RefKind == RefKind.Out))
                        foreach (var leaf in Leaves(argument.Value)) yield return new KeyValuePair<IOperation, bool>(leaf, argument.Parameter.RefKind == RefKind.Ref);
                var declarator = operation as IVariableDeclaratorOperation;
                if (declarator != null && declarator.Symbol.RefKind == RefKind.Ref && declarator.Initializer != null)
                    foreach (var leaf in Leaves(declarator.Initializer.Value)) yield return new KeyValuePair<IOperation, bool>(leaf, true);
                var returned = operation as IReturnOperation;
                var method = returned == null ? null : SemanticOwnerMethod(returned) ?? owner as IMethodSymbol;
                if (returned != null && returned.ReturnedValue != null && method != null && method.RefKind == RefKind.Ref)
                    foreach (var leaf in Leaves(returned.ReturnedValue)) yield return new KeyValuePair<IOperation, bool>(leaf, true);
            }
            private static IMethodSymbol SemanticOwnerMethod(IOperation operation)
            {
                for (var o = operation.Parent; o != null; o = o.Parent) { var lambda = o as IAnonymousFunctionOperation; if (lambda != null) return lambda.Symbol; var local = o as ILocalFunctionOperation; if (local != null) return local.Symbol; }
                return null;
            }
            private static IEnumerable<IOperation> Leaves(IOperation destination)
            {
                destination = Unwrap(destination);
                var tuple = destination as ITupleOperation;
                if (tuple != null) { foreach (var element in tuple.Elements) foreach (var leaf in Leaves(element)) yield return leaf; yield break; }
                var declaration = destination as IDeclarationExpressionOperation;
                if (declaration != null) { foreach (var leaf in Leaves(declaration.Expression)) yield return leaf; yield break; }
                var conditional = destination as IConditionalOperation;
                if (conditional != null && conditional.IsRef) { foreach (var leaf in Leaves(conditional.WhenTrue)) yield return leaf; foreach (var leaf in Leaves(conditional.WhenFalse)) yield return leaf; yield break; }
                if (destination != null) yield return destination;
            }
            //◆ The permission of one destination leaf. Pure kinds: only their own fields in their own constructor,
            //◆ locals and fresh local arrays. Non-pure kinds: locals and parameter variables (a ref/out parameter's
            //◆ referent was judged where the caller took the reference), the writer's own component, fresh local or
            //◆ own-field arrays, and, for Mechanism only, a supplied array (its port's transfer) or a writable
            //◆ reference returned by an external call. A writable reference is judged where it is taken: its referent
            //◆ receives no ownership merely because a local now holds it.
            private static void JudgeWrite(OperationAnalysisContext c, string kind, IOperation leaf, bool takesReference)
            {
                var owner = c.ContainingSymbol;
                var method = owner as IMethodSymbol;
                bool constructor = method != null && method.MethodKind == MethodKind.Constructor;
                string problem = null;
                var field = leaf as IFieldReferenceOperation;
                var property = leaf as IPropertyReferenceOperation;
                if (field != null && field.Field.IsConst) return;
                if (field != null || property != null)
                {
                    ISymbol member = field != null ? (ISymbol)field.Field : property.Property;
                    if (Pure(kind))
                    {
                        if (field != null && !OwnConstructor(c, field.Field)) problem = "Pure body mutates retained state: " + field.Field;
                        if (property != null && !(property.Property.SetMethod == null && OwnConstructor(c, property.Property))) problem = "Pure body assigns a property (setter dispatch)";
                    }
                    else if (Kind(member.ContainingType) != "External" && !SameComponent(member.ContainingType, owner)) problem = kind + " writes another component's representation: " + member;
                }
                else if (leaf is IInstanceReferenceOperation)
                {
                    if (Pure(kind) && !constructor) problem = "Pure body replaces its whole instance (this) outside construction";
                }
                else if (leaf is IParameterReferenceOperation)
                {
                    if (Pure(kind) && ((IParameterReferenceOperation)leaf).Parameter.RefKind != RefKind.None) problem = "Pure body writes retained, by-reference or non-local array state";
                }
                else if (leaf is ILocalReferenceOperation)
                {
                    if (Pure(kind) && ((ILocalReferenceOperation)leaf).Local.RefKind != RefKind.None) problem = "Pure body writes retained, by-reference or non-local array state";
                }
                else if (leaf is IArrayElementReferenceOperation)
                {
                    var root = Unwrap(((IArrayElementReferenceOperation)leaf).ArrayReference);
                    var rootLocal = root as ILocalReferenceOperation;
                    var rootField = root as IFieldReferenceOperation;
                    bool fresh = rootLocal != null && FreshLocal(c, rootLocal.Local);
                    bool own = !Pure(kind) && rootField != null && SameComponent(rootField.Field.ContainingType, owner);
                    if (!fresh && !own && kind != "Mechanism") problem = Pure(kind) ? "Pure body writes retained, by-reference or non-local array state" : kind + " writes into a borrowed array: " + root.Syntax;
                }
                else if (takesReference && kind != "Mechanism")
                {
                    var call = leaf as IInvocationOperation;
                    if (Pure(kind) || call == null || !SameComponent(call.TargetMethod.ContainingType, owner)) problem = kind + " takes a writable reference to storage it does not own: " + leaf.Syntax;
                }
                if (problem != null) Emit(c, Pure(kind) ? Target : Capability, problem);
            }
            //◆ A local array is fresh only if it is created by its own declaration and nothing else in the member
            //◆ (closures and local functions included) writes the local again: no assignment, deconstruction leaf,
            //◆ ref/out argument or writable reference bound to it. Conservative and member-local; an array that escapes
            //◆ is not tracked.
            private static bool FreshLocal(OperationAnalysisContext c, ILocalSymbol local)
            {
                if (local.RefKind != RefKind.None) return false;
                //◆ Created by its declaration, as the compiler binds it: `new byte[2]`, `new byte[] { 1, 2 }` and the
                //◆ bare `byte[] b = { 1, 2 }` all bind the declarator's initializer to an array creation.
                bool created = local.DeclaringSyntaxReferences.Any(r =>
                {
                    var d = r.GetSyntax() as VariableDeclaratorSyntax;
                    if (d == null || d.Initializer == null) return false;
                    var declarator = c.Compilation.GetSemanticModel(d.SyntaxTree).GetOperation(d) as IVariableDeclaratorOperation;
                    var initializer = declarator == null ? null : declarator.Initializer ?? (declarator.Parent as IVariableDeclarationOperation)?.Initializer;
                    return initializer != null && Unwrap(initializer.Value) is IArrayCreationOperation;
                });
                if (!created) return false;
                var root = c.Operation;
                while (root.Parent != null) root = root.Parent;
                foreach (var operation in root.Descendants())
                {
                    IEnumerable<IOperation> written = Enumerable.Empty<IOperation>();
                    var assignment = operation as IAssignmentOperation; if (assignment != null) written = Leaves(assignment.Target);
                    var argument = operation as IArgumentOperation; if (argument != null && argument.Parameter != null && (argument.Parameter.RefKind == RefKind.Ref || argument.Parameter.RefKind == RefKind.Out)) written = Leaves(argument.Value);
                    var simple = operation as ISimpleAssignmentOperation; if (simple != null && simple.IsRef) written = written.Concat(Leaves(simple.Value));
                    var declarator = operation as IVariableDeclaratorOperation; if (declarator != null && declarator.Symbol.RefKind == RefKind.Ref && declarator.Initializer != null) written = Leaves(declarator.Initializer.Value);
                    if (written.Any(w => { var l = w as ILocalReferenceOperation; return l != null && SymbolEqualityComparer.Default.Equals(l.Local, local); })) return false;
                }
                return true;
            }
            //◆ One capability-origin judgement (R3): the target is a first-party offered/required interface or a type
            //◆ parameter, and the source's static type does not already cover it. A State or other own-unit class
            //◆ target is own memory, not authority.
            private static bool ManufacturesAuthority(ITypeSymbol from, ITypeSymbol to)
            {
                if (to == null || SymbolEqualityComparer.Default.Equals(from, to)) return false;
                if (to.TypeKind == TypeKind.TypeParameter) return true;
                var target = to as INamedTypeSymbol;
                if (target == null || target.TypeKind != TypeKind.Interface) return false;
                string kind = Kind(target);
                return (kind == "Offered" || kind == "Required") && !Covers(from, target);
            }
            private static bool OwnConstructor(OperationAnalysisContext c, ISymbol member)
            {
                var method = c.ContainingSymbol as IMethodSymbol;
                return method != null && method.MethodKind == MethodKind.Constructor && !member.IsStatic && SymbolEqualityComparer.Default.Equals(member.ContainingType, method.ContainingType);
            }
            private static void Emit(OperationAnalysisContext c, DiagnosticDescriptor rule, string message) { c.ReportDiagnostic(Diagnostic.Create(rule, c.Operation.Syntax.GetLocation(), message)); }
            private static bool UsingInitializer(SyntaxNode creation)
            {
                var node = creation.Parent;
                while (node is ParenthesizedExpressionSyntax || node is CastExpressionSyntax) node = node.Parent;
                var clause = node as EqualsValueClauseSyntax;
                var declarator = clause == null ? null : clause.Parent as VariableDeclaratorSyntax;
                var declaration = declarator == null ? null : declarator.Parent as VariableDeclarationSyntax;
                return declaration != null && declaration.Parent is UsingStatementSyntax;
            }

            //◆ A generic declared in a pure kind assumes closed type arguments, so `new T()` and calls through T inside
            //◆ it stay pure. Each use of a constructed pure generic is checked where it is instantiated: every type
            //◆ argument is a pure argument, or a type parameter of a pure generic (whose own instantiations are checked
            //◆ the same way). No flow analysis is needed.
            private static string OpenInstantiation(ISymbol member)
            {
                if (member == null) return null;
                var method = member as IMethodSymbol;
                if (method != null && method.IsGenericMethod && Pure(Kind(method)))
                {
                    string open = OpenArgument(method.TypeArguments);
                    if (open != null) return method.OriginalDefinition.ToDisplayString() + " with " + open;
                }
                for (var t = member as INamedTypeSymbol ?? member.ContainingType; t != null; t = t.ContainingType)
                {
                    if (!t.IsGenericType || SymbolEqualityComparer.Default.Equals(t, t.OriginalDefinition) || !Pure(Kind(t))) continue;
                    string open = OpenArgument(t.TypeArguments);
                    if (open != null) return t.OriginalDefinition.ToDisplayString() + " with " + open;
                }
                return null;
            }
            //◆ A pure argument: a type whose construction and members are pure targets. A closed transport shape (a
            //◆ Required observation) or an interface is not one: inside a pure generic its constructor or dispatch
            //◆ would run unchecked.
            private static bool PureArgument(ITypeSymbol type)
            {
                if (type == null) return false;
                var parameter = type as ITypeParameterSymbol;
                if (parameter != null) return Pure(Kind(parameter.ContainingSymbol));
                if (type.TypeKind == TypeKind.Enum) return true;
                if (type.SpecialType != SpecialType.None && type.SpecialType != SpecialType.System_Object && type.SpecialType != SpecialType.System_Delegate && type.SpecialType != SpecialType.System_MulticastDelegate && type.SpecialType != SpecialType.System_IntPtr && type.SpecialType != SpecialType.System_UIntPtr && Corlib(type)) return true;
                if (Framework(type, "System.TimeSpan") || Framework(type, "System.DateTimeOffset")) return true;
                var named = type as INamedTypeSymbol;
                if (named == null) return false;
                if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && Corlib(named) || Immutable(named, "System.Collections.Immutable.ImmutableArray`1")) return named.TypeArguments.All(PureArgument);
                return named.TypeKind != TypeKind.Interface && named.TypeKind != TypeKind.Delegate && Kind(named) == "Value" && SafeType(named);
            }
            private static string OpenArgument(ImmutableArray<ITypeSymbol> arguments)
            {
                foreach (var argument in arguments)
                {
                    if (!PureArgument(argument)) return argument.ToDisplayString();
                }
                return null;
            }

            //◆ Implicit dispatch with no operator method: string concatenation calls ToString on a non-string operand,
            //◆ and using calls Dispose on its resource. Each resolved target goes through TargetProblem. Admitted
            //◆ without user code: object, ValueType and Enum ToString, char and bool (culture-invariant), the scoped
            //◆ carriers' lifetime and a Protocol's scoped timer. Pure kinds and Lifetime refuse culture-dependent
            //◆ primitive formatting/concatenation; their narrow invariant form is AdmittedInvariantText. Entry and
            //◆ Mechanism retain their broader startup/technology target profiles. Unknown dispatch (interface, type
            //◆ parameter, object, unsealed class) is refused.
            private static IEnumerable<string> ImplicitDispatch(OperationAnalysisContext c, string kind, IBinaryOperation binary, ICompoundAssignmentOperation compound)
            {
                var operands = new List<IOperation>();
                if (binary != null && binary.OperatorMethod == null && binary.OperatorKind == BinaryOperatorKind.Add && Special(binary.Type, SpecialType.System_String)) { operands.Add(binary.LeftOperand); operands.Add(binary.RightOperand); }
                if (compound != null && compound.OperatorMethod == null && compound.OperatorKind == BinaryOperatorKind.Add && Special(compound.Target.Type, SpecialType.System_String)) operands.Add(compound.Value);
                foreach (var operand in operands)
                {
                    var type = Unwrap(operand).Type;
                    if (type == null || type.TypeKind == TypeKind.Enum || Special(type, SpecialType.System_String) || Special(type, SpecialType.System_Char) || Special(type, SpecialType.System_Boolean)) continue;
                    string problem = Dispatched(type, "ToString", kind, c);
                    if (problem != null) yield return "ToString through string concatenation: " + problem;
                }
                var usingOperation = c.Operation as IUsingOperation;
                if (usingOperation == null) yield break;
                var resources = new List<ITypeSymbol>();
                var declarations = usingOperation.Resources as IVariableDeclarationGroupOperation;
                if (declarations != null) resources.AddRange(declarations.Declarations.SelectMany(d => d.Declarators).Select(d => d.Symbol.Type));
                else if (usingOperation.Resources != null) resources.Add(Unwrap(usingOperation.Resources).Type);
                foreach (var type in resources)
                {
                    if (type == null || Carrier(type) || (kind == "Protocol" || kind == "Lifetime") && Bcl(type, "System.Threading.ITimer")) continue;
                    string problem = Dispatched(type, "Dispose", kind, c);
                    if (problem != null) yield return "Dispose through using: " + problem;
                }
            }
            private static string Dispatched(ITypeSymbol type, string name, string kind, OperationAnalysisContext c)
            {
                if (kind == "Mechanism" && type != null && Kind(type) == "External") return null;
                var named = type as INamedTypeSymbol;
                //◆ R5: outside the pure kinds, an implicit call on a trusted framework class is checked as the same
                //◆ explicit call resolves; interfaces, object and first-party or third-party unsealed classes stay
                //◆ unknown implementations.
                bool frameworkClass = named != null && named.TypeKind == TypeKind.Class && !Pure(kind) && FrameworkAssembly(named);
                if (named == null || named.TypeKind == TypeKind.Interface || Special(named, SpecialType.System_Object) || named.TypeKind == TypeKind.Class && !named.IsSealed && !frameworkClass)
                    return kind == "Test" || kind == "NativeTest" ? null : name + " on " + type + " dispatches to an unknown implementation";
                IMethodSymbol target = null;
                if (name == "Dispose")
                {
                    var dispose = c.Compilation.GetSpecialType(SpecialType.System_IDisposable).GetMembers("Dispose").FirstOrDefault();
                    target = dispose == null ? null : named.FindImplementationForInterfaceMember(dispose) as IMethodSymbol;
                    if (target == null) return "no resolvable Dispose on " + type;
                }
                else
                {
                    for (var t = named; t != null && target == null; t = t.BaseType) target = t.GetMembers(name).OfType<IMethodSymbol>().FirstOrDefault(x => !x.IsStatic && x.Parameters.Length == 0);
                    if (target == null) return "no resolvable ToString on " + type;
                    if (Special(target.ContainingType, SpecialType.System_Object) || Special(target.ContainingType, SpecialType.System_ValueType) || Special(target.ContainingType, SpecialType.System_Enum)) return null;
                }
                return TargetProblem(target, kind, c.ContainingSymbol, null);
            }

            internal void CheckOperation(OperationAnalysisContext c)
            {
                var tree = c.Operation.Syntax.SyntaxTree;
                bool production = InScope(tree);
                if (!production && !InTests(tree)) return;
                string kind = production ? KindOf(tree) : NativeOwner(tree) ? "NativeTest" : "Test";
                if (kind == "Unknown" || InAttribute(c.Operation) || InSentinel(c.Operation)) return;
                IMethodSymbol target = null;
                var inv = c.Operation as IInvocationOperation; if (inv != null) target = inv.TargetMethod;
                var creation = c.Operation as IObjectCreationOperation; if (creation != null) target = creation.Constructor;
                var prop = c.Operation as IPropertyReferenceOperation; if (prop != null) target = prop.Property.GetMethod ?? prop.Property.SetMethod;
                //◆ A property written (assignment, compound, ++/--, ref) dispatches its setter, which is checked like
                //◆ any call.
                if (prop != null && prop.Property.SetMethod != null && IsWriteTarget(prop)) target = prop.Property.SetMethod;
                var conv = c.Operation as IConversionOperation; if (conv != null) target = conv.OperatorMethod;
                var binary = c.Operation as IBinaryOperation; if (binary != null) target = binary.OperatorMethod;
                var unary = c.Operation as IUnaryOperation; if (unary != null) target = unary.OperatorMethod;
                //◆ User-defined ++/-- and compound assignment dispatch to their operator (and its conversions) without
                //◆ an explicit call.
                var stepOperation = c.Operation as IIncrementOrDecrementOperation; if (stepOperation != null) target = stepOperation.OperatorMethod;
                var compoundOperation = c.Operation as ICompoundAssignmentOperation; if (compoundOperation != null) target = compoundOperation.OperatorMethod;
                var targets = new List<IMethodSymbol> { target };
                if (prop != null && prop.Property.GetMethod != null && SymbolEqualityComparer.Default.Equals(target, prop.Property.SetMethod) && (prop.Parent is ICompoundAssignmentOperation || prop.Parent is IIncrementOrDecrementOperation)) targets.Add(prop.Property.GetMethod);
                if (compoundOperation != null) { targets.Add(compoundOperation.InConversion.MethodSymbol); targets.Add(compoundOperation.OutConversion.MethodSymbol); }
                //◆ An event += or -= calls the resolved add or remove accessor; outside the pure kinds, which refuse
                //◆ event assignment wholesale below, that accessor is checked like an explicit call.
                var eventAssignment = c.Operation as IEventAssignmentOperation;
                var eventReference = eventAssignment == null ? null : Unwrap(eventAssignment.EventReference) as IEventReferenceOperation;
                if (eventReference != null && !Pure(kind)) targets.Add(eventAssignment.Adds ? eventReference.Event.AddMethod : eventReference.Event.RemoveMethod);
                var methodReference = c.Operation as IMethodReferenceOperation;
                if (methodReference != null) targets.Add(methodReference.Method);
                if (!production)
                {
                    foreach (var dispatched in targets.Where(t => t != null))
                    {
                        string problem = TargetProblem(dispatched, kind, c.ContainingSymbol, c.Operation);
                        if (problem != null) Emit(c, Target, kind + " cannot use " + problem);
                    }
                    foreach (string problem in ImplicitDispatch(c, kind, binary, compoundOperation)) Emit(c, Target, kind + " implicitly calls " + problem);
                    if (c.Operation.Kind == OperationKind.DynamicInvocation || c.Operation.Kind == OperationKind.DynamicMemberReference || c.Operation.Kind == OperationKind.DynamicObjectCreation)
                        Emit(c, Target, "Test uses unresolved dynamic dispatch");
                    return;
                }
                if (creation != null && ValueMisuse(creation.Type) != null) Emit(c, Shape, kind + " constructs non-closed Value shape " + ValueMisuse(creation.Type));
                var fieldReference = c.Operation as IFieldReferenceOperation;
                if (fieldReference != null && !fieldReference.Field.IsConst && !Pure(kind))
                {
                    string fieldKind = Kind(fieldReference.Field);
                    bool ownObservation = fieldKind == "Required" && SymbolEqualityComparer.Default.Equals(fieldReference.Field.ContainingAssembly, c.ContainingSymbol.ContainingAssembly);
                    if (fieldKind != "External" && !Pure(fieldKind) && !SameComponent(fieldReference.Field.ContainingType, c.ContainingSymbol) && !ownObservation) Emit(c, Capability, kind + " reads another component's representation field: " + fieldReference.Field);
                }
                string instantiation = OpenInstantiation(target) ?? OpenInstantiation(methodReference == null ? null : methodReference.Method) ?? OpenInstantiation(fieldReference == null ? null : fieldReference.Field);
                if (instantiation != null) Emit(c, Shape, kind + " instantiates the pure generic " + instantiation + ", which is not a pure argument (a closed Value, primitive, admitted corlib value or a pure generic's type parameter)");
                if (c.Operation.Kind == OperationKind.TypeParameterObjectCreation && !Pure(kind)) Emit(c, Target, kind + " cannot construct a type parameter (new T()): its constructor is unknown here");
                if (kind != "Unknown")
                    foreach (string implicitProblem in ImplicitDispatch(c, kind, binary, compoundOperation)) Emit(c, Target, kind + " implicitly calls " + implicitProblem);
                foreach (var dispatched in targets.Where(t => t != null))
                {
                    string problem = TargetProblem(dispatched, kind, c.ContainingSymbol, c.Operation);
                    if (problem != null) Emit(c, (Kind(dispatched) == "Offered" || Kind(dispatched) == "Required") && !Pure(kind) ? Capability : Target, kind + " cannot use " + problem);
                }
                bool dynamicDispatch = c.Operation.Kind == OperationKind.DynamicInvocation || c.Operation.Kind == OperationKind.DynamicMemberReference || c.Operation.Kind == OperationKind.DynamicObjectCreation;
                if (dynamicDispatch && !Pure(kind) && kind != "State" && kind != "Protocol") Emit(c, Target, kind + " uses unresolved dynamic dispatch");
                if (c.Operation.Kind == OperationKind.Await && (kind == "Composition" || kind == "Entry" || kind == "Required" || kind == "Offered")) Emit(c, Target, kind + " cannot own asynchronous activity");
                var awaitOperation = c.Operation as IAwaitOperation;
                if (awaitOperation != null && (kind == "Lifetime" || kind == "Mechanism") && !Framework(awaitOperation.Operation.Type, "System.Threading.Tasks.Task") && !Framework(awaitOperation.Operation.Type, "System.Threading.Tasks.Task`1") && !Framework(awaitOperation.Operation.Type, "System.Runtime.CompilerServices.ConfiguredTaskAwaitable") && !Framework(awaitOperation.Operation.Type, "System.Runtime.CompilerServices.ConfiguredTaskAwaitable`1") && !Framework(awaitOperation.Operation.Type, "System.Runtime.CompilerServices.YieldAwaitable") && !TrustedAsyncType(awaitOperation.Operation.Type)) Emit(c, Target, kind + " awaits an unassessed custom awaiter");
                //◆ R3: a capability is never manufactured. Every conversion, implicit or explicit (dynamic included),
                //◆ every type test and declaration pattern that manufactures authority (ManufacturesAuthority) is
                //◆ refused in every non-pure kind; capabilities arrive typed through construction or an operation
                //◆ contract (a private parameter grants nothing).
                ITypeSymbol testedType = null, testedFrom = null;
                if (conv != null) { testedType = conv.Type; testedFrom = conv.Operand.Type; }
                var typeTest = c.Operation as IIsTypeOperation; if (typeTest != null) { testedType = typeTest.TypeOperand; testedFrom = typeTest.ValueOperand.Type; }
                var declarationPattern = c.Operation as IDeclarationPatternOperation; if (declarationPattern != null) { testedType = declarationPattern.MatchedType; testedFrom = declarationPattern.InputType; }
                if (!Pure(kind) && testedFrom != null && ManufacturesAuthority(testedFrom, testedType))
                    Emit(c, Capability, kind + " converts " + testedFrom + " into " + testedType + " that it does not already hold; capabilities and type-parameter values arrive typed through construction or an operation contract");
                foreach (var site in WriteSites(c.Operation, c.ContainingSymbol, inv, creation)) JudgeWrite(c, kind, site.Key, site.Value);
                var lockOperation = c.Operation as ILockOperation;
                if (lockOperation != null && kind == "Protocol") Emit(c, Target, "Protocol owns no monitor; the memory State owns its short critical section");
                if (lockOperation != null && kind == "State" && !OwnLock(lockOperation.LockedValue, c.ContainingSymbol)) Emit(c, Target, "State locks only its own private memory field");
                if (lockOperation != null && (kind == "Composition" || kind == "Entry" || kind == "Required" || kind == "Offered")) Emit(c, Target, kind + " cannot own a monitor activity");
                if (Pure(kind))
                {
                    if (creation != null && Carrier(creation.Type) && !UsingInitializer(creation.Syntax)) Emit(c, Escape, "Memory carrier " + creation.Type + " must be created as a using declaration's initializer");
                    var field = c.Operation as IFieldReferenceOperation;
                    if (field != null && field.Field.IsStatic && !InertStatic(field.Field, c.ContainingSymbol)) Emit(c, Target, "Pure body reads mutable or static external state: " + field.Field);
                    if (c.Operation.Kind == OperationKind.DynamicInvocation || c.Operation.Kind == OperationKind.DynamicMemberReference || c.Operation.Kind == OperationKind.DynamicObjectCreation || c.Operation.Kind == OperationKind.Await || c.Operation.Kind == OperationKind.EventAssignment || c.Operation.Kind == OperationKind.Lock) Emit(c, Target, "Pure body uses " + c.Operation.Kind);
                    var dc = c.Operation as IDelegateCreationOperation;
                    if (dc != null && !(dc.Target is IAnonymousFunctionOperation)) Emit(c, Target, "Delegate from an unadmitted target");
                }
                if (kind == "Protocol" || kind == "State")
                {
                    //◆ No resolved target (dynamic) and no supported async operation profile (await) in State or
                    //◆ Protocol: both fail closed, as in the pure kinds. Asynchronous activity is Lifetime/Mechanism
                    //◆ scope.
                    if (c.Operation.Kind == OperationKind.DynamicInvocation || c.Operation.Kind == OperationKind.DynamicMemberReference || c.Operation.Kind == OperationKind.DynamicObjectCreation) Emit(c, Target, kind + " uses " + c.Operation.Kind + ": dynamic dispatch has no resolved target");
                    if (c.Operation.Kind == OperationKind.Await) Emit(c, Target, kind + " uses await: no async operation profile is admitted for " + kind);
                    ISymbol member = null; ITypeSymbol memberType = null;
                    var staticField = c.Operation as IFieldReferenceOperation; if (staticField != null && staticField.Field.IsStatic) { member = staticField.Field; memberType = staticField.Field.Type; }
                    if (prop != null && prop.Property.IsStatic) { member = prop.Property; memberType = prop.Property.Type; }
                    bool external = member != null && !SameComponent(member.ContainingType, c.ContainingSymbol);
                    if (external && !SafeType(memberType) && !Framework(memberType, "System.Threading.CancellationToken")) Emit(c, Capability, kind + " acquires ambient " + memberType + " through static " + member + "; capabilities arrive through construction");
                    //◆ Another type's static field is shared external state, as in the pure kinds: only constants and
                    //◆ static readonly TimeSpan/ImmutableArray values are inert. The owner's own statics are its own
                    //◆ memory.
                    else if (external && staticField != null && !InertStatic(staticField.Field, c.ContainingSymbol)) Emit(c, Target, kind + " reads mutable or static external state: " + staticField.Field);
                }
                if (kind == "Protocol" && inv != null && (Kind(inv.TargetMethod) == "Offered" || Kind(inv.TargetMethod) == "Required") && !Received(inv.TargetMethod, c.ContainingSymbol)) Emit(c, Capability, "Surface is not received: " + inv.TargetMethod.ContainingType);
            }

            internal void CheckLocal(SyntaxNodeAnalysisContext c)
            {
                if (!InScope(c.Node.SyntaxTree)) return;
                var local = c.SemanticModel.GetDeclaredSymbol(c.Node) as ILocalSymbol;
                string kind = KindOf(c.Node.SyntaxTree);
                if (local != null && kind != "Unknown" && ValueMisuse(local.Type) != null) c.ReportDiagnostic(Diagnostic.Create(Shape, c.Node.GetLocation(), kind + " local " + local.Name + " uses non-closed Value shape " + ValueMisuse(local.Type)));
                if (kind == "Protocol" && local != null && Bcl(local.Type, "System.Threading.ITimer") && !c.Node.Ancestors().OfType<UsingStatementSyntax>().Any(u => u.Declaration != null && u.Declaration.Variables.Contains(c.Node))) c.ReportDiagnostic(Diagnostic.Create(Escape, c.Node.GetLocation(), "Protocol timer is directly owned by a using local"));
                if (!Pure(kind)) return;
                if (local != null && Carrier(local.Type) && !c.Node.Ancestors().OfType<UsingStatementSyntax>().Any(u => u.Declaration != null && u.Declaration.Variables.Contains(c.Node))) c.ReportDiagnostic(Diagnostic.Create(Escape, c.Node.GetLocation(), "Memory carrier must be directly declared in using"));
            }

            internal void CheckResourceReference(SyntaxNodeAnalysisContext c)
            {
                if (!InScope(c.Node.SyntaxTree)) return;
                ISymbol symbol = c.SemanticModel.GetSymbolInfo(c.Node).Symbol;
                var local = symbol as ILocalSymbol; var parameter = symbol as IParameterSymbol;
                ITypeSymbol type = local != null ? local.Type : parameter != null ? parameter.Type : null;
                if (KindOf(c.Node.SyntaxTree) == "Protocol" && Bcl(type, "System.Threading.ITimer"))
                {
                    var timerUse = c.SemanticModel.GetOperation(c.Node);
                    if (timerUse == null) return;
                    var timerParent = timerUse.Parent;
                    while (timerParent is IConversionOperation) timerParent = timerParent.Parent;
                    var timerCall = timerParent as IInvocationOperation;
                    bool admitted = timerCall != null && Unwrap(timerCall.Instance) == timerUse && ScopedTimer(timerCall.TargetMethod, timerCall, c.ContainingSymbol);
                    if (c.Node.Ancestors().Any(n => n is AnonymousFunctionExpressionSyntax || n is LocalFunctionStatementSyntax)) admitted = false;
                    if (!admitted) c.ReportDiagnostic(Diagnostic.Create(Escape, c.Node.GetLocation(), "Scoped timer escapes its operation or is captured: " + symbol));
                    return;
                }
                if (!Pure(KindOf(c.Node.SyntaxTree))) return;
                if (!Carrier(type)) return;
                var op = c.SemanticModel.GetOperation(c.Node);
                if (op == null) return;
                IOperation parent = op.Parent;
                while (parent is IConversionOperation) parent = parent.Parent;
                bool allowed = false;
                var invocation = parent as IInvocationOperation;
                if (invocation != null && invocation.Instance == op) allowed = AdmittedMemory(invocation.TargetMethod, invocation);
                var property = parent as IPropertyReferenceOperation;
                if (property != null && property.Instance == op)
                {
                    var accessor = property.Property.SetMethod != null && IsWriteTarget(property) ? property.Property.SetMethod : property.Property.GetMethod;
                    allowed = accessor != null && AdmittedMemory(accessor, property);
                }
                var argument = parent as IArgumentOperation;
                if (argument != null)
                {
                    var construct = argument.Parent as IObjectCreationOperation;
                    if (construct != null) allowed = AdmittedMemory(construct.Constructor, construct);
                    var call = argument.Parent as IInvocationOperation;
                    if (call != null) allowed = call.TargetMethod.DeclaredAccessibility == Accessibility.Private && SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, c.ContainingSymbol.ContainingType) && !Deferred(call.TargetMethod);
                }
                if (c.Node.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any() || c.Node.Ancestors().OfType<LocalFunctionStatementSyntax>().Any()) allowed = false;
                if (!allowed) c.ReportDiagnostic(Diagnostic.Create(Escape, c.Node.GetLocation(), "Unsupported scoped resource use/escape: " + symbol));
            }

            //◆ The calls the compiler generates for foreach (GetEnumerator, MoveNext, Current, Dispose) and
            //◆ deconstruction (Deconstruct and its conversions) go through TargetProblem in every constrained kind, as
            //◆ concatenation and using do. A surface target in a non-pure kind is a capability finding, as for an
            //◆ explicit call.
            internal void CheckImplicit(SyntaxNodeAnalysisContext c)
            {
                if (!Governed(c.Node.SyntaxTree)) return;
                string kind = InScope(c.Node.SyntaxTree) ? KindOf(c.Node.SyntaxTree) : NativeOwner(c.Node.SyntaxTree) ? "NativeTest" : "Test";
                if (kind == "Unknown") return;
                var loop = c.Node as CommonForEachStatementSyntax;
                if (loop != null)
                {
                    var variable = loop as ForEachVariableStatementSyntax;
                    if (variable != null) ReportDeconstruction(c, kind, c.SemanticModel.GetDeconstructionInfo(variable), loop);
                    if (c.SemanticModel.GetTypeInfo(loop.Expression).Type is IArrayTypeSymbol) return;
                    var info = c.SemanticModel.GetForEachStatementInfo(loop);
                    var loopOperation = c.SemanticModel.GetOperation(loop);
                    //◆ The compiler names IDisposable.Dispose; the call lands on the enumerator's own implementation
                    //◆ when its type is known (as for using), and stays unknown dispatch when the enumerator is an
                    //◆ interface.
                    var dispose = info.DisposeMethod;
                    var enumerator = info.GetEnumeratorMethod == null ? null : info.GetEnumeratorMethod.ReturnType as INamedTypeSymbol;
                    if (dispose != null && enumerator != null && enumerator.TypeKind != TypeKind.Interface && (enumerator.IsSealed || enumerator.IsValueType))
                        dispose = enumerator.FindImplementationForInterfaceMember(dispose) as IMethodSymbol ?? dispose;
                    foreach (var m in new[] { info.GetEnumeratorMethod, info.MoveNextMethod, info.CurrentProperty == null ? null : info.CurrentProperty.GetMethod, dispose })
                    {
                        if (m == null) continue;
                        string problem = TargetProblem(m, kind, c.ContainingSymbol, loopOperation);
                        if (problem != null) c.ReportDiagnostic(Diagnostic.Create(ImplicitRule(m, kind), loop.GetLocation(), kind + " implicit foreach target: " + problem));
                    }
                    return;
                }
                var assignment = c.Node as AssignmentExpressionSyntax;
                if (assignment != null && (assignment.Left is TupleExpressionSyntax || assignment.Left is DeclarationExpressionSyntax)) ReportDeconstruction(c, kind, c.SemanticModel.GetDeconstructionInfo(assignment), assignment);
            }
            private static DiagnosticDescriptor ImplicitRule(IMethodSymbol target, string kind) { return (Kind(target) == "Offered" || Kind(target) == "Required") && !Pure(kind) ? Capability : Target; }
            private static void ReportDeconstruction(SyntaxNodeAnalysisContext c, string kind, DeconstructionInfo info, SyntaxNode at)
            {
                foreach (var m in new[] { info.Method, info.Conversion.HasValue ? info.Conversion.Value.MethodSymbol : null })
                {
                    if (m == null) continue;
                    string problem = TargetProblem(m, kind, c.ContainingSymbol, null);
                    if (problem != null) c.ReportDiagnostic(Diagnostic.Create(ImplicitRule(m, kind), at.GetLocation(), kind + " implicit deconstruction target: " + problem));
                }
                foreach (var nested in info.Nested) ReportDeconstruction(c, kind, nested, at);
            }
        }
    }
}
