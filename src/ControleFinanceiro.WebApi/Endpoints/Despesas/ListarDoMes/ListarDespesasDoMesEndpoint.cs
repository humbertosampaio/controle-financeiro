using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;

/// <summary>
/// As despesas do usuário num mês de referência: as gravadas e as que as recorrentes preveem para ele, sem gravar nada. A
/// parcelada sai com os dados da parcela daquele mês.
/// </summary>
public sealed class ListarDespesasDoMesEndpoint : Endpoint<ListarDespesasDoMesRequest, ListarDespesasDoMesResponse>
{
    private readonly DespesasMesAppService _despesasMesAppService;

    public ListarDespesasDoMesEndpoint(DespesasMesAppService despesasMesAppService)
    {
        _despesasMesAppService = despesasMesAppService;
    }

    public override void Configure()
    {
        Get("usuarios/{idUsuario}/despesas");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ListarDespesasDoMesRequest req, CancellationToken ct)
    {
        MesReferencia mesReferencia = (MesReferencia)(req.Mes, req.Ano);
        DespesasMes despesas = await _despesasMesAppService.ListarAsync(mesReferencia, ct);

        ListarDespesasDoMesResponse.Despesa[] despesasResponse = despesas
            .OrderBy(d => d.Despesa.DataOcorrencia)
            .ThenBy(d => d.Despesa.Descricao.Value, StringComparer.CurrentCultureIgnoreCase)
            .Select(despesaMes => Ler(despesaMes, mesReferencia))
            .ToArray();

        await Send.OkAsync(
            new ListarDespesasDoMesResponse(despesasResponse),
            ct);
    }

    /// <exception cref="InvalidOperationException">Quando o tipo da despesa não tem resposta mapeada.</exception>
    private static ListarDespesasDoMesResponse.Despesa Ler(DespesaMes despesaMes, MesReferencia mesReferencia)
    {
        ListarDespesasDoMesResponse.VinculoAutomatico? vinculoAutomatico = despesaMes.Despesa
            .VinculoAutomaticoDoMes(mesReferencia)
            .Map(Ler)
            .GetValueOrDefault();

        return despesaMes.Despesa switch
        {
            DespesaInteira inteira => Ler(despesaMes, inteira, vinculoAutomatico),
            DespesaParcelada parcelada => Ler(despesaMes, parcelada, parcelada.ParcelaDoMes(mesReferencia).Value, vinculoAutomatico),
            _ => throw new InvalidOperationException($"Despesa sem resposta mapeada: {despesaMes.Despesa.GetType().Name}"),
        };
    }

    private static ListarDespesasDoMesResponse.Despesa Ler(
        DespesaMes despesaMes,
        DespesaInteira inteira,
        ListarDespesasDoMesResponse.VinculoAutomatico? vinculoAutomatico)
    {
        DespesaAdiada? adiada = inteira as DespesaAdiada;

        return new(
            inteira.Id,
            despesaMes.Situacao,
            despesaMes.PossuiCompraCandidata,
            inteira.IdBeneficiario,
            inteira.Descricao,
            inteira.IdCategoria,
            inteira.DataOcorrencia,
            inteira.FormaPagamento,
            adiada?.IdCartao,
            inteira.IdDespesaRecorrente,
            despesaMes.Pagamento.ValorProjetado,
            despesaMes.Pagamento.ValorEfetivo?.Value,
            despesaMes.Pagamento.Status,
            despesaMes.Pagamento.DataProjetada,
            despesaMes.Pagamento.DataEfetiva,
            despesaMes.Pagamento.IdTransacao?.Value,
            adiada?.Cobranca?.IdTransacao.Value,
            adiada?.Cobranca?.Valor.Value,
            adiada?.Cobranca?.IdTransacaoEstorno?.Value,
            vinculoAutomatico,
            Parcela: null);
    }

    private static ListarDespesasDoMesResponse.Despesa Ler(
        DespesaMes despesaMes,
        DespesaParcelada parcelada,
        ParcelaDespesa parcela,
        ListarDespesasDoMesResponse.VinculoAutomatico? vinculoAutomatico)
    {
        return new(
            parcelada.Id,
            despesaMes.Situacao,
            despesaMes.PossuiCompraCandidata,
            parcelada.IdBeneficiario,
            parcelada.Descricao,
            parcelada.IdCategoria,
            parcelada.DataOcorrencia,
            parcelada.FormaPagamento,
            parcelada.IdCartao,
            parcelada.IdDespesaRecorrente,
            despesaMes.Pagamento.ValorProjetado,
            despesaMes.Pagamento.ValorEfetivo?.Value,
            despesaMes.Pagamento.Status,
            despesaMes.Pagamento.DataProjetada,
            despesaMes.Pagamento.DataEfetiva,
            despesaMes.Pagamento.IdTransacao?.Value,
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
            vinculo.Criterios.Itens.Select(criterio => criterio.Value).ToArray(),
            vinculo.RegistradoEm);
    }
}
