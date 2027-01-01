using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Refazer;

/// <summary>
/// Refaz a transferência entre contas próprias que o usuário desfez: as duas transações voltam a ser o mesmo movimento, fora
/// da receita e da despesa. Repetir responde 204 sem mudar nada; quando uma das transações já tem outro uso, responde 409 e
/// diz qual.
/// </summary>
public sealed class RefazerTransferenciaPropriaEndpoint : Endpoint<RefazerTransferenciaPropriaRequest>
{
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public RefazerTransferenciaPropriaEndpoint(
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IDespesaRepository despesaRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository,
        IUnitOfWork unitOfWork)
    {
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _despesaRepository = despesaRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Put("transferencias-proprias/{idTransferenciaPropria}");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict));
    }

    public override async Task HandleAsync(RefazerTransferenciaPropriaRequest req, CancellationToken ct)
    {
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);
        Maybe<TransferenciaPropria> transferencia = transferencias.Obter(IdTransferenciaPropria.From(req.IdTransferenciaPropria));
        if (transferencia.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        ParTransferenciaPropria par = transferencia.Value.Par;
        IReadOnlyList<Despesa> despesasPagas = await _despesaRepository.ListarPagasPorAsync([par.IdSaida, par.IdEntrada], ct);
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);

        await TransferenciaPropriaService
            .Refazer(transferencia.Value, despesasPagas, pagamentosFaturas, transferencias)
            .Tap(() => _unitOfWork.CommitAsync(ct))
            .Match(
                () => Send.NoContentAsync(ct),
                erro => EnviarErroAsync(erro, ct));
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroTransacaoJaVinculada or ErroTransacaoPagouFatura or ErroTransacaoEmTransferenciaPropria:
                AddError(r => r.IdTransferenciaPropria, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
