using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarComprasCandidatas;

/// <summary>
/// As compras já importadas que podem ser de uma despesa recorrente e ainda esperam a confirmação do usuário, mês a mês desde o
/// início dela, inclusive fora da margem de valor. O mês em que a recorrente já tem despesa gravada não aparece, nem a compra que
/// teve a ligação desfeita. A recorrente que não existe responde 404.
/// Use depois de o worker tratar a importação: antes, aparecem também a compra que ele ainda ligaria sozinho e a devolvida, cujo
/// estorno não foi registrado.
/// </summary>
public sealed class ListarComprasCandidatasEndpoint : Endpoint<ListarComprasCandidatasRequest, ListarComprasCandidatasResponse>
{
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly ICartaoRepository _cartaoRepository;

    public ListarComprasCandidatasEndpoint(
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        IDespesaRepository despesaRepository,
        ICartaoRepository cartaoRepository)
    {
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _despesaRepository = despesaRepository;
        _cartaoRepository = cartaoRepository;
    }

    public override void Configure()
    {
        Get("despesas-recorrentes/{idDespesaRecorrente}/compras-candidatas");
        Description(rota => rota.Produces(StatusCodes.Status404NotFound));
    }

    public override async Task HandleAsync(ListarComprasCandidatasRequest req, CancellationToken ct)
    {
        Maybe<DespesaRecorrente> recorrente = await _despesaRecorrenteRepository.ObterAsync(
            IdDespesaRecorrente.From(req.IdDespesaRecorrente),
            ct);
        if (recorrente.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        CartoesUsuario cartoesUsuario = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<DespesaAdiada> adiadas = await _despesaRepository.ListarAdiadasAsync(ct);

        ListarComprasCandidatasResponse.ComprasMes[] meses = ConfirmacaoLigacaoRecorrenteService
            .ListarComprasCandidatas(recorrente.Value, cartoesUsuario, adiadas)
            .GroupBy(compra => compra.MesReferencia)
            .Select(comprasMes => new ListarComprasCandidatasResponse.ComprasMes(
                comprasMes.Key.Ano,
                comprasMes.Key.Mes,
                comprasMes.Select(compra => Ler(compra, recorrente.Value)).ToArray()))
            .ToArray();

        await Send.OkAsync(new ListarComprasCandidatasResponse(meses), ct);
    }

    private static ListarComprasCandidatasResponse.Compra Ler(DespesaAdiada compra, DespesaRecorrente recorrente)
    {
        return new(
            compra.Id,
            compra.Descricao,
            compra.DataOcorrencia,
            compra.ValorVigente,
            recorrente.ValorEstaProximoDe(compra.ValorVigente));
    }
}
