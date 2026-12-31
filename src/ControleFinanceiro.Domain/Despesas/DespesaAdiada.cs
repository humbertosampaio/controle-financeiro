using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas;

public sealed class DespesaAdiada : DespesaInteira, IDespesaDoCartao
{
    public IdCartao IdCartao { get; private set; }

    /// <summary>A compra da fatura que cobrou a despesa, ou nulo enquanto nenhuma a cobrou.</summary>
    public Cobranca? Cobranca { get; private set; }

    /// <summary>A ligação com a recorrente feita depois de a despesa existir, ou nulo quando ela nunca foi ligada.</summary>
    public LigacaoRecorrente? LigacaoRecorrente { get; private set; }

    private DespesaAdiada()
    {
    }

    private DespesaAdiada(
        IdDespesa id,
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        FormaPagamento formaPagamento,
        IdCartao idCartao,
        IdDespesaRecorrente? idDespesaRecorrente,
        Pagamento pagamento)
        : base(
            id,
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            formaPagamento,
            idDespesaRecorrente,
            pagamento)
    {
        IdCartao = idCartao;
    }

    /// <summary>A despesa sem recorrente, ainda pendente.</summary>
    /// <param name="vencimento">O vencimento da fatura em que a ocorrência cai.</param>
    /// <exception cref="ArgumentException">Quando o mês de vencimento vem antes do mês da ocorrência.</exception>
    public static DespesaAdiada Criar(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        ReaisNaoNegativo valor,
        IdCartao idCartao,
        VencimentoFatura vencimento)
    {
        return new DespesaAdiada(
            IdDespesa.FromNewVersion7Guid(),
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            FormaPagamento.Credito,
            idCartao,
            idDespesaRecorrente: null,
            CriarPagamentoPendente(valor, dataOcorrencia, vencimento));
    }

    /// <summary>A despesa do mês que nasce de uma recorrente, ainda pendente, com o pagamento projetado para o vencimento.</summary>
    /// <param name="vencimento">O vencimento da fatura em que a ocorrência cai.</param>
    /// <exception cref="ArgumentException">Quando o mês de vencimento vem antes do mês da ocorrência.</exception>
    public static DespesaAdiada Prever(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        ReaisNaoNegativo valor,
        IdCartao idCartao,
        VencimentoFatura vencimento,
        IdDespesaRecorrente idDespesaRecorrente)
    {
        return new DespesaAdiada(
            IdDespesa.DaRecorrente(idDespesaRecorrente, vencimento.Mes),
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            FormaPagamento.Credito,
            idCartao,
            idDespesaRecorrente,
            CriarPagamentoPendente(valor, dataOcorrencia, vencimento));
    }

    private static Pagamento CriarPagamentoPendente(ReaisNaoNegativo valor, DateOnly dataOcorrencia, VencimentoFatura vencimento)
    {
        MesReferencia mesOcorrencia = dataOcorrencia;
        if (vencimento.Mes < mesOcorrencia)
            throw new ArgumentException("O mês de vencimento vem antes do mês da ocorrência.", nameof(vencimento));

        return Pagamento.Pendente(valor, dataProjetada: vencimento);
    }

    /// <summary>
    /// A despesa da compra à vista que a fatura trouxe sem despesa prevista: nasce cobrada pela compra, com o valor dela, e
    /// pendente até a saída da conta pagar a fatura.
    /// </summary>
    /// <remarks>Interno porque só a <see cref="Services.DespesaAdiadaFactory"/> confere a compra e a previsão.</remarks>
    internal static DespesaAdiada CriarCobrada(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        IdCartao idCartao,
        VencimentoFatura vencimento,
        Cobranca cobranca)
    {
        DespesaAdiada despesa = Criar(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            cobranca.Valor,
            idCartao,
            vencimento);

        despesa.Cobranca = cobranca;
        return despesa;
    }

    /// <summary>
    /// Verdadeiro quando a despesa prevê a compra do beneficiário na fatura: ainda sem cobrança, e por isso pendente, no
    /// mês de vencimento dela e num dos cartões dela, para a recorrente prevista num final e cobrada noutro.
    /// </summary>
    public bool EhPrevisaoDe(FaturaCartao fatura, IdBeneficiario idBeneficiario)
    {
        return Cobranca is null
            && IdBeneficiario == idBeneficiario
            && MesReferencia == fatura.Vencimento.Mes
            && fatura.Contem(IdCartao);
    }

