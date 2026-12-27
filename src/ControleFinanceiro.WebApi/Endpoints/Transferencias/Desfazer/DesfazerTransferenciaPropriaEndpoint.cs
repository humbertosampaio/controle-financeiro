using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Desfazer;

/// <summary>
/// Desfaz a transferência entre contas próprias: as duas transações ficam livres, e a identificação das próximas
/// importações não refaz o par.
/// </summary>
public sealed class DesfazerTransferenciaPropriaEndpoint : Endpoint<DesfazerTransferenciaPropriaRequest>
{
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DesfazerTransferenciaPropriaEndpoint(
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IUnitOfWork unitOfWork)
    {
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Delete("usuarios/{idUsuario}/transferencias-proprias/{idTransferenciaPropria}");
        AllowAnonymous();
    }

    public override async Task HandleAsync(DesfazerTransferenciaPropriaRequest req, CancellationToken ct)
    {
        Maybe<TransferenciaPropria> transferencia = await _transferenciaPropriaRepository.ObterAsync(
            IdTransferenciaPropria.From(req.IdTransferenciaPropria),
            ct);
        if (transferencia.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        await transferencia.Value
            .Desfazer()
            .Tap(() => _unitOfWork.CommitAsync(ct))
            .Match(
                () => Send.NoContentAsync(ct),
                erro => EnviarErroAsync(erro, ct));
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroTransferenciaPropriaJaDesfeita:
                await Send.NotFoundAsync(ct);
                break;

            default:
                throw new InvalidOperationException($"Erro sem status mapeado: {erro}");
        }

        Logger.RegistrarErro(erro);
    }
}
