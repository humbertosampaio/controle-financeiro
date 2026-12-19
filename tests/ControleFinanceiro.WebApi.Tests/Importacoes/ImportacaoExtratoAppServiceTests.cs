using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using System.ComponentModel.DataAnnotations;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// A importação do extrato pelo <see cref="ImportacaoExtratoAppService"/>, pela ponte <see cref="ImportacaoExtensions"/>,
/// com os beneficiários cadastrados pela API e o que foi gravado lido do banco.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class ImportacaoExtratoAppServiceTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ImportacaoExtratoAppServiceTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Importar_Quando_PrimeiroExtratoConta_Deve_GravarAsTransacoesEAImportacaoNaConta(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);

        Extrato completo = extrato.Completo();
        ContaBancaria conta = (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle().Subject;
        ImportacaoExtrato importacao = (await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoExtrato>())).Should().ContainSingle().Subject;
        importacao.IdConta.Should().Be(conta.Id);
        importacao.Periodo.Should().Be(completo.Periodo);
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Should()
            .HaveSameCount(completo.Lancamentos)
            .And.OnlyContain(t => t.IdConta == conta.Id && t.IdImportacao == importacao.Id);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_LancamentosIdenticosNoMesmoDia_Deve_GravarUmaTransacaoParaCadaSemDuplicarNaReimportacao(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        Extrato completo = extrato.Completo();

        await _api.ImportarExtratoComSucessoAsync(idUsuario, completo);

        (await _api.ObterTodosAsync(db => db.Transacoes))
            .Where(t => t.Descricao == extrato.TarifaRepetida.Descricao)
            .Should()
            .HaveSameCount(completo.Lancamentos.Where(l => l == extrato.TarifaRepetida));
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_ContaNaoCadastrada_Deve_CriarAContaEGravar(CadastrarUsuarioRequest cadastro, ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Extrato completo = extrato.Completo();

        ExtratoImportadoDto importado = await _api.ImportarExtratoComSucessoAsync(idUsuario, completo);

        importado.ContaCriada.Should().BeTrue();
        ContaBancaria conta = (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle().Subject;
        conta.Id.Should().Be(importado.IdConta);
        conta.IdUsuario.Value.Should().Be(idUsuario);
        conta.Banco.Should().Be(completo.Banco);
        conta.Tipo.Should().Be(completo.TipoConta);
        conta.Sufixo.Should().Be(completo.SufixoConta);
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Should()
            .HaveSameCount(completo.Lancamentos)
            .And.OnlyContain(t => t.IdConta == conta.Id);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_ContaJaExiste_Deve_UsarAContaSemCriarOutra(CadastrarUsuarioRequest cadastro, ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        ExtratoImportadoDto primeiro = await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);

        ExtratoImportadoDto seguinte = await _api.ImportarExtratoComSucessoAsync(idUsuario, extrato.Seguinte(diasSemImportacao: 1));

        seguinte.ContaCriada.Should().BeFalse();
        seguinte.IdConta.Should().Be(primeiro.IdConta);
        (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle();
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_ContaCadastradaComOutroTipo_Deve_FalharSemGravar(CadastrarUsuarioRequest cadastro, ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        TipoConta outroTipo = TipoConta.List.First(t => t != extrato.TipoConta);
        await _api.AdicionarContaAsync(idUsuario, new AdicionarContaRequest
        {
            Banco = extrato.Banco,
            Tipo = outroTipo,
            Sufixo = extrato.SufixoConta.ToString(),
        });

        Result<ExtratoImportadoDto, Erro> importacao = await _api.ImportarExtratoAsync(idUsuario, extrato.Completo());

        importacao.Should().Fail().Which.Should().BeOfType<ErroContaDeOutroTipo>()
            .Which.TipoExistente.Should().BeSameAs(outroTipo);
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_ContaCadastradaApenasPorOutroUsuario_Deve_CriarAContaDoUsuario(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutroUsuario,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(cadastroOutroUsuario);
        Guid idContaOutroUsuario = await _api.AdicionarContaAsync(idOutroUsuario, new AdicionarContaRequest
        {
            Banco = extrato.Banco,
            Tipo = extrato.TipoConta,
            Sufixo = extrato.SufixoConta.ToString(),
        });

        ExtratoImportadoDto importado = await _api.ImportarExtratoComSucessoAsync(idUsuario, extrato.Completo());

        importado.ContaCriada.Should().BeTrue();
        importado.IdConta.Value.Should().NotBe(idContaOutroUsuario);
        (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle(c => c.Id == importado.IdConta)
            .Which.IdUsuario.Value.Should().Be(idUsuario);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_PeriodoSobrepostoAoJaImportado_Deve_GravarApenasAsTransacoesNovas(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Extrato completo = extrato.Completo();
        await _api.ImportarExtratoComSucessoAsync(idUsuario, extrato.SemSaida());

        ExtratoImportadoDto importado = await _api.ImportarExtratoComSucessoAsync(idUsuario, completo);

        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        transacoes.Should().HaveSameCount(completo.Lancamentos);
        transacoes.Should().ContainSingle(t => t.IdImportacao == importado.IdImportacao)
            .Which.Descricao.Should().Be(extrato.Saida.Descricao);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_GravadaNoPeriodoQueOExtratoNaoTraz_Deve_AvisarASomaDoPeriodo(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);

        ExtratoImportadoDto importado = await _api.ImportarExtratoComSucessoAsync(idUsuario, extrato.SemSaidaNoMesmoPeriodo());

        importado.SomaPeriodo.Should().Fail();
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_NovaNoPeriodoJaImportado_Deve_FecharASomaDoPeriodo(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Extrato completo = extrato.Completo();
        await _api.ImportarExtratoComSucessoAsync(idUsuario, extrato.SemSaidaNoMesmoPeriodo());

        ExtratoImportadoDto importado = await _api.ImportarExtratoComSucessoAsync(idUsuario, completo);

        importado.SomaPeriodo.Should().Succeed();
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_BeneficiariosSemAlias_Deve_ContarOsTextosQueAsPendenciasListam(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Extrato completo = extrato.Completo();
        PendenciasExtratoDto pendencias = await _api.ListarPendenciasExtratoAsync(idUsuario, completo);

        ExtratoImportadoDto importado = await _api.ImportarExtratoComSucessoAsync(idUsuario, completo);

        importado.BeneficiariosSemAlias.Should().Be(pendencias.Beneficiarios.Count);
    }

    [Theory, ApiAutoData]
    public async Task Importar_Quando_DiasSemImportacaoDesdeAAnterior_Deve_AvisarOPeriodoNaoImportado(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        [Range(1, 30)] int diasSemImportacao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Extrato completo = extrato.Completo();
        await _api.ImportarExtratoComSucessoAsync(idUsuario, completo);

        ExtratoImportadoDto seguinte = await _api.ImportarExtratoComSucessoAsync(idUsuario, extrato.Seguinte(diasSemImportacao));

        DateOnly fimAnterior = completo.Periodo.Fim;
        seguinte.PeriodoNaoImportado.Should().HaveValue(Periodo.Criar(fimAnterior.AddDays(1), fimAnterior.AddDays(diasSemImportacao)).Value);
    }
}
