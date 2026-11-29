using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Immutable;

namespace ControleFinanceiro.Analyzers;

/// <summary>
/// CF0014: classe, struct, interface ou record sem membros declarado com corpo vazio, no lugar da forma sem corpo
/// (<c>class C;</c>). O corpo com comentário ou diretiva fica de fora.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyBodyAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Regra = new(
        id: "CF0014",
        title: "Tipo sem membros declarado com corpo vazio",
        messageFormat: "'{0}' não tem membros: declare-o sem corpo, com ';' no lugar de '{{ }}'",
        category: Catalogo.Categoria,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: Catalogo.Url + "#cf0014");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Regra];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Analisar,
            SyntaxKind.ClassDeclaration,
            SyntaxKind.StructDeclaration,
            SyntaxKind.InterfaceDeclaration,
            SyntaxKind.RecordDeclaration,
            SyntaxKind.RecordStructDeclaration);
    }

    private static void Analisar(SyntaxNodeAnalysisContext context)
    {
        TypeDeclarationSyntax tipo = (TypeDeclarationSyntax)context.Node;
        SyntaxToken abre = tipo.OpenBraceToken;
        SyntaxToken fecha = tipo.CloseBraceToken;
        if (!abre.IsKind(SyntaxKind.OpenBraceToken) || abre.IsMissing || fecha.IsMissing || tipo.Members.Count > 0)
            return;

        SyntaxTriviaList[] trivias = [abre.GetPreviousToken().TrailingTrivia, abre.LeadingTrivia, abre.TrailingTrivia, fecha.LeadingTrivia];
        if (trivias.SelectMany(lista => lista).All(EspacoOuQuebraLinha))
        {
            Location corpo = Location.Create(tipo.SyntaxTree, TextSpan.FromBounds(abre.SpanStart, fecha.Span.End));
            context.ReportDiagnostic(Diagnostic.Create(Regra, corpo, tipo.Identifier.ValueText));
        }
    }

    private static bool EspacoOuQuebraLinha(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia);
    }
}
