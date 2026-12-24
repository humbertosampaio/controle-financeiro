using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// A fatura fechada de um cartão como o Open Finance a informa: o banco, a data de vencimento e a de fechamento, o total
/// que o banco cobrou, os lançamentos na ordem da fonte, cada um com o final do cartão que fez a compra, e o pagamento da
/// fatura anterior, à parte. Uma fatura traz vários finais (o cartão físico e o virtual), e cada final é um cartão. Do
/// cartão, só o final: o número completo e o titular não entram nela. A fatura com os cartões cadastrados do usuário é a
/// <see cref="FaturaCartao"/> (<see cref="CartoesUsuario.ObterFaturaCartao"/>).
/// </summary>
/// <remarks>
/// O vencimento vem da fonte. A fatura não declara período nem saldo. O período de cada cartão, e o da fatura inteira,
/// vai da menor à maior data de compra, e a parcela de uma compra antiga traz a data da compra original, então ele pode
/// cobrir vários meses.
/// </remarks>
public sealed class FaturaOpenFinance : ValueObject
{
    /// <summary>
    /// Quantos meses, no máximo, a parcela de uma compra que a fatura traz vence depois do mês da compra, contada a partir
    /// da primeira: nenhum ciclo cadastrável põe a primeira fatura de uma compra mais longe que isso.
    /// </summary>
    public const int MaximoMesesAteVencimento = 2;

    private readonly List<LancamentoFatura> _lancamentos;
    private readonly List<PagamentoFaturaAnterior> _pagamentosAnteriores;
    private readonly List<SufixoCartao> _sufixos;

    public Banco Banco { get; }

    /// <summary>O vencimento da fatura, o mesmo para todos os finais.</summary>
    public VencimentoFatura Vencimento { get; }

    /// <summary>O último dia de compras da fatura, como veio da fonte; vazio quando ela não o informa.</summary>
    public DateOnly? Fechamento { get; }

    /// <summary>
    /// O que o banco cobrou na fatura, com sinal: positivo quando ela cobra, negativo quando sobra crédito. Vazio quando a
    /// fonte não o informa.
    /// </summary>
    public Reais? TotalCobrado { get; }

    public IReadOnlyList<LancamentoFatura> Lancamentos => _lancamentos;

    /// <summary>Os pagamentos da fatura anterior, na ordem da fonte, que são do cartão principal.</summary>
    public IReadOnlyList<PagamentoFaturaAnterior> PagamentosAnteriores => _pagamentosAnteriores;

    /// <summary>
    /// Os finais distintos dos lançamentos, na ordem em que aparecem pela primeira vez na fatura. O final do pagamento da
    /// fatura anterior fica de fora: ele pode não ser de cartão nenhum.
    /// </summary>
    public IReadOnlyList<SufixoCartao> Sufixos => _sufixos;

