using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarParcelas;

/// <summary>
/// Liga as saídas parceladas sem vínculo às parcelas da mesma compra, inclusive as já gravadas, pelo
/// <see cref="ConciliacaoParcelasAppService"/>. Chamar de novo não muda o que já foi ligado nem refaz o
/// vínculo desfeito.
/// </summary>
public sealed class ConciliarParcelasEndpoint : Endpoint<ConciliarParcelasRequest, ConciliarParcelasResponse>
{
    private readonly ConciliacaoParcelasAppService _conciliacaoParcelasAppService;

    public ConciliarParcelasEndpoint(ConciliacaoParcelasAppService conciliacaoParcelasAppService)
    {
        _conciliacaoParcelasAppService = conciliacaoParcelasAppService;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/despesas/conciliacoes");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ConciliarParcelasRequest req, CancellationToken ct)
    {
        ConciliacaoParcelas conciliacao = await _conciliacaoParcelasAppService.ConciliarAsync(IdUsuario.From(req.IdUsuario), ct);

        await Send.OkAsync(new ConciliarParcelasResponse(conciliacao.Vinculadas, conciliacao.SemParcela), ct);
    }
}
