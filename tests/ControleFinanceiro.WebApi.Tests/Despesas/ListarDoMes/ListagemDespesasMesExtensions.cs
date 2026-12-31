using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

namespace ControleFinanceiro.WebApi.Tests.Despesas.ListarDoMes;

/// <summary>
/// A listagem das despesas do mês, compartilhada pelos testes que conferem o que só ela calcula, como o pagamento da fatura.
/// </summary>
internal static class ListagemDespesasMesExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public async Task<IReadOnlyList<ListarDespesasDoMesResponse.Despesa>> ListarDespesasMesAsync(Guid idUsuario, MesReferencia mes)
        {
            ListarDespesasDoMesResponse? listagem = await api.CriarCliente(idUsuario).GetFromJsonAsync<ListarDespesasDoMesResponse>(
                new Uri($"/api/usuarios/{idUsuario}/despesas?ano={mes.Ano}&mes={mes.Mes}", UriKind.Relative));

            return listagem!.Despesas;
        }
    }
}
