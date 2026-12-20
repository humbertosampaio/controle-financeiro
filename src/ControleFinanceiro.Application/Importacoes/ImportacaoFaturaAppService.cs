using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using CartoesFatura = (System.Collections.Generic.IReadOnlyList<ControleFinanceiro.Domain.Cartoes.Cartao> Cartoes, CSharpFunctionalExtensions.Maybe<ControleFinanceiro.Domain.Cartoes.Cartao> Principal);
using LoteCartao = (ControleFinanceiro.Domain.Cartoes.Cartao Cartao, ControleFinanceiro.Domain.Importacoes.ImportacaoFatura Importacao, System.Collections.Generic.IReadOnlyList<ControleFinanceiro.Domain.Transacoes.TransacaoCartao> Transacoes, System.Collections.Generic.IReadOnlyList<ControleFinanceiro.Domain.Despesas.DespesaParcelada> DespesasParceladas);

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O que a importação de uma fatura faz depois de lida da fonte: confere o vencimento com as compras
/// (<see cref="Fatura.ConferirVencimento"/>), que todo final já tem cartão, que o banco tem o principal quando a fatura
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
    public async Task<Result<FaturaImportadaDto, Erro>> ImportarAsync(
        IdUsuario idUsuario,
        Fatura fatura,
        CancellationToken ct)
    {
        return await AplicarAsync(idUsuario, fatura, ct)
            .Tap(() => _unitOfWork.CommitAsync(ct));
    }

    /// <summary>
    /// Confere o vencimento, obtém os cartões e monta o lote de cada um; só acrescenta ao escopo se o vencimento fechar
    /// com as compras, nenhum final ficar sem cartão, a fatura não tiver sido importada com outro vencimento no mesmo mês
    /// e nenhum lote falhar. Não grava.
    /// </summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    public async Task<Result<FaturaImportadaDto, Erro>> AplicarAsync(
        IdUsuario idUsuario,
        Fatura fatura,
        CancellationToken ct)
    {
        IReadOnlyList<Cartao> cartoesDoUsuario = await _cartaoRepository.ListarAsync(ct);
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
            .Bind(() => CartaoFactory.ObterDosFinais(idUsuario, cartoesDoUsuario, fatura.Banco, fatura.Sufixos))
            .Bind(cartoes => IncluirPrincipal(idUsuario, cartoesDoUsuario, fatura, cartoes))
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

    /// <summary>
    /// Na fatura que traz o pagamento da fatura anterior, acrescenta o principal vigente aos cartões dos finais, quando ele
    /// não tem compra nela. Falha com <see cref="ErroCartaoPrincipalNaoDefinido"/> quando o banco não tem principal.
    /// </summary>
    private static Result<CartoesFatura, Erro> IncluirPrincipal(
        IdUsuario idUsuario,
        IReadOnlyList<Cartao> cartoesDoUsuario,
        Fatura fatura,
        IReadOnlyList<Cartao> cartoesFinais)
    {
        if (fatura.PagamentosAnteriores.Count == 0)
            return (cartoesFinais, Maybe<Cartao>.None);

        Maybe<Cartao> principal = CartaoFactory.ObterPrincipal(idUsuario, cartoesDoUsuario, fatura.Banco);

        if (principal.HasNoValue)
            return ErroCartaoPrincipalNaoDefinido.Instancia;

        IReadOnlyList<Cartao> cartoes = cartoesFinais.Contains(principal.Value) ? cartoesFinais : [.. cartoesFinais, principal.Value];

        return (cartoes, principal);
    }

    /// <summary>Para no primeiro lote que falhar.</summary>
    private Result<IReadOnlyList<LoteCartao>, Erro> MontarLotes(
        IdUsuario idUsuario,
        IReadOnlyList<Cartao> cartoesUsuario,
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes,
        IReadOnlyList<Beneficiario> beneficiariosDoUsuario,
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario,
        IReadOnlyList<DespesaParcelada> parceladasDoUsuario,
        Fatura fatura,
        CartoesFatura cartoes)
    {
        DateTimeOffset importadaEm = _timeProvider.GetUtcNow();
        List<LoteCartao> lotes = [];

        foreach (Cartao cartao in cartoes.Cartoes)
        {
            Result<LoteCartao, Erro> lote = MontarLote(
                idUsuario,
                cartoesUsuario,
                importacoesFaturaMes,
                beneficiariosDoUsuario,
                categoriasDoUsuario,
                parceladasDoUsuario,
                fatura,
                cartao,
                ehPrincipal: cartoes.Principal.HasValue && cartoes.Principal.Value == cartao,
                importadaEm);
            if (lote.IsFailure)
                return lote.Error;

            lotes.Add(lote.Value);
        }

        return lotes;
    }

    /// <summary>
    /// O período da importação do cartão: o das compras dele e, no principal, também o dos pagamentos da fatura anterior.
    /// O cartão só chega aqui com compra na fatura ou, o principal, com pagamento, então um dos dois existe.
    /// </summary>
    private static Periodo PeriodoImportacao(Fatura fatura, Cartao cartao, bool ehPrincipal)
    {
        Maybe<Periodo> compras = fatura.PeriodoCartao(cartao.Sufixo);
        Maybe<Periodo> pagamentos = ehPrincipal ? fatura.PeriodoPagamentosAnteriores : Maybe<Periodo>.None;

        if (compras.HasValue && pagamentos.HasValue)
            return compras.Value.Unir(pagamentos.Value);

        return compras.Or(pagamentos).Value;
    }

    /// <param name="ehPrincipal">
    /// Se o cartão é o principal de uma fatura com pagamento da fatura anterior: a importação dele guarda o pagamento, e
    /// ele pode não ter compra na fatura.
    /// </param>
    private static Result<LoteCartao, Erro> MontarLote(
        IdUsuario idUsuario,
        IReadOnlyList<Cartao> cartoesUsuario,
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes,
        IReadOnlyList<Beneficiario> beneficiariosDoUsuario,
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario,
        IReadOnlyList<DespesaParcelada> parceladasDoUsuario,
        Fatura fatura,
        Cartao cartao,
        bool ehPrincipal,
        DateTimeOffset importadaEm)
    {
        bool temCompras = fatura.Sufixos.Contains(cartao.Sufixo);
        IReadOnlyList<LancamentoCartao> lancamentos = temCompras ? fatura.LancamentosCartao(cartao.Sufixo) : [];

        Result<ImportacaoFatura, Erro> importacao = ImportacaoFactory.Registrar(
            cartao,
            cartoesUsuario,
            importacoesFaturaMes,
            PeriodoImportacao(fatura, cartao, ehPrincipal),
            fatura.Vencimento,
            lancamentos.Count,
            ehPrincipal ? fatura.PagamentosAnteriores : [],
            importadaEm);

        if (!temCompras)
            return importacao.Map(registrada => (LoteCartao)(cartao, registrada, [], []));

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

                    return (cartao, registrada, transacoes, despesasParceladas);
                }));
    }

    /// <param name="criarAdiadas">
    /// Cria as despesas adiadas das transações novas de todos os cartões de uma vez, para a previsão num final cobrir a
    /// compra de outro final da mesma fatura uma vez só.
    /// </param>
    private async Task<FaturaImportadaDto> AcrescentarAsync(
        Fatura fatura,
        int beneficiariosSemAlias,
        IReadOnlyList<LoteCartao> lotes,
        Func<IReadOnlyList<TransacaoCartao>, IReadOnlyList<DespesaAdiada>> criarAdiadas,
        CancellationToken ct)
    {
        List<TransacaoCartao> novasDaFatura = [];
        List<(LoteCartao Lote, int Novas)> acrescentados = [];

        foreach (LoteCartao lote in lotes)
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
