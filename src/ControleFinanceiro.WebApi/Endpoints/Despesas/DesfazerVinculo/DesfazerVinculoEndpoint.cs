using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerVinculo;

/// <summary>
/// Desfaz o que a transação fez na despesa: a compra do cartão perde a cobrança, e a saída da conta deixa de pagar a
/// despesa simples, que volta para pendente. A despesa do cartão já paga pela fatura não perde a cobrança (409).
/// O vínculo desfeito fica registrado: a conciliação não o refaz sozinha, e vincular de novo à mão tira o registro.
/// </summary>
public sealed class DesfazerVinculoEndpoint : Endpoint<DesfazerVinculoRequest>
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DesfazerVinculoEndpoint(
        IDespesaRepository despesaRepository,
        ITransacaoRepository transacaoRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository,
        IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _transacaoRepository = transacaoRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Delete("despesas/{idDespesa}/vinculos/{idTransacao}");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict));
    }

    public override async Task HandleAsync(DesfazerVinculoRequest req, CancellationToken ct)
    {
        Maybe<Despesa> despesa = await _despesaRepository.ObterAsync(IdDespesa.From(req.IdDespesa), ct);
        Maybe<Transacao> transacao = await _transacaoRepository.ObterAsync(IdTransacao.From(req.IdTransacao), ct);
        if (despesa.HasNoValue || transacao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);

        UnitResult<Erro> desfeito = VinculoTransacaoService.DesfazerVinculo(transacao.Value, despesa.Value, pagamentosFaturas);
        if (desfeito.IsFailure)
        {
            await EnviarErroAsync(desfeito.Error, ct);
            return;
        }

        await _unitOfWork.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroTransacaoNaoCobrouADespesa or ErroTransacaoNaoPagouADespesa:
                await Send.NotFoundAsync(ct);
                break;

            case ErroDespesaJaPaga:
                AddError(erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
