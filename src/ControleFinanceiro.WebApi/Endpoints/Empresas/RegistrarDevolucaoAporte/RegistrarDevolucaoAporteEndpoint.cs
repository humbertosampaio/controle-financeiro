using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.RegistrarDevolucaoAporte;

/// <summary>
/// Marca a entrada que veio de uma empresa do usuário como devolução de aporte, e não como renda. Repetir responde 204 sem
/// mudar nada; a transação que não é entrada de uma empresa dele responde 422.
/// </summary>
public sealed class RegistrarDevolucaoAporteEndpoint : Endpoint<RegistrarDevolucaoAporteRequest>
{
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly IEmpresaRepository _empresaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public RegistrarDevolucaoAporteEndpoint(
        ITransacaoRepository transacaoRepository,
        IEmpresaRepository empresaRepository,
        IUnitOfWork unitOfWork)
    {
        _transacaoRepository = transacaoRepository;
        _empresaRepository = empresaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Put("empresas/devolucoes-aporte/{idTransacao}");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity));
    }

    public override async Task HandleAsync(RegistrarDevolucaoAporteRequest req, CancellationToken ct)
    {
        Maybe<Transacao> transacao = await _transacaoRepository.ObterAsync(IdTransacao.From(req.IdTransacao), ct);
        if (transacao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        await DevolucaoAporteService
            .Registrar(empresasUsuario, transacao.Value)
            .Tap(() => _unitOfWork.CommitAsync(ct))
            .Match(
                () => Send.NoContentAsync(ct),
                erro => EnviarErroAsync(erro, ct));
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroTransacaoNaoEhEntradaEmpresa:
                AddError(r => r.IdTransacao, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
