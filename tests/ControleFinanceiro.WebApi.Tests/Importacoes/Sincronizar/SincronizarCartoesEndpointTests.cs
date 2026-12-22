using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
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
        Fatura completa = fatura.Completa();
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
        parcelada.Parcelas.Should().HaveCount(fatura.Parcela.Total);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SegundaSincronizacaoComFaturaNova_Deve_ContarAsJaImportadasEGravarApenasANova(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Fatura completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);
        await _api.SincronizarComSucessoAsync(idUsuario);
        Fatura seguinte = fatura.NaFaturaSeguinte();
        await _api.PluggySimulada.ResetarAsync();
        await ResponderCartaoAsync(idCartaoPluggy, fatura.Banco, completa, seguinte);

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

    [Theory, SincronizacaoAutoData]
    public async Task Post_Quando_FaturasDoCartaoFalham_Deve_RecusarApenasOCartaoComoIndisponivelEGravarAConta(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        Guid idCartaoPluggy)
    {
        Fatura completa = fatura.Completa();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);
        await _api.ResponderCartaoAsync(CriarCartaoOpenFinance(idCartaoPluggy, fatura.Banco, completa), completa);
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
        Fatura completa = fatura.Completa();
        Guid idUsuario = await CadastrarEResponderCartaoAsync(cadastro, idCartaoPluggy, completa);
        await _api.SincronizarComSucessoAsync(idUsuario);
        CartaoOpenFinance comPrincipalNovo = CartaoOpenFinance.Criar(
            banco,
            (ReferenciaOpenFinance)idCartaoPluggy.ToString(),
            sufixoPrincipalNovo,
            sufixosAdicionais: [fatura.SufixoVirtual]);
        Fatura outroCartao = faturaOutroCartao.SemPagamentoFaturaAnterior();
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
        Fatura completa = fatura.Completa();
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
        Fatura completa = fatura.Completa();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        EstadoConexaoDeTeste autorizacaoExpirada = EstadoConexaoDeTeste.Atualizada with { Status = ItemStatus.LOGIN_ERROR };
        await _api.ResponderConexoesSemContasAsync(fatura.Banco);
        await _api.ResponderCartaoAsync(CriarCartaoOpenFinance(idCartaoPluggy, fatura.Banco, completa), autorizacaoExpirada, completa);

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

    /// <summary>
    /// O usuário cadastrado, com os beneficiários das <paramref name="faturas"/> e a Pluggy simulada trazendo o cartão
    /// delas, o físico como principal e o virtual como adicional.
    /// </summary>
    private async Task<Guid> CadastrarEResponderCartaoAsync(CadastrarUsuarioRequest cadastro, Guid idCartaoPluggy, params Fatura[] faturas)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        foreach (Fatura fatura in faturas)
            await _api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura);

        await ResponderCartaoAsync(idCartaoPluggy, faturas[0].Banco, faturas);

        return idUsuario;
    }

    private async Task ResponderCartaoAsync(Guid idCartaoPluggy, Banco banco, params Fatura[] faturas)
    {
        await _api.ResponderConexoesSemContasAsync(banco);
        await _api.ResponderCartaoAsync(CriarCartaoOpenFinance(idCartaoPluggy, banco, faturas[0]), faturas);
    }

    /// <summary>A conta-cartão da <paramref name="fatura"/>, com o físico como principal e o virtual como adicional.</summary>
    private static CartaoOpenFinance CriarCartaoOpenFinance(Guid idCartaoPluggy, Banco banco, Fatura fatura)
    {
        return CartaoOpenFinance.Criar(
            banco,
            (ReferenciaOpenFinance)idCartaoPluggy.ToString(),
            sufixoPrincipal: fatura.Sufixos[0],
            sufixosAdicionais: fatura.Sufixos.Skip(1));
    }

    private DateOnly Hoje() => DateOnly.FromDateTime(_api.Relogio.GetLocalNow().DateTime);
}
