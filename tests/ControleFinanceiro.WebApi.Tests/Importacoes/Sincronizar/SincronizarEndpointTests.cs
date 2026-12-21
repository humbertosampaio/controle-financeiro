using AutoFixture.Kernel;
using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.Sincronizar;

/// <summary>
/// A sincronização do extrato das contas pela API, com a Pluggy simulada respondendo as conexões configuradas e o
/// relógio da API no dia dos lançamentos de teste.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class SincronizarEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public SincronizarEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, SincronizacaoAutoData]
    public async Task Post_Quando_PrimeiraSincronizacao_Deve_CriarAContaEGravarOsDozeMesesAteHoje(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        IReadOnlyList<Guid> idsContas = await _api.ResponderConexaoAsync(extrato);
        DateOnly hoje = Hoje();

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        Extrato completo = extrato.Completo();
        SincronizarResponse.Importacao importacao = corpo.Conexoes[0].Contas.Should().ContainSingle().Subject.Importacao!;
        importacao.ContaCriada.Should().BeTrue();
        importacao.Novas.Should().Be(completo.Lancamentos.Count);
        corpo.Conexoes[1].Contas.Should().BeEmpty();
        Periodo historicoComUmDiaACadaLado = Periodo.Criar(hoje.AddMonths(-12).AddDays(-1), hoje.AddDays(1)).Value;
        (await _api.ListarPeriodosPedidosAsync(idsContas[0])).Should().NotBeEmpty().And.OnlyContain(p => p == historicoComUmDiaACadaLado);
        ContaBancaria conta = (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle().Subject;
        conta.Id.Should().Be(IdConta.From(importacao.IdConta));
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Should()
            .HaveSameCount(completo.Lancamentos)
            .And.OnlyContain(t => t.IdConta == conta.Id && t.IdImportacao == IdImportacao.From(importacao.IdImportacao));
    }

    [Theory, SincronizacaoAutoData]
    public async Task Post_Quando_SegundaSincronizacao_Deve_RelerDesdeSeteDiasAntesDoFimEGravarApenasAsNovas(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);
        await _api.SincronizarComSucessoAsync(idUsuario);
        DateOnly fimPrimeira = extrato.Completo().Periodo.Fim;
        _api.Relogio.Advance(TimeSpan.FromDays(1));
        Extrato releitura = extrato.ComSeguinte(diasSemImportacao: 0);
        await _api.PluggySimulada.ResetarAsync();
        IReadOnlyList<Guid> idsContas = await _api.ResponderConexaoAsync(releitura);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.Importacao importacao = corpo.Conexoes[0].Contas.Single().Importacao!;
        int jaImportadas = extrato.Completo().Lancamentos.Count;
        importacao.Should().BeEquivalentTo(new
        {
            ContaCriada = false,
            Lidas = releitura.Lancamentos.Count,
            Novas = releitura.Lancamentos.Count - jaImportadas,
            JaExistentes = jaImportadas,
        });
        Periodo releituraComUmDiaACadaLado = Periodo.Criar(fimPrimeira.AddDays(-7).AddDays(-1), Hoje().AddDays(1)).Value;
        (await _api.ListarPeriodosPedidosAsync(idsContas[0])).Should().OnlyContain(p => p == releituraComUmDiaACadaLado);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(releitura.Lancamentos);
    }

    [Theory, SincronizacaoAutoData]
    public async Task Post_Quando_ContaSemLancamentosNoPeriodo_Deve_RegistrarAImportacaoSemLidas(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato.Vazio());

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        corpo.Conexoes[0].Contas.Single().Importacao!.Lidas.Should().Be(0);
        (await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoExtrato>())).Should().ContainSingle()
            .Which.Lidas.Should().Be(0);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().BeEmpty();
    }

    private DateOnly Hoje() => DateOnly.FromDateTime(_api.Relogio.GetLocalNow().DateTime);

    /// <summary>Só os tipos de conta que a Pluggy informa: corrente e poupança.</summary>
    private sealed class SincronizacaoAutoDataAttribute : AutoDataAttribute
    {
        public SincronizacaoAutoDataAttribute()
            : base(() =>
            {
                ApiFixture fixture = ApiFixture.Create();
                fixture.Customizations.Insert(index: 0, new ElementsBuilder<TipoConta>(TipoConta.ContaCorrente, TipoConta.ContaPoupanca));
                return fixture;
            })
        {
        }
    }
}
