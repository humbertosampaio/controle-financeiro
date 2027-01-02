using AutoFixture;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.Extensions;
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
    private readonly VinculoDeTeste _vinculo;

    public BalancoMensalToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
        _vinculo = new VinculoDeTeste(servidor);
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

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "entradas", "receitaAReceber", "pago", "pendente", "saldo");
        BalancoLido balanco = new(json);
        balanco.Mes.Should().Be(mes.ToString());
        balanco.Entradas.Total.Should().Be(0m);
        balanco.Pago.Should().Be(0m);
        balanco.Pendente.Should().Be(recorrente.Valor);
        balanco.Saldo.Should().Be(-recorrente.Valor);
    }

    [Theory, DomainAutoData]
    public async Task Obter_Quando_MesPassadoComUmaEntradaDeCadaTipo_Deve_TrazerSoOsTotaisDeleSemPrevisao(Fixture fixture, LancamentoConta linha)
    {
        EntradasDeTeste entradas = MontarEntradasMesPassado(fixture);
        LancamentoConta rendaMaiorMesAnterior = entradas.EmpresasUsuario.Single()
            .MontarLinhaComCnpj(linha)
            .NaContaComValor(entradas.RendaEmpresa.Data.AddMonths(-1), entradas.RendaEmpresa.Valor + 1m);
        await GravarAsync(fixture, entradas, rendaMaiorMesAnterior);

        BalancoLido balanco = new((await ObterDoMesAsync(entradas)).Json);

        balanco.Entradas.Receita.Should().Be(entradas.RendaEmpresa.Valor + entradas.Rendimento.Valor + entradas.Terceiro.Valor);
        balanco.Entradas.RendaEmpresas.Should().Be(entradas.RendaEmpresa.Valor);
        balanco.Entradas.Rendimentos.Should().Be(entradas.Rendimento.Valor);
        balanco.Entradas.Terceiros.Should().Be(entradas.Terceiro.Valor);
        balanco.Entradas.ContasProprias.Should().Be(entradas.ContaPropria.Valor);
        balanco.Entradas.DevolucoesAporte.Should().Be(entradas.DevolucaoAporte.Valor);
        balanco.Entradas.CapitalInvestimento.Should().Be(entradas.CapitalInvestimento.Valor);
        balanco.Entradas.Total.Should().Be(entradas.Linhas.Sum(l => l.Valor.Value));
        balanco.Saldo.Should().Be(entradas.RendaEmpresa.Valor + entradas.Rendimento.Valor + entradas.Terceiro.Valor);
        balanco.ReceitaAReceber.Should().Be(0m);
    }

    // A entrada tem o CNPJ da empresa: sem a transferência, seria renda dela.
    [Theory, DomainAutoData]
    public async Task Obter_Quando_TransferenciaVigenteComCnpjDeEmpresa_Deve_ContarEmContasProprias(Fixture fixture, LancamentoConta linha)
    {
        fixture.Inject(_servidor.Usuario);
        fixture.Inject(_servidor.Usuario.Id);
        Empresa empresa = fixture.Create<Empresa>();
        await _vinculo.GravarEmpresaAsync(empresa);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, _vinculo.MontarSaidaTransferencia(fixture));
        await _vinculo.GravarTransferenciaPropriaAsync(saida, empresa.MontarLinhaComCnpj(linha));
        MesReferencia mes = saida.Data;

        BalancoLido balanco = new((await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes.Mes, mes.Ano)).Json);

        balanco.Entradas.ContasProprias.Should().Be(saida.ValorAbsoluto);
        balanco.Entradas.RendaEmpresas.Should().Be(0m);
        balanco.Entradas.Receita.Should().Be(0m);
    }

    // O relógio é o da máquina, o mesmo do processo do servidor. A mediana é 200 com os 3 meses anteriores ao corrente, e
    // não com 2 nem com 4, nem com os anteriores ao mês pedido, e continua 200 se o mês virar entre a gravação e a chamada.
    [Theory, DomainAutoData]
    public async Task Obter_Quando_MesFuturo_Deve_PreverARendaPelosMesesAnterioresAoCorrente(Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario);
        fixture.Inject(_servidor.Usuario.Id);
        Empresa empresa = fixture.Create<Empresa>();
        MesReferencia mesCorrente = TimeProvider.System.GetUtcNow().ToDateOnly();
        decimal[] rendasDoCorrenteParaTras = [500m, 100m, 200m, 300m, 900m];
        LancamentoConta[] rendas = rendasDoCorrenteParaTras
            .Select((renda, meses) => empresa
                .MontarLinhaComCnpj(fixture.Create<LancamentoConta>())
                .NaContaComValor(mesCorrente.Anterior(meses).Inicio, renda))
            .ToArray();
        await _vinculo.GravarExtratoAsync(fixture, rendas);
        await _vinculo.GravarEmpresaAsync(empresa);
        MesReferencia mesFuturo = mesCorrente.Posterior(2);

        BalancoLido balanco = new((await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mesFuturo.Mes, mesFuturo.Ano)).Json);

        balanco.Entradas.Total.Should().Be(0m);
        balanco.ReceitaAReceber.Should().Be(200m);
        balanco.Saldo.Should().Be(200m);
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

        new BalancoLido(resultado.Json).Entradas.Total.Should().BePositive();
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
        IReadOnlyList<TransacaoConta> gravadas = await _vinculo.GravarExtratoAsync(fixture, [.. entradas.Linhas, .. outrasLinhas]);
        entradas.MarcarDevolucaoAporte(gravadas);
        await _vinculo.GravarEmpresaAsync(entradas.EmpresasUsuario.Single());
    }

    private ValueTask<CallToolResult> ObterDoMesAsync(EntradasDeTeste entradas)
    {
        MesReferencia mes = entradas.Terceiro.Data;
        return _servidor.ClienteMcp.ChamarDoMesAsync(Tools.BalancoMensal, mes.Mes, mes.Ano);
    }
}
