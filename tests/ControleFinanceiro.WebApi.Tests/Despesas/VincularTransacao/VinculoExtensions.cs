using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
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

        /// <summary>A despesa que uma recorrente no Pix, cadastrada aqui, prevê para o mês, sem nenhuma linha gravada.</summary>
        public async Task<DespesaSimples> PreverSimplesAsync(
            Guid idUsuario,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            MesReferencia mes)
        {
            IReadOnlyList<Guid> idsBeneficiarios = await api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
            Guid idRecorrente = await api.CadastrarRecorrenteNoPixAsync(idUsuario, idsBeneficiarios[0], recorrente);

            return await api.PreverSimplesAsync(idRecorrente, mes);
        }

        /// <summary>A mesma prevista, já gravada e ainda pendente.</summary>
        public async Task<DespesaSimples> GravarPrevistaSimplesAsync(
            Guid idUsuario,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            MesReferencia mes)
        {
            DespesaSimples prevista = await api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
            await api.GravarPrevistaAsync(prevista);

            return prevista;
        }

        /// <summary>
        /// A prevista de uma recorrente no Pix, gravada e pendente, do beneficiário que o texto da <paramref name="saida"/>
        /// identifica e do mês dela, como o vínculo automático exige.
        /// </summary>
        public async Task<DespesaSimples> GravarPrevistaBeneficiarioIdentificadoAsync(
            Guid idUsuario,
            Transacao saida,
            CadastrarDespesaRecorrenteRequest recorrente)
        {
            Beneficiario beneficiario = (await api.ObterTodosAsync(db => db.Beneficiarios))
                .Single(b => b.IdUsuario == IdUsuario.From(idUsuario) && b.PossuiAlias(saida.AliasTextoBeneficiario));
            Guid idRecorrente = await api.CadastrarRecorrenteNoPixAsync(idUsuario, beneficiario.Id.Value, recorrente);
            DespesaSimples prevista = await api.PreverSimplesAsync(idRecorrente, saida.MesDespesa);
            await api.GravarPrevistaAsync(prevista);

            return prevista;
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
                        new PagamentosFaturas(pendente.IdUsuario, pagamentos: []),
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
        /// A prevista de uma recorrente no crédito em cada final da fatura fictícia, gravada e pendente: a do físico e a do
        /// virtual, que saem na mesma fatura.
        /// </summary>
        public async Task<(DespesaAdiada Fisico, DespesaAdiada Virtual)> GravarPrevistaEmCadaFinalAsync(
            Guid idUsuario,
            FaturaDeTeste fatura,
            CadastrarLoteBeneficiariosRequest beneficiarios,
            CadastrarDespesaRecorrenteRequest recorrente,
            MesReferencia mes)
        {
            IReadOnlyList<Cartao> cartoes = (await api.ObterTodosAsync(db => db.Cartoes))
                .Where(c => c.IdUsuario == IdUsuario.From(idUsuario))
                .ToList();
            Cartao fisico = cartoes.Single(c => c.Sufixo == fatura.SufixoFisico);
            Cartao @virtual = cartoes.Single(c => c.Sufixo == fatura.SufixoVirtual);
            IReadOnlyList<Guid> idsBeneficiarios = await api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);

            return (
                await api.GravarPrevistaNoCreditoAsync(idUsuario, IdBeneficiario.From(idsBeneficiarios[0]), fisico.Id, recorrente, mes),
                await api.GravarPrevistaNoCreditoAsync(idUsuario, IdBeneficiario.From(idsBeneficiarios[1]), @virtual.Id, recorrente, mes));
        }

        /// <summary>
        /// A fatura importada depois de gravada, no cartão físico, a despesa adiada que prevê a compra: a importação não cria
        /// despesa para ela, e a compra fica livre para o vínculo. As demais compras à vista ganham uma adiada já cobrada.
        /// </summary>
        /// <returns>A adiada prevista, pendente e sem cobrança.</returns>
        public Task<DespesaAdiada> ImportarFaturaComPrevisaoAsync(
            Guid idUsuario,
            FaturaDeTeste cenario,
            LancamentoCartao compraPrevista,
            CadastrarDespesaRecorrenteRequest recorrente) =>
            api.ImportarFaturaComPrevisaoAsync(idUsuario, cenario.Completa(), compraPrevista, recorrente);

        /// <summary>Como o outro, com a fatura do caso no lugar da completa.</summary>
        public async Task<DespesaAdiada> ImportarFaturaComPrevisaoAsync(
            Guid idUsuario,
            FaturaOpenFinance fatura,
            LancamentoCartao compraPrevista,
            CadastrarDespesaRecorrenteRequest recorrente)
        {
            await api.ResolverPendenciasFaturaAsync(idUsuario, fatura);

            Cartao fisico = (await api.ObterTodosAsync(db => db.Cartoes))
                .Single(c => c.IdUsuario == IdUsuario.From(idUsuario) && c.EhPrincipal);
            Beneficiario beneficiario = (await api.ObterTodosAsync(db => db.Beneficiarios))
                .Single(b => b.IdUsuario == IdUsuario.From(idUsuario) && b.PossuiAlias(compraPrevista.AliasTextoBeneficiario!));
            DespesaAdiada prevista = await api.GravarPrevistaNoCreditoAsync(
                idUsuario,
                beneficiario.Id,
                fisico.Id,
                recorrente,
                fatura.Vencimento.Mes);
            await api.ImportarFaturaComSucessoAsync(idUsuario, fatura);

            return prevista;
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

        private async Task<DespesaAdiada> GravarPrevistaNoCreditoAsync(
            Guid idUsuario,
            IdBeneficiario idBeneficiario,
            IdCartao idCartao,
            CadastrarDespesaRecorrenteRequest recorrente,
            MesReferencia mes)
        {
            Guid idRecorrente = await api.CadastrarRecorrenteNoCreditoAsync(idUsuario, idBeneficiario, idCartao, recorrente, recorrente.Valor);
            DespesaAdiada prevista = await api.PreverAdiadaAsync(idRecorrente, mes);
            await api.GravarPrevistaAsync(prevista);

            return prevista;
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
    }
}
