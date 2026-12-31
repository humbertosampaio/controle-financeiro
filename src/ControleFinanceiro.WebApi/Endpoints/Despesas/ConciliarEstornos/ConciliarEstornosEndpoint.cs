using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;

/// <summary>
/// Registra os estornos das faturas já importadas nas cobranças que eles devolveram, pelo
/// <see cref="ConciliacaoEstornosAppService"/>. Chamar de novo não muda o que já foi registrado.
/// </summary>
public sealed class ConciliarEstornosEndpoint : EndpointWithoutRequest<ConciliarEstornosResponse>
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly IUnitOfWork _unitOfWork;

    public ConciliarEstornosEndpoint(
        IUsuarioAtual usuarioAtual,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService,
        IUnitOfWork unitOfWork)
    {
        _usuarioAtual = usuarioAtual;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("despesas/conciliacoes-estornos");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        ConciliacaoEstornos conciliacao = await _conciliacaoEstornosAppService.ConciliarAsync(_usuarioAtual.Id, despesasNovas: [], ct);

        await _unitOfWork.CommitAsync(ct);
        await Send.OkAsync(new ConciliarEstornosResponse(conciliacao.ComCobranca.Count, conciliacao.SemCobranca.Count), ct);
    }
}
