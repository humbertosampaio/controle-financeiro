using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O que a importação de uma fatura faz depois de lida da fonte: confere o vencimento com as compras
/// (<see cref="Fatura.ConferirVencimento"/>), obtém ou cria o cartão de cada final, com o papel que a conta-cartão da
/// fonte lhe dá e, no cartão novo, o ciclo estimado das faturas (<see cref="CartoesUsuario.ObterOuCriarCartoesFatura"/>),
/// confere que o banco tem o principal quando a fatura
/// traz o pagamento da fatura anterior, que vai para a importação dele, que a fatura não foi importada com outro
/// vencimento no mesmo mês (<see cref="ImportacaoFactory.ConferirVencimentoFatura"/>) e que toda categoria do banco
/// já é alias, conta os textos de beneficiário sem alias e acrescenta, de cada cartão, a importação, só as transações
/// novas e as despesas parceladas que faltam, e, das compras à vista novas sem despesa prevista, as despesas adiadas já
/// cobradas. A compra cujo texto ainda não é alias fica sem despesa até o alias ser cadastrado. O <see cref="AplicarAsync"/> deixa tudo no escopo sem gravar, para a
/// prévia que descarta o escopo; o <see cref="ImportarAsync"/> grava num commit só. Nada é gravado quando o resultado é
/// de erro.
/// </summary>
public sealed class ImportacaoFaturaAppService
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ICategoriaDespesaRepository _categoriaDespesaRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IUnitOfWork _unitOfWork;

    public ImportacaoFaturaAppService(
        ICartaoRepository cartaoRepository,
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaDespesaRepository,
        IDespesaRepository despesaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        TimeProvider timeProvider,
        IUnitOfWork unitOfWork)
    {
        _cartaoRepository = cartaoRepository;
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaDespesaRepository = categoriaDespesaRepository;
        _despesaRepository = despesaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _timeProvider = timeProvider;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Aplica a importação e grava, num commit só, se nada falhar.</summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    /// <param name="cartaoOpenFinance">A conta-cartão da fonte da fatura, que diz o papel de cada final.</param>
    /// <param name="faturasCartao">As faturas do cartão que a fonte devolveu, de onde sai o ciclo dos cartões novos.</param>
    public async Task<Result<FaturaImportadaDto, Erro>> ImportarAsync(
        IdUsuario idUsuario,
        CartaoOpenFinance cartaoOpenFinance,
        IReadOnlyCollection<Fatura> faturasCartao,
        Fatura fatura,
        CancellationToken ct)
    {
        return await AplicarAsync(idUsuario, cartaoOpenFinance, faturasCartao, fatura, ct)
            .Tap(() => _unitOfWork.CommitAsync(ct));
    }

    /// <summary>
    /// Confere o vencimento, obtém ou cria os cartões e monta o lote de cada um; só acrescenta ao escopo se o vencimento
    /// fechar com as compras, a fatura não tiver sido importada com outro vencimento no mesmo mês e nenhum lote falhar.
    /// Não grava.
    /// </summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    /// <param name="cartaoOpenFinance">A conta-cartão da fonte da fatura, que diz o papel de cada final.</param>
    /// <param name="faturasCartao">As faturas do cartão que a fonte devolveu, de onde sai o ciclo dos cartões novos.</param>
    public async Task<Result<FaturaImportadaDto, Erro>> AplicarAsync(
        IdUsuario idUsuario,
        CartaoOpenFinance cartaoOpenFinance,
        IReadOnlyCollection<Fatura> faturasCartao,
        Fatura fatura,
        CancellationToken ct)
    {
        CartoesUsuario cartoesDoUsuario = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<Beneficiario> beneficiariosDoUsuario = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario = await _categoriaDespesaRepository.ListarAsync(ct);
        IReadOnlyList<DespesaParcelada> parceladasDoUsuario = await _despesaRepository.ListarParceladasAsync(ct);
        IReadOnlyList<DespesaAdiada> adiadasDoUsuario = await _despesaRepository.ListarAdiadasAsync(ct);
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes = await _importacaoFaturaRepository.ListarEmAsync(fatura.Vencimento.Mes, ct);
        int beneficiariosSemAlias = AliasesBeneficiarioPendentesService
            .Listar(idUsuario, beneficiariosDoUsuario, fatura.Lancamentos.Select(l => l.Lancamento))
            .Count;

        return await fatura
            .ConferirVencimento()
            .Bind(() => cartoesDoUsuario.ObterOuCriarCartoesFatura(cartaoOpenFinance, fatura, EstimarCiclo(fatura, faturasCartao)))
            .Bind(cartoes => MontarLotes(
                idUsuario,
                cartoesDoUsuario,
                importacoesFaturaMes,
                beneficiariosDoUsuario,
                categoriasDoUsuario,
                parceladasDoUsuario,
                fatura,
                cartoes))
            .Map(lotes => AcrescentarAsync(
                fatura,
                cartoesDoUsuario.Criados,
                beneficiariosSemAlias,
                lotes,
                novas => DespesaAdiadaFactory.CriarDaFatura(
                    idUsuario,
                    beneficiariosDoUsuario,
                    categoriasDoUsuario,
                    cartoesDoUsuario,
                    adiadasDoUsuario,
                    fatura.Vencimento,
                    novas),
                ct));
    }

    /// <summary>O ciclo dos cartões novos, das faturas do cartão com a que se importa, sem repetidas.</summary>
    private static CicloEstimado EstimarCiclo(Fatura fatura, IReadOnlyCollection<Fatura> faturasCartao)
    {
        Fatura[] faturas = faturasCartao
            .Append(fatura)
            .Distinct()
            .ToArray();

        return CicloFatura.Estimar(faturas);
    }

    /// <summary>Para no primeiro lote que falhar.</summary>
    private Result<IReadOnlyList<LoteImportacaoCartao>, Erro> MontarLotes(
        IdUsuario idUsuario,
        CartoesUsuario cartoesUsuario,
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes,
        IReadOnlyList<Beneficiario> beneficiariosDoUsuario,
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario,
        IReadOnlyList<DespesaParcelada> parceladasDoUsuario,
        Fatura fatura,
        CartoesFatura cartoes)
    {
        DateTimeOffset importadaEm = _timeProvider.GetUtcNow();
        List<LoteImportacaoCartao> lotes = [];

        foreach (Cartao cartao in cartoes.Cartoes)
        {
            Result<LoteImportacaoCartao, Erro> lote = MontarLote(
                idUsuario,
                cartoesUsuario,
                importacoesFaturaMes,
                beneficiariosDoUsuario,
                categoriasDoUsuario,
                parceladasDoUsuario,
                fatura,
                cartao,
                guardaPagamentoAnterior: cartoes.GuardaPagamentoAnterior(cartao),
                importadaEm);
            if (lote.IsFailure)
                return lote.Error;

            lotes.Add(lote.Value);
        }

        return lotes;
    }

    /// <param name="guardaPagamentoAnterior">
    /// Se o cartão é o principal de uma fatura com pagamento da fatura anterior: a importação dele guarda o pagamento, e
    /// ele pode não ter compra na fatura. O cartão só chega aqui com compra na fatura ou com pagamento a guardar, então o
    /// período da importação existe.
    /// </param>
    private static Result<LoteImportacaoCartao, Erro> MontarLote(
        IdUsuario idUsuario,
        CartoesUsuario cartoesUsuario,
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes,
        IReadOnlyList<Beneficiario> beneficiariosDoUsuario,
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario,
        IReadOnlyList<DespesaParcelada> parceladasDoUsuario,
        Fatura fatura,
        Cartao cartao,
        bool guardaPagamentoAnterior,
        DateTimeOffset importadaEm)
    {
        bool temCompras = fatura.Sufixos.Contains(cartao.Sufixo);
        IReadOnlyList<LancamentoCartao> lancamentos = temCompras ? fatura.LancamentosCartao(cartao.Sufixo) : [];

        Result<ImportacaoFatura, Erro> importacao = ImportacaoFactory.Registrar(
            cartao,
            cartoesUsuario,
            importacoesFaturaMes,
            fatura.PeriodoImportacao(cartao.Sufixo, guardaPagamentoAnterior).Value,
            fatura.Vencimento,
            lancamentos.Count,
            guardaPagamentoAnterior ? fatura.PagamentosAnteriores : [],
            importadaEm);

        if (!temCompras)
            return importacao.Map(registrada => new LoteImportacaoCartao(cartao, registrada, Transacoes: [], DespesasParceladas: []));

        return importacao
            .Bind(registrada => LoteTransacoesCartaoFactory
                .Criar(idUsuario, categoriasDoUsuario, cartao, registrada, lancamentos)
                .Map(transacoes =>
                {
                    IReadOnlyList<DespesaParcelada> despesasParceladas = DespesaParceladaFactory.CriarDaFatura(
                        idUsuario,
                        beneficiariosDoUsuario,
                        categoriasDoUsuario,
                        cartao,
                        fatura,
                        parceladasDoUsuario);

                    return new LoteImportacaoCartao(cartao, registrada, transacoes, despesasParceladas);
                }));
    }

    /// <param name="criarAdiadas">
    /// Cria as despesas adiadas das transações novas de todos os cartões de uma vez, para a previsão num final cobrir a
    /// compra de outro final da mesma fatura uma vez só.
    /// </param>
    private async Task<FaturaImportadaDto> AcrescentarAsync(
        Fatura fatura,
        IReadOnlyList<Cartao> cartoesCriados,
        int beneficiariosSemAlias,
        IReadOnlyList<LoteImportacaoCartao> lotes,
        Func<IReadOnlyList<TransacaoCartao>, IReadOnlyList<DespesaAdiada>> criarAdiadas,
        CancellationToken ct)
    {
        List<TransacaoCartao> novasDaFatura = [];
        List<(LoteImportacaoCartao Lote, int Novas)> acrescentados = [];

        foreach (Cartao criado in cartoesCriados)
            await _cartaoRepository.AdicionarAsync(criado, ct);

        foreach (LoteImportacaoCartao lote in lotes)
        {
            await _importacaoFaturaRepository.AdicionarAsync(lote.Importacao, ct);
            IReadOnlyList<TransacaoCartao> novas = await _transacaoCartaoRepository.AdicionarNovasAsync(lote.Transacoes, ct);
            await _despesaRepository.AdicionarAsync(lote.DespesasParceladas, ct);

            novasDaFatura.AddRange(novas);
            acrescentados.Add((lote, novas.Count));
        }

        IReadOnlyList<DespesaAdiada> despesasAdiadas = criarAdiadas(novasDaFatura);
        await _despesaRepository.AdicionarAsync(despesasAdiadas, ct);

        // Os cartões da mesma fatura têm o mesmo ciclo, e o aviso sai uma vez só.
        Result vencimentoCicloCartoes = lotes
            .Select(lote => lote.Cartao.ConferirVencimento(fatura.Vencimento))
            .FirstOrDefault(conferencia => conferencia.IsFailure, Result.Success());

        return new FaturaImportadaDto(
            fatura.Banco,
            fatura.Vencimento,
            acrescentados
                .Select(acrescentado => new FaturaImportadaDto.CartaoImportado(
                    acrescentado.Lote.Importacao.Id,
                    acrescentado.Lote.Cartao.Id,
                    acrescentado.Lote.Cartao.Sufixo,
                    acrescentado.Lote.Importacao.Lidas,
                    acrescentado.Novas,
                    acrescentado.Lote.Importacao.Lidas - acrescentado.Novas,
                    acrescentado.Lote.DespesasParceladas.Count,
                    despesasAdiadas.Count(d => d.IdCartao == acrescentado.Lote.Cartao.Id)))
                .ToArray(),
            beneficiariosSemAlias,
            fatura.ConferirPagamentoAnterior(),
            vencimentoCicloCartoes);
    }
}
