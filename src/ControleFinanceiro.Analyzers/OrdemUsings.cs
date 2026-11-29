using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Globalization;

namespace ControleFinanceiro.Analyzers;

/// <summary>
/// A ordem do formatador de imports do Roslyn, portada para cá porque os comparadores dele são internos ao Workspaces,
/// que os analisadores não referenciam. Espelha as instâncias <c>Normal</c> do
/// <c>UsingsAndExternAliasesDirectiveComparer</c>, do <c>NameSyntaxComparer</c>, do <c>TypeSyntaxComparer</c> e do
/// <c>TokenComparer</c>, que correspondem ao <c>dotnet_sort_system_directives_first = false</c> e ao
/// <c>dotnet_separate_import_directive_groups = false</c> do <c>.editorconfig</c>.
/// </summary>
internal static class OrdemUsings
{
    private const CompareOptions SemCaixa = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth;

    private const CompareOptions ComCaixa = CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth;

    private enum TipoDiretiva
    {
        ExternAlias,
        GlobalNamespace,
        GlobalStatic,
        GlobalAlias,
        Namespace,
        Static,
        Alias,
    }

    /// <summary>Compara duas diretivas, <see cref="ExternAliasDirectiveSyntax"/> ou <see cref="UsingDirectiveSyntax"/>.</summary>
    public static int Comparar(SyntaxNode primeira, SyntaxNode segunda)
    {
        int tipos = Tipo(primeira) - Tipo(segunda);
        if (tipos != 0)
            return tipos;

        if (primeira is ExternAliasDirectiveSyntax externPrimeira && segunda is ExternAliasDirectiveSyntax externSegunda)
            return CompararTokens(externPrimeira.Identifier, externSegunda.Identifier);

        UsingDirectiveSyntax usingPrimeira = (UsingDirectiveSyntax)primeira;
        UsingDirectiveSyntax usingSegunda = (UsingDirectiveSyntax)segunda;
        if (usingPrimeira.Alias is NameEqualsSyntax aliasPrimeira && usingSegunda.Alias is NameEqualsSyntax aliasSegunda)
        {
            int aliases = CompararTokens(aliasPrimeira.Name.Identifier, aliasSegunda.Name.Identifier);
            if (aliases == 0 && usingPrimeira.Name is not null && usingSegunda.Name is not null)
                return CompararNomes(usingPrimeira.Name, usingSegunda.Name);

            return aliases;
        }

        // A diretiva sem nome, que o compilador recusa, compara como igual, onde o Roslyn lançaria exceção.
        if (usingPrimeira.Name is null || usingSegunda.Name is null)
            return 0;

        return CompararNomes(usingPrimeira.Name, usingSegunda.Name);
    }

    private static TipoDiretiva Tipo(SyntaxNode diretiva)
    {
        if (diretiva is not UsingDirectiveSyntax usingDiretiva)
            return TipoDiretiva.ExternAlias;

        bool global = usingDiretiva.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword);
        if (usingDiretiva.Alias is not null)
            return global ? TipoDiretiva.GlobalAlias : TipoDiretiva.Alias;

        if (usingDiretiva.StaticKeyword.IsKind(SyntaxKind.StaticKeyword))
            return global ? TipoDiretiva.GlobalStatic : TipoDiretiva.Static;

