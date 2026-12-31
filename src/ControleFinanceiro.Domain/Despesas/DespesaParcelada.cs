using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas;

public sealed class DespesaParcelada : Despesa, IDespesaDoCartao
{
    /// <summary>
    /// As parcelas, sem ordem definida quando a despesa é carregada do armazenamento. Dentro da classe, use sempre este
    /// campo, e não a <see cref="Parcelas"/>: com <c>Order()</c> quando a ordem muda o resultado ou a lista de parcelas é
    /// devolvida a quem chama, e sem ele nos outros casos (busca, contagem, condição).
    /// </summary>
    private readonly List<ParcelaDespesa> _parcelas = [];

    public IdCartao IdCartao { get; private set; }

    /// <summary>Todas as parcelas da compra, em ordem de número.</summary>
    public IReadOnlyList<ParcelaDespesa> Parcelas => _parcelas.Order().ToList();

    /// <summary>As compras da fatura que cobraram alguma parcela.</summary>
    public IEnumerable<IdTransacao> TransacoesCobranca => _parcelas
        .Select(p => p.Cobranca)
        .OfType<Cobranca>()
        .Select(c => c.IdTransacao);

    private DespesaParcelada()
    {
    }

    private DespesaParcelada(
        IdDespesa id,
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        IdCartao idCartao)
        : base(
            id,
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            FormaPagamento.Credito,
            idDespesaRecorrente: null)
    {
        IdCartao = idCartao;
    }

    /// <summary>
    /// A compra com todas as parcelas, em meses consecutivos e com o mesmo valor. As anteriores à informada nascem
    /// pagas, e ela e as seguintes, pendentes. A parcela informada vence na data exata da fatura que a trouxe; as outras,
    /// no mês delas, recuado ou avançado a partir do dela, no dia de vencimento do cartão.
    /// </summary>
    /// <remarks>
    /// Interno porque só a <see cref="Services.DespesaParceladaFactory"/>, que recebe as listas do usuário e a importação
    /// da fatura, recusa a compra repetida e confere a posse dos itens.
    /// </remarks>
    /// <param name="valor">O valor da parcela informada, o único que a fatura traz.</param>
    /// <param name="vencimentoParcelaInformada">O vencimento exato da fatura que trouxe a parcela informada.</param>
    /// <param name="diaVencimento">O dia de vencimento do cartão, para as parcelas que não estão na fatura.</param>
    /// <param name="parcela">A parcela como o banco a informou.</param>
    internal static DespesaParcelada Criar(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        ReaisNaoNegativo valor,
        IdCartao idCartao,
        VencimentoFatura vencimentoParcelaInformada,
        DiaVencimentoCartao diaVencimento,
        Parcela parcela)
    {
        DespesaParcelada despesa = new(
            IdDespesa.FromNewVersion7Guid(),
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            idCartao);

        MesReferencia mesPrimeiraParcela = vencimentoParcelaInformada.Mes.Anterior(parcela.QuantidadeParcelasAnteriores);
        for (int numero = 1; numero <= parcela.Total; numero++)
        {
            VencimentoFatura vencimento = numero == parcela.Numero
                ? vencimentoParcelaInformada
                : VencimentoFatura.Projetado(mesPrimeiraParcela.Posterior(numero - 1), diaVencimento);

            despesa._parcelas.Add(numero < parcela.Numero
                ? ParcelaDespesa.CriarPaga(numero, vencimento, valor)
                : ParcelaDespesa.CriarPendente(numero, vencimento, valor));
        }

        return despesa;
    }

    public Maybe<ParcelaDespesa> ParcelaDoMes(MesReferencia mesReferencia) => _parcelas.TryFirst(p => p.MesReferencia == mesReferencia);

    public override Maybe<Pagamento> PagamentoDoMes(MesReferencia mesReferencia) => ParcelaDoMes(mesReferencia).Map(p => p.Pagamento);

    public override Maybe<ReaisNaoNegativo> ValorVigenteDoMes(MesReferencia mesReferencia) => ParcelaDoMes(mesReferencia).Map(p => p.ValorVigente);

    /// <summary>A parcela que a compra da fatura cobrou, ou nada quando ela não cobrou nenhuma.</summary>
    public Maybe<ParcelaDespesa> ParcelaCobradaPor(IdTransacao idTransacao) => _parcelas.TryFirst(p => p.Cobranca?.IdTransacao == idTransacao);

    public override Maybe<Pagamento> PagamentoCobradoPor(IdTransacao idTransacao) => ParcelaCobradaPor(idTransacao).Map(p => p.Pagamento);

