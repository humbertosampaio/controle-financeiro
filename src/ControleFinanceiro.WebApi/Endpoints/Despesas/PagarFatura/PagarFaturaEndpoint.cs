using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;

/// <summary>
/// Registra que uma saída da conta pagou a fatura do cartão, que precisa ter sido importada. As despesas não mudam: as
/// cobradas dos cartões da fatura passam a sair pagas no mês de vencimento, com a data da saída e o valor cobrado, também as
/// que forem cobradas depois. Chamar de novo com a mesma saída e a mesma fatura inclui os cartões que entraram nela.
/// </summary>
public sealed class PagarFaturaEndpoint : Endpoint<PagarFaturaRequest, PagarFaturaResponse>
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly IUnitOfWork _unitOfWork;

    public PagarFaturaEndpoint(
        IDespesaRepository despesaRepository,
        ITransacaoRepository transacaoRepository,
        ICartaoRepository cartaoRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository,
        DespesasMesAppService despesasMesAppService,
        IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _transacaoRepository = transacaoRepository;
        _cartaoRepository = cartaoRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _despesasMesAppService = despesasMesAppService;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("despesas/pagamentos-fatura");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict)
            .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity));
    }

    public override async Task HandleAsync(PagarFaturaRequest req, CancellationToken ct)
    {
        Maybe<Transacao> saida = await _transacaoRepository.ObterAsync(IdTransacao.From(req.IdTransacao), ct);
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        Maybe<Cartao> cartao = cartoes.Obter(IdCartao.From(req.IdCartao));
        if (saida.HasNoValue || cartao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        MesReferencia mesVencimento = (MesReferencia)(req.Mes, req.Ano);
        FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Value.Id, cartoes, mesVencimento);
        IReadOnlyList<ImportacaoFatura> importacoesFaturasMes = await _importacaoFaturaRepository.ListarEmAsync(mesVencimento, ct);
        Maybe<Despesa> despesaQueUsaATransacao = await _despesaRepository.ObterQueUsaAsync(saida.Value, ct);
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);
        TransferenciasProprias transferenciasProprias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        Result<PagamentoFatura, Erro> pagamento = PagamentoFaturaService.Pagar(
            saida.Value,
            fatura,
            importacoesFaturasMes,
            despesaQueUsaATransacao,
            pagamentosFaturas,
            transferenciasProprias,
            empresasUsuario);
        if (pagamento.IsFailure)
        {
            await EnviarErroAsync(pagamento.Error, ct);
            return;
        }

        await _pagamentoFaturaRepository.AdicionarAsync(pagamentosFaturas.Criados, ct);
        await _unitOfWork.CommitAsync(ct);

        DespesasMes despesasMes = await _despesasMesAppService.ListarAsync(mesVencimento, pagamentosFaturas, ct);
        await Send.OkAsync(Ler(despesasMes.ListarPagasPor(saida.Value.Id), mesVencimento), ct);
    }

    private static PagarFaturaResponse Ler(IReadOnlyList<DespesaMes> despesasPagas, MesReferencia mesVencimento)
    {
        return new PagarFaturaResponse(despesasPagas.Select(d => Ler(d, mesVencimento)).ToList());
    }

    /// <exception cref="InvalidOperationException">Quando o tipo da despesa não tem resposta mapeada.</exception>
    private static PagarFaturaResponse.DespesaPaga Ler(DespesaMes despesaMes, MesReferencia mesVencimento)
    {
        return despesaMes.Despesa switch
        {
            DespesaAdiada adiada => Ler(adiada.Id, despesaMes.Pagamento, parcela: null),
            // O Value é seguro: a despesa é do mês pela parcela dele.
            DespesaParcelada parcelada => Ler(parcelada, parcelada.ParcelaDoMes(mesVencimento).Value, despesaMes.Pagamento),
            _ => throw new InvalidOperationException($"Despesa sem resposta mapeada: {despesaMes.Despesa.GetType().Name}"),
        };
    }

    private static PagarFaturaResponse.DespesaPaga Ler(DespesaParcelada parcelada, ParcelaDespesa parcela, Pagamento pagamento)
    {
        return Ler(
            parcelada.Id,
            pagamento,
            new PagarFaturaResponse.ParcelaPaga(parcela.Id.Value, parcela.NumeroParcela, parcelada.Parcelas.Count));
    }

    /// <exception cref="InvalidOperationException">Quando o pagamento não está pago: é bug da listagem do mês.</exception>
    private static PagarFaturaResponse.DespesaPaga Ler(IdDespesa idDespesa, Pagamento pagamento, PagarFaturaResponse.ParcelaPaga? parcela)
    {
        if (!pagamento.EstaPago)
            throw new InvalidOperationException("A despesa paga pela saída está pendente.");

        return new(idDespesa.Value, pagamento.ValorEfetivo, pagamento.DataEfetiva.Value, parcela);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroTransacaoJaVinculada
                or ErroTransacaoPagouOutraFatura
                or ErroTransacaoEmTransferenciaPropria
                or ErroTransacaoEhAporte:
                AddError(r => r.IdTransacao, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case ErroTransacaoNaoEhSaida or ErroOrigemIncompativelComDespesa:
                AddError(r => r.IdTransacao, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            case ErroFaturaPagaPorOutraSaida:
                AddError(r => r.IdCartao, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case ErroFaturaNaoImportada:
                AddError(r => r.IdCartao, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
