using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace ControleFinanceiro.Analyzers;

/// <summary>
/// CF0015: membro público ou protegido com nome de id e tipo primitivo (<c>Guid</c>, <c>long</c>, <c>int</c>,
/// <c>string</c>), em vez do id Vogen. Vem desligado: o <c>.editorconfig</c> o liga só no Domain.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PrimitiveIdAnalyzer : DiagnosticAnalyzer
{
    private const string NamespaceCsfe = "CSharpFunctionalExtensions";

    private static readonly ImmutableHashSet<string> _basesValueObject = ImmutableHashSet.Create(
        "ValueObject",
        "ComparableValueObject",
        "SimpleValueObject");

    public static readonly DiagnosticDescriptor Regra = new(
        id: "CF0015",
        title: "Id tipado como primitivo",
        messageFormat: "'{0}' tem nome de id e tipo primitivo: use o id Vogen",
        category: Catalogo.Categoria,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: false,
        helpLinkUri: Catalogo.Url + "#cf0015");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Regra];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalisarPropriedade, SymbolKind.Property);
        context.RegisterSymbolAction(AnalisarCampo, SymbolKind.Field);
        context.RegisterSymbolAction(AnalisarMetodo, SymbolKind.Method);
    }

    private static void AnalisarPropriedade(SymbolAnalysisContext context)
    {
        IPropertySymbol propriedade = (IPropertySymbol)context.Symbol;
        if (!propriedade.IsOverride)
            Conferir(context, propriedade, propriedade.Type);
    }

    private static void AnalisarCampo(SymbolAnalysisContext context)
    {
        IFieldSymbol campo = (IFieldSymbol)context.Symbol;
        Conferir(context, campo, campo.Type);
    }

    private static void AnalisarMetodo(SymbolAnalysisContext context)
    {
        IMethodSymbol metodo = (IMethodSymbol)context.Symbol;
        if (metodo.IsOverride || !EhMetodoDeclarado(metodo) || !Visivel(metodo))
            return;

        if (metodo.MethodKind == MethodKind.Ordinary)
            Conferir(context, metodo, metodo.ReturnType);

        if (EhFactoryValueObject(metodo))
            return;

        foreach (IParameterSymbol parametro in metodo.Parameters)
            Conferir(context, parametro, parametro.Type);
    }

    private static void Conferir(SymbolAnalysisContext context, ISymbol simbolo, ITypeSymbol tipo)
    {
        if (simbolo.IsImplicitlyDeclared || !EhNomeId(simbolo.Name) || !TemPrimitivo(tipo))
            return;

        if (simbolo is IParameterSymbol || Visivel(simbolo))
            context.ReportDiagnostic(Diagnostic.Create(Regra, simbolo.Locations[0], simbolo.Name));
    }

    private static bool EhMetodoDeclarado(IMethodSymbol metodo)
    {
        return metodo.MethodKind is MethodKind.Ordinary
            or MethodKind.Constructor
            or MethodKind.UserDefinedOperator
            or MethodKind.Conversion;
    }

    /// <summary>
    /// <c>Id</c>, terminado em <c>Id</c> (<c>CartaoId</c>) ou começado por <c>Id</c> seguido de maiúscula
    /// (<c>IdUsuario</c>, <c>idExterno</c>), também no plural (<c>Ids</c>, <c>IdsCartoes</c>); <c>Identificador</c> fica
    /// de fora.
    /// </summary>
    private static bool EhNomeId(string nome)
    {
        if (nome is "Id" or "id" or "Ids" or "ids"
            || nome.EndsWith("Id", StringComparison.Ordinal)
            || nome.EndsWith("Ids", StringComparison.Ordinal))
            return true;

        if (!nome.StartsWith("Id", StringComparison.Ordinal) && !nome.StartsWith("id", StringComparison.Ordinal))
            return false;

        int depoisPrefixo = nome.Length > 3 && nome[2] == 's' ? 3 : 2;
        return nome.Length > depoisPrefixo && char.IsUpper(nome[depoisPrefixo]);
    }

    /// <summary>O primitivo também conta anulável, em array ou como argumento genérico.</summary>
    private static bool TemPrimitivo(ITypeSymbol tipo)
    {
        switch (tipo)
        {
            case IArrayTypeSymbol array:
                return TemPrimitivo(array.ElementType);
            case INamedTypeSymbol nomeado when nomeado.IsGenericType:
                return nomeado.TypeArguments.Any(TemPrimitivo);
            default:
                return tipo.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_String
                    || tipo.ToDisplayString() == "System.Guid";
        }
    }

    /// <summary>A factory estática do value object que devolve o próprio tipo, ou o <c>Result</c> dele, recebe o primitivo.</summary>
    private static bool EhFactoryValueObject(IMethodSymbol metodo)
    {
        INamedTypeSymbol tipo = metodo.ContainingType;
        if (!metodo.IsStatic || !EhValueObject(tipo))
            return false;

        ITypeSymbol retorno = metodo.ReturnType;
        if (SymbolEqualityComparer.Default.Equals(retorno, tipo))
            return true;

        return retorno is INamedTypeSymbol { Name: "Result", IsGenericType: true } result
            && result.ContainingNamespace.ToDisplayString() == NamespaceCsfe
            && SymbolEqualityComparer.Default.Equals(result.TypeArguments[0], tipo);
    }

    private static bool EhValueObject(INamedTypeSymbol tipo)
    {
        for (INamedTypeSymbol? baseTipo = tipo.BaseType; baseTipo is not null; baseTipo = baseTipo.BaseType)
        {
            if (_basesValueObject.Contains(baseTipo.Name) && baseTipo.ContainingNamespace.ToDisplayString() == NamespaceCsfe)
                return true;
        }

        return false;
    }

    /// <summary>Público ou protegido, assim como cada tipo que o contém.</summary>
    private static bool Visivel(ISymbol simbolo)
    {
        for (ISymbol? atual = simbolo; atual is not null; atual = atual.ContainingType)
        {
            if (atual.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
                return false;
        }

        return true;
    }
}
