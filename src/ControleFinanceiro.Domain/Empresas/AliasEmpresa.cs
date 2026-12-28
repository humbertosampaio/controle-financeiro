using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>
/// Um texto com que a empresa aparece no extrato. Guarda o <see cref="TextoOriginal"/>, para exibir, e o
/// <see cref="TextoNormalizado"/>, para comparar. Dois aliases são iguais quando só mudam nos separadores: <c>A.B.C.</c> e
/// <c>ABC</c> são o mesmo, porque cada banco escreve de um jeito.
/// </summary>
public sealed class AliasEmpresa : ValueObject
{
    public string TextoOriginal { get; }
    public string TextoNormalizado { get; }

    private TextoNormalizado SemSeparadores => ((TextoNormalizado)TextoNormalizado).SemSeparadores;

    private AliasEmpresa(string textoOriginal, string textoNormalizado)
    {
        TextoOriginal = textoOriginal;
        TextoNormalizado = textoNormalizado;
    }

    /// <remarks>
    /// O texto com CPF ou CNPJ falha porque o reconhecimento tira os documentos do texto da transação antes de procurar o
    /// alias, e ele nunca seria achado.
    /// </remarks>
    public static Result<AliasEmpresa> Criar(string? texto)
    {
        TextoNormalizado normalizado = (TextoNormalizado)texto;

        if (normalizado.QuantidadePalavras == 0)
            return Result.Failure<AliasEmpresa>("O alias da empresa precisa ter ao menos uma letra ou um dígito.");

        string textoOriginal = texto!.Trim();

        return TemDocumento(textoOriginal)
            ? Result.Failure<AliasEmpresa>("O alias da empresa não pode ter CPF nem CNPJ.")
            : new AliasEmpresa(textoOriginal, normalizado);
    }

    /// <summary>
    /// O alias que o texto traz, em palavras inteiras e seguidas (<see cref="TextoNormalizado.ContemSequencia"/>); vazio
    /// quando não traz nenhum. Com mais de um, vence o mais específico, o de mais letras e dígitos, e, no empate, o primeiro.
    /// </summary>
    public static Maybe<AliasEmpresa> ObterMencionadoEm(TextoNormalizado texto, IEnumerable<AliasEmpresa> aliases)
    {
        return aliases
            .Where(alias => texto.ContemSequencia(alias.SemSeparadores))
            .OrderByDescending(alias => alias.SemSeparadores.Value.Length)
            .TryFirst();
    }

    public static explicit operator AliasEmpresa(string? texto) => Criar(texto).Value;

    public override string ToString() => TextoOriginal;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return SemSeparadores;
    }

    /// <summary>
    /// Verdadeiro também com o CNPJ colado a letras, que a máscara altera, mas o <see cref="DocumentoMascarado.TemDocumento"/>
    /// não reconhece.
    /// </summary>
    private static bool TemDocumento(string texto)
    {
        DocumentoMascarado mascarado = DocumentoMascarado.Criar(texto);
        return mascarado.TemDocumento || mascarado != texto;
    }
}
