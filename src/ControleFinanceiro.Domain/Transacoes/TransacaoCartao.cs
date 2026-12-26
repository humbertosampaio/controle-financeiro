using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>Uma transação vinda da fatura de um cartão: a compra, à vista ou parcelada, o estorno ou a tarifa.</summary>
public sealed class TransacaoCartao : Transacao, ICompraCartao
{
    /// <summary>O que alguns bancos escrevem antes do texto da compra, na linha do estorno dela.</summary>
    private const string PrefixoEstorno = "ESTORNO";

    public IdCartao IdCartao { get; private set; }

    /// <summary>
    /// O mês em que vence a fatura que trouxe a transação, copiado da importação que a criou. Uma reimportação com outro
    /// vencimento não o muda.
    /// </summary>
    public MesReferencia MesVencimentoFatura { get; private set; } = null!;

    /// <summary>O <see cref="MesVencimentoFatura"/>, e não o da data: a despesa do cartão cai no mês em que a fatura vence.</summary>
    public override MesReferencia MesDespesa => MesVencimentoFatura;

    /// <summary>Preenchida quando o banco informou a parcela; nula na compra à vista.</summary>
    public Parcela? Parcela { get; private set; }

    /// <summary>Verdadeiro quando a transação é uma parcela de uma compra parcelada.</summary>
    public bool EhParcelada => Parcela is not null;

    /// <summary>Verdadeiro quando a transação é uma saída parcelada, a única que pode pagar uma parcela.</summary>
    public bool EhParcelaPaga => EhSaida && EhParcelada;

    /// <summary>A descrição na saída, pela regra do <see cref="LancamentoCartao.TextoBeneficiario"/>.</summary>
    public override string? TextoBeneficiario => LancamentoCartao.TextoBeneficiarioDe(EhSaida, Descricao);

    /// <summary>
    /// Verdadeiro na saída sem parcela que <see cref="Transacao.MencionaBeneficiario"/>. O estorno chega como entrada e fica
    /// de fora.
    /// </summary>
    public bool GeraDespesaAdiada => EhSaida && !EhParcelada && MencionaBeneficiario;

    /// <inheritdoc/>
    public bool GeraDespesaParcelada => EhParcelaPaga && MencionaBeneficiario;

    private TransacaoCartao()
    {
    }

    private TransacaoCartao(
        IdTransacao id,
        IdUsuario idUsuario,
        IdImportacao idImportacao,
        IdCartao idCartao,
        MesReferencia mesVencimentoFatura,
        LancamentoCartao lancamento,
        ChaveDeduplicacao chave)
            : base(id, idUsuario, idImportacao, lancamento, chave)
    {
        IdCartao = idCartao;
        MesVencimentoFatura = mesVencimentoFatura;
        Parcela = lancamento.Parcela;
    }

    /// <summary>
    /// Verdadeiro na linha que entra no total da <paramref name="fatura"/>: de um cartão dela, trazida pela fatura do mês
    /// de vencimento dela (o <see cref="MesVencimentoFatura"/>). Entram as compras, as parcelas, os estornos e as tarifas;
    /// o pagamento da fatura anterior não é transação.
    /// </summary>
    public bool CompoeTotalFatura(FaturaCartao fatura)
    {
        return fatura.Contem(IdCartao)
            && MesVencimentoFatura == fatura.Vencimento.Mes;
    }

    /// <summary>
    /// Verdadeiro quando a transação é uma entrada que pode ser o estorno integral da <paramref name="compra"/>: do mesmo
    /// cartão, na mesma fatura, com o mesmo valor, em data igual ou posterior e com o texto dela, com ou sem o prefixo
    /// "Estorno". Compara só as duas: duas compras iguais aceitam o mesmo estorno, e quem chama confere o empate.
    /// </summary>
    public bool EhEstornoDe(TransacaoCartao compra)
    {
        return EhEntrada
            && compra.EhSaida
            && EhDoMesmoCartaoQue(compra)
            && VeioEmFaturaDoMesmoMesQue(compra)
            && TemMesmoValorQue(compra)
            && OcorreuNaDataOuDepoisDe(compra)
            && DescreveEstornoDe(compra);
    }

    /// <summary>Verdadeiro no mesmo cartão. O outro final da mesma fatura não serve: o estorno chega no cartão da compra.</summary>
    private bool EhDoMesmoCartaoQue(TransacaoCartao outra) => IdCartao == outra.IdCartao;

    /// <summary>Verdadeiro quando as faturas que trouxeram as duas vencem no mesmo mês.</summary>
    private bool VeioEmFaturaDoMesmoMesQue(TransacaoCartao outra) => MesVencimentoFatura == outra.MesVencimentoFatura;

    /// <summary>Verdadeiro quando o valor sem sinal é o mesmo: o estorno parcial não devolve a compra inteira.</summary>
    private bool TemMesmoValorQue(TransacaoCartao outra) => ValorAbsoluto == outra.ValorAbsoluto;

    /// <summary>Verdadeiro quando a data não é anterior: a devolução pode vir dias depois da compra, e nunca antes.</summary>
    private bool OcorreuNaDataOuDepoisDe(TransacaoCartao outra) => Data >= outra.Data;

    /// <summary>Verdadeiro quando a descrição, normalizada, é a da compra ou o <see cref="PrefixoEstorno"/>, um espaço e a da compra.</summary>
    private bool DescreveEstornoDe(TransacaoCartao compra)
    {
        TextoNormalizado descricao = (TextoNormalizado)Descricao;

        return descricao == (TextoNormalizado)compra.Descricao
            || descricao == (TextoNormalizado)$"{PrefixoEstorno} {compra.Descricao}";
    }

    /// <remarks>
    /// Interno pois a <paramref name="chave"/> precisa vir de <see cref="ChaveDeduplicacao.CalcularLote(Shared.ValueObjects.Banco, Cartoes.IdCartao, IEnumerable{IdentidadeLancamento})"/>, com o mesmo cartão e o lote do
    /// lançamento, o <paramref name="idUsuario"/> precisa ser o dono do cartão e a importação precisa ser do mesmo cartão, e só a
    /// <see cref="Services.LoteTransacoesCartaoFactory"/> garante isso.
    /// </remarks>
    /// <param name="mesVencimentoFatura">O mês da fatura da importação.</param>
    internal static TransacaoCartao Criar(
        IdUsuario idUsuario,
        IdImportacao idImportacao,
        IdCartao idCartao,
        MesReferencia mesVencimentoFatura,
        LancamentoCartao lancamento,
        ChaveDeduplicacao chave)
    {
        return new TransacaoCartao(IdTransacao.FromNewVersion7Guid(), idUsuario, idImportacao, idCartao, mesVencimentoFatura, lancamento, chave);
    }
}
