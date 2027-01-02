using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>
/// O que se sabe de quem está do outro lado de um lançamento: quem recebeu o dinheiro da saída ou pagou a entrada. Na
/// transferência entre contas próprias, é o próprio titular da conta. A fonte pode não informar nenhum dos dados.
/// </summary>
public sealed class Contraparte : ValueObject
{
    /// <summary>Como a fonte a descreve; nulo quando a fonte não traz o texto.</summary>
    public TextoObrigatorio? Texto { get; }

    public Titularidade Titularidade { get; }

    /// <summary>
    /// O banco da conta dela. Só com a <see cref="Titularidade.Mesma"/>, e nulo também quando a fonte não o informa.
    /// </summary>
    public Ispb? Ispb { get; }

    /// <summary>Verdadeiro quando a fonte diz que o outro lado é o próprio titular da conta; não informada, é falso.</summary>
    public bool EhProprioTitular => Titularidade == Titularidade.Mesma;

    private Contraparte(TextoObrigatorio? texto, Titularidade titularidade, Ispb? ispb)
    {
        Texto = texto;
        Titularidade = titularidade;
        Ispb = ispb;
    }

    /// <summary>
    /// A contraparte com a titularidade que os documentos dos dois lados provam: o mesmo documento, a mesma; diferentes,
    /// outra. Sem um deles, ela é não informada, e nunca outra. Os documentos só são comparados, e não ficam guardados.
    /// </summary>
    /// <param name="documentoTitular">O do titular da conta do lançamento; nulo quando não vem legível.</param>
    /// <param name="documentoContraparte">O de quem está do outro lado; nulo quando não vem legível.</param>
    /// <param name="ispb">O banco da contraparte, que só fica na de mesma titularidade.</param>
    public static Contraparte IdentificarPelosDocumentos(
        TextoObrigatorio? texto,
        Documento? documentoTitular,
        Documento? documentoContraparte,
        Ispb? ispb)
    {
        if (documentoTitular is null || documentoContraparte is null)
            return DoTexto(texto);

        return documentoTitular == documentoContraparte
            ? DeMesmaTitularidade(texto, ispb)
            : DeOutraTitularidade(texto);
    }

    /// <summary>A contraparte de que só se tem o texto, sem a titularidade.</summary>
    public static Contraparte DoTexto(TextoObrigatorio? texto) => new(texto, Titularidade.NaoInformada, ispb: null);

    public static Contraparte DeMesmaTitularidade(TextoObrigatorio? texto, Ispb? ispb) => new(texto, Titularidade.Mesma, ispb);

    public static Contraparte DeOutraTitularidade(TextoObrigatorio? texto) => new(texto, Titularidade.Outra, ispb: null);

    /// <summary>O que se sabe de a contraparte ser uma conta do próprio titular no <paramref name="banco"/>.</summary>
    public EvidenciaContaPropria ObterEvidenciaContaPropria(Banco banco)
    {
        if (Titularidade == Titularidade.NaoInformada)
            return EvidenciaContaPropria.TitularidadeNaoInformada;

        if (Titularidade == Titularidade.Outra)
            return EvidenciaContaPropria.Contraditoria;

        if (Ispb is null)
            return EvidenciaContaPropria.BancoNaoInformado;

        return Ispb == banco.Ispb ? EvidenciaContaPropria.Comprovada : EvidenciaContaPropria.Contraditoria;
    }

    /// <summary>
    /// Verdadeiro quando a fonte diz o mesmo das duas, inclusive quando não informa a titularidade ou o banco de nenhuma. O texto
    /// não conta, porque o banco pode escrevê-lo de outro jeito em cada lançamento.
    /// </summary>
    public bool TemMesmaTitularidadeEBancoQue(Contraparte outra) => Titularidade == outra.Titularidade && Ispb == outra.Ispb;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Texto;
        yield return Titularidade;
        yield return Ispb;
    }
}
