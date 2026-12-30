using AutoFixture;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

[Collection(ServidorMcpCollection.Nome)]
public sealed class ListarTransacoesSemVinculoToolTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly VinculoDeTeste _vinculo;
    private readonly PagamentoFaturaDeTeste _fatura;

    public ListarTransacoesSemVinculoToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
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

        JsonElement esquema = ferramentas.Single(f => f.Name == Tools.ListarTransacoesSemVinculo).ProtocolTool.InputSchema;

        esquema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().BeEquivalentTo("mes", "ano");
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaSemVinculo_Deve_TrazerASaida(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, _) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);

        TransacoesDoMesLidas lidas = await ListarAsync(saida.Data);

        lidas.Transacoes.Select(t => t.Id).Should().Equal(saida.Id.Value);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaPagaPelaConta_Deve_OmitirASaida(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoAsync(saida, despesa);

        TransacoesDoMesLidas lidas = await ListarAsync(saida.Data);

        lidas.Transacoes.Should().BeEmpty();
    }

    // A compra e a saída da conta saem na mesma data: só a saída, que ainda não pagou a fatura, fica sem vínculo.
    [Theory, DomainAutoData]
    public async Task Listar_Quando_CompraCobrouDespesa_Deve_OmitirACompra(Fixture fixture)
    {
        FaturaDeTeste fatura = await _fatura.GravarAsync(fixture);

        TransacoesDoMesLidas lidas = await ListarAsync(fatura.Saida.Data);

        lidas.Transacoes.Select(t => t.Id).Should().Equal(fatura.Saida.Id.Value);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_CompraParceladaCobrouDespesa_Deve_OmitirACompra(Fixture fixture)
    {
        (TransacaoCartao compra, _) = await _fatura.GravarParceladaCobradaAsync(fixture);

        TransacoesDoMesLidas lidas = await ListarAsync(compra.Data);

        lidas.Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaPagouFaturaSemDespesaPaga_Deve_OmitirASaida(Fixture fixture)
    {
        FaturaDeTeste fatura = await _fatura.GravarAsync(fixture);
        await _fatura.RegistrarPagamentoAsync(fatura.Saida, fatura.Cartao, fatura.Adiada.MesReferencia);

        TransacoesDoMesLidas lidas = await ListarAsync(fatura.Saida.Data);

        lidas.Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaEmTransferenciaPropria_Deve_OmitirASaida(Fixture fixture)
    {
        Transacao saida = await GravarSaidaTransferenciaAsync(fixture);
        await _vinculo.GravarTransferenciaPropriaAsync(saida);

        TransacoesDoMesLidas lidas = await ListarAsync(saida.Data);

        lidas.Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_TransferenciaPropriaDesfeita_Deve_VoltarATrazerASaida(Fixture fixture)
    {
        Transacao saida = await GravarSaidaTransferenciaAsync(fixture);
        TransferenciaPropria transferencia = await _vinculo.GravarTransferenciaPropriaAsync(saida);
        await _vinculo.DesfazerTransferenciaPropriaAsync(transferencia);

        TransacoesDoMesLidas lidas = await ListarAsync(saida.Data);

        lidas.Transacoes.Select(t => t.Id).Should().Equal(saida.Id.Value);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaEhAporte_Deve_OmitirASaida(Fixture fixture)
    {
        (Empresa empresa, LancamentoConta linha) = _vinculo.MontarAporte(fixture);
        (Transacao aporte, _) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture, linha);
        await _vinculo.GravarEmpresaAsync(empresa);

        TransacoesDoMesLidas lidas = await ListarAsync(aporte.Data);

        lidas.Transacoes.Should().BeEmpty();
    }

    // O lançamento gerado tem valor positivo: é uma entrada.
    [Theory, DomainAutoData]
    public async Task Listar_Quando_Entrada_Deve_OmitirAEntrada(Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Transacao entrada = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria());

        TransacoesDoMesLidas lidas = await ListarAsync(entrada.Data);

        lidas.Transacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_Quando_MesInvalido_Deve_DevolverApenasOErroSemRepetirOMes()
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mes: 13, ano: 2026);

        resultado.IsError.Should().NotBe(true);
        resultado.Json.Select(campo => campo.Key).Should().Equal("erro");
        resultado.Texto.Should().NotContain("13");
    }

    private Task<Transacao> GravarSaidaTransferenciaAsync(Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        return _vinculo.GravarExtratoAsync(fixture, _vinculo.MontarSaidaTransferencia(fixture));
    }

    private async Task<TransacoesDoMesLidas> ListarAsync(MesReferencia mes)
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mes.Mes, mes.Ano);
        return new TransacoesDoMesLidas(resultado.Json);
    }
}
