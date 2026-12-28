using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarParcelas;

/// <summary>
/// Vincula as saídas parceladas sem vínculo às parcelas da mesma compra, inclusive as já gravadas, pelo
/// <see cref="ConciliacaoParcelasAppService"/>. Chamar de novo não muda o que já foi vinculado nem refaz o
/// vínculo desfeito.
/// </summary>
public sealed class ConciliarParcelasEndpoint : Endpoint<ConciliarParcelasRequest, ConciliarParcelasResponse>
{
    private readonly ConciliacaoParcelasAppService _conciliacaoParcelasAppService;
    private readonly IUnitOfWork _unitOfWork;

    public ConciliarParcelasEndpoint(ConciliacaoParcelasAppService conciliacaoParcelasAppService, IUnitOfWork unitOfWork)
    {
        _conciliacaoParcelasAppService = conciliacaoParcelasAppService;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/despesas/conciliacoes");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ConciliarParcelasRequest req, CancellationToken ct)
    {
        ConciliacaoParcelas conciliacao = await _conciliacaoParcelasAppService.ConciliarAsync(IdUsuario.From(req.IdUsuario), ct);

        await _unitOfWork.CommitAsync(ct);
        await Send.OkAsync(new ConciliarParcelasResponse(conciliacao.Vinculadas.Count, conciliacao.SemParcela.Count), ct);
    }
}
