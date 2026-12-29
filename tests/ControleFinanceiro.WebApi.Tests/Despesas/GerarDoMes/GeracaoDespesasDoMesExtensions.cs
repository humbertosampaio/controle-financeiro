using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;

/// <summary>A geração do mês pela rota, compartilhada pelos testes de gerar e de desfazer a ligação com a recorrente.</summary>
internal static class GeracaoDespesasDoMesExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> GerarDoMesAsync(Guid idUsuario, GerarDespesasDoMesRequest requisicao)
        {
            return api.Client.PostAsJsonAsync(
                new Uri($"/api/usuarios/{idUsuario}/despesas/geracoes", UriKind.Relative),
                requisicao);
        }

        public async Task<GerarDespesasDoMesResponse> GerarDoMesComSucessoAsync(Guid idUsuario, MesReferencia mesReferencia)
        {
            using HttpResponseMessage resposta = await api.GerarDoMesAsync(
                idUsuario,
                new GerarDespesasDoMesRequest { Ano = mesReferencia.Ano, Mes = mesReferencia.Mes });
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);

            return (await resposta.Content.ReadFromJsonAsync<GerarDespesasDoMesResponse>())!;
        }

        /// <summary>A recorrente no crédito do beneficiário e do cartão da compra, com margem de 20%.</summary>
        public Task<Guid> CadastrarRecorrenteDaCompraAsync(
            Guid idUsuario,
            DespesaAdiada compra,
            CadastrarDespesaRecorrenteRequest recorrente,
            decimal valor)
        {
            return api.CadastrarRecorrenteNoCreditoAsync(idUsuario, compra.IdBeneficiario, compra.IdCartao, recorrente, valor);
        }

        /// <summary>A recorrente no crédito da categoria Outros, com margem de 20%.</summary>
        public async Task<Guid> CadastrarRecorrenteNoCreditoAsync(
            Guid idUsuario,
            IdBeneficiario idBeneficiario,
            IdCartao idCartao,
            CadastrarDespesaRecorrenteRequest recorrente,
            decimal valor)
        {
            Guid idOutros = await api.ObterIdCategoriaOutrosAsync(idUsuario);

            return await api.CadastrarDespesaRecorrenteAsync(idUsuario, recorrente with
            {
                IdBeneficiario = idBeneficiario.Value,
                IdCategoria = idOutros,
                FormaPagamento = FormaPagamento.Credito,
                IdCartao = idCartao.Value,
                Valor = valor,
                MargemValor = 20m,
            });
        }

        /// <summary>A categoria que nasce com o usuário, quando o teste não cadastra outra.</summary>
        public async Task<Guid> ObterIdCategoriaOutrosAsync(Guid idUsuario)
        {
            return (await api.ObterTodosAsync(db => db.Categorias))
                .Single(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .Id.Value;
        }
    }
}
