using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace ControleFinanceiro.Analyzers;

/// <summary>
/// CF0017: <c>maybe.GetValueOrDefault() ?? throw ...</c> sobre um <c>Maybe&lt;T&gt;</c> do CSharpFunctionalExtensions.
/// O <c>GetValueOrThrow(exceção)</c> diz o mesmo numa chamada só.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MaybeCoalesceThrowAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Regra = new(
        id: "CF0017",
        title: "GetValueOrDefault() ?? throw no Maybe",
        messageFormat: "Use '{0}.GetValueOrThrow(exceção)' no lugar do GetValueOrDefault() ?? throw",
        category: Catalogo.Categoria,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: Catalogo.Url + "#cf0017");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Regra];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analisar, SyntaxKind.CoalesceExpression);
    }

    private static void Analisar(SyntaxNodeAnalysisContext context)
    {
        BinaryExpressionSyntax coalescencia = (BinaryExpressionSyntax)context.Node;
        if (coalescencia.Right is not ThrowExpressionSyntax
            || coalescencia.Left is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } chamada
            || chamada.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetValueOrDefault" } acesso)
            return;

        ITypeSymbol? receptor = context.SemanticModel.GetTypeInfo(acesso.Expression, context.CancellationToken).Type;
        if (receptor is INamedTypeSymbol { Name: "Maybe", IsGenericType: true } maybe
            && maybe.ContainingNamespace.ToDisplayString() == "CSharpFunctionalExtensions")
            context.ReportDiagnostic(Diagnostic.Create(Regra, coalescencia.GetLocation(), acesso.Expression.ToString()));
    }
}
