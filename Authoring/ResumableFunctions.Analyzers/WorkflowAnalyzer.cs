using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ResumableFunctions.Analyzers
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class WorkflowAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticIdWF000 = "WF000";
        public const string DiagnosticIdWF001 = "WF001";
        public const string DiagnosticIdWF003 = "WF003";
        public const string DiagnosticIdWF004 = "WF004";
        public const string DiagnosticIdWF005 = "WF005";
        public const string DiagnosticIdWF006 = "WF006";
        public const string DiagnosticIdWF007 = "WF007";
        public const string DiagnosticIdWF103 = "WF103";
        public const string DiagnosticIdWF201 = "WF201";
        public const string DiagnosticIdWF202 = "WF202";
        public const string DiagnosticIdWF203 = "WF203";
        public const string DiagnosticIdWF204 = "WF204";
        public const string DiagnosticIdWF205 = "WF205";
        public const string DiagnosticIdWF206 = "WF206";
        public const string DiagnosticIdWF207 = "WF207";
        public const string DiagnosticIdWF208 = "WF208";
        public const string DiagnosticIdWF209 = "WF209";
        public const string DiagnosticIdWF008 = "WF008";
        public const string DiagnosticIdWF009 = "WF009";

        private static readonly DiagnosticDescriptor WF000 = new DiagnosticDescriptor(
            DiagnosticIdWF000,
            "Strict No-Closure Enforcement",
            "Lambda expression captures local variable/parameter '{0}' from the outer scope, violating the strict no-closure constraint. Pass state explicitly using '.WithState(state)' or move it to the state POCO parameter.",
            "Workflow.Safety",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "All builder callbacks must be closure-free to allow compilation and persistence.");

        private static readonly DiagnosticDescriptor WF001 = new DiagnosticDescriptor(
            DiagnosticIdWF001,
            "Unsupported Sub-Workflow Execution",
            "Iterating directly over a sub-workflow using 'await foreach' is unsupported. Yield execution to the Runner via 'yield return WaitSubWorkflow(...)' instead.",
            "Workflow.Serialization",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF003 = new DiagnosticDescriptor(
            DiagnosticIdWF003,
            "No Anonymous Types",
            "Passing anonymous type to '.WithState()' is disallowed. Use a state class/record POCO to ensure serialization stability.",
            "Workflow.Serialization",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF004 = new DiagnosticDescriptor(
            DiagnosticIdWF004,
            "No Unserializable Locals",
            "Local variable '{0}' of type '{1}' is unserializable (IDisposable, Stream, or SqlConnection cannot be declared as local variables)",
            "Workflow.Serialization",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF005 = new DiagnosticDescriptor(
            DiagnosticIdWF005,
            "Unserializable State Object",
            "Passing object '{0}' of type '{1}' to '.WithState()' is disallowed because it is unserializable (delegates, IDisposable, or streams cannot be serialized)",
            "Workflow.Safety",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF006 = new DiagnosticDescriptor(
            DiagnosticIdWF006,
            "Yield Inside Using Block",
            "Yield return statement is not allowed inside a using block or while a using declaration is active",
            "Workflow.Serialization",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF007 = new DiagnosticDescriptor(
            DiagnosticIdWF007,
            "Invalid AsyncLocal Capture",
            "Access to AsyncLocal/HttpContext is invalid within a workflow. Ambient thread contexts do not survive workflow dehydration/rehydration.",
            "Workflow.Serialization",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF103 = new DiagnosticDescriptor(
            DiagnosticIdWF103,
            "Mutable Class Property inside Parallel Closures",
            "Mutating class field/property '{0}' inside a parallel GroupWait closure can cause race conditions",
            "Workflow.Purity",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF201 = new DiagnosticDescriptor(
            DiagnosticIdWF201,
            "Unsealed Workflow Container",
            "Workflow container class '{0}' must be marked as sealed to guarantee perfect AssemblyQualifiedName resolution",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF202 = new DiagnosticDescriptor(
            DiagnosticIdWF202,
            "Overloaded Workflow Methods",
            "Workflow method '{0}' returning IAsyncEnumerable<Wait> must not be overloaded to prevent routing ambiguity",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF203 = new DiagnosticDescriptor(
            DiagnosticIdWF203,
            "Impure Match Logic",
            "Using custom C# method call '{0}' inside MatchIf is warned. It cannot be parsed by Orchestrator for Tier 1.5 indexing, causing fallback to heavy Runner evaluation.",
            "Workflow.Routing",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF204 = new DiagnosticDescriptor(
            DiagnosticIdWF204,
            "Missing Wait Name",
            "Wait name is mandatory. Wait definition '{0}' must specify a non-empty name.",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF205 = new DiagnosticDescriptor(
            DiagnosticIdWF205,
            "Duplicate Wait Name",
            "Wait name '{0}' is already defined in workflow '{1}'. Wait names must be unique within a workflow.",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF206 = new DiagnosticDescriptor(
            DiagnosticIdWF206,
            "Sub-Workflow Must Be Private",
            "Sub-workflow method '{0}' must be private to prevent usage outside of its parent workflow container",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF207 = new DiagnosticDescriptor(
            DiagnosticIdWF207,
            "Sub-Workflow Attribute in Invalid Class",
            "Sub-workflow method '{0}' is decorated with [SubWorkflow] but the containing class does not inherit from WorkflowContainer",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF208 = new DiagnosticDescriptor(
            DiagnosticIdWF208,
            "Sub-Workflow Missing Attribute",
            "Sub-workflow method '{0}' must be decorated with [SubWorkflow] attribute",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        private static readonly DiagnosticDescriptor WF209 = new DiagnosticDescriptor(
            DiagnosticIdWF209,
            "Missing Workflow Attribute",
            "Workflow container class '{0}' is missing [WorkflowAttribute]. Concrete workflow classes must have the attribute.",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        // WF008: redundant hand-off of a workflow container member
        private static readonly DiagnosticDescriptor WF008 = new DiagnosticDescriptor(
            DiagnosticIdWF008,
            "Redundant WithState Hand-off",
            "'{0}' is a member of the workflow container and is already available inside the matcher and wait callbacks. Pass only stack locals and method parameters to '.WithState(...)'; container members are rebound to the live instance.",
            "Workflow.Safety",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Container properties/fields are serialized with the workflow instance. Handing them off freezes a snapshot at wait-creation time and duplicates it into the persisted wait payload.");

        // WF009: redundant hand-off of the workflow input state parameter
        private static readonly DiagnosticDescriptor WF009 = new DiagnosticDescriptor(
            DiagnosticIdWF009,
            "Input State Hand-off",
            "'{0}' is the workflow input state parameter. Copy the values you need into container properties or locals, then read those inside the matcher instead of passing the whole POCO to '.WithState(...)'.",
            "Workflow.Safety",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Persisting the input state POCO per wait duplicates it into the workflow snapshot and freezes stale values.");

        public const string DiagnosticIdWFUnsafeState = "WF_ERR_UNSAFE_STATE";

        private static readonly DiagnosticDescriptor WF_ERR_UNSAFE_STATE = new DiagnosticDescriptor(
            DiagnosticIdWFUnsafeState,
            "Local variable across wait boundary",
            "Local variable '{0}' is accessed across a yield return boundary. Move this variable to the state POCO to ensure serialization safety.",
            "Workflow.Safety",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public const string DiagnosticIdWF210 = "WF210";

        private static readonly DiagnosticDescriptor WF210 = new DiagnosticDescriptor(
            DiagnosticIdWF210,
            "Missing Run Method",
            "Workflow container class '{0}' must implement a public/protected 'Run' method returning IAsyncEnumerable<WaitInfrastructureDto>",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        // WF211: Workflow method must accept state parameter
        public const string DiagnosticIdWF211 = "WF211";

        private static readonly DiagnosticDescriptor WF211 = new DiagnosticDescriptor(
            DiagnosticIdWF211,
            "Workflow Must Accept State Parameter",
            "Workflow method '{0}' must accept a state DTO parameter. Add a parameter (e.g., 'Run(MyState state)').",
            "Workflow.Structure",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        // WF010: Write to a member excluded from the snapshot
        public const string DiagnosticIdWF010 = "WF010";
        private static readonly DiagnosticDescriptor WF010 = new DiagnosticDescriptor(
            DiagnosticIdWF010,
            "Ignored state member is written",
            "Member '{0}' is excluded from serialization but workflow method '{1}' writes to it. The value is lost at the next yield; keep it in a serialized member.",
            "Workflow.Serialization",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        // WF011: Interface or abstract typed state member
        public const string DiagnosticIdWF011 = "WF011";
        private static readonly DiagnosticDescriptor WF011 = new DiagnosticDescriptor(
            DiagnosticIdWF011,
            "State member cannot be reconstructed",
            "Member '{0}' is declared as '{1}', which cannot be reconstructed from the persisted snapshot. Use a concrete type or supply polymorphic metadata.",
            "Workflow.Serialization",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        // WF400: Self-recursive sub-workflow
        public const string DiagnosticIdWF400 = "WF400";
        private static readonly DiagnosticDescriptor WF400 = new DiagnosticDescriptor(
            DiagnosticIdWF400,
            "Self-recursive sub-workflow",
            "Sub-workflow '{0}' passes itself to WaitSubWorkflow. Unbounded recursion grows the persisted snapshot without limit; prefer a flat loop over a state property.",
            "Workflow.Structure",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        // WF300: Version bumped — archive required
        public const string DiagnosticIdWF300 = "WF300";
        private static readonly DiagnosticDescriptor WF300 = new DiagnosticDescriptor(
            DiagnosticIdWF300,
            "Workflow version incremented",
            "Workflow '{0}' version bumped from {1} to {2}. Apply 'Archive V{1} and generate schema' code fix.",
            "Workflow.Versioning",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        // WF301: Schema drift in archived file
        public const string DiagnosticIdWF301 = "WF301";
        private static readonly DiagnosticDescriptor WF301 = new DiagnosticDescriptor(
            DiagnosticIdWF301,
            "Archived workflow schema drift",
            "Property '{0}' in archived '{1}' changed or was {2}. This breaks the serialization contract in '{3}'.",
            "Workflow.Versioning",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(
            WF000, WF001, WF003, WF004, WF005, WF006, WF007, WF008, WF009, WF010, WF011, WF103, WF201, WF202, WF203, WF204, WF205, WF206, WF207, WF208, WF209, WF_ERR_UNSAFE_STATE, WF210, WF211, WF300, WF301, WF400);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
            context.RegisterSyntaxNodeAction(AnalyzeInvocationExpression, SyntaxKind.InvocationExpression);
            context.RegisterSyntaxNodeAction(AnalyzeYieldStatement, SyntaxKind.YieldReturnStatement, SyntaxKind.YieldBreakStatement);
            context.RegisterSyntaxNodeAction(AnalyzeAwaitForeach, SyntaxKind.ForEachStatement);
            context.RegisterSyntaxNodeAction(AnalyzeVariableDeclaration, SyntaxKind.VariableDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeMemberAccessExpression, SyntaxKind.SimpleMemberAccessExpression);
            context.RegisterSyntaxNodeAction(AnalyzeAssignmentExpression, SyntaxKind.SimpleAssignmentExpression);
            context.RegisterSyntaxNodeAction(AnalyzeIdentifierName, SyntaxKind.IdentifierName);
            context.RegisterSyntaxNodeAction(AnalyzeMethodDeclaration, SyntaxKind.MethodDeclaration);
        }

        private static void AnalyzeNamedType(SymbolAnalysisContext context)
        {
            Rules.StructureRules.AnalyzeNamedType(context, WF201, WF202, WF209, WF210, WF211);
            Rules.WaitRules.AnalyzeNamedType(context, WF204, WF205, WF206, WF207, WF208);
            Rules.VersioningRules.AnalyzeNamedType(context, WF300, WF301);
            Rules.SerializationRules.AnalyzeStateShape(context, WF011);
        }

        private static void AnalyzeAwaitForeach(SyntaxNodeAnalysisContext context)
        {
            Rules.SerializationRules.AnalyzeAwaitForeach(context, WF001);
        }

        private static void AnalyzeVariableDeclaration(SyntaxNodeAnalysisContext context)
        {
            Rules.SerializationRules.AnalyzeVariableDeclaration(context, WF004);
        }

        private static void AnalyzeYieldStatement(SyntaxNodeAnalysisContext context)
        {
            Rules.SerializationRules.AnalyzeYieldStatement(context, WF006);
        }

        private static void AnalyzeMemberAccessExpression(SyntaxNodeAnalysisContext context)
        {
            Rules.SerializationRules.AnalyzeMemberAccessExpression(context, WF007);
        }

        private static void AnalyzeIdentifierName(SyntaxNodeAnalysisContext context)
        {
            Rules.SerializationRules.AnalyzeIdentifierName(context, WF007);
        }

        private static void AnalyzeAssignmentExpression(SyntaxNodeAnalysisContext context)
        {
            Rules.PurityRules.AnalyzeAssignmentExpression(context, WF103);
            Rules.SerializationRules.AnalyzeIgnoredStateWrite(context, WF010);
        }

        private static void AnalyzeInvocationExpression(SyntaxNodeAnalysisContext context)
        {
            var invocation = (InvocationExpressionSyntax)context.Node;
            Rules.SerializationRules.AnalyzeWithStateInvocation(context, invocation, WF005);
            Rules.SerializationRules.AnalyzeWithStateAnonymousType(context, invocation, WF003);
            Rules.StateHandoffRules.AnalyzeWithStateInvocation(context, invocation, WF008, WF009);

            var methodSymbol = context.SemanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            if (methodSymbol == null) return;

            Rules.SerializationRules.AnalyzeWithStateShape(context, invocation, methodSymbol, WF011);
            Rules.SubWorkflowRules.AnalyzeInvocation(context, invocation, methodSymbol, WF400);
            Rules.ClosureRules.AnalyzeInvocation(context, invocation, methodSymbol, WF000);
            Rules.PurityRules.AnalyzeMatchIfPurity(context, invocation, methodSymbol, WF203);
        }

        internal static bool InheritsFromWorkflowContainer(INamedTypeSymbol? typeSymbol)
        {
            while (typeSymbol != null)
            {
                if (typeSymbol.ToDisplayString() == "ResumableFunctions.Authoring.WorkflowContainer" ||
                    typeSymbol.Name == "WorkflowContainer")
                {
                    return true;
                }
                typeSymbol = typeSymbol.BaseType;
            }
            return false;
        }

        internal static ITypeSymbol? GetWorkflowStateType(INamedTypeSymbol? typeSymbol)
        {
            if (typeSymbol == null) return null;
            
            // Check [Workflow] attribute first if present
            var workflowAttr = typeSymbol.GetAttributes().FirstOrDefault(a => 
                a.AttributeClass?.ToDisplayString() == "ResumableFunctions.Authoring.WorkflowAttribute" ||
                a.AttributeClass?.Name == "WorkflowAttribute");

            string startMethodName = "Run";
            if (workflowAttr != null)
            {
                // Check if StateType was specified explicitly in the attribute
                var stateTypeArg = workflowAttr.NamedArguments.FirstOrDefault(kv => kv.Key == "StateType").Value;
                if (stateTypeArg.Value is ITypeSymbol explicitStateType)
                {
                    return explicitStateType;
                }

                // Check if StartMethod was specified explicitly in the attribute
                var startMethodArg = workflowAttr.NamedArguments.FirstOrDefault(kv => kv.Key == "StartMethod").Value;
                if (startMethodArg.Value is string customStartMethodName && !string.IsNullOrEmpty(customStartMethodName))
                {
                    startMethodName = customStartMethodName;
                }
            }

            // Find the start point method
            var method = typeSymbol.GetMembers().OfType<IMethodSymbol>()
                .FirstOrDefault(m => m.Name == startMethodName && IsWorkflowMethod(m));

            if (method != null && method.Parameters.Length == 1)
            {
                return method.Parameters[0].Type;
            }

            return null;
        }

        internal static bool InheritsFromWait(ITypeSymbol? typeSymbol)
        {
            while (typeSymbol != null)
            {
                if (typeSymbol.ToDisplayString() == "ResumableFunctions.Authoring.Wait" ||
                    typeSymbol.Name == "Wait")
                {
                    return true;
                }
                typeSymbol = typeSymbol.BaseType;
            }
            return false;
        }

        internal static bool IsWorkflowMethod(IMethodSymbol? methodSymbol)
        {
            if (methodSymbol == null) return false;
            if (!InheritsFromWorkflowContainer(methodSymbol.ContainingType)) return false;

            return IsAsyncEnumerableOfWaitInfrastructureDto(methodSymbol.ReturnType)
                || IsAsyncEnumerableOfWait(methodSymbol.ReturnType);
        }

        internal static bool IsRawWorkflowMethod(IMethodSymbol? methodSymbol)
        {
            if (methodSymbol == null) return false;

            return IsAsyncEnumerableOfWaitInfrastructureDto(methodSymbol.ReturnType)
                || IsAsyncEnumerableOfWait(methodSymbol.ReturnType);
        }

        private static bool IsAsyncEnumerableOfWaitInfrastructureDto(ITypeSymbol? returnType)
        {
            if (returnType is not INamedTypeSymbol namedType) return false;

            if (namedType.ConstructedFrom?.ToDisplayString() == "System.Collections.Generic.IAsyncEnumerable<T>" ||
                namedType.Name == "IAsyncEnumerable")
            {
                var typeArg = namedType.TypeArguments.FirstOrDefault();
                if (typeArg != null)
                {
                    var typeArgName = typeArg.ToDisplayString();
                    if (typeArgName == "ResumableFunctions.Abstraction.DTOs.Waits.WaitInfrastructureDto" ||
                        typeArgName == "WaitInfrastructureDto")
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsAsyncEnumerableOfWait(ITypeSymbol? returnType)
        {
            if (returnType is not INamedTypeSymbol namedType) return false;

            if (namedType.ConstructedFrom?.ToDisplayString() == "System.Collections.Generic.IAsyncEnumerable<T>" ||
                namedType.Name == "IAsyncEnumerable")
            {
                var typeArg = namedType.TypeArguments.FirstOrDefault();
                if (typeArg != null && (InheritsFromWait(typeArg) || typeArg.Name == "Wait"))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool ImplementsDisposable(ITypeSymbol typeSymbol)
        {
            foreach (var iface in typeSymbol.AllInterfaces)
            {
                var name = iface.ToDisplayString();
                if (name == "System.IDisposable" || name == "System.IAsyncDisposable")
                {
                    return true;
                }
            }
            var selfName = typeSymbol.ToDisplayString();
            if (selfName == "System.IDisposable" || selfName == "System.IAsyncDisposable")
            {
                return true;
            }
            return false;
        }

        private static void AnalyzeMethodDeclaration(SyntaxNodeAnalysisContext context)
        {
            var methodDecl = (MethodDeclarationSyntax)context.Node;
            var methodSymbol = context.SemanticModel.GetDeclaredSymbol(methodDecl);
            if (methodSymbol == null) return;

            // WF211: Workflow method must accept state parameter checks are run in StructureRules.cs

            if (IsWorkflowMethod(methodSymbol))
            {
                var localVariables = new List<VariableDeclaratorSyntax>();
                var yieldReturns = new List<YieldStatementSyntax>();
                var identifierUsages = new Dictionary<string, List<IdentifierNameSyntax>>();

                var walker = new WorkflowMethodWalker(localVariables, yieldReturns, identifierUsages);
                walker.Visit(methodDecl.Body);

                foreach (var localVar in localVariables)
                {
                    var symbol = context.SemanticModel.GetDeclaredSymbol(localVar) as ILocalSymbol;
                    if (symbol == null) continue;

                    var name = symbol.Name;
                    if (!identifierUsages.TryGetValue(name, out var usages)) continue;

                    foreach (var yieldReturn in yieldReturns)
                    {
                        if (yieldReturn.SpanStart > localVar.SpanStart)
                        {
                            var unsafeUsage = usages.FirstOrDefault(u => u.SpanStart > yieldReturn.SpanStart && 
                                !yieldReturn.Span.Contains(u.Span) &&
                                SymbolEqualityComparer.Default.Equals(context.SemanticModel.GetSymbolInfo(u).Symbol, symbol));

                            if (unsafeUsage != null)
                            {
                                var diagnostic = Diagnostic.Create(WF_ERR_UNSAFE_STATE, localVar.Identifier.GetLocation(), name);
                                context.ReportDiagnostic(diagnostic);
                                break;
                            }
                        }
                    }
                }
            }
        }

        private class WorkflowMethodWalker : CSharpSyntaxWalker
        {
            private readonly List<VariableDeclaratorSyntax> _localVariables;
            private readonly List<YieldStatementSyntax> _yieldReturns;
            private readonly Dictionary<string, List<IdentifierNameSyntax>> _identifierUsages;

            public WorkflowMethodWalker(List<VariableDeclaratorSyntax> localVariables, List<YieldStatementSyntax> yieldReturns, Dictionary<string, List<IdentifierNameSyntax>> identifierUsages)
            {
                _localVariables = localVariables;
                _yieldReturns = yieldReturns;
                _identifierUsages = identifierUsages;
            }

            public override void VisitVariableDeclarator(VariableDeclaratorSyntax node)
            {
                _localVariables.Add(node);
                base.VisitVariableDeclarator(node);
            }

            public override void VisitYieldStatement(YieldStatementSyntax node)
            {
                if (node.IsKind(SyntaxKind.YieldReturnStatement))
                {
                    _yieldReturns.Add(node);
                }
                base.VisitYieldStatement(node);
            }

            public override void VisitIdentifierName(IdentifierNameSyntax node)
            {
                var name = node.Identifier.ValueText;
                if (!_identifierUsages.TryGetValue(name, out var list))
                {
                    list = new List<IdentifierNameSyntax>();
                    _identifierUsages[name] = list;
                }
                list.Add(node);
                base.VisitIdentifierName(node);
            }
        }
    }
}