using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace ControleFinanceiro.Analyzers.Tests;

/// <summary>
/// Compila um trecho de código em memória e devolve o que o analisador aponta nele. O trecho tem de compilar: com um
/// erro de compilação, o analisador olharia para uma árvore que o código real nunca teria.
/// </summary>
internal static class Analise
{
    private static readonly MetadataReference[] _referencias = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(caminho => MetadataReference.CreateFromFile(caminho))
        .ToArray();

    /// <param name="aliasesExternos">
    /// Os aliases de uma referência a mais, a este assembly, para que o trecho compile com <c>extern alias</c>.
    /// </param>
    public static async Task<Diagnostic[]> ApontarAsync(
        DiagnosticAnalyzer analisador,
        string codigo,
        params string[] aliasesExternos)
    {
        SyntaxTree arvore = CSharpSyntaxTree.ParseText(
            codigo,
            new CSharpParseOptions(LanguageVersion.Latest),
            path: "Codigo.cs");
        // Liga também o diagnóstico que vem desligado por padrão, como o CF0006, que o .editorconfig liga só em src.
        ImmutableDictionary<string, ReportDiagnostic> ligados = analisador.SupportedDiagnostics
            .ToImmutableDictionary(regra => regra.Id, _ => ReportDiagnostic.Warn);
        CSharpCompilation compilacao = CSharpCompilation.Create(
            "Analise",
            [arvore],
            ComAliasesExternos(aliasesExternos),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                specificDiagnosticOptions: ligados));

        compilacao.GetDiagnostics()
            .Where(diagnostico => diagnostico.Severity == DiagnosticSeverity.Error)
            .Should().BeEmpty();

        ImmutableArray<Diagnostic> apontados = await compilacao
            .WithAnalyzers([analisador])
            .GetAnalyzerDiagnosticsAsync();
        return apontados.ToArray();
    }

    private static MetadataReference[] ComAliasesExternos(string[] aliasesExternos)
    {
        if (aliasesExternos.Length == 0)
            return _referencias;

        MetadataReference comAliases = MetadataReference.CreateFromFile(
            typeof(Analise).Assembly.Location,
            new MetadataReferenceProperties(aliases: aliasesExternos.ToImmutableArray()));
        return [.. _referencias, comAliases];
    }
}
