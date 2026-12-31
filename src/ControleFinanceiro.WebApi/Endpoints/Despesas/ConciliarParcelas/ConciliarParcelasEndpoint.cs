using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarParcelas;

/// <summary>
/// Vincula as saídas parceladas sem vínculo às parcelas da mesma compra, inclusive as já gravadas, pelo
/// <see cref="ConciliacaoParcelasAppService"/>. Chamar de novo não muda o que já foi vinculado nem refaz o
/// vínculo desfeito.
/// </summary>
public sealed class ConciliarParcelasEndpoint : EndpointWithoutRequest<ConciliarParcelasResponse>
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly ConciliacaoParcelasAppService _conciliacaoParcelasAppService;
    private readonly IUnitOfWork _unitOfWork;

    public ConciliarParcelasEndpoint(
        IUsuarioAtual usuarioAtual,
        ConciliacaoParcelasAppService conciliacaoParcelasAppService,
        IUnitOfWork unitOfWork)
    {
        _usuarioAtual = usuarioAtual;
        _conciliacaoParcelasAppService = conciliacaoParcelasAppService;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("despesas/conciliacoes");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        ConciliacaoParcelas conciliacao = await _conciliacaoParcelasAppService.ConciliarAsync(_usuarioAtual.Id, ct);

        await _unitOfWork.CommitAsync(ct);
        await Send.OkAsync(new ConciliarParcelasResponse(conciliacao.Vinculadas.Count, conciliacao.SemParcela.Count), ct);
    }
}
