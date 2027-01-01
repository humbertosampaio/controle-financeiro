using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.DesfazerDevolucaoAporte;

/// <summary>
/// Desmarca a devolução de aporte: a entrada volta a ser renda. A transação sem marca responde 204 sem mudar nada.
/// </summary>
public sealed class DesfazerDevolucaoAporteEndpoint : Endpoint<DesfazerDevolucaoAporteRequest>
{
    private readonly ITransacaoRepository _transacaoRepository;
    private readonly IEmpresaRepository _empresaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DesfazerDevolucaoAporteEndpoint(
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
        Delete("empresas/devolucoes-aporte/{idTransacao}");
        Description(rota => rota.Produces(StatusCodes.Status404NotFound));
    }

    public override async Task HandleAsync(DesfazerDevolucaoAporteRequest req, CancellationToken ct)
    {
        Maybe<Transacao> transacao = await _transacaoRepository.ObterAsync(IdTransacao.From(req.IdTransacao), ct);
        if (transacao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);
        DevolucaoAporteService.Desfazer(empresasUsuario, transacao.Value);
        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