    protected override bool FoiCobradaEm(MesReferencia mesReferencia) =>
        ParcelaDoMes(mesReferencia).Map(p => p.TemCobranca).GetValueOrDefault(defaultValue: false);

    /// <summary>
    /// Sempre nada: cada parcela tem o próprio vínculo, criado pela conciliação automática, e nenhuma espera o vínculo da
    /// conciliação da despesa prevista.
    /// </summary>
    protected override Maybe<IdTransacao> TransacaoVinculada => Maybe<IdTransacao>.None;

    /// <summary>As parcelas que a transação pagou, em ordem de número; vazio quando ela não pagou nenhuma.</summary>
    public IReadOnlyList<ParcelaDespesa> ParcelasPagasPor(IdTransacao idTransacao) =>
        _parcelas.Where(p => p.Pagamento.IdTransacao == idTransacao).Order().ToList();

    public override IReadOnlyList<Pagamento> PagamentosRealizadosPor(IdTransacao idTransacao) =>
        ParcelasPagasPor(idTransacao).Select(p => p.Pagamento).ToList();

    /// <param name="numero">Um número até o total de parcelas da compra.</param>
    private ParcelaDespesa ParcelaNumero(int numero) => _parcelas.First(p => p.NumeroParcela == numero);

    public bool EhDaCompra(ChaveCompraParcelada chave) =>
        chave == new ChaveCompraParcelada(IdCartao, DataOcorrencia, IdBeneficiario, _parcelas.Count);

    /// <summary>
    /// Verdadeiro quando a compra é a transação que cobrou alguma parcela. O lançamento lido da fatura, ainda sem transação,
    /// nunca cobrou.
    /// </summary>
    internal bool FoiCobradaPor(CompraParceladaCartao parcelada) =>
        parcelada.Compra is TransacaoCartao transacao && ParcelaCobradaPor(transacao.Id).HasValue;

    /// <summary>Verdadeiro quando a compra tem o valor projetado da parcela de mesmo número.</summary>
    /// <param name="compra">Uma linha desta compra, o que quem chama já conferiu pelo <see cref="EhDaCompra"/>.</param>
    /// <param name="numeroParcela">O número da parcela que a <paramref name="compra"/> traz.</param>
    internal bool ProjetaValorCompra(ICompraCartao compra, int numeroParcela) =>
        ParcelaNumero(numeroParcela).ValorProjetado == compra.ValorAbsoluto;

    /// <summary>
    /// Verdadeiro quando a descrição da despesa é o texto da compra, comparados como <see cref="Alias"/>. Só desempata
    /// gêmeas: o banco pode mudar o texto entre as parcelas da mesma compra.
    /// </summary>
    internal bool TemTextoCompra(ICompraCartao compra) => Alias.DoTextoOuNulo(Descricao) == compra.AliasTextoBeneficiario;

    /// <summary>
    /// A parcela informada, quando é desta compra e ainda não tem cobrança. A que nasceu paga também serve: recebe a
    /// cobrança, que vincula a compra a ela, e o valor vigente continua o efetivo.
    /// </summary>
    internal Maybe<ParcelaDespesa> ObterParcelaSemCobranca(ParcelaDaCompra parcela)
    {
        if (!EhDaCompra(parcela.Chave))
            return Maybe<ParcelaDespesa>.None;

        ParcelaDespesa parcelaDespesa = ParcelaNumero(parcela.Numero);
        return parcelaDespesa.TemCobranca ? Maybe<ParcelaDespesa>.None : parcelaDespesa;
    }

    /// <summary>Interno porque só o <see cref="Services.VinculoTransacaoService"/> confere que a transação é desta compra.</summary>
    /// <param name="parcela">A parcela como o banco a informou, de uma compra com o mesmo total.</param>
    internal Result<VinculoTransacao, Erro> CobrarParcela(Parcela parcela, Cobranca cobranca, bool refazerVinculoDesfeito) =>
        Vincular(cobranca.IdTransacao, refazerVinculoDesfeito, () => ParcelaNumero(parcela.Numero).CobrarCom(cobranca));

    public bool TemEstornoCom(IdTransacao idTransacao) =>
        _parcelas.Exists(p => p.Cobranca is not null && p.Cobranca.TemEstornoCom(idTransacao));

    public bool FoiPagaApenasPelaFatura(FaturaCartao fatura, IdTransacao idSaida)
    {
        return fatura.Contem(IdCartao)
            && _parcelas.TrueForAll(p => p.Pagamento.IdTransacao != idSaida || p.MesReferencia == fatura.Vencimento.Mes);
    }

