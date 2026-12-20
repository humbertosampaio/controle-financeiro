using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// Um cartão da conexão: a conta-cartão, que reúne os cartões que saem na mesma fatura. Traz os finais que a fonte diz
/// de quem são: o do principal vigente e os dos adicionais, que ela não separa do virtual. O final que só aparece nos
/// lançamentos da fatura, como o de um principal substituído, não está em nenhum dos dois.
/// </summary>
public sealed class CartaoOpenFinance : OrigemOpenFinance
{
    /// <summary>O final do principal vigente; vazio quando a fonte não o informa.</summary>
    public SufixoCartao? SufixoPrincipal { get; }

    /// <summary>Os finais dos adicionais e dos virtuais, na ordem da fonte.</summary>
    public IReadOnlyList<SufixoCartao> SufixosAdicionais { get; }

    private CartaoOpenFinance(
        Banco banco,
        ReferenciaOpenFinance referencia,
        SufixoCartao? sufixoPrincipal,
        IEnumerable<SufixoCartao> sufixosAdicionais)
        : base(banco, referencia)
    {
        SufixoPrincipal = sufixoPrincipal;
        SufixosAdicionais = sufixosAdicionais.ToList().AsReadOnly();
    }

    public static CartaoOpenFinance Criar(
        Banco banco,
        ReferenciaOpenFinance referencia,
        SufixoCartao? sufixoPrincipal,
        IEnumerable<SufixoCartao> sufixosAdicionais)
    {
        return new CartaoOpenFinance(banco, referencia, sufixoPrincipal, sufixosAdicionais);
    }

    /// <summary>
    /// O papel que a fonte dá ao final: o principal vigente, um adicional ou, quando ela não diz de quem é, a classificar.
    /// A fonte não separa o virtual do adicional.
    /// </summary>
    public PapelCartao ObterPapel(SufixoCartao sufixo)
    {
        if (sufixo == SufixoPrincipal)
            return PapelCartao.Principal;

        return SufixosAdicionais.Contains(sufixo) ? PapelCartao.Adicional : PapelCartao.AClassificar;
    }

    protected override IEnumerable<object?> ComponentesIgualdadeOrigem()
    {
        yield return SufixoPrincipal;

        foreach (SufixoCartao sufixo in SufixosAdicionais)
            yield return sufixo;
    }
}
