using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace ControleFinanceiro.Analyzers;

/// <summary>
/// CF0008: lista de usings fora da ordem do formatador de imports do Roslyn (<see cref="OrdemUsings"/>). Cada unidade de
/// compilação e cada namespace tem a sua lista, com os externs e os usings juntos, e a lista com diretiva de
/// pré-processador entre os usings fica de fora, como no formatador.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UsingDirectiveOrderAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Regra = new(
        id: "CF0008",
        title: "Usings fora de ordem",
        messageFormat: "'{0}' fora de ordem: vem antes de '{1}'; ordene os usings em ordem alfabética, com os System.* entre os demais",
        category: Catalogo.Categoria,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: Catalogo.Url + "#cf0008");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Regra];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Analisar,
            SyntaxKind.CompilationUnit,
            SyntaxKind.NamespaceDeclaration,
            SyntaxKind.FileScopedNamespaceDeclaration);
    }

    private static void Analisar(SyntaxNodeAnalysisContext context)
    {
        SyntaxNode[] diretivas = Diretivas(context.Node);
        if (diretivas.Length < 2 || TemPreProcessadorEntre(diretivas))
            return;

        for (int i = 1; i < diretivas.Length; i++)
        {
            if (OrdemUsings.Comparar(diretivas[i - 1], diretivas[i]) > 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Regra,
                    diretivas[i].GetLocation(),
                    diretivas[i].WithoutTrivia().ToString(),
                    diretivas[i - 1].WithoutTrivia().ToString()));
                return;
            }
        }
    }

    private static SyntaxNode[] Diretivas(SyntaxNode lista)
    {
        (SyntaxList<ExternAliasDirectiveSyntax> externs, SyntaxList<UsingDirectiveSyntax> usings) = lista switch
        {
            CompilationUnitSyntax unidade => (unidade.Externs, unidade.Usings),
            BaseNamespaceDeclarationSyntax ns => (ns.Externs, ns.Usings),
            _ => (default, default),
        };
        return externs
            .Cast<SyntaxNode>()
            .Concat(usings)
            .OrderBy(diretiva => diretiva.SpanStart)
            .ToArray();
    }

    /// <summary>
    /// Se há diretiva de pré-processador entre o primeiro e o último token da lista: a trivia inicial de todo token
    /// menos o primeiro e a trivia final de todo token menos o último.
    /// </summary>
    private static bool TemPreProcessadorEntre(SyntaxNode[] diretivas)
    {
        SyntaxToken primeiro = diretivas[0].GetFirstToken();
        SyntaxToken ultimo = diretivas[diretivas.Length - 1].GetLastToken();
        return diretivas
            .SelectMany(diretiva => diretiva.DescendantTokens())
            .Any(token => (token != primeiro && token.LeadingTrivia.Any(trivia => trivia.IsDirective))
                || (token != ultimo && token.TrailingTrivia.Any(trivia => trivia.IsDirective)));
    }
}
