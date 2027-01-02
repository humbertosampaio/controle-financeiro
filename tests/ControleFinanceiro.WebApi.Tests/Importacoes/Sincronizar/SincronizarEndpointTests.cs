using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;
using ControleFinanceiro.WebApi.Endpoints.Contas.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Pluggy.SDK.Model;
using System.ComponentModel.DataAnnotations;
using System.Net;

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

    [Theory, ApiAutoData]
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

    [Theory, ApiAutoData]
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

    [Theory, ApiAutoData]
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

    [Theory, ApiAutoData]
    public async Task Post_Quando_LancamentosIdenticosNoMesmoDia_Deve_GravarUmaTransacaoParaCadaSemDuplicarNaRessincronizacao(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);
        Extrato completo = extrato.Completo();
        await _api.SincronizarComSucessoAsync(idUsuario, completo.Periodo);

        await _api.SincronizarComSucessoAsync(idUsuario, completo.Periodo);

        (await _api.ObterTodosAsync(db => db.Transacoes))
            .Where(t => t.Descricao == extrato.TarifaRepetida.Descricao)
            .Should()
            .HaveSameCount(completo.Lancamentos.Where(l => l == extrato.TarifaRepetida));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TitularidadeInformada_Deve_GravarATitularidadeEOBancoDaMesma(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        Contraparte contraparte)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato.ComSaidas(
            extrato.Saida.ComContraparte(contraparte),
            extrato.OutraSaida.ComContraparte(Contraparte.DeOutraTitularidade(contraparte.Texto))));

        await _api.SincronizarComSucessoAsync(idUsuario);

        List<Transacao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes);
        transacoes
            .Single(t => t.Descricao == extrato.Saida.Descricao)
            .Contraparte
            .Should()
            .Be(Contraparte.DeMesmaTitularidade(extrato.Saida.Descricao, contraparte.Ispb));
        transacoes
            .Single(t => t.Descricao == extrato.OutraSaida.Descricao)
            .Contraparte
            .Should()
            .Be(Contraparte.DeOutraTitularidade(extrato.OutraSaida.Descricao));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OperacaoDeInvestimento_Deve_GravarORendimentoEOCapital(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        LancamentoConta linhaCapital)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        LancamentoConta rendimento = extrato.Entrada.ComoEntradaInvestimento(OperacaoInvestimento.Rendimento);
        LancamentoConta capital = linhaCapital.SemCategoria().ComoEntradaInvestimento(OperacaoInvestimento.Capital);
        await _api.ResponderConexaoAsync(extrato.ComEntradas(rendimento, capital));

        await _api.SincronizarComSucessoAsync(idUsuario);

        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        transacoes.Single(t => t.Descricao == rendimento.Descricao).OperacaoInvestimento.Should().Be(OperacaoInvestimento.Rendimento);
        transacoes.Single(t => t.Descricao == capital.Descricao).OperacaoInvestimento.Should().Be(OperacaoInvestimento.Capital);
        transacoes.Single(t => t.Descricao == extrato.Saida.Descricao).OperacaoInvestimento.Should().Be(OperacaoInvestimento.NaoInformada);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ContaJaCadastrada_Deve_UsarAContaSemCriarOutra(CadastrarUsuarioRequest cadastro, ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idConta = await _api.AdicionarContaAsync(idUsuario, new AdicionarContaRequest
        {
            Banco = extrato.Banco,
            Tipo = extrato.TipoConta,
            Sufixo = extrato.SufixoConta.ToString(),
        });
        await _api.ResponderConexaoAsync(extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.Importacao importacao = corpo.Conexoes[0].Contas.Single().Importacao!;
        importacao.ContaCriada.Should().BeFalse();
        importacao.IdConta.Should().Be(idConta);
        (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ContaCadastradaApenasPorOutroUsuario_Deve_CriarAContaDoUsuario(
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
        await _api.ResponderConexaoAsync(extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.Importacao importacao = corpo.Conexoes[0].Contas.Single().Importacao!;
        importacao.ContaCriada.Should().BeTrue();
        importacao.IdConta.Should().NotBe(idContaOutroUsuario);
        (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle(c => c.Id == IdConta.From(importacao.IdConta))
            .Which.IdUsuario.Value.Should().Be(idUsuario);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_GravadaNoPeriodoQueAFonteNaoTrazMais_Deve_AvisarASomaDoPeriodo(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Periodo periodo = extrato.Completo().Periodo;
        await _api.ResponderConexaoAsync(extrato);
        await _api.SincronizarComSucessoAsync(idUsuario, periodo);
        await _api.PluggySimulada.ResetarAsync();
        await _api.ResponderConexaoAsync(extrato.SemSaidaNoMesmoPeriodo());

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario, periodo);

        corpo.Conexoes[0].Contas.Single().Importacao!.AvisoSomaPeriodo.Should().NotBeNull();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_NovaNoPeriodoJaSincronizado_Deve_FecharASomaDoPeriodo(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Periodo periodo = extrato.Completo().Periodo;
        await _api.ResponderConexaoAsync(extrato.SemSaidaNoMesmoPeriodo());
        await _api.SincronizarComSucessoAsync(idUsuario, periodo);
        await _api.PluggySimulada.ResetarAsync();
        await _api.ResponderConexaoAsync(extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario, periodo);

        corpo.Conexoes[0].Contas.Single().Importacao!.AvisoSomaPeriodo.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DiasSemImportacaoDesdeAAnterior_Deve_AvisarOPeriodoNaoImportado(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        [Range(1, 30)] int diasSemImportacao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Extrato completo = extrato.Completo();
        Extrato seguinte = extrato.Seguinte(diasSemImportacao);
        await _api.ResponderConexaoAsync(extrato);
        await _api.SincronizarComSucessoAsync(idUsuario, completo.Periodo);
        _api.Relogio.Advance(TimeSpan.FromDays(seguinte.Periodo.Fim.DayNumber - Hoje().DayNumber));
        await _api.PluggySimulada.ResetarAsync();
        await _api.ResponderConexaoAsync(seguinte);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario, seguinte.Periodo);

        DateOnly fimAnterior = completo.Periodo.Fim;
        corpo.Conexoes[0].Contas.Single().Importacao!.PeriodoNaoImportado.Should()
            .Be(new SincronizarResponse.Periodo(fimAnterior.AddDays(1), fimAnterior.AddDays(diasSemImportacao)));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_BeneficiariosSemAlias_Deve_ContarOsTextosQueAsPendenciasListam(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        ListarPendenciasBeneficiarioResponse pendencias = await _api.ListarPendenciasBeneficiarioAsync(idUsuario);
        corpo.Conexoes[0].Contas.Single().Importacao!.BeneficiariosSemAlias.Should().Be(pendencias.Pendencias.Count);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutrosTextosJaSaoAlias_Deve_ContarApenasOTextoSemAlias(CadastrarUsuarioRequest cadastro, ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
        {
            Itens = new[] { extrato.OutraSaida, extrato.TarifaRepetida }
                .Select(l => new ItemBeneficiarioDto { Alias = l.Descricao, Nome = l.Descricao })
                .ToArray(),
        });
        await _api.ResponderConexaoAsync(extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        corpo.Conexoes[0].Contas.Single().Importacao!.BeneficiariosSemAlias.Should().Be(1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ConsentimentoVenceEmTrintaDias_Deve_AvisarDoVencimentoEGravarAConta(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DateOnly vencimento = Hoje().AddDays(30);
        EstadoConexaoDeTeste consentimentoVencendo = EstadoConexaoDeTeste.Atualizada with { ConsentimentoVenceEm = vencimento };
        await _api.ResponderConexaoAsync(consentimentoVencendo, extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.Conexao conexao = corpo.Conexoes[0];
        conexao.Falha.Should().BeNull();
        conexao.Avisos.Should().ContainSingle()
            .Which.Should().StartWith("O consentimento da conexão").And.Contain($"{vencimento:dd/MM/yyyy}");
        conexao.Contas.Single().Importacao!.Novas.Should().Be(extrato.Completo().Lancamentos.Count);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ConsentimentoVenceDepoisDeTrintaDias_Deve_SincronizarSemAviso(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        EstadoConexaoDeTeste consentimentoDistante = EstadoConexaoDeTeste.Atualizada with { ConsentimentoVenceEm = Hoje().AddDays(31) };
        await _api.ResponderConexaoAsync(consentimentoDistante, extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        corpo.Conexoes.Should().OnlyContain(c => c.Falha == null && c.Avisos.Count == 0);
    }

    [Theory]
    [InlineApiAutoData(ItemStatus.OUTDATED, EstadoConexaoDeTeste.ExecucaoSucesso)]
    [InlineApiAutoData(ItemStatus.UPDATED, "PARTIAL_SUCCESS")]
    public async Task Post_Quando_UltimaAtualizacaoIncompleta_Deve_AvisarDaAtualizacaoEGravarAConta(
        ItemStatus status,
        string execucao,
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(new EstadoConexaoDeTeste(status, execucao, ConsentimentoVenceEm: null), extrato);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.Conexao conexao = corpo.Conexoes[0];
        conexao.Falha.Should().BeNull();
        conexao.Avisos.Should().ContainSingle().Which.Should().Contain("atualização da conexão");
        conexao.Contas.Single().Importacao!.Novas.Should().Be(extrato.Completo().Lancamentos.Count);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AutorizacaoExpirada_Deve_ResponderAFalhaSemLerAsContasDelaEGravarAOutraConexao(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste expirado,
        ExtratoDeTeste gravado)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        EstadoConexaoDeTeste autorizacaoExpirada = EstadoConexaoDeTeste.Atualizada with { Status = ItemStatus.LOGIN_ERROR };
        (Guid contaExpirada, _) = await _api.ResponderDuasConexoesAsync(autorizacaoExpirada, expirado, gravado);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.Conexao conexaoExpirada = corpo.Conexoes[0];
        conexaoExpirada.Falha.Should().StartWith("A autorização da conexão");
        conexaoExpirada.Contas.Should().BeEmpty();
        (await _api.ListarPeriodosPedidosAsync(contaExpirada)).Should().BeEmpty();
        SincronizarResponse.Importacao importacao = corpo.Conexoes[1].Contas.Should().ContainSingle().Subject.Importacao!;
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Should()
            .HaveSameCount(gravado.Completo().Lancamentos)
            .And.OnlyContain(t => t.IdConta == IdConta.From(importacao.IdConta));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ContaCadastradaComOutroTipo_Deve_RecusarApenasElaEGravarAOutra(
        CadastrarUsuarioRequest cadastro,
        [Frozen] Banco banco,
        ExtratoDeTeste recusado,
        ExtratoDeTeste gravado)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idContaOutroTipo = await _api.AdicionarContaAsync(idUsuario, new AdicionarContaRequest
        {
            Banco = banco,
            Tipo = TipoConta.List.First(t => t != recusado.TipoConta),
            Sufixo = recusado.SufixoConta.ToString(),
        });
        IReadOnlyList<Guid> idsContas = await _api.ResponderConexaoAsync(recusado, gravado);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        IReadOnlyList<SincronizarResponse.Conta> contas = corpo.Conexoes[0].Contas;
        contas[0].Should().BeEquivalentTo(new { Importacao = (object?)null, Recusa = new { Codigo = "Contas.DeOutroTipo" } });
        SincronizarResponse.Importacao importacao = contas[1].Importacao!;
        importacao.Novas.Should().Be(gravado.Completo().Lancamentos.Count);
        (await _api.ListarPeriodosPedidosAsync(idsContas[0])).Should().BeEmpty();
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().ContainSingle()
            .Which.Id.Should().Be(IdImportacao.From(importacao.IdImportacao));
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Should()
            .HaveSameCount(gravado.Completo().Lancamentos)
            .And.OnlyContain(t => t.IdConta == IdConta.From(importacao.IdConta) && t.IdConta != IdConta.From(idContaOutroTipo));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacoesDeUmaContaFalham_Deve_RecusarApenasElaComoIndisponivelDepoisDasRepeticoes(
        CadastrarUsuarioRequest cadastro,
        [Frozen] Banco banco,
        ExtratoDeTeste recusado,
        ExtratoDeTeste gravado)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        IReadOnlyList<Guid> idsContas = await _api.ResponderConexaoAsync(recusado, gravado);
        await _api.ResponderTransacoesComFalhaAsync(idsContas[0], HttpStatusCode.InternalServerError);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        IReadOnlyList<SincronizarResponse.Conta> contas = corpo.Conexoes[0].Contas;
        corpo.Conexoes[0].Banco.Should().Be(banco);
        contas[0].Should().BeEquivalentTo(new
        {
            Importacao = (object?)null,
            Recusa = new
            {
                Codigo = "Indisponivel",
                Mensagem = "A Pluggy está indisponível ou recusou o pedido por excesso de chamadas: tente de novo mais tarde.",
            },
        });
        int primeiraEAsTresRepeticoes = 4;
        (await _api.ListarPeriodosPedidosAsync(idsContas[0])).Should().HaveCount(primeiraEAsTresRepeticoes);
        SincronizarResponse.Importacao importacao = contas[1].Importacao!;
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Should()
            .HaveSameCount(gravado.Completo().Lancamentos)
            .And.OnlyContain(t => t.IdConta == IdConta.From(importacao.IdConta));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PeriodoEscolhidoDesdeAMenorData_Deve_PedirOPeriodoEscolhidoEmCadaContaTambemNaJaImportada(
        CadastrarUsuarioRequest cadastro,
        [Frozen] Banco banco,
        ExtratoDeTeste jaImportado,
        ExtratoDeTeste novo)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(jaImportado);
        await _api.SincronizarComSucessoAsync(idUsuario);
        await _api.PluggySimulada.ResetarAsync();
        IReadOnlyList<Guid> idsContas = await _api.ResponderConexaoAsync(jaImportado, novo);
        DateOnly fimExtratos = jaImportado.Completo().Periodo.Unir(novo.Completo().Periodo).Fim;
        Periodo escolhido = Periodo.Criar(DateOnly.MinValue, fimExtratos).Value;

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario, escolhido);

        corpo.Conexoes[0].Banco.Should().Be(banco);
        corpo.Conexoes[0].Contas.Should().HaveCount(idsContas.Count).And.OnlyContain(c => c.Recusa == null);
        Periodo escolhidoComUmDiaDepois = escolhido.Ampliado(diasAntes: 0, diasDepois: 1);
        (await _api.ListarPeriodosPedidosAsync(idsContas[0])).Should().NotBeEmpty().And.OnlyContain(p => p == escolhidoComUmDiaDepois);
        (await _api.ListarPeriodosPedidosAsync(idsContas[1])).Should().NotBeEmpty().And.OnlyContain(p => p == escolhidoComUmDiaDepois);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PeriodoEscolhidoTerminaDepoisDeHoje_Deve_RetornarErroNoFimSemChamarAPluggy(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);
        DateOnly amanha = Hoje().AddDays(1);

        using HttpResponseMessage resposta = await _api.SincronizarAsync(idUsuario, Hoje(), amanha);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("fim");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("O período precisa terminar até hoje.");
        (await _api.ContarRequisicoesPluggyAsync()).Should().Be(0);
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory]
    [InlineApiAutoData(FalhaListagem.AutenticacaoRecusada, HttpStatusCode.BadGateway)]
    [InlineApiAutoData(FalhaListagem.ConexaoInexistente, HttpStatusCode.BadGateway)]
    [InlineApiAutoData(FalhaListagem.ConectorDesconhecido, HttpStatusCode.BadGateway)]
    [InlineApiAutoData(FalhaListagem.PluggyIndisponivel, HttpStatusCode.ServiceUnavailable)]
    public async Task Post_Quando_ListagemConexoesFalha_Deve_ResponderOStatusDaFalhaSemGravar(
        FalhaListagem falha,
        HttpStatusCode esperado,
        CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ResponderAsync(falha);

        using HttpResponseMessage resposta = await _api.SincronizarAsync(idUsuario);

        resposta.StatusCode.Should().Be(esperado);
        await _api.DeveEstarSemImportacaoAsync();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ApenasInicio_Deve_RetornarErroNoFim(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.SincronizarAsync(idUsuario, Hoje(), fim: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("fim");
    }

    /// <summary>A resposta da Pluggy simulada que faz a listagem das conexões falhar.</summary>
    public enum FalhaListagem
    {
        /// <summary>O <c>/auth</c> responde 401, com as conexões respondidas: só a autenticação falha.</summary>
        AutenticacaoRecusada,

        /// <summary>O item da primeira conexão responde 404.</summary>
        ConexaoInexistente,

        /// <summary>O item da primeira conexão é de um banco que o app não conhece.</summary>
        ConectorDesconhecido,

        /// <summary>O item da primeira conexão responde 503, também nas repetições.</summary>
        PluggyIndisponivel,
    }

    private Task ResponderAsync(FalhaListagem falha)
    {
        return falha switch
        {
            FalhaListagem.AutenticacaoRecusada => ResponderAutenticacaoRecusadaAsync(),
            FalhaListagem.ConexaoInexistente => _api.ResponderPrimeiraConexaoComFalhaAsync(HttpStatusCode.NotFound),
            FalhaListagem.ConectorDesconhecido => _api.ResponderPrimeiraConexaoComConectorDesconhecidoAsync(),
            FalhaListagem.PluggyIndisponivel => _api.ResponderPrimeiraConexaoComFalhaAsync(HttpStatusCode.ServiceUnavailable),
            _ => throw new ArgumentOutOfRangeException(nameof(falha), falha, message: null),
        };
    }

    private async Task ResponderAutenticacaoRecusadaAsync()
    {
        await _api.ResponderConexoesSemContasAsync(Banco.C6);
        await _api.ResponderAutenticacaoComFalhaAsync(HttpStatusCode.Unauthorized);
    }

    private DateOnly Hoje() => DateOnly.FromDateTime(_api.Relogio.GetLocalNow().DateTime);
}