    /// <summary>Verdadeiro quando a despesa já foi ligada a uma recorrente e o usuário desfez a ligação.</summary>
    public bool LigacaoRecorrenteFoiDesfeita => LigacaoRecorrente == LigacaoRecorrente.Desfeita;

    /// <summary>
    /// Verdadeiro quando a despesa pode ser ligada a uma recorrente: a fatura já a cobrou, ela não foi estornada e não tem
    /// recorrente. A que teve a ligação desfeita também pode, mas só pelo usuário.
    /// </summary>
    public bool PodeLigarRecorrente =>
        Cobranca is not null
        && !Pagamento.FoiEstornado
        && IdDespesaRecorrente is null;

    /// <summary>
    /// Verdadeiro quando a despesa é uma compra candidata à ligação com uma recorrente do beneficiário no cartão da
    /// <paramref name="fatura"/>: ela passa no <see cref="ConferirLigacao"/> e não teve a ligação desfeita, que só o usuário
    /// refaz.
    /// </summary>
    public bool EhCompraCandidata(FaturaCartao fatura, IdBeneficiario idBeneficiario) =>
        !LigacaoRecorrenteFoiDesfeita && ConferirLigacao(fatura, idBeneficiario).IsSuccess;

    /// <summary>
    /// Confere que a despesa pode ser ligada a uma recorrente do beneficiário no cartão da <paramref name="fatura"/>. Falha com
    /// <see cref="ErroDespesaJaTemRecorrente"/> quando ela já é de uma recorrente, e com
    /// <see cref="ErroCompraIncompativelComRecorrente"/> quando não <see cref="PodeLigarRecorrente"/> por outro motivo, é de
    /// outro beneficiário ou não consta na fatura.
    /// </summary>
    internal UnitResult<Erro> ConferirLigacao(FaturaCartao fatura, IdBeneficiario idBeneficiario)
    {
        if (IdDespesaRecorrente is not null)
            return ErroDespesaJaTemRecorrente.Instancia;

        return PodeLigarRecorrente && IdBeneficiario == idBeneficiario && ConstaNaFatura(fatura)
            ? UnitResult.Success<Erro>()
            : ErroCompraIncompativelComRecorrente.Instancia;
    }

    /// <summary>
    /// Liga sozinha à recorrente a despesa que já existe, com a categoria da recorrente no lugar da que a despesa tinha. O resto
    /// da despesa fica como está.
    /// </summary>
    /// <remarks>
    /// Interno porque só o <see cref="Services.LigacaoRecorrenteService"/> confere que a compra é da recorrente e não deixa dúvida.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Quando a despesa não <see cref="PodeLigarRecorrente"/> ou o usuário desfez a ligação dela, que só ele refaz: é bug de quem
    /// chama.
    /// </exception>
    internal void LigarRecorrente(IdDespesaRecorrente idDespesaRecorrente, IdCategoriaDespesa idCategoria)
    {
        if (LigacaoRecorrenteFoiDesfeita)
            throw new InvalidOperationException("Só o usuário refaz a ligação que ele desfez.");

        AssumirRecorrente(idDespesaRecorrente, idCategoria);
    }

    /// <summary>
    /// Liga à recorrente a despesa que o usuário confirmou ser dela, como o <see cref="LigarRecorrente"/>, também quando ele
    /// tinha desfeito a ligação.
    /// </summary>
    /// <remarks>
    /// Interno porque só o <see cref="Services.ConfirmacaoLigacaoRecorrenteService"/> confere que a compra é da recorrente.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Quando a despesa não <see cref="PodeLigarRecorrente"/>: é bug de quem chama.
    /// </exception>
    internal void ConfirmarLigacaoRecorrente(IdDespesaRecorrente idDespesaRecorrente, IdCategoriaDespesa idCategoria) =>
        AssumirRecorrente(idDespesaRecorrente, idCategoria);

    private void AssumirRecorrente(IdDespesaRecorrente idDespesaRecorrente, IdCategoriaDespesa idCategoria)
    {
        if (!PodeLigarRecorrente)
            throw new InvalidOperationException("A despesa não pode ser ligada a uma recorrente.");

        IdDespesaRecorrente = idDespesaRecorrente;
        IdCategoria = idCategoria;
        LigacaoRecorrente = LigacaoRecorrente.Vigente;
    }

