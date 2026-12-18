using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes.ImportarExtrato;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.ImportarFatura;

[Collection(ApiCollection.Nome)]
public sealed class ImportarFaturaEndpointTests : IAsyncLifetime
{
    /// <summary>A descrição de uma compra à vista do final físico do arquivo.</summary>
    private const string CompraAVista = "MERCADO FICTICIO";

    /// <summary>A descrição de outra compra à vista do final físico do arquivo, no mesmo mês de vencimento.</summary>
    private const string CompraInternacional = "SERVICO INTERNACIONAL FICTICIO";

    /// <summary>A descrição da compra à vista do final virtual que aparece duas vezes no arquivo.</summary>
    private const string CompraRepetidaDoVirtual = "APLICATIVO DE TRANSPORTE FICTICIO";

    private readonly ApiComPostgresFixture _api;

    public ImportarFaturaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_ExtratoImportadoComASaidaDoTotal_Deve_ApontarASaidaComoCandidata(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarExtratoC6Async(idUsuario);

        ImportarFaturaResponse resposta = await _api.ImportarFaturaPagaPeloBoletoAsync(idUsuario);

        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        TransacaoConta boleto = transacoes.Single(t => t.EhSaida && t.Data == ExtratoContaC6.DiaBoleto && t.ValorAbsoluto == (ReaisPositivo)FaturaCartaoC6.TotalPagaPeloBoleto);
        resposta.CandidatosPagamentoFatura.Should().Equal(new ImportarFaturaResponse.CandidatoPagamentoFaturaResponse(
            boleto.Id.Value,
            ExtratoContaC6.DiaBoleto,
            resposta.Cartoes.Single().IdCartao,
            Banco.C6.Name,
            Ano: 2026,
            Mes: 3,
            FaturaCartaoC6.VencimentoPagaPeloBoleto,
            FaturaCartaoC6.TotalPagaPeloBoleto));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FinaisEAliasesResolvidos_Deve_GravarUmaImportacaoPorCartaoEAsTransacoes(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ImportarFaturaResponse corpo = (await resposta.Content.ReadFromJsonAsync<ImportarFaturaResponse>())!;
        corpo.DataVencimento.Should().Be(FaturaCartaoC6.Vencimento);
        corpo.AvisoVencimentoForaCiclo.Should().BeNull();
        corpo.Cartoes.Select(c => (SufixoCartao)c.Sufixo).Should().Equal(FaturaCartaoC6.SufixoFisico, FaturaCartaoC6.SufixoVirtual);
        corpo.Cartoes.Should().AllSatisfy(c =>
        {
            c.Lidas.Should().Be(FaturaCartaoC6.LancamentosPorCartao);
            c.Novas.Should().Be(FaturaCartaoC6.LancamentosPorCartao);
            c.JaExistentes.Should().Be(0);
        });

        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Select(c => c.Sufixo).Should().BeEquivalentTo([FaturaCartaoC6.SufixoFisico, FaturaCartaoC6.SufixoVirtual]);
        cartoes.Should().AllSatisfy(c =>
        {
            c.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
            c.Banco.Should().BeSameAs(Banco.C6);
        });

        Cartao fisico = cartoes.Single(c => c.Sufixo == FaturaCartaoC6.SufixoFisico);
        ImportarFaturaResponse.CartaoImportado linhaFisico = corpo.Cartoes[0];
        ((Guid)fisico.Id).Should().Be(linhaFisico.IdCartao);

        ImportacaoFatura[] importacoes = (await _api.ObterTodosAsync(db => db.Importacoes)).OfType<ImportacaoFatura>().ToArray();
        importacoes.Should().HaveCount(2);
        ImportacaoFatura importacaoFisico = importacoes.Single(i => i.IdCartao == fisico.Id);
        ((Guid)importacaoFisico.Id).Should().Be(linhaFisico.IdImportacao);
        importacaoFisico.Fonte.Should().BeSameAs(FonteImportacao.C6CartaoCsv);
        importacaoFisico.Periodo.Should().Be(Periodo.Criar(FaturaCartaoC6.PrimeiraCompraFisico, FaturaCartaoC6.UltimaCompraFisico).Value);
        importacaoFisico.Lidas.Should().Be(FaturaCartaoC6.LancamentosPorCartao);
        VencimentoFatura vencimento = (VencimentoFatura)FaturaCartaoC6.Vencimento;
        importacoes.Should().OnlyContain(i => i.Vencimento == vencimento);

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should().HaveCount(FaturaCartaoC6.QuantidadeLancamentos);
        transacoes.Where(t => t.IdCartao == fisico.Id).Should().AllSatisfy(t =>
        {
            t.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
            t.IdImportacao.Should().Be(importacaoFisico.Id);
        });
        transacoes.Should().OnlyContain(t => t.MesVencimentoFatura == FaturaCartaoC6.MesVencimento);
        transacoes.Sum(t => t.Valor).Should().Be(213.75m);
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_GravarUmaMensagemPendentePorCartaoImportado(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        List<ImportacaoFatura> importacoes = await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>());
        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "fatura-cartao-importada"));
        mensagens.Should().AllSatisfy(m =>
        {
            m.FoiProcessada.Should().BeFalse();
            m.Falhas.Should().Be(0);
            m.UltimoErro.Should().BeNull();
        });
        mensagens.Select(m => JsonSerializer.Deserialize<FaturaCartaoImportadaEvent>(m.Conteudo)).Should().BeEquivalentTo(
            importacoes.Select(i => new FaturaCartaoImportadaEvent(IdUsuario.From(idUsuario), i.Id, i.IdCartao)));
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_GravarAParcelaEACategoriaDoBanco(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        TransacaoCartao parcelada = transacoes.Should().ContainSingle(t => t.EhParcelada).Subject;
        parcelada.Parcela.Should().Be((Parcela)(9, 10));
        parcelada.Data.Should().Be(FaturaCartaoC6.PrimeiraCompraFisico);
        parcelada.CategoriaBanco.Should().Be("Eletrônicos");
        transacoes.Should().ContainSingle(t => t.CategoriaBanco == null);
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_MarcarSoOPagamentoDaFatura(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should().ContainSingle(t => t.EhPagamentoFaturaAnterior)
            .Which.Valor.Should().Be((Reais)500.00m);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaSemPagamento_Deve_AvisarEGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.SemPagamento());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.SemPagamento());

