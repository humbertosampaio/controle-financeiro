using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;

/// <summary>
/// Vincula uma saída a uma despesa do usuário no mês informado. A prevista, que ainda não está gravada, é gravada com o vínculo e
/// mantém o id da listagem.
/// A saída da conta paga a despesa simples, e a compra do cartão cobra a despesa adiada, também de outro cartão da mesma fatura,
/// ou uma parcela, sem pagá-la: se a fatura dela já foi paga, a resposta traz a despesa paga por esse pagamento. Na parcelada, a
/// parcela vem do número informado na transação, e não da requisição. A compra que a fatura já estornou deixa a despesa estornada.
/// A compra à vista só cobra a despesa que vence na mesma fatura que a trouxe, e a de outro mês responde 422.
/// A saída que pagou uma fatura, a que está numa transferência própria vigente e o aporte numa empresa do usuário respondem 409.
/// A despesa que não está entre as do mês responde 404, inclusive a prevista cujo lugar foi ocupado por uma compra ligada à recorrente.
/// </summary>
public sealed class VincularTransacaoEndpoint : Endpoint<VincularTransacaoRequest, VincularTransacaoResponse>
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly IUnitOfWork _unitOfWork;

    public VincularTransacaoEndpoint(
        IDespesaRepository despesaRepository,
        ITransacaoRepository transacaoRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository,
        ICartaoRepository cartaoRepository,
        DespesasMesAppService despesasMesAppService,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService,
        IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _transacaoRepository = transacaoRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
        _cartaoRepository = cartaoRepository;
        _despesasMesAppService = despesasMesAppService;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("despesas/{idDespesa}/vinculos");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict)
            .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity));
    }

    public override async Task HandleAsync(VincularTransacaoRequest req, CancellationToken ct)
    {
        IdTransacao idTransacao = IdTransacao.From(req.IdTransacao);
        MesReferencia mesDespesa = (MesReferencia)(req.MesDespesa.Mes, req.MesDespesa.Ano);
        Maybe<DespesaMes> despesaMes = await _despesasMesAppService.ObterAsync(IdDespesa.From(req.IdDespesa), mesDespesa, ct);
        Maybe<Transacao> transacao = await _transacaoRepository.ObterAsync(idTransacao, ct);
        if (despesaMes.HasNoValue || transacao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        Despesa despesa = despesaMes.Value.Despesa;
        Maybe<Despesa> despesaQueUsaATransacao = await _despesaRepository.ObterQueUsaAsync(transacao.Value, ct);
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);
        TransferenciasProprias transferenciasProprias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);
        CartoesUsuario cartoesDoUsuario = await _cartaoRepository.ListarAsync(ct);

        Result<VinculoTransacao, Erro> vinculo = VinculoTransacaoService.Vincular(
            transacao.Value,
            despesa,
            despesaQueUsaATransacao,
            pagamentosFaturas,
            transferenciasProprias,
            empresasUsuario,
            cartoesDoUsuario,
            refazerVinculoDesfeito: true);
        if (vinculo.IsFailure)
        {
            await EnviarErroAsync(vinculo.Error, ct);
            return;
        }

        IReadOnlyList<Despesa> despesasNovas = await _despesasMesAppService.AdicionarProjetadaAsync(despesaMes.Value, ct);
        await _conciliacaoEstornosAppService.ConciliarAposVinculoAsync(transacao.Value, despesasNovas, ct);
        await _unitOfWork.CommitAsync(ct);
        await Send.OkAsync(Ler(despesa, idTransacao, pagamentosFaturas), ct);
    }

    /// <exception cref="InvalidOperationException">Quando o tipo da despesa não tem resposta mapeada.</exception>
    private static VincularTransacaoResponse Ler(Despesa despesa, IdTransacao idTransacao, PagamentosFaturas pagamentosFaturas)
    {
        // Os dois Value são seguros: a transação acabou de pagar a despesa, ou de cobrar ela ou uma parcela dela.
        Pagamento pagamento = PagamentoDespesaMesService.ObterDaTransacao(despesa, idTransacao, pagamentosFaturas).Value;

        return despesa switch
        {
            DespesaSimples simples => Ler(simples.Id, parcela: null, pagamento, cobranca: null),
            DespesaAdiada adiada => Ler(adiada.Id, parcela: null, pagamento, adiada.Cobranca),
            DespesaParcelada parcelada => Ler(parcelada.Id, parcelada.ParcelaCobradaPor(idTransacao).Value, pagamento),
            _ => throw new InvalidOperationException($"Despesa sem resposta mapeada: {despesa.GetType().Name}"),
        };
    }

    private static VincularTransacaoResponse Ler(IdDespesa idDespesa, ParcelaDespesa parcela, Pagamento pagamento) =>
        Ler(idDespesa, parcela, pagamento, parcela.Cobranca);

    private static VincularTransacaoResponse Ler(IdDespesa idDespesa, ParcelaDespesa? parcela, Pagamento pagamento, Cobranca? cobranca)
    {
        return new(
            idDespesa.Value,
            parcela?.Id.Value,
            parcela?.NumeroParcela,
            pagamento.ValorProjetado,
            pagamento.ValorEfetivo?.Value,
            pagamento.DataEfetiva,
            cobranca?.Valor.Value,
            cobranca?.IdTransacaoEstorno?.Value);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        AddError(r => r.IdTransacao, erro.Descricao);

        switch (erro)
        {
            case ErroTransacaoJaVinculada
                or ErroTransacaoPagouFatura
                or ErroTransacaoEmTransferenciaPropria
                or ErroTransacaoEhAporte
                or ErroDespesaJaPaga
                or ErroDespesaJaCobrada
                or ErroVinculoDesfeito:
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case ErroTransacaoNaoEhSaida
                or ErroOrigemIncompativelComDespesa
                or ErroFaturaIncompativelComDespesa
                or ErroParcelaIncompativelComDespesa:
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
