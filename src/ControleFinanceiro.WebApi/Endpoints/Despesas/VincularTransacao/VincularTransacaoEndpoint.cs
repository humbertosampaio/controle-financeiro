using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;

/// <summary>
/// Vincula uma saída a uma despesa do usuário: a da conta paga a despesa simples, e a compra do cartão cobra a despesa
/// adiada, também de outro cartão da mesma fatura, ou uma parcela, sem pagá-la. Na parcelada, a parcela vem do número informado na transação, e não da requisição.
/// A compra que a fatura já estornou deixa a despesa estornada. A saída numa transferência própria vigente e o
/// aporte numa empresa do usuário respondem 409.
/// </summary>
public sealed class VincularTransacaoEndpoint : Endpoint<VincularTransacaoRequest, VincularTransacaoResponse>
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly IUnitOfWork _unitOfWork;

    public VincularTransacaoEndpoint(
        IDespesaRepository despesaRepository,
        ITransacaoRepository transacaoRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository,
        ICartaoRepository cartaoRepository,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService,
        IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _transacaoRepository = transacaoRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
        _cartaoRepository = cartaoRepository;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/despesas/{idDespesa}/vinculos");
        AllowAnonymous();
    }

    public override async Task HandleAsync(VincularTransacaoRequest req, CancellationToken ct)
    {
        IdTransacao idTransacao = IdTransacao.From(req.IdTransacao);
        Maybe<Despesa> despesa = await _despesaRepository.ObterAsync(IdDespesa.From(req.IdDespesa), ct);
        Maybe<Transacao> transacao = await _transacaoRepository.ObterAsync(idTransacao, ct);
        if (despesa.HasNoValue || transacao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        Maybe<Despesa> despesaQueUsaATransacao = await _despesaRepository.ObterQueUsaAsync(transacao.Value, ct);
        TransferenciasProprias transferenciasProprias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);
        CartoesUsuario cartoesDoUsuario = await _cartaoRepository.ListarAsync(ct);

        Result<VinculoTransacao, Erro> vinculo = VinculoTransacaoService.Vincular(
            transacao.Value,
            despesa.Value,
            despesaQueUsaATransacao,
            transferenciasProprias,
            empresasUsuario,
            cartoesDoUsuario,
            refazerVinculoDesfeito: true);
        if (vinculo.IsFailure)
        {
            await EnviarErroAsync(vinculo.Error, ct);
            return;
        }

        await _conciliacaoEstornosAppService.ConciliarAposVinculoAsync(transacao.Value, ct);
        await _unitOfWork.CommitAsync(ct);
        await Send.OkAsync(Ler(despesa.Value, idTransacao), ct);
    }

    /// <exception cref="InvalidOperationException">Quando o tipo da despesa não tem resposta mapeada.</exception>
    private static VincularTransacaoResponse Ler(Despesa despesa, IdTransacao idTransacao)
    {
        return despesa switch
        {
            DespesaSimples simples => Ler(simples.Id, parcela: null, simples.Pagamento, cobranca: null),
            DespesaAdiada adiada => Ler(adiada.Id, parcela: null, adiada.Pagamento, adiada.Cobranca),
            // O Value é seguro: a transação acabou de cobrar uma parcela da despesa.
            DespesaParcelada parcelada => Ler(parcelada.Id, parcelada.ParcelaCobradaPor(idTransacao).Value),
            _ => throw new InvalidOperationException($"Despesa sem resposta mapeada: {despesa.GetType().Name}"),
        };
    }

    private static VincularTransacaoResponse Ler(IdDespesa idDespesa, ParcelaDespesa parcela) =>
        Ler(idDespesa, parcela, parcela.Pagamento, parcela.Cobranca);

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
                or ErroTransacaoEmTransferenciaPropria
                or ErroTransacaoEhAporte
                or ErroDespesaJaPaga
                or ErroDespesaJaCobrada
                or ErroVinculoDesfeito:
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case ErroTransacaoNaoEhSaida or ErroOrigemIncompativelComDespesa or ErroParcelaIncompativelComDespesa:
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
