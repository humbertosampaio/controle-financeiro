using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace ControleFinanceiro.Analyzers;

/// <summary>
/// CF0016: texto do código com um <c>SELECT *</c> (ou <c>SELECT t.*</c>), em literal comum, verbatim, raw ou
/// interpolado. A consulta lista as colunas.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SelectAsteriskAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Regra = new(
        id: "CF0016",
        title: "SELECT * no SQL",
        messageFormat: "O SQL usa SELECT *: liste as colunas",
        category: Catalogo.Categoria,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: Catalogo.Url + "#cf0016");

    private static readonly Regex _selectAsterisco = new(
        @"\bSELECT\s+(?:DISTINCT\s+)?(?:\w+\.)?\*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Regra];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalisarLiteral, SyntaxKind.StringLiteralExpression);
        context.RegisterSyntaxNodeAction(AnalisarInterpolado, SyntaxKind.InterpolatedStringExpression);
    }

    private static void AnalisarLiteral(SyntaxNodeAnalysisContext context)
    {
        LiteralExpressionSyntax literal = (LiteralExpressionSyntax)context.Node;
        if (_selectAsterisco.IsMatch(literal.Token.ValueText))
            context.ReportDiagnostic(Diagnostic.Create(Regra, literal.GetLocation()));
    }

    /// <summary>Junta os trechos de texto, com um espaço no lugar de cada interpolação.</summary>
    private static void AnalisarInterpolado(SyntaxNodeAnalysisContext context)
    {
        InterpolatedStringExpressionSyntax interpolado = (InterpolatedStringExpressionSyntax)context.Node;
        StringBuilder texto = new();
        foreach (InterpolatedStringContentSyntax trecho in interpolado.Contents)
            texto.Append(trecho is InterpolatedStringTextSyntax textoFixo ? textoFixo.TextToken.ValueText : " ");

        if (_selectAsterisco.IsMatch(texto.ToString()))
            context.ReportDiagnostic(Diagnostic.Create(Regra, interpolado.GetLocation()));
    }
}