    /// <summary>
    /// Tira a recorrente e registra a ligação como desfeita, para só o usuário a refazer. O resto da despesa fica como
    /// está, inclusive a categoria que veio da recorrente, também na já paga pela fatura. Falha com
    /// <see cref="ErroDespesaNaoLigadaRecorrente"/> quando não há ligação vigente.
    /// </summary>
    public UnitResult<Erro> DesfazerLigacaoRecorrente()
    {
        if (LigacaoRecorrente != LigacaoRecorrente.Vigente)
            return ErroDespesaNaoLigadaRecorrente.Instancia;

        IdDespesaRecorrente = null;
        LigacaoRecorrente = LigacaoRecorrente.Desfeita;
        return UnitResult.Success<Erro>();
    }

    /// <summary>
    /// A ligada à recorrente fica fora da conciliação, mesmo quando o usuário confirmou a ligação: a compra já a cobrou quando
    /// ela nasceu, e a descrição e o valor dela são os da própria compra.
    /// Desfazer o vínculo da compra não desfaz a ligação: a despesa volta a aguardar vínculo e continua fora, mesmo que o
    /// usuário confirme outro depois.
    /// </summary>
    public override bool PassaPelaConciliacao => base.PassaPelaConciliacao && LigacaoRecorrente is null;

    /// <summary>
    /// Verdadeiro quando a despesa é a previsão de uma recorrente no crédito para o cartão: a lançada avulsa e a de
    /// outro cartão não seguem o ciclo dele.
    /// </summary>
    public bool EhPrevisaoRecorrenteNo(IdCartao idCartao) => IdCartao == idCartao && PassaPelaConciliacao;

    /// <summary>
    /// Verdadeiro quando a despesa está pendente e nenhuma compra da fatura a cobrou: o vencimento dela ainda é o projetado
    /// pelo ciclo do cartão.
    /// </summary>
    public bool AguardaCobranca => Cobranca is null && Pagamento.EstaPendente;

    /// <summary>
    /// Leva a despesa que nasceu da recorrente ao <paramref name="ciclo"/>, como a projeção do mês a daria com ele: o
    /// pagamento vence no dia do ciclo e a ocorrência vai para a compra que cai nessa fatura, a partir do mesmo mês de
    /// referência, que não muda. Devolve se mudou: a despesa cobrada, a paga, a de mês com fatura importada e a que já está
    /// no ciclo ficam como estão.
    /// </summary>
    /// <remarks>
    /// Interno porque só o <see cref="Services.ReprojecaoDespesasCartaoService"/> confere que o ciclo é o do cartão, acha
    /// a recorrente da despesa e os meses com fatura importada.
    /// </remarks>
    /// <param name="diaOcorrencia">O dia de ocorrência da recorrente da despesa.</param>
    /// <param name="mesesFaturaImportada">
    /// Os meses em que alguma fatura importada de um final da mesma fatura vence: neles, quem dá o vencimento é a fatura.
    /// </param>
    internal bool ReprojetarPrevisao(
        CicloFatura ciclo,
        DiaOcorrenciaRecorrente diaOcorrencia,
        IReadOnlyCollection<MesReferencia> mesesFaturaImportada)
    {
        if (!AguardaCobranca || mesesFaturaImportada.Contains(MesReferencia))
            return false;

        VencimentoFatura vencimento = ciclo.ObterVencimentoNoMes(MesReferencia);
        DateOnly dataOcorrencia = ciclo.DataOcorrenciaQueVenceEm(MesReferencia, diaOcorrencia);
        if ((VencimentoFatura)Pagamento.DataProjetada == vencimento && DataOcorrencia == dataOcorrencia)
            return false;

        Pagamento = Pagamento.ReprojetarPara(vencimento);
        DataOcorrencia = dataOcorrencia;
        return true;
    }

    /// <summary>O efetivo quando paga, o cobrado quando a fatura a cobrou, senão o projetado.</summary>
    public override ReaisNaoNegativo ValorVigente => Pagamento.ValorVigenteCom(Cobranca);

    /// <summary>
    /// Interno porque só o <see cref="Services.VinculoTransacaoService"/> confere a transação. Cobrar não paga: o
    /// pagamento continua como está.
    /// </summary>
    internal Result<VinculoTransacao, Erro> CobrarCom(Cobranca cobranca, bool refazerVinculoDesfeito) =>
        Vincular(cobranca.IdTransacao, refazerVinculoDesfeito, () => CobrarComCore(cobranca));

    private UnitResult<Erro> CobrarComCore(Cobranca cobranca)
    {
        if (Cobranca is not null)
            return ErroDespesaJaCobrada.Instancia;

        Cobranca = cobranca;
        return UnitResult.Success<Erro>();
    }

