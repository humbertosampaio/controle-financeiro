using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;

/// <summary>
/// Liga os estornos das faturas já importadas às cobranças que eles devolveram, pelo
/// <see cref="ConciliacaoEstornosAppService"/>. Chamar de novo não muda o que já foi ligado.
/// </summary>
public sealed class ConciliarEstornosEndpoint : Endpoint<ConciliarEstornosRequest, ConciliarEstornosResponse>
{
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;

    public ConciliarEstornosEndpoint(ConciliacaoEstornosAppService conciliacaoEstornosAppService)
    {
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/despesas/conciliacoes-estornos");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ConciliarEstornosRequest req, CancellationToken ct)
    {
        ConciliacaoEstornos conciliacao = await _conciliacaoEstornosAppService.ConciliarAsync(IdUsuario.From(req.IdUsuario), ct);

        await Send.OkAsync(new ConciliarEstornosResponse(conciliacao.Ligados, conciliacao.SemCobranca), ct);
    }
}
