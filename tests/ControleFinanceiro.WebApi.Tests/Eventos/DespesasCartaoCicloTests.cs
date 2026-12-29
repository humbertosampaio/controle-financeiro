using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Cartoes.Eventos;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarCicloFaturaCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using ControleFinanceiro.WebApi.Tests.Usuarios.AlterarCicloFaturaCartao;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// As despesas do cartão reprojetadas, e as compras ligadas às recorrentes, quando o worker trata a mensagem do ciclo da fatura que o usuário corrigiu.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class DespesasCartaoCicloTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DespesasCartaoCicloTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CicloCorrigidoDepoisDaImportacao_Deve_VencerAsParcelasFuturasNoDiaNovo(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaParcelada original = await ImportarFaturaAsync(idUsuario, fatura);

        await AlterarCicloFisicoAsync(idUsuario, fatura, requisicao);
        await _api.ProcessarOutboxAsync();

        DiaVencimentoCartao diaNovo = (DiaVencimentoCartao)requisicao.DiaVencimento;
        ParcelaDespesa[] parcelas = (await _api.ObterParceladasAsync()).Single().Parcelas.ToArray();
        parcelas.Where(p => p.NumeroParcela > fatura.Parcela.Numero).Should().NotBeEmpty().And.AllSatisfy(p =>
            p.Pagamento.DataProjetada.Should().Be(VencimentoFatura.Projetado(p.MesReferencia, diaNovo)));
        parcelas.Select(p => p.MesReferencia).Should().Equal(original.Parcelas.Select(p => p.MesReferencia));
        parcelas.Where(p => p.NumeroParcela <= fatura.Parcela.Numero).Select(p => p.Pagamento).Should().Equal(
            original.Parcelas.Where(p => p.NumeroParcela <= fatura.Parcela.Numero).Select(p => p.Pagamento));
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CicloCorrigidoDepoisDaGeracaoDoMes_Deve_RecalcularAOcorrenciaEOVencimentoDaRecorrente(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        AdicionarCartaoRequest cartao,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        await CadastrarRecorrenteNoCreditoAsync(idUsuario, idCartao, beneficiarios, recorrente);
        await GerarDoMesAsync(idUsuario, geracao);
        MesReferencia mes = (MesReferencia)(geracao.Mes, geracao.Ano);

        await _api.AlterarCicloFaturaCartaoComSucessoAsync(idUsuario, idCartao, requisicao);
        await _api.ProcessarOutboxAsync();

        CicloFatura ciclo = CicloFatura.Criar((DiaVencimentoCartao)requisicao.DiaVencimento, (DiaFechamentoCartao)requisicao.DiaFechamento);
        DespesaRecorrente gravada = (await _api.ObterTodosAsync(db => db.DespesasRecorrentes)).Single();
        DespesaAdiada adiada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Single();
        adiada.MesReferencia.Should().Be(mes);
        adiada.Pagamento.DataProjetada.Should().Be(ciclo.ObterVencimentoNoMes(mes));
        adiada.DataOcorrencia.Should().Be(ciclo.DataOcorrenciaQueVenceEm(mes, gravada.DiaOcorrencia));
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_EventosDoCicloTratadosDeNovo_Deve_NaoMudarAsDespesas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarFaturaAsync(idUsuario, fatura);
        await AlterarCicloFisicoAsync(idUsuario, fatura, requisicao);
        await _api.ProcessarOutboxAsync();
        List<Despesa> reprojetadas = await _api.ObterTodosAsync(db => db.Despesas);

        await TratarDeNovoAsync();

        await _api.DeveManterDespesasAsync(reprojetadas);
    }

    // A recorrente está num cartão do mesmo banco com outro ciclo, que não sai na fatura da compra até o ciclo ser corrigido.
    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CicloCorrigidoPoeARecorrenteNaFaturaDaCompra_Deve_LigarACompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        AdicionarCartaoRequest outroCartao,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idOutroCartao = await _api.AdicionarCartaoAsync(idUsuario, outroCartao with { Banco = fatura.Banco, Papel = PapelCartao.Adicional });
        Guid idRecorrente = await _api.CadastrarRecorrenteNoCreditoAsync(
            idUsuario,
            compra.IdBeneficiario,
            IdCartao.From(idOutroCartao),
            recorrente,
            valor: compra.ValorVigente);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).IdDespesaRecorrente.Should().BeNull();
        CicloFatura cicloFisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == fatura.SufixoFisico).CicloFatura;

        await _api.AlterarCicloFaturaCartaoComSucessoAsync(idUsuario, idOutroCartao, new AlterarCicloFaturaCartaoRequest
        {
            DiaVencimento = cicloFisico.DiaVencimento,
            DiaFechamento = cicloFisico.DiaFechamento,
        });
        await _api.ProcessarOutboxAsync();

        DespesaAdiada ligada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        ligada.IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        ligada.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }

    /// <summary>Importa a fatura com as pendências resolvidas e trata as mensagens dela: a parcela informada fica cobrada.</summary>
    private async Task<DespesaParcelada> ImportarFaturaAsync(Guid idUsuario, FaturaDeTeste fatura)
    {
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        await _api.ProcessarOutboxAsync();

        return (await _api.ObterParceladasAsync()).Single();
    }

    private async Task AlterarCicloFisicoAsync(Guid idUsuario, FaturaDeTeste fatura, AlterarCicloFaturaCartaoRequest requisicao)
    {
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == fatura.SufixoFisico);
        await _api.AlterarCicloFaturaCartaoComSucessoAsync(idUsuario, fisico.Id.Value, requisicao);
    }

    /// <summary>A recorrente no crédito do cartão, com um beneficiário novo e a categoria Outros, que nasce com o usuário.</summary>
    private async Task CadastrarRecorrenteNoCreditoAsync(
        Guid idUsuario,
        Guid idCartao,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        IReadOnlyList<Guid> idsBeneficiarios = await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
        Guid idOutros = (await _api.ObterTodosAsync(db => db.Categorias))
            .Single(c => c.IdUsuario == IdUsuario.From(idUsuario))
            .Id.Value;

        await _api.CadastrarDespesaRecorrenteAsync(idUsuario, recorrente with
        {
            IdBeneficiario = idsBeneficiarios[0],
            IdCategoria = idOutros,
            FormaPagamento = FormaPagamento.Credito,
            IdCartao = idCartao,
        });
    }

    private async Task GerarDoMesAsync(Guid idUsuario, GerarDespesasDoMesRequest geracao)
    {
        using HttpResponseMessage resposta = await _api.Client.PostAsJsonAsync(
            new Uri($"/api/usuarios/{idUsuario}/despesas/geracoes", UriKind.Relative),
            geracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Entrega de novo ao tratador cada evento de ciclo gravado, como numa mensagem tratada duas vezes.</summary>
    private async Task TratarDeNovoAsync()
    {
        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "ciclo-fatura-cartao-alterado"));
        foreach (MensagemOutbox mensagem in mensagens)
        {
            await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
            await escopo.ServiceProvider
                .GetRequiredService<IEventDispatcher>()
                .DispatchAsync(JsonSerializer.Deserialize<CicloFaturaCartaoAlteradoEvent>(mensagem.Conteudo)!, CancellationToken.None);
            await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
        }
    }
}
