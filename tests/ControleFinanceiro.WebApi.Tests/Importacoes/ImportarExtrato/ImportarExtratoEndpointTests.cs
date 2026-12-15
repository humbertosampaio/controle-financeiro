using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarExtrato;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.ImportarExtrato;

[Collection(ApiCollection.Nome)]
public sealed class ImportarExtratoEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ImportarExtratoEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrimeiroExtratoDaConta_Deve_GravarAsTransacoesEAImportacaoNaContaCadastrada(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ImportarExtratoResponse corpo = (await resposta.Content.ReadFromJsonAsync<ImportarExtratoResponse>())!;
        corpo.Lidas.Should().Be(ExtratoContaC6.QuantidadeLancamentos);
        corpo.Novas.Should().Be(ExtratoContaC6.QuantidadeLancamentos);
        corpo.JaExistentes.Should().Be(0);
        corpo.PeriodoNaoImportado.Should().BeNull();
        corpo.AvisoSomaPeriodo.Should().BeNull();

        ContaBancaria conta = (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle().Subject;
        ((Guid)conta.Id).Should().Be(corpo.IdConta);
        conta.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        conta.Banco.Should().BeSameAs(Banco.C6);
        conta.Tipo.Should().BeSameAs(TipoConta.ContaCorrente);
        conta.Sufixo.Value.Should().Be(ExtratoContaC6.SufixoConta);

        ImportacaoExtrato importacao = (await _api.ObterTodosAsync(db => db.Importacoes)).Should().ContainSingle().Which.Should().BeOfType<ImportacaoExtrato>().Subject;
        ((Guid)importacao.Id).Should().Be(corpo.IdImportacao);
        importacao.IdConta.Should().Be(conta.Id);
        importacao.Layout.Should().BeSameAs(LayoutArquivoImportacao.C6ContaCsv);

        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        transacoes.Should().HaveCount(ExtratoContaC6.QuantidadeLancamentos);
        transacoes.Should().AllSatisfy(t =>
        {
            t.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
            t.IdImportacao.Should().Be(importacao.Id);
            t.IdConta.Should().Be(conta.Id);
        });
        transacoes.Sum(t => t.Valor).Should().Be(1841.99m);
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_GravarSoOSufixoDaConta(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaC6.Completo());

        await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Completo());

        ContaBancaria conta = (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle().Subject;
        conta.Sufixo.Value.Should().NotContain(ExtratoContaC6.NumeroCompletoConta);
        conta.Apelido.Value.Should().NotContain(ExtratoContaC6.NumeroCompletoConta);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_LancamentosIdenticosNoMesmoDia_Deve_GravarUmaTransacaoParaCada(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaC6.Completo());

        await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Completo());

        List<Transacao> tarifas = (await _api.ObterTodosAsync(db => db.Transacoes))
            .Where(t => t.Data == ExtratoContaC6.DiaTarifasIdenticas && t.Descricao == "Tarifa de exemplo")
            .ToList();
        tarifas.Should().HaveCount(2);
        tarifas.Should().OnlyHaveUniqueItems(t => t.Chave);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ReimportaOMesmoArquivo_Deve_ManterAsTransacoesERegistrarANovaImportacao(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaC6.Completo());
        ImportarExtratoResponse primeira = await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Completo());

        ImportarExtratoResponse segunda = await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Completo());

        segunda.Novas.Should().Be(0);
        segunda.JaExistentes.Should().Be(ExtratoContaC6.QuantidadeLancamentos);
        segunda.IdConta.Should().Be(primeira.IdConta);
        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        transacoes.Should().HaveCount(ExtratoContaC6.QuantidadeLancamentos);
        transacoes.Should().AllSatisfy(t => ((Guid)t.IdImportacao).Should().Be(primeira.IdImportacao));
        (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle();
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().HaveCount(2);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ContaNaoCadastrada_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        ProblemDetails? problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>();
        ProblemDetails.Error erro = problema!.Errors.Should().ContainSingle().Subject;
        erro.Name.Should().Be("arquivo");
        erro.Reason.Should().Be("A conta do arquivo não está cadastrada; refaça a prévia e cadastre-a antes de importar.");
        (await _api.ObterTodosAsync(db => db.Contas)).Should().BeEmpty();
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ContaCadastradaComOutroTipo_Deve_RetornarConflitoNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaC6.Completo());
        await _api.AdicionarContaAsync(idUsuario, new AdicionarContaRequest
        {
            Banco = Banco.C6,
            Tipo = TipoConta.ContaPoupanca,
            Sufixo = ExtratoContaC6.SufixoConta,
        });

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroUsuarioTemAContaDoExtrato_Deve_RecusarOArquivo(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutro = await _api.CadastrarUsuarioAsync(cadastroOutro);
        await ResolverPendenciasAsync(idOutro, ExtratoContaC6.Completo());
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PeriodoSobrepostoAoJaImportado_Deve_GravarSoAsNovas(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaC6.Recortado(ExtratoContaC6.Inicio, new DateOnly(2026, 3, 4)));
        ImportarExtratoResponse inicio = await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Recortado(ExtratoContaC6.Inicio, new DateOnly(2026, 3, 4)));
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaC6.Completo());

        ImportarExtratoResponse completo = await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Completo());

        inicio.Novas.Should().Be(7);
        completo.Novas.Should().Be(3);
        completo.JaExistentes.Should().Be(7);
        completo.PeriodoNaoImportado.Should().BeNull();
        completo.AvisoSomaPeriodo.Should().BeNull();
        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        transacoes.Should().HaveCount(ExtratoContaC6.QuantidadeLancamentos);
        transacoes.Count(t => t.IdImportacao == IdImportacao.From(completo.IdImportacao)).Should().Be(3);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DiasSemImportacaoDesdeAAnterior_Deve_AvisarOPeriodoNaoImportado(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaC6.Recortado(ExtratoContaC6.Inicio, new DateOnly(2026, 3, 4)));
        await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Recortado(ExtratoContaC6.Inicio, new DateOnly(2026, 3, 4)));
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaC6.Recortado(new DateOnly(2026, 3, 7), new DateOnly(2026, 3, 9)));

        ImportarExtratoResponse corpo = await ImportarComSucessoAsync(
            idUsuario,
            ExtratoContaC6.Recortado(new DateOnly(2026, 3, 7), new DateOnly(2026, 3, 9)));

        corpo.PeriodoNaoImportado.Should().Be(new ImportarExtratoResponse.Periodo(new DateOnly(2026, 3, 5), new DateOnly(2026, 3, 6)));
        corpo.Novas.Should().Be(3);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_GravadaNoPeriodoQueOArquivoNaoTraz_Deve_AvisarASomaEGravarAsNovas(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaC6.Completo());
        await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Completo());
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaC6.ComDescricaoTrocada());

        ImportarExtratoResponse corpo = await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.ComDescricaoTrocada());

        corpo.AvisoSomaPeriodo.Should().Be(
            "A soma das transações gravadas de 02/03/2026 a 09/03/2026 não fecha com a soma dos lançamentos do extrato.");
        corpo.Novas.Should().Be(1);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(ExtratoContaC6.QuantidadeLancamentos + 1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ArquivoForaDoLayout_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, Encoding.UTF8.GetBytes("isto não é um extrato"));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaldoDoArquivoNaoFecha_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.ComSaldoQueNaoFecha());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_BeneficiarioSemAlias_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverContaAsync(idUsuario, ExtratoContaC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_BeneficiariosResolvidosDepoisDaRecusa_Deve_Importar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverContaAsync(idUsuario, ExtratoContaC6.Completo());
        using HttpResponseMessage recusa = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());
        recusa.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaC6.Completo());

        ImportarExtratoResponse corpo = await ImportarComSucessoAsync(idUsuario, ExtratoContaC6.Completo());

        corpo.Novas.Should().Be(ExtratoContaC6.QuantidadeLancamentos);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(ExtratoContaC6.QuantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroUsuarioResolveuOsTextos_Deve_RecusarOArquivo(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutro = await _api.CadastrarUsuarioAsync(cadastroOutro);
        await ResolverBeneficiariosAsync(idOutro, ExtratoContaC6.Completo());
        await ResolverContaAsync(idUsuario, ExtratoContaC6.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_UsuarioNaoExiste_Deve_RetornarNaoEncontradoSemGravar(Guid idUsuario)
    {
        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaC6.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await DeveEstarSemImportacaoAsync();
    }

    // A leitura do formulário para no limite da rota, antes do validator: o erro é geral, e não no campo do arquivo.
    [Theory, ApiAutoData]
    public async Task Post_Quando_FormularioAcimaDoLimiteDaRota_Deve_RecusarSemLerOArquivoInteiro(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, new byte[ImportarExtratoEndpoint.TamanhoMaximoFormulario + 1]);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("generalErrors");
        await DeveEstarSemImportacaoAsync();
    }

    [Fact]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo()
    {
        // O formulário multipart vazio não chega ao validator. O sufixo só é conferido nos layouts que o pedem.
        using MultipartFormDataContent formulario = new() { { new StringContent("12a4"), "sufixoConta" } };

        using HttpResponseMessage resposta = await _api.Client.PostAsync(Rota(Guid.Empty, layout: "layout-desconhecido"), formulario);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "layout", "arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaImportadaComOTotalDeUmaSaida_Deve_ApontarASaidaComoCandidata(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        ImportarFaturaResponse fatura = await _api.ImportarFaturaPagaPeloBoletoAsync(idUsuario);

        ImportarExtratoResponse resposta = await _api.ImportarExtratoC6Async(idUsuario);

        TransacaoConta boleto = await ObterBoletoAsync();
        resposta.CandidatosPagamentoFatura.Should().Equal(new ImportarExtratoResponse.CandidatoPagamentoFaturaResponse(
            boleto.Id.Value,
            ExtratoContaC6.DiaBoleto,
            fatura.Cartoes.Single().IdCartao,
            Banco.C6.Name,
            Ano: 2026,
            Mes: 3,
            FaturaCartaoC6.VencimentoPagaPeloBoleto,
            FaturaCartaoC6.TotalPagaPeloBoleto));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ReimportadoSemPagarAFatura_Deve_ApontarOMesmoCandidato(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaPagaPeloBoletoAsync(idUsuario);
        ImportarExtratoResponse primeira = await _api.ImportarExtratoC6Async(idUsuario);

        ImportarExtratoResponse resposta = await _api.ImportarExtratoC6Async(idUsuario);

        resposta.CandidatosPagamentoFatura.Should().ContainSingle();
        resposta.CandidatosPagamentoFatura.Should().Equal(primeira.CandidatosPagamentoFatura);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaJaPagaPeloCandidato_Deve_FicarSemCandidato(CadastrarUsuarioRequest cadastro, PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaPagaPeloBoletoAsync(idUsuario);
        ImportarExtratoResponse.CandidatoPagamentoFaturaResponse candidato = (await _api.ImportarExtratoC6Async(idUsuario)).CandidatosPagamentoFatura.Single();
        await _api.PagarFaturaComSucessoAsync(
            idUsuario,
            requisicao with { IdTransacao = candidato.IdTransacao, IdCartao = candidato.IdCartao, Ano = candidato.Ano, Mes = candidato.Mes });

        ImportarExtratoResponse resposta = await _api.ImportarExtratoC6Async(idUsuario);

        resposta.CandidatosPagamentoFatura.Should().BeEmpty();
    }

    private async Task<HttpResponseMessage> ImportarAsync(Guid idUsuario, byte[] arquivo)
    {
        using ByteArrayContent conteudo = new(arquivo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("text/csv");

        using MultipartFormDataContent formulario = new()
        {
            { conteudo, "arquivo", "extrato.csv" },
        };

        return await _api.Client.PostAsync(Rota(idUsuario), formulario);
    }

    private async Task<ImportarExtratoResponse> ImportarComSucessoAsync(Guid idUsuario, byte[] arquivo)
    {
        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await resposta.Content.ReadFromJsonAsync<ImportarExtratoResponse>())!;
    }

    private static Uri Rota(Guid idUsuario) => Rota(idUsuario, LayoutArquivoImportacao.C6ContaCsv);

    private static Uri Rota(Guid idUsuario, string layout) => new($"/api/usuarios/{idUsuario}/importacoes/extratos/{layout}", UriKind.Relative);

    /// <summary>A conta é cadastro, e não fruto da importação: a importação recusada não grava transação nem importação.</summary>
    private async Task DeveEstarSemImportacaoAsync()
    {
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().BeEmpty();
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().BeEmpty();
    }

    private Task ResolverContaAsync(Guid idUsuario, byte[] arquivo) =>
        _api.ResolverContaDoExtratoAsync(idUsuario, LayoutArquivoImportacao.C6ContaCsv, arquivo);

    private Task ResolverBeneficiariosAsync(Guid idUsuario, byte[] arquivo) =>
        _api.ResolverBeneficiariosDoExtratoAsync(idUsuario, LayoutArquivoImportacao.C6ContaCsv, arquivo);

    /// <summary>Cadastra a conta do extrato e resolve os beneficiários, o que a importação pede.</summary>
    private async Task ResolverPendenciasAsync(Guid idUsuario, byte[] arquivo)
    {
        await ResolverContaAsync(idUsuario, arquivo);
        await ResolverBeneficiariosAsync(idUsuario, arquivo);
    }

    /// <summary>A saída do pagamento de boleto do extrato fictício, lida do banco.</summary>
    private async Task<TransacaoConta> ObterBoletoAsync()
    {
        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        return transacoes.Single(t => t.EhSaida && t.Data == ExtratoContaC6.DiaBoleto && t.ValorAbsoluto == (ReaisPositivo)FaturaCartaoC6.TotalPagaPeloBoleto);
    }
}
