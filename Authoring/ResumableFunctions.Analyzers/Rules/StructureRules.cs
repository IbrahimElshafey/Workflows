using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ResumableFunctions.Analyzers.Rules
{
    public static class StructureRules
    {
        public static void AnalyzeNamedType(SymbolAnalysisContext context, DiagnosticDescriptor wf201, DiagnosticDescriptor wf202, DiagnosticDescriptor wf209, DiagnosticDescriptor wf210, DiagnosticDescriptor wf211)
        {
            var typeSymbol = (INamedTypeSymbol)context.Symbol;
            if (typeSymbol.TypeKind != TypeKind.Class) return;

            bool inherits = WorkflowAnalyzer.InheritsFromWorkflowContainer(typeSymbol);
            var members = typeSymbol.GetMembers().OfType<IMethodSymbol>().ToList();
            bool hasRunMethod = members.Any(m => m.Name == "Run" && WorkflowAnalyzer.IsRawWorkflowMethod(m));

            if (inherits || hasRunMethod)
            {
                // WF201: Sealed class check
                if (inherits && !typeSymbol.IsSealed)
                {
                    var syntax = typeSymbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as ClassDeclarationSyntax;
                    if (syntax != null)
                    {
                        var diagnostic = Diagnostic.Create(wf201, syntax.Identifier.GetLocation(), typeSymbol.Name);
                        context.ReportDiagnostic(diagnostic);
                    }
                }

                // WF209: Missing Workflow Attribute
                if (!typeSymbol.IsAbstract && typeSymbol.Name != "TestWorkflow")
                {
                    var hasWorkflowAttr = typeSymbol.GetAttributes()
                        .Any(attr => attr.AttributeClass?.ToDisplayString() == "ResumableFunctions.Authoring.WorkflowAttribute" ||
                                    attr.AttributeClass?.Name == "WorkflowAttribute");
                    if (!hasWorkflowAttr)
                    {
                        var syntax = typeSymbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as ClassDeclarationSyntax;
                        if (syntax != null)
                        {
                            var diagnostic = Diagnostic.Create(wf209, syntax.Identifier.GetLocation(), typeSymbol.Name);
                            context.ReportDiagnostic(diagnostic);
                        }
                    }
                }

                // WF210: Missing Run Method check
                if (inherits && !typeSymbol.IsAbstract && typeSymbol.Name != "TestWorkflow")
                {
                    var workflowAttr = typeSymbol.GetAttributes().FirstOrDefault(a => 
                        a.AttributeClass?.ToDisplayString() == "ResumableFunctions.Authoring.WorkflowAttribute" ||
                        a.AttributeClass?.Name == "WorkflowAttribute");

                    string startMethodName = "Run";
                    if (workflowAttr != null)
                    {
                        var startMethodArg = workflowAttr.NamedArguments.FirstOrDefault(kv => kv.Key == "StartMethod").Value;
                        if (startMethodArg.Value is string customStartMethodName && !string.IsNullOrEmpty(customStartMethodName))
                        {
                            startMethodName = customStartMethodName;
                        }
                    }

                    var stateType = WorkflowAnalyzer.GetWorkflowStateType(typeSymbol);
                    var hasActualRunMethod = typeSymbol.GetMembers()
                        .OfType<IMethodSymbol>()
                        .Any(m => m.Name == startMethodName && 
                                  WorkflowAnalyzer.IsWorkflowMethod(m) &&
                                  (m.Parameters.Length == 0 || (stateType != null && m.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, stateType))));
                    if (!hasActualRunMethod)
                    {
                        var syntax = typeSymbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as ClassDeclarationSyntax;
                        if (syntax != null)
                        {
                            var diagnostic = Diagnostic.Create(wf210, syntax.Identifier.GetLocation(), typeSymbol.Name);
                            context.ReportDiagnostic(diagnostic);
                        }
                    }
                }

                // WF211: Workflow method must accept a state DTO parameter
                if (inherits)
                {
                    foreach (var method in members)
                    {
                        if (WorkflowAnalyzer.IsWorkflowMethod(method))
                        {
                            if (method.Parameters.Length != 1)
                            {
                                var syntax = method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as MethodDeclarationSyntax;
                                var location = syntax?.Identifier.GetLocation() ?? method.Locations.FirstOrDefault() ?? Location.None;
                                var diagnostic = Diagnostic.Create(wf211, location, method.Name);
                                context.ReportDiagnostic(diagnostic);
                            }
                        }
                    }
                }

                // WF202: No overloaded workflow methods
                if (inherits)
                {
                    var workflowMethods = typeSymbol.GetMembers()
                        .OfType<IMethodSymbol>()
                        .Where(WorkflowAnalyzer.IsWorkflowMethod)
                        .ToList();

                    var overloadedNames = workflowMethods
                        .GroupBy(m => m.Name)
                        .Where(g => g.Count() > 1)
                        .Select(g => g.Key)
                        .ToImmutableHashSet();

                    foreach (var method in workflowMethods)
                    {
                        if (overloadedNames.Contains(method.Name))
                        {
                            var syntax = method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as MethodDeclarationSyntax;
                            if (syntax != null)
                            {
                                var diagnostic = Diagnostic.Create(wf202, syntax.Identifier.GetLocation(), method.Name);
                                context.ReportDiagnostic(diagnostic);
                            }
                        }
                    }
                }
            }
        }
    }
}
