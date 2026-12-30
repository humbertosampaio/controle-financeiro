using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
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

        /// <summary>Vincula a despesa pelo mês dela; a parcelada, pelo da primeira parcela, que não escolhe a cobrada.</summary>
        public Task<HttpResponseMessage> VincularAsync(Guid idUsuario, Despesa despesa, IdTransacao idTransacao)
        {
            MesReferencia mesDespesa = despesa is DespesaParcelada parcelada
                ? parcelada.Parcelas.Min(p => p.MesReferencia)!
                : ((DespesaInteira)despesa).MesReferencia;

            return api.VincularAsync(idUsuario, despesa.Id.Value, mesDespesa, idTransacao);
        }

        public Task<HttpResponseMessage> VincularAsync(Guid idUsuario, Guid idDespesa, MesReferencia mesDespesa, IdTransacao idTransacao)
        {
            return api.VincularAsync(idUsuario, idDespesa, new VincularTransacaoRequest
            {
                IdTransacao = idTransacao.Value,
                MesDespesa = new MesDespesaDto { Ano = mesDespesa.Ano, Mes = mesDespesa.Mes },
            });
        }

        public async Task VincularComSucessoAsync(Guid idUsuario, Despesa despesa, IdTransacao idTransacao)
        {
            using HttpResponseMessage resposta = await api.VincularAsync(idUsuario, despesa, idTransacao);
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

        /// <summary>O id com que a listagem do mês traz a despesa da recorrente, gravada ou só prevista.</summary>
        public async Task<Guid> ObterIdDespesaListadaAsync(Guid idUsuario, Guid idRecorrente, MesReferencia mes)
        {
            ListarDespesasDoMesResponse? listagem = await api.Client.GetFromJsonAsync<ListarDespesasDoMesResponse>(
                new Uri($"/api/usuarios/{idUsuario}/despesas?ano={mes.Ano}&mes={mes.Mes}", UriKind.Relative));

            return listagem!.Despesas.Single(d => d.IdDespesaRecorrente == idRecorrente).Id;
        }

        /// <summary>A despesa que uma recorrente no Pix prevê para o mês, sem nenhuma linha gravada.</summary>
        /// <returns>O id dela na listagem do mês.</returns>
        public async Task<Guid> PreverSimplesAsync(
            Guid idUsuario,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            MesReferencia mes)
        {
            IReadOnlyList<Guid> idsBeneficiarios = await api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
            Guid idRecorrente = await api.CadastrarRecorrenteNoPixAsync(idUsuario, idsBeneficiarios[0], recorrente);

            return await api.ObterIdDespesaListadaAsync(idUsuario, idRecorrente, mes);
        }

        /// <summary>A despesa do mês gerada de uma recorrente no Pix, pendente.</summary>
        public async Task<DespesaSimples> GerarSimplesAsync(
            Guid idUsuario,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            GerarDespesasDoMesRequest geracao)
        {
            IReadOnlyList<Guid> idsBeneficiarios = await api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);

            return await api.GerarSimplesAsync(idUsuario, idsBeneficiarios[0], recorrente, geracao);
        }

        /// <summary>
        /// A despesa do mês gerada de uma recorrente no Pix, pendente, do beneficiário que o texto da
        /// <paramref name="saida"/> identifica e do mês dela, como o vínculo automático exige.
        /// </summary>
        public async Task<DespesaSimples> GerarSimplesBeneficiarioIdentificadoAsync(
            Guid idUsuario,
            Transacao saida,
            CadastrarDespesaRecorrenteRequest recorrente)
        {
            Beneficiario beneficiario = (await api.ObterTodosAsync(db => db.Beneficiarios))
                .Single(b => b.IdUsuario == IdUsuario.From(idUsuario) && b.PossuiAlias(saida.AliasTextoBeneficiario));

            GerarDespesasDoMesRequest geracao = new() { Ano = saida.MesDespesa.Ano, Mes = saida.MesDespesa.Mes };

            return await api.GerarSimplesAsync(idUsuario, beneficiario.Id.Value, recorrente, geracao);
        }

        /// <summary>
        /// Grava o vínculo como o agente o faz sem perguntar, pelo domínio, porque nenhuma rota o cria. A despesa é do
        /// beneficiário que o texto da <paramref name="saida"/> identifica e do mês dela, e as duas são o par único dele.
        /// </summary>
        /// <param name="modelo">O registro de que saem a confiança, os critérios e o momento.</param>
        /// <returns>O registro que a despesa guarda.</returns>
        public Task<VinculoAutomatico> VincularAutomaticamenteAsync(Transacao saida, Despesa despesa, VinculoAutomatico modelo)
        {
            VinculoAutomatico registro = VinculoAutomatico.Criar(saida.Id, modelo.Confianca, modelo.Criterios, modelo.RegistradoEm).Value;

            return api.ConsultarAsync(async db =>
            {
                Despesa pendente = await db.Despesas
                    .IgnoreQueryFilters([ControleFinanceiroDbContext.FiltroUsuario])
                    .SingleAsync(d => d.Id == despesa.Id);
                Beneficiario beneficiario = await db.Beneficiarios
                    .IgnoreQueryFilters([ControleFinanceiroDbContext.FiltroUsuario])
                    .SingleAsync(b => b.Id == despesa.IdBeneficiario);
                VinculoAutomaticoService
                    .Vincular(
                        saida,
                        pendente,
                        beneficiario,
                        saidasLivresMes: [saida],
                        despesasPendentesMes: [pendente],
                        despesaQueUsaATransacao: Maybe<Despesa>.None,
                        transferenciasProprias: new TransferenciasProprias(pendente.IdUsuario, transferencias: []),
                        empresasUsuario: new EmpresasUsuario(pendente.IdUsuario, empresas: []),
                        cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
                        registro)
                    .Should().Succeed();
                await db.SaveChangesAsync();

                return registro;
            });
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

        private async Task<DespesaSimples> GerarSimplesAsync(
            Guid idUsuario,
            Guid idBeneficiario,
            CadastrarDespesaRecorrenteRequest recorrente,
            GerarDespesasDoMesRequest geracao)
        {
            await api.CadastrarRecorrenteNoPixAsync(idUsuario, idBeneficiario, recorrente);
            await api.GerarDoMesAsync(idUsuario, geracao);

            return (await api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
                .Single(d => d.IdUsuario == IdUsuario.From(idUsuario));
        }

        private async Task<Guid> CadastrarRecorrenteNoPixAsync(Guid idUsuario, Guid idBeneficiario, CadastrarDespesaRecorrenteRequest recorrente)
        {
            Guid idCategoria = (await api.ObterTodosAsync(db => db.Categorias))
                .First(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .Id.Value;

            return await api.CadastrarDespesaRecorrenteAsync(idUsuario, recorrente with
            {
                FormaPagamento = FormaPagamento.Pix,
                IdCartao = null,
                IdBeneficiario = idBeneficiario,
                IdCategoria = idCategoria,
            });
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
