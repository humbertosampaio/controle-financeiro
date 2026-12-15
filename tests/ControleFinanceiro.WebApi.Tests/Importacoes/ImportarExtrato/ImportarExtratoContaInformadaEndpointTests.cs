using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarExtrato;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.ImportarExtrato;

/// <summary>
/// O endpoint de importação do extrato com um layout de <see cref="LayoutArquivoImportacao.ExtratosContaInformada"/>,
/// hoje só o do Mercado Pago, cujo arquivo não traz a conta: o sufixo vem no formulário.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class ImportarExtratoContaInformadaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ImportarExtratoContaInformadaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrimeiroExtratoDaConta_Deve_GravarAsTransacoesEAImportacaoNaContaDePagamentoCadastrada(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ImportarExtratoResponse corpo = (await resposta.Content.ReadFromJsonAsync<ImportarExtratoResponse>())!;
        corpo.Lidas.Should().Be(ExtratoContaMercadoPago.QuantidadeLancamentos);
        corpo.Novas.Should().Be(ExtratoContaMercadoPago.QuantidadeLancamentos);
        corpo.JaExistentes.Should().Be(0);
        corpo.PeriodoNaoImportado.Should().BeNull();
        corpo.AvisoSomaPeriodo.Should().BeNull();

        ContaBancaria conta = (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle().Subject;
        ((Guid)conta.Id).Should().Be(corpo.IdConta);
        conta.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        conta.Banco.Should().BeSameAs(Banco.MercadoPago);
        conta.Tipo.Should().BeSameAs(TipoConta.ContaPagamento);
        conta.Sufixo.Should().Be(ExtratoContaMercadoPago.SufixoConta);

        ImportacaoExtrato importacao = (await _api.ObterTodosAsync(db => db.Importacoes)).Should().ContainSingle().Which.Should().BeOfType<ImportacaoExtrato>().Subject;
        ((Guid)importacao.Id).Should().Be(corpo.IdImportacao);
        importacao.IdConta.Should().Be(conta.Id);
        importacao.Layout.Should().BeSameAs(LayoutArquivoImportacao.MercadoPagoContaCsv);
        importacao.Periodo.Should().Be(ExtratoContaMercadoPago.Periodo);

        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        transacoes.Should().HaveCount(ExtratoContaMercadoPago.QuantidadeLancamentos);
        transacoes.Should().AllSatisfy(t =>
        {
            t.IdImportacao.Should().Be(importacao.Id);
            t.IdConta.Should().Be(conta.Id);
        });
        transacoes.Sum(t => t.Valor).Should().Be(ExtratoContaMercadoPago.SomaLancamentos);
        transacoes.Select(t => t.Contraparte).Should().Contain("BELTRANO FICTICIO 12345678909");
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_GravarAsTransacoesComOCpfDaContraparte(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        await ImportarComSucessoAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        IEnumerable<string?> contrapartes = (await _api.ObterTodosAsync(db => db.Transacoes)).Select(t => t.Contraparte);
        ExtratoContaMercadoPago.CpfFicticio.Should().AllSatisfy(cpf => contrapartes.Should().Contain(c => c != null && c.Contains(cpf)));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ReimportaOMesmoArquivo_Deve_ManterAsTransacoesERegistrarANovaImportacao(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaMercadoPago.Completo());
        ImportarExtratoResponse primeira = await ImportarComSucessoAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        ImportarExtratoResponse segunda = await ImportarComSucessoAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        segunda.Novas.Should().Be(0);
        segunda.JaExistentes.Should().Be(ExtratoContaMercadoPago.QuantidadeLancamentos);
        segunda.IdConta.Should().Be(primeira.IdConta);
        segunda.AvisoSomaPeriodo.Should().BeNull();
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(ExtratoContaMercadoPago.QuantidadeLancamentos);
        (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle();
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().HaveCount(2);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaldoFinalNaoFecha_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.ComSaldoFinalQueNaoFecha());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_IdReferenciaRepetidoNoArquivo_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverContaAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.ComIdReferenciaRepetido());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ContaNaoCadastrada_Deve_RetornarErroNoSufixoContaSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        ProblemDetails? problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>();
        ProblemDetails.Error erro = problema!.Errors.Should().ContainSingle().Subject;
        erro.Name.Should().Be("sufixoConta");
        erro.Reason.Should().Be("A conta do arquivo não está cadastrada; refaça a prévia e cadastre-a antes de importar.");
        (await _api.ObterTodosAsync(db => db.Contas)).Should().BeEmpty();
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ContaCadastradaComOutroTipo_Deve_RetornarConflitoNoSufixoContaSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverBeneficiariosAsync(idUsuario, ExtratoContaMercadoPago.Completo());
        await _api.AdicionarContaAsync(idUsuario, new AdicionarContaRequest
        {
            Banco = Banco.MercadoPago,
            Tipo = TipoConta.ContaPoupanca,
            Sufixo = ExtratoContaMercadoPago.SufixoConta,
        });

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("sufixoConta");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_BeneficiarioSemAlias_Deve_RetornarErroNoArquivoSemGravar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverContaAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("arquivo");
        await DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_BeneficiariosResolvidosDepoisDaRecusa_Deve_Importar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResolverContaAsync(idUsuario, ExtratoContaMercadoPago.Completo());
        using HttpResponseMessage recusa = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.Completo());
        recusa.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await ResolverPendenciasAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        ImportarExtratoResponse corpo = await ImportarComSucessoAsync(idUsuario, ExtratoContaMercadoPago.Completo());

        corpo.Novas.Should().Be(ExtratoContaMercadoPago.QuantidadeLancamentos);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(ExtratoContaMercadoPago.QuantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_UsuarioNaoExiste_Deve_RetornarNaoEncontradoSemGravar(Guid idUsuario)
    {
        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, ExtratoContaMercadoPago.Completo());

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
        using MultipartFormDataContent formulario = new() { { new StringContent("12a4"), "sufixoConta" } };

        using HttpResponseMessage resposta = await _api.Client.PostAsync(Rota(Guid.Empty), formulario);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "arquivo", "sufixoConta");
        await DeveEstarSemImportacaoAsync();
    }

    private async Task<HttpResponseMessage> ImportarAsync(Guid idUsuario, byte[] arquivo)
    {
        using ByteArrayContent conteudo = new(arquivo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("text/csv");

        using MultipartFormDataContent formulario = new()
        {
            { conteudo, "arquivo", "extrato.csv" },
            { new StringContent(ExtratoContaMercadoPago.SufixoConta), "sufixoConta" },
        };

        return await _api.Client.PostAsync(Rota(idUsuario), formulario);
    }

    private async Task<ImportarExtratoResponse> ImportarComSucessoAsync(Guid idUsuario, byte[] arquivo)
    {
        using HttpResponseMessage resposta = await ImportarAsync(idUsuario, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await resposta.Content.ReadFromJsonAsync<ImportarExtratoResponse>())!;
    }

    private static Uri Rota(Guid idUsuario) => new($"/api/usuarios/{idUsuario}/importacoes/extratos/{LayoutArquivoImportacao.MercadoPagoContaCsv.Value}", UriKind.Relative);

    /// <summary>A conta é cadastro, e não fruto da importação: a importação recusada não grava transação nem importação.</summary>
    private async Task DeveEstarSemImportacaoAsync()
    {
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().BeEmpty();
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().BeEmpty();
    }

    private Task ResolverContaAsync(Guid idUsuario, byte[] arquivo)
    {
        return _api.ResolverContaDoExtratoAsync(
            idUsuario,
            LayoutArquivoImportacao.MercadoPagoContaCsv,
            arquivo,
            ExtratoContaMercadoPago.SufixoConta);
    }

    /// <summary>Cadastra a conta do extrato e resolve os beneficiários, o que a importação pede.</summary>
    private async Task ResolverPendenciasAsync(Guid idUsuario, byte[] arquivo)
    {
        await ResolverContaAsync(idUsuario, arquivo);
        await ResolverBeneficiariosAsync(idUsuario, arquivo);
    }

    private Task ResolverBeneficiariosAsync(Guid idUsuario, byte[] arquivo)
    {
        return _api.ResolverBeneficiariosDoExtratoAsync(
            idUsuario,
            LayoutArquivoImportacao.MercadoPagoContaCsv,
            arquivo,
            ExtratoContaMercadoPago.SufixoConta);
    }
}
