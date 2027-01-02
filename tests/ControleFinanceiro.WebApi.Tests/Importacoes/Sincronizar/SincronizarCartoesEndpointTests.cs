using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Pluggy.SDK.Model;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.Sincronizar;

/// <summary>
/// A sincronização das faturas fechadas dos cartões pela API, com a Pluggy simulada trazendo o cartão na segunda conexão
/// e a primeira sem contas, e os beneficiários da fatura cadastrados antes, para as compras ganharem despesa.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class SincronizarCartoesEndpointTests : IAsyncLifetime
{
    /// <summary>Quanto o total cobrado passa da soma dos lançamentos, na fatura que não fecha.</summary>
    private const decimal ValorFaltante = 20m;

    private readonly ApiComPostgresFixture _api;

    public SincronizarCartoesEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrimeiraSincronizacaoCartao_Deve_PedirOsDozeMesesAteHojeEAsFaturasUmaVez(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa());
        DateOnly hoje = Hoje();

        await _api.SincronizarComSucessoAsync(idUsuario);

        Periodo historicoComUmDiaACadaLado = Periodo.Criar(hoje.AddMonths(-12).AddDays(-1), hoje.AddDays(1)).Value;
        (await _api.ListarPeriodosPedidosAsync(idCartaoPluggy)).Should().NotBeEmpty().And.OnlyContain(p => p == historicoComUmDiaACadaLado);
        (await _api.ContarPedidosFaturasAsync(idCartaoPluggy)).Should().Be(1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrimeiraSincronizacaoCartao_Deve_CriarOsCartoesComOPapelDaFonteEOCicloDasFaturas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa());

        await _api.SincronizarComSucessoAsync(idUsuario);

        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Select(c => c.Sufixo).Should().BeEquivalentTo([fatura.SufixoFisico, fatura.SufixoVirtual]);
        cartoes.Should().OnlyContain(c =>
            c.CicloFatura == CicloFatura.Criar((DiaVencimentoCartao)fatura.Vencimento.Value.Day, (DiaFechamentoCartao)fatura.Fechamento.Day)
            && c.OrigemCicloFatura == OrigemCicloFatura.OpenFinance
            && c.OrigemPapel == OrigemPapelCartao.OpenFinance);
        cartoes.Single(c => c.Sufixo == fatura.SufixoFisico).Papel.Should().Be(PapelCartao.Principal);
        cartoes.Single(c => c.Sufixo == fatura.SufixoVirtual).Papel.Should().Be(PapelCartao.Adicional);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrimeiraSincronizacaoCartao_Deve_GravarAFaturaComAsDespesasAdiadasEParceladas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.FaturasCartao faturas = corpo.Conexoes[1].Cartoes.Should().ContainSingle().Subject.Faturas!;
        faturas.JaImportadas.Should().Be(0);
        SincronizarResponse.Fatura gravada = faturas.Novas.Should().ContainSingle().Subject;
        gravada.Vencimento.Should().Be(fatura.Vencimento);
        gravada.Importacao!.Cartoes.Should().HaveCount(FaturaDeTeste.QuantidadeCartoes);
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>())).Should().HaveSameCount(completa.Lancamentos);
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().HaveSameCount(fatura.ComprasAVista);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        parcelada.Parcelas.Select(p => p.NumeroParcela).Should().Equal(Enumerable.Range(start: 1, count: fatura.Parcela.Total));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SegundaSincronizacaoComFaturaNova_Deve_ContarAsJaImportadasEGravarApenasANova(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);
        await _api.SincronizarComSucessoAsync(idUsuario);
        FaturaOpenFinance seguinte = fatura.NaFaturaSeguinte();
        await _api.PluggySimulada.ResetarAsync();
        await _api.ResponderApenasCartaoAsync(idCartaoPluggy, fatura.Banco, completa, seguinte);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.FaturasCartao faturas = corpo.Conexoes[1].Cartoes.Single().Faturas!;
        faturas.JaImportadas.Should().Be(1);
        faturas.Novas.Should().ContainSingle().Which.Importacao.Should().NotBeNull();
        faturas.Novas[0].Vencimento.Should().Be(seguinte.Vencimento);
        List<ImportacaoFatura> importacoes = await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>());
        importacoes.Should().HaveCount(2 * FaturaDeTeste.QuantidadeCartoes);
        importacoes.GroupBy(i => (i.IdCartao, i.Vencimento)).Should().OnlyContain(g => g.Count() == 1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaGravada_Deve_DeixarUmaMensagemFaturaImportadaPorCartaoNoOutbox(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa());

        await _api.SincronizarComSucessoAsync(idUsuario);

        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "fatura-cartao-importada"));
        mensagens.Should().HaveCount(FaturaDeTeste.QuantidadeCartoes);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturasDoCartaoFalham_Deve_RecusarApenasOCartaoComoIndisponivelEGravarAConta(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);
        await _api.ResponderCartaoAsync(SincronizacaoExtensions.CriarCartaoOpenFinance(idCartaoPluggy, fatura.Banco, completa), completa);
        await _api.ResponderFaturasComFalhaAsync(idCartaoPluggy, HttpStatusCode.InternalServerError);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        corpo.Conexoes[1].Cartoes.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Faturas = (object?)null,
            Recusa = new
            {
                Codigo = "Indisponivel",
                Mensagem = "A Pluggy está indisponível ou recusou o pedido por excesso de chamadas: tente de novo mais tarde.",
            },
        });
        int primeiraEAsTresRepeticoes = 4;
        (await _api.ContarPedidosFaturasAsync(idCartaoPluggy)).Should().Be(primeiraEAsTresRepeticoes);
        corpo.Conexoes[0].Contas.Should().ContainSingle().Which.Importacao.Should().NotBeNull();
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Should().HaveSameCount(extrato.Completo().Lancamentos);
        (await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>())).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DuasFaturasNoMesmoMesComVencimentosDiferentes_Deve_RecusarASegundaEGravarAPrimeira(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa(), fatura.ComVencimentoEmpurrado());

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        IReadOnlyList<SincronizarResponse.Fatura> novas = corpo.Conexoes[1].Cartoes.Single().Faturas!.Novas;
        novas.Select(f => f.Vencimento).Should().Equal(fatura.Vencimento, fatura.VencimentoEmpurrado);
        novas[0].Importacao.Should().NotBeNull();
        novas[1].Should().BeEquivalentTo(new { Importacao = (object?)null, Recusa = new { Codigo = "Importacoes.FaturaJaImportadaComOutroVencimento" } });
        (await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>())).Should()
            .HaveCount(FaturaDeTeste.QuantidadeCartoes)
            .And.OnlyContain(i => i.Vencimento == fatura.Vencimento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaRecusadaTrocaOPrincipalPorUmCartaoNovo_Deve_ManterOPrincipalAoGravarOutroCartao(
        CadastrarUsuarioRequest cadastro,
        [Frozen] Banco banco,
        FaturaDeTeste fatura,
        FaturaDeTeste faturaOutroCartao,
        SufixoCartao sufixoPrincipalNovo,
        Guid idCartaoPluggy,
        Guid idOutroCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);
        await _api.SincronizarComSucessoAsync(idUsuario);
        CartaoOpenFinance comPrincipalNovo = CartaoOpenFinance.Criar(
            banco,
            (ReferenciaOpenFinance)idCartaoPluggy.ToString(),
            sufixoPrincipalNovo,
            sufixosAdicionais: [fatura.SufixoVirtual]);
        FaturaOpenFinance outroCartao = faturaOutroCartao.SemPagamentoFaturaAnterior();
        CartaoOpenFinance outroCartaoSemPrincipal = CartaoOpenFinance.Criar(
            banco,
            (ReferenciaOpenFinance)idOutroCartaoPluggy.ToString(),
            sufixoPrincipal: null,
            sufixosAdicionais: outroCartao.Sufixos);
        await _api.PluggySimulada.ResetarAsync();
        await _api.ResponderConexoesSemContasAsync(banco);
        await _api.ResponderCartoesAsync((comPrincipalNovo, [completa, fatura.ComVencimentoEmpurrado()]), (outroCartaoSemPrincipal, [outroCartao]));

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        IReadOnlyList<SincronizarResponse.Cartao> cartoesSincronizados = corpo.Conexoes[1].Cartoes;
        cartoesSincronizados[0].Faturas!.Novas.Should().ContainSingle().Which.Recusa!.Codigo.Should().Be("Importacoes.FaturaJaImportadaComOutroVencimento");
        cartoesSincronizados[1].Faturas!.Novas.Should().ContainSingle().Which.Importacao.Should().NotBeNull();
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Should().ContainSingle(c => c.Papel == PapelCartao.Principal).Which.Sufixo.Should().Be(fatura.SufixoFisico);
        cartoes.Should().NotContain(c => c.Sufixo == sufixoPrincipalNovo);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaComPagamentoAnteriorSemPrincipalNaFonteNemNoCadastro_Deve_RecusarAFatura(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa);
        CartaoOpenFinance semPrincipal = CartaoOpenFinance.Criar(
            fatura.Banco,
            (ReferenciaOpenFinance)idCartaoPluggy.ToString(),
            sufixoPrincipal: null,
            sufixosAdicionais: completa.Sufixos);
        await _api.ResponderConexoesSemContasAsync(fatura.Banco);
        await _api.ResponderCartaoAsync(semPrincipal, completa);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        corpo.Conexoes[1].Cartoes.Single().Faturas!.Novas.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Importacao = (object?)null,
            Recusa = new { Codigo = "Cartoes.PrincipalNaoDefinido" },
        });
        (await _api.ObterTodosAsync(db => db.Importacoes)).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AutorizacaoExpirada_Deve_ResponderAFalhaSemLerOsCartoesDela(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        EstadoConexaoDeTeste autorizacaoExpirada = EstadoConexaoDeTeste.Atualizada with { Status = ItemStatus.LOGIN_ERROR };
        await _api.ResponderConexoesSemContasAsync(fatura.Banco);
        await _api.ResponderCartaoAsync(SincronizacaoExtensions.CriarCartaoOpenFinance(idCartaoPluggy, fatura.Banco, completa), autorizacaoExpirada, completa);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.Conexao conexaoExpirada = corpo.Conexoes[1];
        conexaoExpirada.Falha.Should().StartWith("A autorização da conexão");
        conexaoExpirada.Cartoes.Should().BeEmpty();
        (await _api.ListarPeriodosPedidosAsync(idCartaoPluggy)).Should().BeEmpty();
        (await _api.ContarPedidosFaturasAsync(idCartaoPluggy)).Should().Be(0);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PeriodoEscolhido_Deve_PedirOPeriodoEscolhidoEGravarAFaturaDele(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa());
        Periodo escolhido = Periodo.Criar(fatura.MesVencimento.Anterior().Inicio, fatura.Vencimento).Value;

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario, escolhido);

        SincronizarResponse.FaturasCartao faturas = corpo.Conexoes[1].Cartoes.Single().Faturas!;
        faturas.Periodo.Should().Be(new SincronizarResponse.Periodo(escolhido.Inicio, escolhido.Fim));
        faturas.Novas.Should().ContainSingle().Which.Importacao.Should().NotBeNull();
        Periodo escolhidoComUmDiaACadaLado = escolhido.Ampliado(diasAntes: 1, diasDepois: 1);
        (await _api.ListarPeriodosPedidosAsync(idCartaoPluggy)).Should().NotBeEmpty().And.OnlyContain(p => p == escolhidoComUmDiaACadaLado);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrincipalSemComprasNaFatura_Deve_GravarAImportacaoDeleApenasComOPagamentoAnterior(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance apenasVirtual = fatura.ApenasLancamentosFinal(fatura.SufixoVirtual);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, apenasVirtual);
        await _api.ResponderConexoesSemContasAsync(fatura.Banco);
        await _api.ResponderCartaoAsync(SincronizacaoExtensions.CriarCartaoOpenFinance(idCartaoPluggy, fatura.Banco, fatura.Completa()), apenasVirtual);

        await _api.SincronizarComSucessoAsync(idUsuario);

        Cartao principal = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.EhPrincipal);
        principal.Sufixo.Should().Be(fatura.SufixoFisico);
        ImportacaoFatura importacaoPrincipal = (await _api.ObterTodosAsync(db => db.Importacoes.OfType<ImportacaoFatura>()))
            .Should().ContainSingle(i => i.IdCartao == principal.Id).Subject;
        importacaoPrincipal.Lidas.Should().Be(0);
        importacaoPrincipal.PagamentosAnteriores.Should().Equal(fatura.PagamentoFaturaAnterior);
        (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>())).Should().NotContain(t => t.IdCartao == principal.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaSemPagamentoAnterior_Deve_AvisarEGravar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance semPagamento = fatura.SemPagamentoFaturaAnterior();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, semPagamento);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        ObterImportacaoUnica(corpo).AvisoPagamentoFaturaAnterior.Should().Be(
            "A fatura não traz o pagamento da fatura anterior: se não é a primeira fatura do cartão, confira se a fonte mudou a forma do lançamento.");
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(semPagamento.Lancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaNovaNaoSomaOTotalCobrado_Deve_GravarEAvisarQuantoFalta(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        DateOnly vencimento = fatura.Vencimento;
        Reais totalCobrado = fatura.TotalLancamentos + ValorFaltante;
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.CompletaComTotal(totalCobrado));

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.FaturasCartao faturas = corpo.Conexoes[1].Cartoes.Single().Faturas!;
        faturas.Novas.Should().ContainSingle().Which.Importacao.Should().NotBeNull();
        faturas.Avisos.Should().Equal(
            $"A fatura que vence em {vencimento:dd'/'MM'/'yyyy} não fecha com o total de {totalCobrado} cobrado pelo banco: faltam R$ 20,00 nos lançamentos gravados.");
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(fatura.Completa().Lancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaJaImportadaNaoSomaOTotalCobrado_Deve_RepetirOAviso(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Reais totalCobrado = fatura.TotalLancamentos + ValorFaltante;
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.CompletaComTotal(totalCobrado));
        SincronizarResponse primeira = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse segunda = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.FaturasCartao faturas = segunda.Conexoes[1].Cartoes.Single().Faturas!;
        faturas.JaImportadas.Should().Be(1);
        faturas.Novas.Should().BeEmpty();
        string avisoPrimeira = primeira.Conexoes[1].Cartoes.Single().Faturas!.Avisos.Single();
        faturas.Avisos.Should().Equal(avisoPrimeira);
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(fatura.Completa().Lancamentos);
    }

    // As duas faturas vencem em meses diferentes: a que fecha só não ganha aviso se o gravado dos dois meses for lido.
    [Theory, ApiAutoData]
    public async Task Post_Quando_ApenasUmaDasFaturasNaoSomaOTotalCobrado_Deve_AvisarApenasDela(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        DateOnly vencimento = fatura.Vencimento;
        Reais totalCobrado = fatura.TotalLancamentos + ValorFaltante;
        Guid idUsuario = await CadastrarEResponderCartaoAsync(
            cadastro,
            idCartaoPluggy,
            fatura.CompletaComTotal(totalCobrado),
            fatura.NaFaturaSeguinteComTotal());

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.FaturasCartao faturas = corpo.Conexoes[1].Cartoes.Single().Faturas!;
        faturas.Novas.Should().HaveCount(2).And.OnlyContain(f => f.Importacao != null);
        faturas.Avisos.Should().Equal(
            $"A fatura que vence em {vencimento:dd'/'MM'/'yyyy} não fecha com o total de {totalCobrado} cobrado pelo banco: faltam R$ 20,00 nos lançamentos gravados.");
        // Da fatura seguinte só se grava a parcela: os outros lançamentos já vieram na primeira.
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveCount(fatura.Completa().Lancamentos.Count + 1);
    }

    // A fatura tem dois finais, um estorno e o pagamento da anterior: os dois primeiros entram na soma, e o último, não.
    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaSomaOTotalCobrado_Deve_GravarSemAviso(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.CompletaComTotal(fatura.TotalLancamentos));

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        SincronizarResponse.FaturasCartao faturas = corpo.Conexoes[1].Cartoes.Single().Faturas!;
        faturas.Novas.Should().ContainSingle().Which.Importacao.Should().NotBeNull();
        faturas.Avisos.Should().BeEmpty();
        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(fatura.Completa().Lancamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CartaoCadastradoComOutroDiaVencimento_Deve_AvisarDoCicloSemMudarOVencimentoCadastrado(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        AdicionarCartaoRequest cartao,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa());
        // O dia seguinte ao do vencimento da fatura, ou o primeiro quando ela vence no último dia cadastrável: nos dois, o
        // vencimento fica fora da tolerância do ciclo do cartão, que só aceita a fatura que vence no dia dele ou depois.
        DiaVencimentoCartao diaForaCiclo = (DiaVencimentoCartao)(fatura.Vencimento.Value.Day % DiaVencimentoCartao.Maximo + 1);
        Guid idCartao = await _api.AdicionarCartaoAsync(
            idUsuario,
            cartao with { Banco = fatura.Banco, Sufixo = fatura.SufixoFisico, DiaVencimento = diaForaCiclo, Papel = PapelCartao.Principal });

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        ObterImportacaoUnica(corpo).AvisoVencimentoCicloCartoes.Should().Be(
            "O vencimento da fatura não fecha com o dia de vencimento cadastrado no cartão: confira a data do vencimento e o ciclo do cartão.");
        (await _api.ObterTodosAsync(db => db.Cartoes))
            .Single(c => c.Id == IdCartao.From(idCartao))
            .CicloFatura.DiaVencimento.Should().Be(diaForaCiclo);
    }

    // A troca passa pela EX_cartoes_principal_banco, verificada no fim da transação: o novo principal e o anterior são
    // gravados no mesmo commit da importação. A fatura já importada é pulada, então a troca vem com a fatura seguinte.
    [Theory, ApiAutoData]
    public async Task Post_Quando_PrincipalDaFonteMuda_Deve_GravarOAnteriorComoSubstituido(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);
        await _api.SincronizarComSucessoAsync(idUsuario);
        CartaoOpenFinance comVirtualPrincipal = CartaoOpenFinance.Criar(
            fatura.Banco,
            (ReferenciaOpenFinance)idCartaoPluggy.ToString(),
            fatura.SufixoVirtual,
            sufixosAdicionais: []);
        await _api.PluggySimulada.ResetarAsync();
        await _api.ResponderConexoesSemContasAsync(fatura.Banco);
        await _api.ResponderCartaoAsync(comVirtualPrincipal, completa, fatura.NaFaturaSeguinte());

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        corpo.Conexoes[1].Cartoes.Single().Faturas!.Novas.Should().ContainSingle().Which.Importacao.Should().NotBeNull();
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Single(c => c.Sufixo == fatura.SufixoFisico).Papel.Should().Be(PapelCartao.Substituido);
        cartoes.Single(c => c.Sufixo == fatura.SufixoVirtual).Papel.Should().Be(PapelCartao.Principal);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_BeneficiariosSemAlias_Deve_GravarAsTransacoesSemDespesaEContarOsTextosPendentes(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderApenasCartaoAsync(idCartaoPluggy, fatura.Banco, completa);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        (await _api.ObterTodosAsync(db => db.Transacoes)).Should().HaveSameCount(completa.Lancamentos);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
        ListarPendenciasBeneficiarioResponse pendencias = await _api.ListarPendenciasBeneficiarioAsync(idUsuario);
        ObterImportacaoUnica(corpo).BeneficiariosSemAlias.Should().Be(pendencias.Pendencias.Count);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutrosTextosJaSaoAlias_Deve_ContarApenasOTextoSemAlias(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa, compraSemAlias: fatura.CompraAVista);
        await _api.ResponderApenasCartaoAsync(idCartaoPluggy, fatura.Banco, completa);

        SincronizarResponse corpo = await _api.SincronizarComSucessoAsync(idUsuario);

        ObterImportacaoUnica(corpo).BeneficiariosSemAlias.Should().Be(1);
    }

    // A fatura seguinte, com o vencimento em outro mês, não muda o que já foi gravado: só a transação nova pega o mês dela.
    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaSeguinteComOutroVencimento_Deve_ManterOMesDasTransacoesJaGravadas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa(), fatura.NaFaturaSeguinte());

        await _api.SincronizarComSucessoAsync(idUsuario);

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should().ContainSingle(t => t.Parcela == fatura.ParcelaSeguinte)
            .Which.MesVencimentoFatura.Should().Be(fatura.MesVencimento.Posterior());
        transacoes.Where(t => t.Parcela != fatura.ParcelaSeguinte).Should()
            .HaveSameCount(fatura.Completa().Lancamentos)
            .And.OnlyContain(t => t.MesVencimentoFatura == fatura.MesVencimento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ParcelaSeguinteNaFaturaSeguinte_Deve_GravarUmaTransacaoNovaSemMudarADespesaParcelada(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);
        await _api.SincronizarComSucessoAsync(idUsuario);
        Pagamento[] pagamentosAntes = ObterPagamentos((await _api.ObterParceladasAsync()).Single());
        await _api.PluggySimulada.ResetarAsync();
        await _api.ResponderApenasCartaoAsync(idCartaoPluggy, fatura.Banco, completa, fatura.NaFaturaSeguinte());

        await _api.SincronizarComSucessoAsync(idUsuario);

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        transacoes.Should().HaveCount(completa.Lancamentos.Count + 1);
        transacoes.Where(t => t.EhParcelada).Select(t => t.Parcela).Should().BeEquivalentTo([fatura.Parcela, fatura.ParcelaSeguinte]);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        ObterPagamentos(despesa).Should().Equal(pagamentosAntes);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CompraParcelada_Deve_CriarADespesaParceladaNoCartaoEBeneficiarioDelaComAsAnterioresPagas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa());

        await _api.SincronizarComSucessoAsync(idUsuario);

        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Should().ContainSingle().Subject;
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == fatura.SufixoFisico);
        Beneficiario beneficiario = (await _api.ObterTodosAsync(db => db.Beneficiarios))
            .Single(b => b.PossuiAlias(fatura.CompraParcelada.AliasTextoBeneficiario!));
        despesa.IdCartao.Should().Be(fisico.Id);
        despesa.IdBeneficiario.Should().Be(beneficiario.Id);
        despesa.DataOcorrencia.Should().Be(fatura.CompraParcelada.Data);
        despesa.Parcelas
            .Where(p => p.Pagamento.EstaPago)
            .Select(p => p.NumeroParcela)
            .Should()
            .BeEquivalentTo(Enumerable.Range(start: 1, count: fatura.Parcela.QuantidadeParcelasAnteriores));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ComprasParceladasGemeas_Deve_CriarUmaDespesaParaCada(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance comGemea = fatura.ComCompraParceladaGemea();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, comGemea);

        await _api.SincronizarComSucessoAsync(idUsuario);

        (await _api.ObterParceladasAsync()).Should()
            .HaveSameCount(comGemea.LancamentosCartao(fatura.SufixoFisico).Where(l => l == fatura.CompraParcelada));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DoisUsuariosComAMesmaFatura_Deve_CriarUmaDespesaParaCada(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest cadastroOutroUsuario,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(cadastroOutroUsuario);
        await _api.ResolverBeneficiariosFaturaAsync(idOutroUsuario, completa);
        await _api.SincronizarComSucessoAsync(idUsuario);

        await _api.SincronizarComSucessoAsync(idOutroUsuario);

        (await _api.ObterParceladasAsync()).Select(d => d.IdUsuario).Should()
            .BeEquivalentTo([IdUsuario.From(idUsuario), IdUsuario.From(idOutroUsuario)]);
    }

    [Theory, ApiAutoData]
    public async Task Post_Deve_CriarUmaAdiadaCobradaEPendenteParaCadaCompraAVista(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.Completa());

        await _api.SincronizarComSucessoAsync(idUsuario);

        List<TransacaoCartao> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>());
        List<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        adiadas
            .Select(d => transacoes.Single(t => t.Id == d.Cobranca!.IdTransacao).Descricao)
            .Should()
            .BeEquivalentTo(fatura.ComprasAVista.Select(c => c.Descricao));
        adiadas.Should().AllSatisfy(adiada =>
        {
            TransacaoCartao compra = transacoes.Single(t => t.Id == adiada.Cobranca!.IdTransacao);
            adiada.Cobranca.Should().Be(new Cobranca(compra.Id, compra.ValorAbsoluto));
            adiada.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
            adiada.Pagamento.DataProjetada.Should().Be(fatura.Vencimento);
        });
    }

    // Os cartões vencem no dia do vencimento da fatura, e o banco o empurrou alguns dias: a adiada e a parcela da fatura
    // vencem na data exata, e as parcelas que não estão nela, no dia do cartão.
    [Theory, ApiAutoData]
    public async Task Post_Quando_VencimentoEmpurradoPeloBanco_Deve_CriarAsDespesasDaFaturaNaDataExata(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, fatura.ComVencimentoEmpurrado());
        await _api.ResolverCartoesFaturaAsync(idUsuario, fatura.Completa());

        await _api.SincronizarComSucessoAsync(idUsuario);

        DespesaAdiada adiada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        adiada.Pagamento.DataProjetada.Should().Be(fatura.VencimentoEmpurrado);
        ParcelaDespesa[] parcelas = (await _api.ObterParceladasAsync()).Single().Parcelas.ToArray();
        parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).Pagamento.DataProjetada.Should().Be(fatura.VencimentoEmpurrado);
        parcelas
            .Where(p => p.NumeroParcela != fatura.Parcela.Numero)
            .Should()
            .OnlyContain(p => p.Pagamento.DataProjetada.Day == fatura.Vencimento.Value.Day);
    }

    /// <summary>A importação da única fatura do único cartão da segunda conexão.</summary>
    private static SincronizarResponse.ImportacaoFatura ObterImportacaoUnica(SincronizarResponse corpo) =>
        corpo.Conexoes[1].Cartoes.Single().Faturas!.Novas.Single().Importacao!;

    private static Pagamento[] ObterPagamentos(DespesaParcelada despesa) =>
        despesa.Parcelas.Select(p => p.Pagamento).ToArray();

    /// <summary>
    /// O usuário cadastrado, com os beneficiários das <paramref name="faturas"/> e a Pluggy simulada trazendo o cartão
    /// delas, o físico como principal e o virtual como adicional.
    /// </summary>
    private async Task<Guid> CadastrarEResponderCartaoAsync(CadastrarUsuarioRequest cadastro, Guid idCartaoPluggy, params FaturaOpenFinance[] faturas)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        foreach (FaturaOpenFinance fatura in faturas)
            await _api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura);

        await _api.ResponderApenasCartaoAsync(idCartaoPluggy, faturas[0].Banco, faturas);

        return idUsuario;
    }

    private DateOnly Hoje() => DateOnly.FromDateTime(_api.Relogio.GetLocalNow().DateTime);
}
