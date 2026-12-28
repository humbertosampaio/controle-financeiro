using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;

/// <summary>
/// Registra os estornos das faturas já importadas nas cobranças que eles devolveram, pelo
/// <see cref="ConciliacaoEstornosAppService"/>. Chamar de novo não muda o que já foi registrado.
/// </summary>
public sealed class ConciliarEstornosEndpoint : Endpoint<ConciliarEstornosRequest, ConciliarEstornosResponse>
{
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly IUnitOfWork _unitOfWork;

    public ConciliarEstornosEndpoint(ConciliacaoEstornosAppService conciliacaoEstornosAppService, IUnitOfWork unitOfWork)
    {
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/despesas/conciliacoes-estornos");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ConciliarEstornosRequest req, CancellationToken ct)
    {
        ConciliacaoEstornos conciliacao = await _conciliacaoEstornosAppService.ConciliarAsync(IdUsuario.From(req.IdUsuario), despesasNovas: [], ct);

        await _unitOfWork.CommitAsync(ct);
        await Send.OkAsync(new ConciliarEstornosResponse(conciliacao.ComCobranca.Count, conciliacao.SemCobranca.Count), ct);
    }
}
