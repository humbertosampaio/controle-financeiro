using AutoFixture;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

[Collection(ServidorMcpCollection.Nome)]
public sealed class ListarDespesasPendentesToolTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly BancoDeTeste _banco;
    private readonly VinculoDeTeste _vinculo;
    private readonly PagamentoFaturaDeTeste _fatura;

    public ListarDespesasPendentesToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
        _vinculo = new VinculoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // Um serviço sem registro apareceria aqui como parâmetro que o modelo teria de preencher.
    [Fact]
    public async Task Esquema_Deve_TerApenasOAnoEOMes()
    {
        IList<McpClientTool> ferramentas = await _servidor.ClienteMcp.ListToolsAsync();

        JsonElement esquema = ferramentas.Single(f => f.Name == Tools.ListarDespesasPendentes).ProtocolTool.InputSchema;

        esquema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().BeEquivalentTo("mes", "ano");
    }

    // O beneficiário da recorrente gravada nasce com o nome da descrição dela.
    [Theory, TextoSemDocumentoAutoData]
    public async Task Listar_Quando_DespesaPendente_Deve_TrazerADespesaComOBeneficiario(MesReferencia mes, Fixture fixture)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);

        DespesasPendentesDoMesLidas lidas = await ListarAsync(mes);

        lidas.Mes.Should().Be(mes.ToString());
        DespesaPendenteLida pendente = lidas.DespesasPendentes.Should().ContainSingle().Subject;
        pendente.Despesa.Id.Should().Be(despesa.Id.Value);
        pendente.Beneficiario.Nome.Should().Be(despesa.Descricao);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_DespesaPrevista_Deve_TrazerOIdQueAPreviaAceitaSemGravar(Fixture fixture)
    {
        (Transacao saida, DespesaSimples prevista) = await _vinculo.GravarSaidaERecorrenteAsync(fixture);

        DespesaPendenteLida pendente = (await ListarAsync(prevista.MesReferencia)).DespesasPendentes.Should().ContainSingle().Subject;

        pendente.Despesa.Id.Should().Be(prevista.Id.Value);
        pendente.AConferir.Should().BeNull();
        CallToolResult previa = await _servidor.ClienteMcp.PreverVinculoAsync(saida.Id, IdDespesa.From(pendente.Despesa.Id), prevista.MesReferencia);
        previa.Json.ContainsKey("erro").Should().BeFalse();
        (await _banco.ContarDespesasAsync(prevista.IdUsuario)).Should().Be(0);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_FaturaImportadaSemCompraLigada_Deve_TrazerADespesaAConferir(Fixture fixture)
    {
        MesReferencia mes = await _fatura.GravarFaturaERecorrenteAConferirAsync(fixture);

        DespesasPendentesDoMesLidas lidas = await ListarAsync(mes);

        lidas.DespesasPendentes.Should().ContainSingle().Which.AConferir.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_DespesaPagaPelaSaida_Deve_OmitirADespesa(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoAsync(saida, despesa);

        DespesasPendentesDoMesLidas lidas = await ListarAsync(mes);

        lidas.DespesasPendentes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_DespesaCobradaPelaCompra_Deve_OmitirADespesa(Fixture fixture)
    {
        FaturaDeTeste fatura = await _fatura.GravarAsync(fixture);

        DespesasPendentesDoMesLidas lidas = await ListarAsync(fatura.Adiada.MesReferencia);

        lidas.DespesasPendentes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_ParcelaDoMesCobrada_Deve_OmitirAParcelada(Fixture fixture)
    {
        (_, DespesaParcelada parcelada) = await _fatura.GravarParceladaCobradaAsync(fixture);

        DespesasPendentesDoMesLidas lidas = await ListarAsync(parcelada.Parcelas[0].MesReferencia);

        lidas.DespesasPendentes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_ParcelaDoMesPendenteEOutraCobrada_Deve_TrazerAParcelada(Fixture fixture)
    {
        (_, DespesaParcelada parcelada) = await _fatura.GravarParceladaCobradaAsync(fixture);

        DespesasPendentesDoMesLidas lidas = await ListarAsync(parcelada.Parcelas[1].MesReferencia);

        lidas.DespesasPendentes.Should().ContainSingle().Which.Despesa.Id.Should().Be(parcelada.Id.Value);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_MesSemDespesas_Deve_DevolverListaVazia(MesReferencia mes)
    {
        DespesasPendentesDoMesLidas lidas = await ListarAsync(mes);

        lidas.Mes.Should().Be(mes.ToString());
        lidas.DespesasPendentes.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_Quando_MesInvalido_Deve_DevolverApenasOErroSemRepetirOMes()
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarDespesasPendentes, mes: 13, ano: 2026);

        resultado.IsError.Should().NotBe(true);
        resultado.Json.Select(campo => campo.Key).Should().Equal("erro");
        resultado.Texto.Should().NotContain("13");
    }

    private async Task<DespesasPendentesDoMesLidas> ListarAsync(MesReferencia mes)
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarDespesasPendentes, mes.Mes, mes.Ano);
        return new DespesasPendentesDoMesLidas(resultado.Json);
    }
}
