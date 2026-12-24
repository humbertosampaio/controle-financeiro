using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;

/// <summary>Os cenários de vínculo pelas rotas, compartilhados pelos testes de vincular, desfazer o vínculo e listar.</summary>
internal static class VinculoExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> VincularAsync(Guid idUsuario, Guid idDespesa, VincularTransacaoRequest requisicao)
        {
            return api.Client.PostAsJsonAsync(
                new Uri($"/api/usuarios/{idUsuario}/despesas/{idDespesa}/vinculos", UriKind.Relative),
                requisicao);
        }

        public async Task VincularComSucessoAsync(Guid idUsuario, Guid idDespesa, Guid idTransacao)
        {
            using HttpResponseMessage resposta = await api.VincularAsync(idUsuario, idDespesa, new VincularTransacaoRequest { IdTransacao = idTransacao });
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        }

        public Task<HttpResponseMessage> DesfazerVinculoAsync(Guid idUsuario, Guid idDespesa, Guid idTransacao)
        {
            return api.Client.DeleteAsync(new Uri($"/api/usuarios/{idUsuario}/despesas/{idDespesa}/vinculos/{idTransacao}", UriKind.Relative));
        }

        public async Task DesfazerVinculoComSucessoAsync(Guid idUsuario, Guid idDespesa, Guid idTransacao)
        {
            using HttpResponseMessage resposta = await api.DesfazerVinculoAsync(idUsuario, idDespesa, idTransacao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        }

        /// <summary>A despesa do mês gerada de uma recorrente no Pix, pendente.</summary>
        public async Task<DespesaSimples> GerarSimplesAsync(
            Guid idUsuario,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            GerarDespesasDoMesRequest geracao)
        {
            await api.CadastrarRecorrenteEGerarAsync(idUsuario, beneficiarios, recorrente with { FormaPagamento = FormaPagamento.Pix, IdCartao = null }, geracao);

            return (await api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
                .Single(d => d.IdUsuario == IdUsuario.From(idUsuario));
        }

        /// <summary>
        /// Uma despesa do mês em cada final da fatura fictícia, gerada de uma recorrente no crédito, pendente: a do
        /// físico e a do virtual, que saem na mesma fatura.
        /// </summary>
        public async Task<(DespesaAdiada Fisico, DespesaAdiada Virtual)> GerarAdiadaEmCadaFinalAsync(
            Guid idUsuario,
            FaturaDeTeste fatura,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            GerarDespesasDoMesRequest geracao)
        {
            IReadOnlyList<Cartao> cartoes = (await api.ObterTodosAsync(db => db.Cartoes))
                .Where(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .ToList();
            Cartao fisico = cartoes.Single(c => c.Sufixo == fatura.SufixoFisico);
            Cartao @virtual = cartoes.Single(c => c.Sufixo == fatura.SufixoVirtual);
            IReadOnlyList<Guid> idsBeneficiarios = await api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
            Guid idCategoria = (await api.ObterTodosAsync(db => db.Categorias))
                .First(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .Id.Value;
            CadastrarDespesaRecorrenteRequest noCredito = recorrente with { FormaPagamento = FormaPagamento.Credito, IdCategoria = idCategoria };
            await api.CadastrarDespesaRecorrenteAsync(idUsuario, noCredito with { IdBeneficiario = idsBeneficiarios[0], IdCartao = fisico.Id.Value });
            await api.CadastrarDespesaRecorrenteAsync(idUsuario, noCredito with { IdBeneficiario = idsBeneficiarios[1], IdCartao = @virtual.Id.Value });
            await api.GerarDoMesAsync(idUsuario, geracao);

            IReadOnlyList<DespesaAdiada> geradas = (await api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
                .Where(d => d.IdDespesaRecorrente is not null)
                .ToList();
            return (geradas.Single(d => d.IdCartao == fisico.Id), geradas.Single(d => d.IdCartao == @virtual.Id));
        }

        /// <summary>
        /// A fatura importada depois de gerada, no cartão físico, a despesa adiada que prevê a compra: a importação não cria
        /// despesa para ela, e a compra fica livre para o vínculo. As demais compras à vista ganham uma adiada já cobrada.
        /// </summary>
        /// <returns>A adiada prevista, pendente e sem cobrança.</returns>
        public Task<DespesaAdiada> ImportarFaturaComPrevisaoAsync(
            Guid idUsuario,
            FaturaDeTeste cenario,
            LancamentoCartao compraPrevista,
            CadastrarDespesaRecorrenteRequest recorrente,
            GerarDespesasDoMesRequest geracao) =>
            api.ImportarFaturaComPrevisaoAsync(idUsuario, cenario.Completa(), compraPrevista, recorrente, geracao);

        /// <summary>Como o outro, com a fatura do caso no lugar da completa.</summary>
        public async Task<DespesaAdiada> ImportarFaturaComPrevisaoAsync(
            Guid idUsuario,
            FaturaOpenFinance fatura,
            LancamentoCartao compraPrevista,
            CadastrarDespesaRecorrenteRequest recorrente,
            GerarDespesasDoMesRequest geracao)
        {
            await api.ResolverPendenciasFaturaAsync(idUsuario, fatura);

            Cartao fisico = (await api.ObterTodosAsync(db => db.Cartoes))
                .Single(c => c.IdUsuario == IdUsuario.From(idUsuario) && c.EhPrincipal);
            Beneficiario beneficiario = (await api.ObterTodosAsync(db => db.Beneficiarios))
                .Single(b => b.IdUsuario == IdUsuario.From(idUsuario) && b.PossuiAlias(compraPrevista.AliasTextoBeneficiario!));
            Guid idOutros = (await api.ObterTodosAsync(db => db.Categorias))
                .Single(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .Id.Value;
            await api.CadastrarDespesaRecorrenteAsync(idUsuario, recorrente with
            {
                FormaPagamento = FormaPagamento.Credito,
                IdCartao = fisico.Id.Value,
                IdBeneficiario = beneficiario.Id.Value,
                IdCategoria = idOutros,
            });
            MesReferencia vencimento = fatura.Vencimento.Mes;
            await api.GerarDoMesAsync(idUsuario, geracao with { Ano = vencimento.Ano, Mes = vencimento.Mes });
            await api.ImportarFaturaComSucessoAsync(idUsuario, fatura);

            return (await api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
                .Single(d => d.IdUsuario == IdUsuario.From(idUsuario) && d.IdDespesaRecorrente is not null);
        }

        /// <summary>A despesa adiada que a importação da fatura criou para a compra à vista, já cobrada por ela.</summary>
        public async Task<DespesaAdiada> ObterAdiadaDaCompraAsync(Guid idUsuario, Lancamento compra)
        {
            Transacao transacao = await api.ObterTransacaoAsync(idUsuario, compra);

            return (await api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
                .Single(d => d.Cobranca != null && d.Cobranca.IdTransacao == transacao.Id);
        }

        /// <summary>A transação do usuário que o lançamento gerou; a primeira, quando o lançamento se repete.</summary>
        public async Task<Transacao> ObterTransacaoAsync(Guid idUsuario, Lancamento lancamento)
        {
            return (await api.ObterTodosAsync(db => db.Transacoes))
                .First(t => t.IdUsuario == IdUsuario.From(idUsuario) && t.Descricao == lancamento.Descricao);
        }

        private async Task CadastrarRecorrenteEGerarAsync(
            Guid idUsuario,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            GerarDespesasDoMesRequest geracao)
        {
            IReadOnlyList<Guid> idsBeneficiarios = await api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
            Guid idCategoria = (await api.ObterTodosAsync(db => db.Categorias))
                .First(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .Id.Value;
            await api.CadastrarDespesaRecorrenteAsync(idUsuario, recorrente with { IdBeneficiario = idsBeneficiarios[0], IdCategoria = idCategoria });
            await api.GerarDoMesAsync(idUsuario, geracao);
        }

        private async Task GerarDoMesAsync(Guid idUsuario, GerarDespesasDoMesRequest geracao)
        {
            using HttpResponseMessage gerada = await api.Client.PostAsJsonAsync(
                new Uri($"/api/usuarios/{idUsuario}/despesas/geracoes", UriKind.Relative),
                geracao);
            gerada.StatusCode.Should().Be(HttpStatusCode.OK, await gerada.Content.ReadAsStringAsync());
        }
    }
}
