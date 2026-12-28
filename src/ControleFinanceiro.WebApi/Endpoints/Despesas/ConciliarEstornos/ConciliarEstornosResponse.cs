namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;

/// <param name="ComCobranca">Quantos estornos foram registrados na cobrança que devolveram.</param>
/// <param name="SemCobranca">
/// Quantos estornos continuam sem cobrança: nenhuma compra da fatura casa com eles, mais de uma casa, ou a compra ainda
/// não tem despesa. Serão tentados de novo na próxima chamada.
/// </param>
public sealed record class ConciliarEstornosResponse(int ComCobranca, int SemCobranca);
