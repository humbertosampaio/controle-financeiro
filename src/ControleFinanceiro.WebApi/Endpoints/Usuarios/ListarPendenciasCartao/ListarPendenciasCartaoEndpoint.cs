using ControleFinanceiro.Domain.Cartoes;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.ListarPendenciasCartao;

/// <summary>
/// A fila dos cartões cujo ciclo da fatura veio do padrão ou da fonte, para o usuário confirmar os dias pelo PUT do ciclo.
/// Corrigido o ciclo, o cartão e os finais da mesma fatura saem da fila.
/// </summary>
public sealed class ListarPendenciasCartaoEndpoint : Endpoint<ListarPendenciasCartaoRequest, ListarPendenciasCartaoResponse>
{
    private readonly ICartaoRepository _cartaoRepository;

    public ListarPendenciasCartaoEndpoint(ICartaoRepository cartaoRepository)
    {
        _cartaoRepository = cartaoRepository;
    }

    public override void Configure()
    {
        Get("usuarios/{idUsuario}/cartoes/pendencias");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ListarPendenciasCartaoRequest req, CancellationToken ct)
    {
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);

        ListarPendenciasCartaoResponse.Pendencia[] pendencias = cartoes
            .ListarCicloFaturaAConfirmar()
            .Select(ListarPendenciasCartaoResponse.Pendencia.De)
            .ToArray();

        await Send.OkAsync(new ListarPendenciasCartaoResponse(pendencias), ct);
    }
}