        corpo.AvisoPagamentoFaturaAnterior.Should().Be("A fatura não traz o pagamento da fatura anterior: se não é a primeira fatura do cartão, confira se o layout do banco mudou.");
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>())).Should().HaveCount(FaturaCartaoC6.QuantidadeLancamentos)
            .And.NotContain(t => t.EhPagamentoFaturaAnterior);
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_NaoAvisarPagamentoFaturaAnterior(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.AvisoPagamentoFaturaAnterior.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_DeixarONomeDoTitularForaDoQueEGravado(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().AllSatisfy(t =>
        {
            t.Descricao.Value.Should().NotContain(FaturaCartaoC6.TitularFicticio);
            t.Contraparte.Should().BeNull();
            t.CategoriaBanco.Should().NotBe(FaturaCartaoC6.TitularFicticio);
        });
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CartaoJaCadastrado_Deve_ReaproveitarOCartaoSemMudarOVencimento(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        AdicionarCartaoRequest fisico = cartao with { Banco = Banco.C6, Sufixo = FaturaCartaoC6.SufixoFisico, DiaVencimento = 15 };
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, fisico);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes[0].IdCartao.Should().Be(idCartao);

        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Should().HaveCount(2);
        cartoes.Single(c => c.Id == IdCartao.From(idCartao)).DiaVencimento.Should().Be((DiaVencimentoCartao)15);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CartaoComOutroDiaDeVencimento_Deve_GravarComOAvisoDoCiclo(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.AdicionarCartaoAsync(idUsuario, cartao with { Banco = Banco.C6, Sufixo = FaturaCartaoC6.SufixoFisico, DiaVencimento = 15 });
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.AvisoVencimentoForaCiclo.Should().Be("O vencimento da fatura não fecha com o dia de vencimento cadastrado no cartão: confira a data do vencimento e o ciclo do cartão.");
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(FaturaCartaoC6.QuantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroUsuarioTemOMesmoCartao_Deve_UsarOCartaoDoUsuario(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutro = await _api.CadastrarUsuarioAsync(cadastroOutro);
        await ResolverPendenciasAsync(idOutro, FaturaCartaoC6.Completo());
        ImportarFaturaResponse doOutro = await ImportarComSucessoAsync(idOutro, FaturaCartaoC6.Completo());
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Should().AllSatisfy(c => c.Novas.Should().Be(FaturaCartaoC6.LancamentosPorCartao));
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Where(c => c.IdUsuario == IdUsuario.From(idUsuario)).Select(c => (Guid)c.Id)
            .Should().BeEquivalentTo(corpo.Cartoes.Select(c => c.IdCartao));
        cartoes.Where(c => c.IdUsuario == IdUsuario.From(idOutro)).Select(c => (Guid)c.Id)
            .Should().BeEquivalentTo(doOutro.Cartoes.Select(c => c.IdCartao));
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(2 * FaturaCartaoC6.QuantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ReimportaAMesmaFatura_Deve_ManterAsTransacoesERegistrarAsNovasImportacoes(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        ImportarFaturaResponse primeira = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse segunda = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        segunda.Cartoes.Should().AllSatisfy(c =>
        {
            c.Novas.Should().Be(0);
            c.JaExistentes.Should().Be(FaturaCartaoC6.LancamentosPorCartao);
        });
        segunda.Cartoes.Select(c => c.IdCartao).Should().Equal(primeira.Cartoes.Select(c => c.IdCartao));
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(FaturaCartaoC6.QuantidadeLancamentos);
        (await _api.ObterTodosAsync(db => db.Cartoes)).Should().HaveCount(2);
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().HaveCount(4);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ParcelaSeguinteNaFaturaSeguinte_Deve_GravarUmaTransacaoParaCadaParcela(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.ComParcelaSeguinte());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ComParcelaSeguinte());

        corpo.Cartoes[0].Novas.Should().Be(1);
        corpo.Cartoes[1].Novas.Should().Be(0);
        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should().HaveCount(FaturaCartaoC6.QuantidadeLancamentos + 1);
        transacoes.Where(t => t.EhParcelada).Select(t => t.Parcela).Should().BeEquivalentTo([(Parcela)(9, 10), (Parcela)(10, 10)]);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ArquivoDoExtrato_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FinalSemCartao_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverAliasesAsync(idUsuario, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        (await _api.ObterTodosAsync(db => db.Cartoes)).Should().BeEmpty();
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FinalSemCartaoEAliasesPendentes_Deve_RecusarPeloCartao(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        ProblemDetails? problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>();
        problema!.Errors.Should().ContainSingle().Which.Reason.Should().Be(ErroCartoesNaoResolvidos.Instancia.Descricao);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SoUmFinalComCartao_Deve_RetornarErroNoArquivoSemGravar(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.AdicionarCartaoAsync(idUsuario, cartao with { Banco = Banco.C6, Sufixo = FaturaCartaoC6.SufixoFisico });
        await ResolverAliasesAsync(idUsuario, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        (await _api.ObterTodosAsync(db => db.Cartoes)).Should().ContainSingle();
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SoOutroUsuarioTemOCartao_Deve_RetornarErroNoArquivoSemGravar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutro = await _api.CadastrarUsuarioAsync(cadastroOutro);
        await _api.ResolverCartoesDaFaturaAsync(idOutro, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());
        await ResolverAliasesAsync(idUsuario, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CartoesCadastradosDepoisDaRecusa_Deve_Importar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverAliasesAsync(idUsuario, FaturaCartaoC6.Completo());
        using HttpResponseMessage recusa = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());
        recusa.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await ResolverCartoesAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Sum(c => c.Novas).Should().Be(FaturaCartaoC6.QuantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_BeneficiarioSemAlias_Deve_GravarAsTransacoesSemDespesa(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverCartoesAsync(idUsuario, FaturaCartaoC6.Completo());
        await _api.ResolverCategoriasDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Sum(c => c.Novas).Should().Be(FaturaCartaoC6.QuantidadeLancamentos);
        corpo.Cartoes.Should().OnlyContain(c => c.DespesasParceladasCriadas == 0 && c.DespesasAdiadasCriadas == 0);
        corpo.BeneficiariosSemAlias.Should().BePositive();
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CategoriaBancoSemAlias_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverCartoesAsync(idUsuario, FaturaCartaoC6.Completo());
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CategoriasResolvidasDepoisDaRecusa_Deve_Importar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverCartoesAsync(idUsuario, FaturaCartaoC6.Completo());
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());
        using HttpResponseMessage recusa = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());
        recusa.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await _api.ResolverCategoriasDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Sum(c => c.Novas).Should().Be(FaturaCartaoC6.QuantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroUsuarioResolveuAsCategorias_Deve_RecusarOArquivo(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutro = await _api.CadastrarUsuarioAsync(cadastroOutro);
        await _api.ResolverCategoriasDaFaturaAsync(idOutro, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());
        await ResolverCartoesAsync(idUsuario, FaturaCartaoC6.Completo());
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CategoriasAssociadasAOutros_Deve_Importar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutros = (await _api.ObterTodosAsync(db => db.Categorias)).Single(c => c.EhOutros).Id.Value;
        await ResolverCartoesAsync(idUsuario, FaturaCartaoC6.Completo());
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());
        await _api.AssociarCategoriasDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo(), idOutros);

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Sum(c => c.Novas).Should().Be(FaturaCartaoC6.QuantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_CriarADespesaParceladaDaCompra(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Select(c => c.DespesasParceladasCriadas).Should().Equal(1, 0);

        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == FaturaCartaoC6.SufixoFisico);
        Beneficiario beneficiario = (await _api.ObterTodosAsync(db => db.Beneficiarios)).Single(b => b.PossuiAlias((Alias)"LOJA DE EXEMPLO"));
        CategoriaDespesa categoria = (await _api.ObterTodosAsync(db => db.Categorias)).Single(c => c.PossuiAlias((Alias)"Eletrônicos"));

        despesa.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        despesa.IdCartao.Should().Be(fisico.Id);
        despesa.IdBeneficiario.Should().Be(beneficiario.Id);
        despesa.IdCategoria.Should().Be(categoria.Id);
        despesa.DataOcorrencia.Should().Be(FaturaCartaoC6.PrimeiraCompraFisico);
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_GravarAsParcelasDaDespesa(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;

        // O cartão vence no dia 10 e fecha no dia 3: a compra de 15/07/2025 cai na fatura de 08/2025.
        ParcelaDespesa[] parcelas = despesa.Parcelas.OrderBy(p => p.NumeroParcela).ToArray();
        parcelas.Select(p => p.NumeroParcela).Should().Equal(Enumerable.Range(start: 1, count: 10));
        parcelas[0].MesReferencia.Should().Be((MesReferencia)(08, 2025));
        parcelas[0].Pagamento.DataProjetada.Should().Be(new DateOnly(2025, 08, 10));
        parcelas[9].MesReferencia.Should().Be((MesReferencia)(05, 2026));
        parcelas.Should().OnlyContain(p => p.Pagamento.ValorProjetado == (ReaisPositivo)99.90m);
        parcelas.Take(8).Should().OnlyContain(p => p.Pagamento.EstaPago);
        parcelas.Skip(8).Should().OnlyContain(p => !p.Pagamento.EstaPago);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_Reimportacao_Deve_NaoDuplicarADespesa(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Should().OnlyContain(c => c.DespesasParceladasCriadas == 0);
        (await _api.ObterParceladasAsync()).Should().ContainSingle();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaSeguinte_Deve_NaoCriarNemAlterarADespesa(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ComParcelaSeguinte());

        corpo.Cartoes.Should().OnlyContain(c => c.DespesasParceladasCriadas == 0);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        despesa.Parcelas.Single(p => p.NumeroParcela == 9).Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturasForaDeOrdem_Deve_ManterADespesaDaPrimeiraImportada(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ComParcelaSeguinte());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        despesa.Parcelas.Where(p => p.Pagamento.EstaPago).Select(p => p.NumeroParcela).Should().BeEquivalentTo(Enumerable.Range(start: 1, count: 9));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ComprasGemeas_Deve_CriarUmaDespesaParaCadaSemDuplicarNaReimportacao(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ComCompraParceladaGemea());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ComCompraParceladaGemea());

        corpo.Cartoes[0].DespesasParceladasCriadas.Should().Be(2);
        (await _api.ObterParceladasAsync()).Should().HaveCount(2);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DoisUsuariosComAMesmaFatura_Deve_CriarUmaDespesaParaCada(CadastrarUsuarioRequest cadastro, CadastrarUsuarioRequest outroCadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutro = await _api.CadastrarUsuarioAsync(outroCadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ResolverPendenciasAsync(idOutro, FaturaCartaoC6.Completo());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idOutro, FaturaCartaoC6.Completo());

        (await _api.ObterParceladasAsync()).Select(d => d.IdUsuario).Should().BeEquivalentTo([IdUsuario.From(idUsuario), IdUsuario.From(idOutro)]);
    }

    // Uma fatura tem um vencimento só (#191): o mesmo arquivo reimportado com outra data no mesmo mês, como o C6 com a data
    // digitada errada, é recusado, e o que foi gravado na primeira importação fica como estava.
    [Theory, ApiAutoData]
    public async Task Post_Quando_MesmoArquivoComOutroVencimentoNoMesmoMes_Deve_RetornarErroNoVencimentoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await _api.ImportarFaturaAsync(
            idUsuario,
            FonteImportacao.C6CartaoCsv,
            FaturaCartaoC6.Completo(),
            FaturaCartaoC6.Vencimento.AddDays(3));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("dataVencimento");
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should()
            .HaveCount(2)
            .And.OnlyContain(i => ((ImportacaoFatura)i).Vencimento == (VencimentoFatura)FaturaCartaoC6.Vencimento);
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>())).Should()
            .HaveCount(FaturaCartaoC6.QuantidadeLancamentos)
            .And.OnlyContain(t => t.MesVencimentoFatura == FaturaCartaoC6.MesVencimento);
    }

    // O arquivo parcial, só com o final físico, seguido do outro final da mesma fatura com outra data no mesmo mês: sem
    // linha em comum entre os dois, o segundo também é recusado.
    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroFinalMesmaFaturaComOutroVencimentoNoMesmoMes_Deve_RetornarErroNoVencimentoSemGravar(
        CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ApenasLinhasFinal(FaturaCartaoC6.SufixoFisico));

        using HttpResponseMessage resposta = await _api.ImportarFaturaAsync(
            idUsuario,
            FonteImportacao.C6CartaoCsv,
            FaturaCartaoC6.ApenasLinhasFinal(FaturaCartaoC6.SufixoVirtual),
            FaturaCartaoC6.Vencimento.AddDays(3));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("dataVencimento");
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().ContainSingle();
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(FaturaCartaoC6.LancamentosPorCartao);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroFinalMesmaFaturaComOMesmoVencimento_Deve_Importar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ApenasLinhasFinal(FaturaCartaoC6.SufixoFisico));

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.ApenasLinhasFinal(FaturaCartaoC6.SufixoVirtual));

        corpo.Cartoes.Should().ContainSingle().Which.Novas.Should().Be(FaturaCartaoC6.LancamentosPorCartao);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(FaturaCartaoC6.QuantidadeLancamentos);
    }

    // O banco empurrou o vencimento do dia 10, o do cartão, para o dia 13: a adiada e a parcela do arquivo vencem nele, e as
    // parcelas que não estão no arquivo, no dia do cartão.
    [Theory, ApiAutoData]
    public async Task Post_Quando_VencimentoEmpurrado_Deve_CriarAsDespesasDoArquivoNaDataExata(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        DateOnly vencimentoEmpurrado = FaturaCartaoC6.Vencimento.AddDays(3);

        using HttpResponseMessage resposta = await _api.ImportarFaturaAsync(
            idUsuario,
            FonteImportacao.C6CartaoCsv,
            FaturaCartaoC6.Completo(),
            vencimentoEmpurrado);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        DespesaAdiada adiada = await ObterAdiadaDaCompraAsync(idUsuario, CompraAVista);
        adiada.Pagamento.DataProjetada.Should().Be(vencimentoEmpurrado);
        ParcelaDespesa[] parcelas = (await _api.ObterParceladasAsync()).Single().Parcelas.OrderBy(p => p.NumeroParcela).ToArray();
        parcelas[8].Pagamento.DataProjetada.Should().Be(vencimentoEmpurrado);
        parcelas[9].Pagamento.DataProjetada.Should().Be(new DateOnly(2026, 05, 10));
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_CriarAAdiadaCobradaEPendenteDaCompraAVista(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Select(c => c.DespesasAdiadasCriadas).Should().Equal(2, 3);
        Transacao compra = await ObterTransacaoAsync(idUsuario, CompraAVista);
        DespesaAdiada despesa = await ObterAdiadaDaCompraAsync(idUsuario, CompraAVista);
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == FaturaCartaoC6.SufixoFisico);
        Beneficiario beneficiario = (await _api.ObterTodosAsync(db => db.Beneficiarios))
            .Single(b => b.PossuiAlias((Alias)CompraAVista));
        CategoriaDespesa categoria = (await _api.ObterTodosAsync(db => db.Categorias))
            .Single(c => c.PossuiAlias((Alias)"Supermercado"));

        despesa.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        despesa.IdCartao.Should().Be(fisico.Id);
        despesa.IdBeneficiario.Should().Be(beneficiario.Id);
        despesa.IdCategoria.Should().Be(categoria.Id);
        despesa.IdDespesaRecorrente.Should().BeNull();
        despesa.DataOcorrencia.Should().Be(new DateOnly(2026, 03, 05));
        despesa.MesReferencia.Should().Be(FaturaCartaoC6.MesVencimento);
        despesa.Cobranca.Should().Be(new Cobranca(compra.Id, (ReaisPositivo)123.45m));
        despesa.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        despesa.Pagamento.ValorProjetado.Should().Be((ReaisPositivo)123.45m);
        despesa.Pagamento.DataProjetada.Should().Be(new DateOnly(2026, 04, 10));
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_DeixarPagamentoEstornoECompraParceladaSemAdiada(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        IReadOnlyList<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        IReadOnlyList<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        adiadas
            .Select(d => transacoes.Single(t => t.Id == d.Cobranca!.IdTransacao).Descricao.Value)
            .Should()
            .BeEquivalentTo(
                CompraAVista,
                "PADARIA EXEMPLO",
                CompraInternacional,
                CompraRepetidaDoVirtual,
                CompraRepetidaDoVirtual);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_Reimportacao_Deve_NaoDuplicarAAdiada(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());
        await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        ImportarFaturaResponse corpo = await ImportarComSucessoAsync(idUsuario, FaturaCartaoC6.Completo());

        corpo.Cartoes.Should().OnlyContain(c => c.DespesasAdiadasCriadas == 0);
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().HaveCount(5);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CompraPrevista_Deve_NaoCriarAAdiadaNemCobrarAPrevista(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        DespesaAdiada prevista = await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraAVista, recorrente, geracao);

        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        IReadOnlyList<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        adiadas.Should().HaveCount(fatura.ComprasAVista.Count);
        adiadas.Single(d => d.Id == prevista.Id).Cobranca.Should().BeNull();
        adiadas.Should().NotContain(d => d.Cobranca != null && d.Cobranca.IdTransacao == compra.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrevistaEmOutroFinalDaMesmaFatura_Deve_CobrirUmaCompraSo(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        DespesaAdiada prevista = await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraRepetida, recorrente, geracao);

        IReadOnlyList<TransacaoCartao> repetidas = (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>()))
            .Where(t => t.Descricao == fatura.CompraRepetida.Descricao)
            .ToList();
        IReadOnlyList<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        repetidas.Should().HaveCount(2).And.OnlyContain(t => t.IdCartao != prevista.IdCartao);
        repetidas.Count(t => adiadas.Any(d => d.Cobranca != null && d.Cobranca.IdTransacao == t.Id)).Should().Be(1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_UsuarioNaoExiste_Deve_RetornarNaoEncontradoSemGravar(Guid idUsuario)
    {
        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, FaturaCartaoC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await _api.DeveEstarSemImportacaoAsync();
    }

    // A leitura do formulário para no limite da rota, antes do validator: o erro é geral, e não no campo do arquivo.
    [Theory, ApiAutoData]
    public async Task Post_Quando_FormularioAcimaDoLimiteDaRota_Deve_RecusarSemLerOArquivoInteiro(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, new byte[ImportarFaturaEndpoint.TamanhoMaximoFormulario + 1]);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("generalErrors");
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_VencimentoAntesDasCompras_Deve_RetornarErroNoVencimentoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await _api.ImportarFaturaAsync(
            idUsuario,
            FonteImportacao.C6CartaoCsv,
            FaturaCartaoC6.Completo(),
            FaturaCartaoC6.UltimaCompraFisico);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("dataVencimento");
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SemVencimentoNaFonteQueOPede_Deve_RetornarErroNoVencimentoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, FaturaCartaoC6.Completo());

        using HttpResponseMessage resposta = await _api.ImportarFaturaAsync(
            idUsuario,
            FonteImportacao.C6CartaoCsv,
            FaturaCartaoC6.Completo(),
            dataVencimento: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("dataVencimento");
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Fact]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo()
    {
        // O formulário multipart vazio não chega ao validator; o campo a mais só o deixa não vazio.
        using MultipartFormDataContent formulario = new() { { new StringContent("ignorado"), "outro" } };

        using HttpResponseMessage resposta = await _api.Client.PostAsync(ImportacaoFaturaExtensions.RotaFatura(Guid.Empty, fonte: "fonte-desconhecida"), formulario);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "fonte", "arquivo");
        await _api.DeveEstarSemImportacaoAsync();
    }

    private async Task<Transacao> ObterTransacaoAsync(Guid idUsuario, string descricao)
    {
        return (await _api.ObterTodosAsync(db => db.Transacoes))
            .First(t => t.IdUsuario == IdUsuario.From(idUsuario) && t.Descricao == descricao);
    }

    private async Task<DespesaAdiada> ObterAdiadaDaCompraAsync(Guid idUsuario, string descricaoCompra)
    {
        Transacao compra = await ObterTransacaoAsync(idUsuario, descricaoCompra);

        return (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Cobranca != null && d.Cobranca.IdTransacao == compra.Id);
    }

    private Task<HttpResponseMessage> ImportarAsync(Guid idUsuario, byte[] arquivo)
    {
        return _api.ImportarFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, arquivo);
    }

    private Task<ImportarFaturaResponse> ImportarComSucessoAsync(Guid idUsuario, byte[] arquivo)
    {
        return _api.ImportarFaturaComSucessoAsync(idUsuario, FonteImportacao.C6CartaoCsv, arquivo);
    }

    private Task ResolverCartoesAsync(Guid idUsuario, byte[] arquivo)
    {
        return _api.ResolverCartoesDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, arquivo);
    }

    private async Task ResolverPendenciasAsync(Guid idUsuario, byte[] arquivo)
    {
        await ResolverCartoesAsync(idUsuario, arquivo);
        await ResolverAliasesAsync(idUsuario, arquivo);
    }

    private async Task ResolverAliasesAsync(Guid idUsuario, byte[] arquivo)
    {
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, arquivo);
        await _api.ResolverCategoriasDaFaturaAsync(idUsuario, FonteImportacao.C6CartaoCsv, arquivo);
    }
}
