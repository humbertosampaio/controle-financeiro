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
        Fatura completa = faturas[0];
        CartaoOpenFinance cartao = CartaoOpenFinance.Criar(
            banco,
            (ReferenciaOpenFinance)idCartaoPluggy.ToString(),
            sufixoPrincipal: completa.Sufixos[0],
            sufixosAdicionais: completa.Sufixos.Skip(1));

        await _api.ResponderConexoesSemContasAsync(banco);
        await _api.ResponderCartaoAsync(cartao, faturas);
    }

    private DateOnly Hoje() => DateOnly.FromDateTime(_api.Relogio.GetLocalNow().DateTime);
}
