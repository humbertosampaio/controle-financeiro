using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;

/// <summary>
/// As despesas do usuário num mês de referência, geradas ou não por uma recorrente. A parcelada sai com os dados da
/// parcela daquele mês.
/// </summary>
public sealed class ListarDespesasDoMesEndpoint : Endpoint<ListarDespesasDoMesRequest, ListarDespesasDoMesResponse>
{
    private readonly IDespesaRepository _despesaRepository;

    public ListarDespesasDoMesEndpoint(IDespesaRepository despesaRepository)
    {
        _despesaRepository = despesaRepository;
    }

    public override void Configure()
    {
        Get("usuarios/{idUsuario}/despesas");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ListarDespesasDoMesRequest req, CancellationToken ct)
    {
        MesReferencia mesReferencia = (MesReferencia)(req.Mes, req.Ano);
        IReadOnlyList<Despesa> despesas = await _despesaRepository.ListarDoMesAsync(mesReferencia, ct);

        ListarDespesasDoMesResponse.Despesa[] despesasResponse = despesas
            .OrderBy(d => d.DataOcorrencia)
            .ThenBy(d => d.Descricao.Value, StringComparer.CurrentCultureIgnoreCase)
            .Select(despesa => Ler(despesa, mesReferencia))
            .ToArray();

        await Send.OkAsync(
            new ListarDespesasDoMesResponse(despesasResponse),
            ct);
    }

    /// <exception cref="InvalidOperationException">Quando o tipo da despesa não tem resposta mapeada.</exception>
    private static ListarDespesasDoMesResponse.Despesa Ler(Despesa despesa, MesReferencia mesReferencia)
    {
        ListarDespesasDoMesResponse.VinculoAutomatico? vinculoAutomatico = despesa
            .VinculoAutomaticoDoMes(mesReferencia)
            .Map(Ler)
            .GetValueOrDefault();

        return despesa switch
        {
            DespesaInteira inteira => Ler(inteira, vinculoAutomatico),
            DespesaParcelada parcelada => Ler(parcelada, parcelada.ParcelaDoMes(mesReferencia).Value, vinculoAutomatico),
            _ => throw new InvalidOperationException($"Despesa sem resposta mapeada: {despesa.GetType().Name}"),
        };
    }

    private static ListarDespesasDoMesResponse.Despesa Ler(
        DespesaInteira inteira,
        ListarDespesasDoMesResponse.VinculoAutomatico? vinculoAutomatico)
    {
        DespesaAdiada? adiada = inteira as DespesaAdiada;

        return new(
            inteira.Id,
            inteira.IdBeneficiario,
            inteira.Descricao,
            inteira.IdCategoria,
            inteira.DataOcorrencia,
            inteira.FormaPagamento,
            adiada?.IdCartao,
            inteira.IdDespesaRecorrente,
            inteira.Pagamento.ValorProjetado,
            inteira.Pagamento.ValorEfetivo?.Value,
            inteira.Pagamento.Status,
            inteira.Pagamento.DataProjetada,
            inteira.Pagamento.DataEfetiva,
            inteira.Pagamento.IdTransacao?.Value,
            adiada?.Cobranca?.IdTransacao.Value,
            adiada?.Cobranca?.Valor.Value,
            adiada?.Cobranca?.IdTransacaoEstorno?.Value,
            vinculoAutomatico,
            Parcela: null);
    }

    private static ListarDespesasDoMesResponse.Despesa Ler(
        DespesaParcelada parcelada,
        ParcelaDespesa parcela,
        ListarDespesasDoMesResponse.VinculoAutomatico? vinculoAutomatico)
    {
        return new(
            parcelada.Id,
            parcelada.IdBeneficiario,
            parcelada.Descricao,
            parcelada.IdCategoria,
            parcelada.DataOcorrencia,
            parcelada.FormaPagamento,
            parcelada.IdCartao,
            parcelada.IdDespesaRecorrente,
            parcela.Pagamento.ValorProjetado,
            parcela.Pagamento.ValorEfetivo?.Value,
            parcela.Pagamento.Status,
            parcela.Pagamento.DataProjetada,
            parcela.Pagamento.DataEfetiva,
            parcela.Pagamento.IdTransacao?.Value,
            parcela.Cobranca?.IdTransacao.Value,
            parcela.Cobranca?.Valor.Value,
            parcela.Cobranca?.IdTransacaoEstorno?.Value,
            vinculoAutomatico,
            new ListarDespesasDoMesResponse.ParcelaDoMes(parcela.Id, parcela.NumeroParcela, parcelada.Parcelas.Count));
    }

    private static ListarDespesasDoMesResponse.VinculoAutomatico Ler(VinculoAutomatico vinculo)
    {
        return new(
            vinculo.Confianca,
            vinculo.Criterios.Order().Select(criterio => criterio.Value).ToArray(),
            vinculo.RegistradoEm);
    }
}
