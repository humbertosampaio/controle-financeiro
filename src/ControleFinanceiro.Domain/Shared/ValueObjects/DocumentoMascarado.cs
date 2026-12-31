using System.Text.RegularExpressions;

namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// Um texto vindo de um banco, aparado e com cada CPF e CNPJ de verificadores válidos, com ou sem pontuação, mascarado
/// parcialmente: o CPF sai <c>***.456.78*-**</c>, com os dígitos 4 a 8, e o CNPJ sai <c>12.345.678/****-**</c>, com a
/// raiz. O CPF que o banco já mascarou (<c>***.456.789-**</c>) sai no mesmo formato, para o mesmo documento dar o mesmo
/// texto em qualquer campo.
/// </summary>
/// <remarks>
/// Reduz a exposição de documentos de terceiros, sem garantir que nenhum saia: uma regra mais larga apagaria datas,
/// pedidos e valores, e ainda deixaria escapar outras formas. Ficam no texto, de propósito: número com verificador
/// errado, CPF mascarado de outra forma que não <c>***.ddd.ddd-**</c>, documento com outro separador, CNPJ com letras
/// colado a outras letras, conta, agência, telefone, e-mail e nomes. O que não pode sair de jeito nenhum não entra nos
/// tipos de saída.
/// <para>
/// Desde a #237, o CPF sai com 5 dígitos visíveis (<c>***.456.78*-**</c>), o que deixa cerca de 10.000 candidatos, e o
/// CNPJ sai com a raiz. Junto do nome, o CPF pode ser identificado. É o padrão que o governo usa para publicar CPF,
/// aceito pelo dono numa ferramenta de um usuário só, e afrouxa a decisão da #114.
/// </para>
/// </remarks>
public sealed partial class DocumentoMascarado : SimpleValueObject<string>
{
    private const string NomeGrupoVisiveis = "visiveis";

    private DocumentoMascarado(string value) : base(value)
    {
    }

    /// <summary>Se sobrou alguma letra ou dígito, e não só espaços e separadores.</summary>
    public bool TemConteudo => Value.Any(char.IsLetterOrDigit);

    /// <summary>O texto, ou vazio quando só sobraram espaços e separadores.</summary>
    public string ConteudoOuVazio => TemConteudo ? Value : string.Empty;

    /// <summary>Se o texto traz um CPF ou CNPJ mascarado, que a máscara deixa reconhecível.</summary>
    public bool TemDocumento => DocumentoJaMascarado().IsMatch(Value);

    /// <summary>O texto sem os CPF e CNPJ mascarados, com um espaço no lugar de cada um, aparado.</summary>
    public DocumentoMascarado SemDocumentos => new(DocumentoJaMascarado().Replace(Value, " ").Trim());

    /// <param name="texto">Nulo vira um texto vazio.</param>
    public static DocumentoMascarado Criar(string? texto)
    {
        if (texto is null)
            return new DocumentoMascarado(string.Empty);

        string semCnpjNumerico = CandidatoCnpjNumerico().Replace(texto, MascaraCnpjSeValido);
        string semCnpj = CandidatoCnpjComLetras().Replace(semCnpjNumerico, MascaraCnpjSeValido);
        string semCpf = CandidatoCpf().Replace(semCnpj, MascaraCpfSeValido);
        string semCpfMascaradoBanco = CandidatoCpfMascaradoBanco().Replace(semCpf, NormalizarCpfMascaradoBanco);

        return new DocumentoMascarado(semCpfMascaradoBanco.Trim());
    }

    /// <summary>
    /// Se o texto traz o CNPJ ou o de outro estabelecimento da mesma empresa: a máscara deixa só a raiz, comum à matriz e às
    /// filiais.
    /// </summary>
    public bool MencionaCnpj(Cnpj cnpj) => Value.Contains(MascaraCnpj(cnpj), StringComparison.Ordinal);

    public static explicit operator DocumentoMascarado(string? texto) => Criar(texto);

    public static explicit operator DocumentoMascarado(TextoObrigatorio? texto) => Criar(texto);

    private static string MascaraCnpjSeValido(Match candidato) => Cnpj.Criar(candidato.Value).Map(MascaraCnpj).GetValueOrDefault(candidato.Value);

    private static string MascaraCpfSeValido(Match candidato) => Cpf.Criar(candidato.Value).Map(MascaraCpf).GetValueOrDefault(candidato.Value);

    // Os dígitos 4 a 8: cinco das seis posições que o banco mostra, sem o 9º, que diz a região fiscal.
    private static string MascaraCpf(Cpf cpf) => $"***.{cpf.Value[3..6]}.{cpf.Value[6..8]}*-**";

    // A raiz identifica a empresa e casa a matriz com as filiais.
    private static string MascaraCnpj(Cnpj cnpj) => $"{cnpj.Value[..2]}.{cnpj.Value[2..5]}.{cnpj.Value[5..8]}/****-**";

    // O banco mostra um dígito a mais que a máscara: ele sai, para o texto ficar igual ao do CPF completo.
    private static string NormalizarCpfMascaradoBanco(Match candidato) => $"***.{candidato.Groups[NomeGrupoVisiveis].Value}*-**";

    // Os dois formatos que o Criar produz: o CPF com os dígitos 4 a 8 e o CNPJ com a raiz.
    [GeneratedRegex(@"(?<![0-9*])\*{3}\.[0-9]{3}\.[0-9]{2}\*-\*{2}(?![0-9*])|(?<![0-9A-Za-z])[0-9A-Za-z]{2}\.[0-9A-Za-z]{3}\.[0-9A-Za-z]{3}/\*{4}-\*{2}(?![0-9*])")]
    private static partial Regex DocumentoJaMascarado();

    // Sem verificador para conferir, qualquer texto neste formato exato é tratado como CPF.
    [GeneratedRegex(@"(?<![0-9*])\*{3}\.(?<visiveis>[0-9]{3}\.[0-9]{2})[0-9]-\*{2}(?![0-9*])")]
    private static partial Regex CandidatoCpfMascaradoBanco();

    // [0-9], e não \d, que aceita dígitos de outros alfabetos. Os separadores entre os grupos são opcionais.
    [GeneratedRegex(@"(?<![0-9])[0-9]{3}[. ]?[0-9]{3}[. ]?[0-9]{3}[-. ]?[0-9]{2}(?![0-9])")]
    private static partial Regex CandidatoCpf();

    [GeneratedRegex(@"(?<![0-9])[0-9]{2}[. ]?[0-9]{3}[. ]?[0-9]{3}[/ ]?[0-9]{4}[- ]?[0-9]{2}(?![0-9])")]
    private static partial Regex CandidatoCnpjNumerico();

    // As 12 primeiras posições do CNPJ podem ter letras; os verificadores são sempre dígitos. Sem espaço entre os grupos:
    // com letras, ele faria trechos de nomes virarem candidatos.
    [GeneratedRegex(@"(?<![0-9A-Za-z])[0-9A-Za-z]{2}\.?[0-9A-Za-z]{3}\.?[0-9A-Za-z]{3}/?[0-9A-Za-z]{4}-?[0-9]{2}(?![0-9A-Za-z])")]
    private static partial Regex CandidatoCnpjComLetras();
}
