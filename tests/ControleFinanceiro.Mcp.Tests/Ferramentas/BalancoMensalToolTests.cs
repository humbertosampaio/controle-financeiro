using AutoFixture;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

[Collection(ServidorMcpCollection.Nome)]
public sealed class BalancoMensalToolTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly BancoDeTeste _banco;
    private readonly PagamentoFaturaDeTeste _fatura;
    private readonly VinculoDeTeste _extrato;

    public BalancoMensalToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
        _extrato = new VinculoDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Esquema_Deve_TerSoOAnoEOMes()
    {
        IList<McpClientTool> ferramentas = await _servidor.ClienteMcp.ListToolsAsync();

        JsonElement esquema = ferramentas.Single(f => f.Name == Tools.BalancoMensal).ProtocolTool.InputSchema;

        esquema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().BeEquivalentTo("mes", "ano");
    }

    [Theory, DomainAutoData]
    public async Task Obter_Deve_TrazerSoOMesEOsTotais(MesReferencia mes, Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);
        await _banco.GravarDespesaDoMesAsync(recorrente, mes);

        JsonObject json = (await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes.Mes, mes.Ano)).Json;

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "entradas", "pago", "pendente", "saldo");
        BalancoLido balanco = new(json);
        balanco.Mes.Should().Be(mes.ToString());
        balanco.Entradas.Total.Should().Be(0m);
        balanco.Pago.Should().Be(0m);
        balanco.Pendente.Should().Be(recorrente.Valor);
        balanco.Saldo.Should().Be(-recorrente.Valor);
    }

    [Theory, DomainAutoData]
    public async Task Obter_Quando_UmaEntradaDeCadaTipoEUmaDoMesAnterior_Deve_TrazerSoOsTotaisDoMes(Fixture fixture, LancamentoConta linha)
    {
        EntradasDeTeste entradas = MontarEntradasMesPassado(fixture);
        LancamentoConta entradaMesAnterior = linha.NaContaComValor(entradas.Terceiro.Data.AddMonths(-1), valor: 1m);
        await GravarAsync(fixture, entradas, entradaMesAnterior);

        BalancoLido balanco = new((await ObterDoMesAsync(entradas)).Json);

        balanco.Entradas.RendaEmpresas.Should().Be(entradas.RendaEmpresa.Valor);
        balanco.Entradas.Rendimentos.Should().Be(entradas.Rendimento.Valor);
        balanco.Entradas.Terceiros.Should().Be(entradas.Terceiro.Valor);
        balanco.Entradas.ContasProprias.Should().Be(entradas.ContaPropria.Valor);
        balanco.Entradas.DevolucoesAporte.Should().Be(entradas.DevolucaoAporte.Valor);
        balanco.Entradas.CapitalInvestimento.Should().Be(entradas.CapitalInvestimento.Valor);
        balanco.Entradas.Total.Should().Be(entradas.Linhas.Sum(l => l.Valor.Value));
        balanco.Saldo.Should().Be(entradas.RendaEmpresa.Valor + entradas.Rendimento.Valor + entradas.Terceiro.Valor);
    }

    [Theory, DomainAutoData]
    public async Task Obter_Quando_DespesaPrevista_Deve_ContarNoPendenteSemGravar(MesReferencia mes, Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);

        BalancoLido balanco = new((await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes.Mes, mes.Ano)).Json);

        balanco.Pendente.Should().Be(recorrente.Valor);
        (await _banco.ContarDespesasAsync(recorrente.IdUsuario)).Should().Be(0);
    }

    // A compra dela pode já contar como despesa avulsa, e o valor dobraria.
    [Theory, DomainAutoData]
    public async Task Obter_Quando_DespesaAConferirNaoGravada_Deve_NaoContarNoPendente(Fixture fixture)
    {
        MesReferencia mes = await _fatura.GravarFaturaERecorrenteAConferirAsync(fixture);

        BalancoLido balanco = new((await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes.Mes, mes.Ano)).Json);

        balanco.Pendente.Should().Be(0m);
    }

    [Theory, DomainAutoData]
    public async Task Obter_Deve_NaoTrazerONomeNemAEmpresaNemOsTextosDoExtrato(Fixture fixture)
    {
        EntradasDeTeste entradas = MontarEntradasMesPassado(fixture);
        await GravarAsync(fixture, entradas);
        Empresa empresa = entradas.EmpresasUsuario.Single();

        CallToolResult resultado = await ObterDoMesAsync(entradas);

        resultado.Texto.Should().NotContain(_servidor.Usuario.Nome);
        resultado.Texto.Should().NotContain(empresa.RazaoSocial);
        resultado.Texto.Should().NotContain(empresa.Cnpj);
        foreach (LancamentoConta linha in entradas.Linhas)
        {
            resultado.Texto.Should().NotContain(linha.Descricao);
            resultado.Texto.Should().NotContain(linha.Contraparte.Texto!);
        }
    }

    [Theory, DomainAutoData]
    public async Task Obter_Quando_DespesaDeOutroUsuario_Deve_NaoContarNoPendente(Usuario outroUsuario, MesReferencia mes, Fixture fixture)
    {
        await _banco.GravarUsuarioAsync(outroUsuario);
        fixture.Inject(outroUsuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);
        await _banco.GravarDespesaDoMesAsync(recorrente, mes);

        BalancoLido balanco = new((await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes.Mes, mes.Ano)).Json);

        balanco.Pendente.Should().Be(0m);
    }

    [Fact]
    public async Task Obter_Quando_MesInvalido_Deve_DevolverSoOErroSemRepetirOMes()
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes: 13, ano: 2026);

        resultado.Json.Select(campo => campo.Key).Should().Equal("erro");
        resultado.Texto.Should().NotContain("13");
    }

    [Theory, DomainAutoData]
    public async Task Obter_Quando_UsuarioConfiguradoNaoExiste_Deve_DevolverOErro(IdUsuario usuarioInexistente)
    {
        await using McpClient clienteMcp = await ServidorMcpFixture.IniciarClienteMcpAsync(_servidor.ConexaoDoContainer, usuarioInexistente);

        CallToolResult resultado = await clienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes: 3, ano: 2026);

        resultado.Json.Select(campo => campo.Key).Should().Equal("erro");
        resultado.Texto.Should().NotContain(usuarioInexistente.Value.ToString());
    }

    /// <summary>
    /// Uma entrada de cada tipo, do usuário do servidor, num mês que já passou para o relógio do servidor, que é o da máquina.
    /// </summary>
    private EntradasDeTeste MontarEntradasMesPassado(Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario);
        fixture.Inject(_servidor.Usuario.Id);
        fixture.Inject(fixture.Create<DateOnly>().AddYears(-3));
        return fixture.Create<EntradasDeTeste>();
    }

    private async Task GravarAsync(Fixture fixture, EntradasDeTeste entradas, params LancamentoConta[] outrasLinhas)
    {
        IReadOnlyList<TransacaoConta> gravadas = await _extrato.GravarExtratoAsync(fixture, [.. entradas.Linhas, .. outrasLinhas]);
        entradas.MarcarDevolucaoAporte(gravadas);
        await _extrato.GravarEmpresaAsync(entradas.EmpresasUsuario.Single());
    }

    private ValueTask<CallToolResult> ObterDoMesAsync(EntradasDeTeste entradas)
    {
        MesReferencia mes = entradas.Terceiro.Data;
        return _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes.Mes, mes.Ano);
    }
}