    public bool EstaPagaPelaFatura(FaturaCartao fatura)
    {
        return fatura.Contem(IdCartao)
            && ParcelaDoMes(fatura.Vencimento.Mes).Map(p => p.Pagamento.FoiPagoPorTransacao).GetValueOrDefault(defaultValue: false);
    }

    public Maybe<IdTransacao> SaidaPagamentoFatura(FaturaCartao fatura)
    {
        if (!fatura.Contem(IdCartao))
            return Maybe<IdTransacao>.None;

        return ParcelaDoMes(fatura.Vencimento.Mes).Bind(p => p.Pagamento.TransacaoPagamento);
    }

    public Maybe<Pagamento> ObterPagamentoPelaFatura(IdTransacao idSaida, DateOnly dataPagamento, MesReferencia mesReferencia) =>
        ParcelaDoMes(mesReferencia).Bind(p => p.ObterPagamentoPelaFatura(idSaida, dataPagamento));

    bool IDespesaDoCartao.PagarFatura(FaturaCartao fatura, IdTransacao idSaida, DateOnly dataPagamento)
    {
        if (!fatura.Contem(IdCartao))
            return false;

        return ParcelaDoMes(fatura.Vencimento.Mes)
            .Map(p => p.PagarFatura(idSaida, dataPagamento))
            .GetValueOrDefault(defaultValue: false);
    }

    UnitResult<Erro> IDespesaDoCartao.DesfazerPagamento(IdTransacao idSaida)
    {
        IReadOnlyList<ParcelaDespesa> pagas = ParcelasPagasPor(idSaida);
        if (pagas.Count == 0)
            return ErroTransacaoNaoPagouADespesa.Instancia;

        foreach (ParcelaDespesa parcela in pagas)
            parcela.DesfazerPagamento();

        return UnitResult.Success<Erro>();
    }

    UnitResult<Erro> IDespesaDoCartao.EstornarCobranca(IdTransacao idCompra, IdTransacao idEstorno)
    {
        return ParcelaCobradaPor(idCompra)
            .ToResult<ParcelaDespesa, Erro>(ErroTransacaoNaoCobrouADespesa.Instancia)
            .Bind(p => p.Estornar(idEstorno))
            .Tap(AtualizarCancelamentos);
    }

    /// <summary>
    /// Cancela as parcelas sem cobrança que vêm depois de uma estornada e reabre as outras. Olha só o estado das
    /// parcelas, e por isso o resultado não depende da ordem em que as faturas chegam, a não ser pela parcela que nasceu
    /// paga, que nunca é cancelada: quais nascem pagas depende da primeira fatura que trouxe a compra.
    /// </summary>
    private void AtualizarCancelamentos()
    {
        bool temAnteriorEstornada = false;
        foreach (ParcelaDespesa parcela in _parcelas.Order())
        {
            parcela.AjustarCancelamento(temAnteriorEstornada);
            temAnteriorEstornada |= parcela.FoiEstornada;
        }
    }

    /// <summary>
    /// Passa as parcelas que <see cref="ParcelaDespesa.AguardaCobranca"/>, fora dos meses com fatura importada, a vencer no
    /// <paramref name="diaVencimento"/>, cada uma no próprio mês. Devolve se alguma mudou.
    /// </summary>
    /// <remarks>
    /// Interno porque só o <see cref="Services.ReprojecaoDespesasCartaoService"/> confere que o dia é o do cartão da compra
    /// e acha os meses com fatura importada.
    /// </remarks>
    /// <param name="mesesFaturaImportada">
    /// Os meses em que alguma fatura importada de um final da mesma fatura vence: neles, quem dá o vencimento é a fatura.
    /// </param>
    internal bool ReprojetarVencimento(DiaVencimentoCartao diaVencimento, IReadOnlyCollection<MesReferencia> mesesFaturaImportada)
    {
        bool reprojetou = false;
        foreach (ParcelaDespesa parcela in _parcelas.Where(p => p.AguardaCobranca && !mesesFaturaImportada.Contains(p.MesReferencia)))
            reprojetou |= parcela.ReprojetarVencimento(VencimentoFatura.Projetado(parcela.MesReferencia, diaVencimento));

        return reprojetou;
    }

    /// <summary>Tira a cobrança da parcela que a transação cobrou e atualiza as canceladas.</summary>
    protected override UnitResult<Erro> DesfazerVinculoCore(IdTransacao idTransacao)
    {
        return ParcelaCobradaPor(idTransacao)
            .ToResult<ParcelaDespesa, Erro>(ErroTransacaoNaoCobrouADespesa.Instancia)
            .Bind(p => p.DesfazerCobranca())
            .Tap(AtualizarCancelamentos);
    }
}
