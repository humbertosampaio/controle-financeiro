using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ConfirmarLigacaoRecorrente;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

namespace ControleFinanceiro.WebApi.Tests.Despesas;

/// <summary>As recorrentes cadastradas pela rota e as despesas que elas preveem, compartilhadas pelos testes que partem delas.</summary>
internal static class DespesasRecorrentesExtensions
{
    extension(ApiComPostgresFixture api)
    {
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

        /// <summary>Altera a recorrente pela rota.</summary>
        public Task<HttpResponseMessage> AlterarRecorrenteAsync(
            Guid idUsuario,
            Guid idDespesaRecorrente,
            AlterarDespesaRecorrenteRequest requisicao)
        {
            return api.CriarCliente(idUsuario).PatchAsJsonAsync(
                new Uri($"/api/usuarios/{idUsuario}/despesas-recorrentes/{idDespesaRecorrente}", UriKind.Relative),
                requisicao);
        }

        /// <summary>Confirma pela rota que a despesa é da recorrente.</summary>
        public Task<HttpResponseMessage> ConfirmarLigacaoRecorrenteAsync(Guid idUsuario, Guid idDespesa, Guid idDespesaRecorrente)
        {
            return api.CriarCliente(idUsuario).PostAsJsonAsync(
                new Uri($"/api/usuarios/{idUsuario}/despesas/{idDespesa}/recorrente", UriKind.Relative),
                new ConfirmarLigacaoRecorrenteRequest { IdDespesaRecorrente = idDespesaRecorrente });
        }

        /// <summary>A categoria que nasce com o usuário, quando o teste não cadastra outra.</summary>
        public async Task<Guid> ObterIdCategoriaOutrosAsync(Guid idUsuario)
        {
            return (await api.ObterTodosAsync(db => db.Categorias))
                .Single(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .Id.Value;
        }

        /// <summary>
        /// A despesa que a recorrente no Pix prevê para o mês, como a listagem a calcula, sem gravá-la: a rota de vincular é a
        /// que a grava.
        /// </summary>
        public async Task<DespesaSimples> PreverSimplesAsync(Guid idRecorrente, MesReferencia mes)
        {
            return ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(await api.ObterRecorrenteAsync(idRecorrente), mes);
        }

        /// <summary>Como a do Pix, da recorrente no crédito, pelo ciclo atual do cartão.</summary>
        public async Task<DespesaAdiada> PreverAdiadaAsync(Guid idRecorrente, MesReferencia mes)
        {
            DespesaRecorrente recorrente = await api.ObterRecorrenteAsync(idRecorrente);
            Cartao cartao = (await api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Id == recorrente.IdCartao);

            return ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, mes);
        }

        /// <summary>
        /// Grava a prevista ainda pendente, pelo <c>DbContext</c>, porque nenhuma rota a grava sem vincular uma transação.
        /// </summary>
        public Task GravarPrevistaAsync(DespesaInteira prevista)
        {
            return api.ConsultarAsync(async db =>
            {
                db.Despesas.Add(prevista);

                return await db.SaveChangesAsync();
            });
        }

        private async Task<DespesaRecorrente> ObterRecorrenteAsync(Guid idRecorrente)
        {
            return (await api.ObterTodosAsync(db => db.DespesasRecorrentes)).Single(r => r.Id == IdDespesaRecorrente.From(idRecorrente));
        }
    }
}
