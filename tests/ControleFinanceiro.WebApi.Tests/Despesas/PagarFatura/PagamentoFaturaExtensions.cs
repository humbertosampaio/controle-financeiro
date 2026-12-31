using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;

/// <summary>O pagamento da fatura, compartilhado pelos testes de pagar a fatura, de desfazer o vínculo e de listar as despesas.</summary>
internal static class PagamentoFaturaExtensions
{
    extension(PagarFaturaRequest requisicao)
    {
        /// <summary>A requisição do fixture apontada para a saída, um cartão da fatura e o mês de vencimento do teste.</summary>
        public PagarFaturaRequest Pagando(Transacao saida, IdCartao idCartao, MesReferencia mesVencimento)
        {
            return requisicao with
            {
                IdTransacao = saida.Id.Value,
                IdCartao = idCartao.Value,
                Ano = mesVencimento.Ano,
                Mes = mesVencimento.Mes,
            };
        }
    }

    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> PagarFaturaAsync(Guid idUsuario, PagarFaturaRequest requisicao)
        {
            return api.CriarCliente(idUsuario).PostAsJsonAsync(new Uri($"/api/usuarios/{idUsuario}/despesas/pagamentos-fatura", UriKind.Relative), requisicao);
        }

        public async Task PagarFaturaComSucessoAsync(Guid idUsuario, PagarFaturaRequest requisicao)
        {
            using HttpResponseMessage resposta = await api.PagarFaturaAsync(idUsuario, requisicao);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        }

        /// <summary>
        /// Grava o pagamento da fatura do cartão sem as conferências da saída, como duas requisições ao mesmo tempo fariam: a
        /// rota recusa a saída que já está numa transferência própria.
        /// </summary>
        public async Task RegistrarPagamentoFaturaAsync(Transacao saida, IdCartao idCartao, MesReferencia mesVencimento)
        {
            Cartao[] cartoes = (await api.ObterTodosAsync(db => db.Cartoes)).Where(c => c.IdUsuario == saida.IdUsuario).ToArray();
            FaturaCartao fatura = FaturaCartao.DoCartao(idCartao, new CartoesUsuario(saida.IdUsuario, cartoes), mesVencimento);
            PagamentosFaturas pagamentos = new(saida.IdUsuario, pagamentos: []);
            pagamentos.Registrar(saida.Id, saida.Data, fatura).Should().Succeed();

            await api.ConsultarAsync(db =>
            {
                db.PagamentosFaturas.AddRange(pagamentos.Criados);
                return db.SaveChangesAsync();
            });
        }
    }
}
