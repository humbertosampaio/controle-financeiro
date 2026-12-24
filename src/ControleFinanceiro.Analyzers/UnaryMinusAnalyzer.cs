using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace ControleFinanceiro.Analyzers;

/// <summary>CF0018: sinal de uma expressão invertido com o menos unário (<c>-(a + b)</c>), e não com <c>* -1</c>.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnaryMinusAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Regra = new(
        id: "CF0018",
        title: "Sinal invertido com o menos unário",
        messageFormat: "Multiplique por -1 para inverter o sinal, e não ponha um '-' antes da expressão",
        category: Catalogo.Categoria,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: Catalogo.Url + "#cf0018");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Regra];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analisar, SyntaxKind.UnaryMinusExpression);
    }

    private static void Analisar(SyntaxNodeAnalysisContext context)
    {
        PrefixUnaryExpressionSyntax inversao = (PrefixUnaryExpressionSyntax)context.Node;
        if (inversao.Operand is not (LiteralExpressionSyntax or IdentifierNameSyntax or MemberAccessExpressionSyntax))
            context.ReportDiagnostic(Diagnostic.Create(Regra, inversao.GetLocation()));
    }
}