    private FaturaOpenFinance(
        Banco banco,
        VencimentoFatura vencimento,
        DateOnly? fechamento,
        Reais? totalCobrado,
        List<LancamentoFatura> lancamentos,
        List<PagamentoFaturaAnterior> pagamentosAnteriores)
    {
        Banco = banco;
        Vencimento = vencimento;
        Fechamento = fechamento;
        TotalCobrado = totalCobrado;
        _lancamentos = lancamentos;
        _pagamentosAnteriores = pagamentosAnteriores;
        _sufixos = lancamentos
            .Select(l => l.SufixoCartao)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Falha quando a fatura não traz lançamento nem pagamento da fatura anterior. A que só traz o pagamento, de um mês
    /// sem compras, é uma fatura.
    /// </summary>
    public static Result<FaturaOpenFinance> Criar(
        Banco banco,
        VencimentoFatura vencimento,
        DateOnly? fechamento,
        Reais? totalCobrado,
        IEnumerable<LancamentoFatura> lancamentos,
        IEnumerable<PagamentoFaturaAnterior> pagamentosAnteriores)
    {
        List<LancamentoFatura> lancamentosFatura = lancamentos.ToList();
        List<PagamentoFaturaAnterior> pagamentosFatura = pagamentosAnteriores.ToList();

        return Result.SuccessIf(
            lancamentosFatura.Count > 0 || pagamentosFatura.Count > 0,
            value: new FaturaOpenFinance(banco, vencimento, fechamento, totalCobrado, lancamentosFatura, pagamentosFatura),
            "A fatura não traz lançamentos nem o pagamento da fatura anterior.");
    }

    /// <summary>Os lançamentos do cartão, na ordem da fonte, como a <see cref="Services.LoteTransacoesCartaoFactory"/> os recebe.</summary>
    /// <exception cref="ArgumentException">Quando o final não está na fatura.</exception>
    public IReadOnlyList<LancamentoCartao> LancamentosCartao(SufixoCartao sufixo)
    {
        GarantirSufixo(sufixo);

        return _lancamentos
            .Where(l => l.SufixoCartao == sufixo)
            .Select(l => l.Lancamento)
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    /// Toda fatura traz o pagamento da anterior. Falha quando a fatura não traz nenhum
    /// (<see cref="PagamentosAnteriores"/>): na primeira fatura do cartão e na fatura anterior zerada isso é esperado, e
    /// nas demais costuma ser a fonte que mudou a forma do lançamento. Não impede a importação. A falha é um texto fixo,
    /// sem dado da fatura.
    /// </summary>
    public Result ConferirPagamentoAnterior()
    {
        return Result.SuccessIf(
            _pagamentosAnteriores.Count > 0,
            "A fatura não traz o pagamento da fatura anterior: se não é a primeira fatura do cartão, confira se a fonte mudou a forma do lançamento.");
    }

    /// <summary>
    /// Compara o total que o banco cobrou com o gravado, sem tolerância. Falha com a diferença quando os dois não são
    /// iguais, e tem sucesso quando a fonte não informa o <see cref="TotalCobrado"/>, porque não há com o que comparar.
    /// </summary>
    /// <param name="totalGravado">
    /// O total desta fatura nas transações gravadas, pelo <see cref="FaturaCartao.CalcularTotal"/>, com o mesmo sinal do
    /// <see cref="TotalCobrado"/>.
    /// </param>
    public UnitResult<DiferencaTotalFatura> ConferirTotalCom(Reais totalGravado)
    {
        if (TotalCobrado is null)
            return UnitResult.Success<DiferencaTotalFatura>();

        Reais diferenca = TotalCobrado - totalGravado;

        if (diferenca == 0)
            return UnitResult.Success<DiferencaTotalFatura>();

        return new DiferencaTotalFatura(Vencimento, TotalCobrado, diferenca);
    }

    /// <summary>
    /// Confere o vencimento com as compras, as saídas da fatura: a entrada, como o estorno, e o pagamento da fatura
    /// anterior não têm o que conferir. Falha quando uma compra à vista é do dia do vencimento ou depois, ou quando,
    /// para a parcela <c>n</c> de uma compra (a compra à vista conta como a parcela 1), o mês do vencimento fica antes do
    /// mês da compra avançado <c>n − 1</c> meses ou mais de <see cref="MaximoMesesAteVencimento"/> meses depois dele.
    /// </summary>
    public UnitResult<Erro> ConferirVencimento()
    {
        MesReferencia mesVencimento = Vencimento.Mes;
        bool confere = Compras.All(compra => CompraAVistaAntesVencimento(compra) && ParcelaVenceNestaFatura(compra, mesVencimento));

        return UnitResult.SuccessIf<Erro>(confere, ErroVencimentoIncompativelComFatura.Instancia);
    }

    /// <summary>As saídas da fatura. As entradas, como o estorno, ficam de fora.</summary>
    private IEnumerable<LancamentoCartao> Compras => _lancamentos.Select(l => l.Lancamento).Where(l => l.EhSaida);

    /// <summary>
    /// A fatura fecha antes de vencer, então a compra à vista dela é anterior ao vencimento. A parcela traz a data da
    /// compra original, que é antiga, e fica de fora.
    /// </summary>
    /// <param name="compra">Uma saída da fatura.</param>
    private bool CompraAVistaAntesVencimento(LancamentoCartao compra) => !compra.EhAVista || compra.Data < Vencimento;

    /// <summary>
    /// O mês do vencimento está entre o primeiro mês em que a compra pode vencer e
    /// <see cref="MaximoMesesAteVencimento"/> meses depois dele.
    /// </summary>
    /// <param name="compra">Uma saída da fatura.</param>
    /// <param name="mesVencimento">O mês do <see cref="Vencimento"/>.</param>
    private static bool ParcelaVenceNestaFatura(LancamentoCartao compra, MesReferencia mesVencimento)
    {
        MesReferencia primeiroMes = compra.PrimeiroMesVencimentoPossivel;
        MesReferencia ultimoMes = primeiroMes.Posterior(MaximoMesesAteVencimento);

        return mesVencimento >= primeiroMes && mesVencimento <= ultimoMes;
    }

    /// <summary>Da menor à maior data de compra de todos os cartões e de pagamento da fatura anterior.</summary>
    public Periodo Periodo => PeriodoDe(_lancamentos.Select(l => l.Lancamento.Data).Concat(DatasPagamentosAnteriores).ToArray()).Value;

    /// <summary>
    /// Da menor à maior data de compra do cartão; vazio quando o final não tem compra na fatura, como o principal que só
    /// recebe o pagamento da fatura anterior.
    /// </summary>
    public Maybe<Periodo> PeriodoCartao(SufixoCartao sufixo) =>
        PeriodoDe(_lancamentos.Where(l => l.SufixoCartao == sufixo).Select(l => l.Lancamento.Data).ToArray());

    /// <summary>
    /// Da menor à maior data de pagamento da fatura anterior; vazio quando a fatura não traz pagamento. A fatura não sabe
    /// de que cartão é o pagamento: o papel do cartão é do cadastro, e o final do pagamento pode não ser de cartão nenhum.
    /// </summary>
    public Maybe<Periodo> PeriodoPagamentosAnteriores => PeriodoDe(DatasPagamentosAnteriores.ToArray());

    /// <summary>
    /// O período da importação do cartão: o das compras dele e, quando a importação dele guarda o pagamento da fatura
    /// anterior, também o dos pagamentos. Vazio quando o final não tem nenhum dos dois.
    /// </summary>
    /// <param name="guardaPagamentoAnterior">
    /// Se a importação do cartão guarda o pagamento da fatura anterior, o que só o cadastro sabe (o cartão principal).
    /// </param>
    public Maybe<Periodo> PeriodoImportacao(SufixoCartao sufixo, bool guardaPagamentoAnterior)
    {
        Maybe<Periodo> compras = PeriodoCartao(sufixo);
        Maybe<Periodo> pagamentos = guardaPagamentoAnterior ? PeriodoPagamentosAnteriores : Maybe<Periodo>.None;

        if (compras.HasValue && pagamentos.HasValue)
            return compras.Value.Unir(pagamentos.Value);

        return compras.Or(pagamentos);
    }

    private IEnumerable<DateOnly> DatasPagamentosAnteriores => _pagamentosAnteriores.Select(p => p.Data);

    /// <summary>Da menor à maior das datas; vazio sem data.</summary>
    private static Maybe<Periodo> PeriodoDe(DateOnly[] datas) =>
        datas.Length == 0 ? Maybe<Periodo>.None : Periodo.Criar(datas.Min(), datas.Max()).Value;

    private void GarantirSufixo(SufixoCartao sufixo)
    {
        if (!_sufixos.Contains(sufixo))
            throw new ArgumentException("O final não está na fatura.", nameof(sufixo));
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return Vencimento;
        yield return Fechamento;
        yield return TotalCobrado;

        foreach (LancamentoFatura lancamento in _lancamentos)
            yield return lancamento;

        foreach (PagamentoFaturaAnterior pagamento in _pagamentosAnteriores)
            yield return pagamento;
    }
}