        return global ? TipoDiretiva.GlobalNamespace : TipoDiretiva.Namespace;
    }

    private static int CompararNomes(NameSyntax? primeiro, NameSyntax? segundo)
    {
        if (primeiro == segundo)
            return 0;

        if (primeiro is null)
            return -1;

        if (segundo is null)
            return 1;

        if (primeiro.IsMissing)
            return segundo.IsMissing ? 0 : -1;

        if (segundo.IsMissing)
            return 1;

        switch (primeiro, segundo)
        {
            case (IdentifierNameSyntax identificador1, IdentifierNameSyntax identificador2):
                return CompararTokens(identificador1.Identifier, identificador2.Identifier);
            case (GenericNameSyntax generico1, GenericNameSyntax generico2):
                return CompararGenericos(generico1, generico2);
            // Nome simples contra genérico de mesmo identificador dá -1 nos dois sentidos, como no Roslyn: as duas
            // ordens passam.
            case (SimpleNameSyntax simples1, SimpleNameSyntax simples2):
                int identificadores = CompararTokens(simples1.Identifier, simples2.Identifier);
                return identificadores != 0 ? identificadores : -1;
        }

        List<SimpleNameSyntax> partes1 = Partes(primeiro);
        List<SimpleNameSyntax> partes2 = Partes(segundo);
        for (int i = 0; i < partes1.Count && i < partes2.Count; i++)
        {
            int partes = CompararNomes(partes1[i], partes2[i]);
            if (partes != 0)
                return partes;
        }

        return partes1.Count - partes2.Count;
    }

    private static int CompararGenericos(GenericNameSyntax primeiro, GenericNameSyntax segundo)
    {
        int identificadores = CompararTokens(primeiro.Identifier, segundo.Identifier);
        if (identificadores != 0)
            return identificadores;

        int aridades = primeiro.Arity - segundo.Arity;
        if (aridades != 0)
            return aridades;

        for (int i = 0; i < primeiro.Arity; i++)
        {
            int argumentos = CompararTipos(primeiro.TypeArgumentList.Arguments[i], segundo.TypeArgumentList.Arguments[i]);
            if (argumentos != 0)
                return argumentos;
        }

        return 0;
    }

    private static int CompararTipos(TypeSyntax? primeiro, TypeSyntax? segundo)
    {
        if (primeiro is null)
            return segundo is null ? 0 : -1;

        if (segundo is null)
            return 1;

        if (primeiro == segundo)
            return 0;

        TypeSyntax desembrulhado1 = Desembrulhar(primeiro);
        TypeSyntax desembrulhado2 = Desembrulhar(segundo);
        if (desembrulhado1 is NameSyntax nome1 && desembrulhado2 is NameSyntax nome2)
            return CompararNomes(nome1, nome2);

        return CompararTokens(
            desembrulhado1.GetFirstToken(includeSkipped: true),
            desembrulhado2.GetFirstToken());
    }

    private static TypeSyntax Desembrulhar(TypeSyntax tipo)
    {
        while (true)
        {
            switch (tipo)
            {
                case ArrayTypeSyntax array:
                    tipo = array.ElementType;
                    break;
                case PointerTypeSyntax ponteiro:
                    tipo = ponteiro.ElementType;
                    break;
                case NullableTypeSyntax nullable:
                    tipo = nullable.ElementType;
                    break;
                default:
                    return tipo;
            }
        }
    }

    /// <summary>As partes do nome, da esquerda para a direita; o <c>global::</c> conta como a parte <c>global</c>.</summary>
    private static List<SimpleNameSyntax> Partes(NameSyntax nome)
    {
        List<SimpleNameSyntax> partes = [];
        AcrescentarPartes(nome, partes);
        return partes;
    }

    private static void AcrescentarPartes(NameSyntax nome, List<SimpleNameSyntax> partes)
    {
        switch (nome)
        {
            case QualifiedNameSyntax qualificado:
                AcrescentarPartes(qualificado.Left, partes);
                AcrescentarPartes(qualificado.Right, partes);
                break;
            case AliasQualifiedNameSyntax comAlias:
                partes.Add(comAlias.Alias);
                AcrescentarPartes(comAlias.Name, partes);
                break;
            case SimpleNameSyntax simples:
                partes.Add(simples);
                break;
        }
    }

    /// <summary>Por cultura, e não ordinal: primeiro sem diferenciar maiúsculas, e no empate com a caixa.</summary>
    private static int CompararTokens(SyntaxToken primeiro, SyntaxToken segundo)
    {
        if (primeiro == segundo)
            return 0;

        CompareInfo comparacao = CultureInfo.InvariantCulture.CompareInfo;
        int semCaixa = comparacao.Compare(primeiro.ValueText, segundo.ValueText, SemCaixa);
        return semCaixa != 0 ? semCaixa : comparacao.Compare(primeiro.ValueText, segundo.ValueText, ComCaixa);
    }
}