    /// <summary>
    /// Tira a cobrança, e com ela o estorno: a estornada volta a pendente. A despesa já paga pela fatura falha com
    /// <see cref="ErroDespesaJaPaga"/>.
    /// </summary>
    protected override UnitResult<Erro> DesfazerVinculoCore(IdTransacao idTransacao)
    {
        if (Cobranca?.IdTransacao != idTransacao)
            return ErroTransacaoNaoCobrouADespesa.Instancia;

        if (Pagamento.FoiPagoPorTransacao)
            return ErroDespesaJaPaga.Instancia;

        if (Pagamento.FoiEstornado)
            Pagamento = Pagamento.Reabrir();

        Cobranca = null;
        return UnitResult.Success<Erro>();
    }

    public bool TemEstornoCom(IdTransacao idTransacao) => Cobranca is not null && Cobranca.TemEstornoCom(idTransacao);

    public bool FoiPagaApenasPelaFatura(FaturaCartao fatura, IdTransacao idSaida)
    {
        return fatura.Contem(IdCartao) && (Pagamento.IdTransacao != idSaida || MesReferencia == fatura.Vencimento.Mes);
    }

    public bool EstaPagaPelaFatura(FaturaCartao fatura) => ConstaNaFatura(fatura) && Pagamento.FoiPagoPorTransacao;

    public Maybe<IdTransacao> SaidaPagamentoFatura(FaturaCartao fatura) => ConstaNaFatura(fatura) ? Pagamento.TransacaoPagamento : Maybe<IdTransacao>.None;

    public Maybe<Pagamento> ObterPagamentoPelaFatura(IdTransacao idSaida, DateOnly dataPagamento, MesReferencia mesReferencia) =>
        PagamentoDoMes(mesReferencia).Bind(p => p.PagarPelaFatura(Cobranca, idSaida, dataPagamento));

    bool IDespesaDoCartao.PagarFatura(FaturaCartao fatura, IdTransacao idSaida, DateOnly dataPagamento)
    {
        if (!ConstaNaFatura(fatura))
            return false;

        Maybe<Pagamento> pago = ObterPagamentoPelaFatura(idSaida, dataPagamento, MesReferencia);
        if (pago.HasNoValue)
            return false;

        Pagamento = pago.Value;
        return true;
    }

    UnitResult<Erro> IDespesaDoCartao.DesfazerPagamento(IdTransacao idSaida) => Pagamento.Reabrir(idSaida).Map(p => Pagamento = p);

    UnitResult<Erro> IDespesaDoCartao.EstornarCobranca(IdTransacao idCompra, IdTransacao idEstorno)
    {
        if (Cobranca is null || Cobranca.IdTransacao != idCompra)
            return ErroTransacaoNaoCobrouADespesa.Instancia;

        return Cobranca.Estornar(idEstorno)
            .Tap(estornada => Cobranca = estornada)
            .Tap(() => Pagamento = Pagamento.Estornar());
    }

    /// <summary>A adiada paga pela fatura volta a pendente, para a cobrança poder sair; a que não foi paga fica como está.</summary>
    protected override UnitResult<Erro> DesfazerPagamentoFaturaCore()
    {
        return Pagamento.IdTransacao is IdTransacao saidaFatura
            ? ((IDespesaDoCartao)this).DesfazerPagamento(saidaFatura)
            : UnitResult.Success<Erro>();
    }

    /// <summary>
    /// Verdadeiro quando a despesa consta na <paramref name="fatura"/>: a compra foi num cartão dela e o pagamento
    /// adiado vence no mês de vencimento dela.
    /// </summary>
    private bool ConstaNaFatura(FaturaCartao fatura) => fatura.Contem(IdCartao) && MesReferencia == fatura.Vencimento.Mes;

    public override Maybe<Pagamento> PagamentoCobradoPor(IdTransacao idTransacao) =>
        Cobranca?.IdTransacao == idTransacao ? Pagamento : Maybe<Pagamento>.None;

    protected override bool FoiCobradaEm(MesReferencia mesReferencia) => MesReferencia == mesReferencia && Cobranca is not null;

    /// <summary>A compra que cobrou a adiada. A saída que pagou a fatura não conta: ela paga a fatura inteira.</summary>
    protected override Maybe<IdTransacao> TransacaoVinculada =>
        Cobranca is null ? Maybe<IdTransacao>.None : Cobranca.IdTransacao;
}
