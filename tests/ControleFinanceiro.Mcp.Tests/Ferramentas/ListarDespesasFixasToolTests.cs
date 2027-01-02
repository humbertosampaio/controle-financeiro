using AutoFixture;
using AutoFixture.Xunit2;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

[Collection(ServidorMcpCollection.Nome)]
public sealed class ListarDespesasFixasToolTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly BancoDeTeste _banco;

    public ListarDespesasFixasToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Esquema_Deve_TerSoOAnoEOMes()
    {
        IList<McpClientTool> ferramentas = await _servidor.ClienteMcp.ListToolsAsync();

        JsonElement esquema = ferramentas.Single(f => f.Name == Tools.ListarDespesasFixas).ProtocolTool.InputSchema;

        esquema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().BeEquivalentTo("mes", "ano");
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_DespesaDoMesNaoGravada_Deve_TrazerAPrevistaSemGravar(MesReferencia mes, Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);

        JsonObject json = (await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarDespesasFixas, mes.Mes, mes.Ano)).Json;

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "despesasFixas");
        json["despesasFixas"]![0]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia", "despesaDoMes");
        DespesaFixaLida fixa = new DespesasFixasDoMesLidas(json).DespesasFixas.Single();
        fixa.Id.Should().Be(recorrente.Id.Value);
        fixa.Valor.Should().Be(recorrente.Valor);
        fixa.DiaOcorrencia.Should().Be(recorrente.DiaOcorrencia);
        fixa.DespesaDoMes.Id.Should().Be(IdDespesa.DaRecorrente(recorrente.Id, mes).Value);
        fixa.DespesaDoMes.Mes.Should().Be(mes.ToString());
        fixa.DespesaDoMes.Status.Should().Be(StatusPagamento.Pendente.Name);
        (await _banco.ContarDespesasAsync(recorrente.IdUsuario)).Should().Be(0);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_DespesaDoMesGravada_Deve_TrazerADespesaComOStatus(MesReferencia mes, Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);
        Despesa despesa = await _banco.GravarDespesaDoMesAsync(recorrente, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarDespesasFixas, mes.Mes, mes.Ano);

        resultado.Json["despesasFixas"]![0]!["despesaDoMes"]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("id", "descricao", "dataOcorrencia", "valor", "mes", "status");
        DespesaDoMesLida despesaDoMes = new DespesasFixasDoMesLidas(resultado.Json).DespesasFixas.Single().DespesaDoMes;
        despesaDoMes.Id.Should().Be(despesa.Id.Value);
        despesaDoMes.Mes.Should().Be(mes.ToString());
        despesaDoMes.Status.Should().Be(StatusPagamento.Pendente.Name);
        resultado.Texto.Should().NotContain(recorrente.IdBeneficiario.Value.ToString())
            .And.NotContain(recorrente.IdCategoria.Value.ToString())
            .And.NotContain(recorrente.IdUsuario.Value.ToString());
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_RecorrenteNaoVigenteSemDespesaDoMes_Deve_NaoTrazerA([Frozen] MesInicioRecorrente mesInicio, Fixture fixture)
    {
        MesReferencia mesAnterior = mesInicio.Value.Anterior();
        fixture.Inject(_servidor.Usuario.Id);
        await _banco.GravarRecorrenteAsync(fixture);

        DespesasFixasDoMesLidas lidas = await ListarAsync(mesAnterior);

        lidas.DespesasFixas.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_RecorrenteNaoVigenteComDespesaDoMes_Deve_TrazerADespesa([Frozen] MesInicioRecorrente mesInicio, Fixture fixture)
    {
        MesReferencia mesAnterior = mesInicio.Value.Anterior();
        fixture.Inject(_servidor.Usuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);
        Despesa despesa = await _banco.GravarDespesaDoMesAsync(recorrente, mesAnterior);

        DespesasFixasDoMesLidas lidas = await ListarAsync(mesAnterior);

        lidas.DespesasFixas.Single().DespesaDoMes.Id.Should().Be(despesa.Id.Value);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_FaturaImportadaSemCompraLigada_Deve_TrazerADespesaAConferir(Fixture fixture)
    {
        (Cartao cartao, ImportacaoFatura importacao) = MontarFatura(fixture);
        await _banco.GravarFaturaAsync(cartao, importacao, lancamentos: []);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteNoCreditoAsync(fixture, cartao);

        DespesaFixaLida fixa = (await ListarAsync(importacao.Vencimento.Mes)).DespesasFixas.Single();

        fixa.AConferir.Should().BeTrue();
        fixa.DespesaDoMes.Id.Should().Be(IdDespesa.DaRecorrente(recorrente.Id, importacao.Vencimento.Mes).Value);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_FaturaDoMesNaoImportada_Deve_OmitirAConferir(Fixture fixture)
    {
        (Cartao cartao, ImportacaoFatura importacao) = MontarFatura(fixture);
        await _banco.GravarFaturaAsync(cartao, importacao, lancamentos: []);
        await _banco.GravarRecorrenteNoCreditoAsync(fixture, cartao);

        DespesaFixaLida fixa = (await ListarAsync(importacao.Vencimento.Mes.Posterior())).DespesasFixas.Single();

        fixa.AConferir.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_CompraDaFaturaLigada_Deve_TrazerADespesaDoMesSemAConferir(Fixture fixture)
    {
        (Cartao cartao, ImportacaoFatura importacao) = MontarFatura(fixture);
        ReaisPositivo valor = fixture.Freeze<ReaisPositivo>();
        LancamentoCartao linha = fixture.Create<LancamentoCartao>().SemCategoria();
        LancamentoCartao compraAVista = linha.NaFatura(linha.Data, parcela: null).NoCartaoComValor(-valor);
        TransacaoCartao compra = (await _banco.GravarFaturaAsync(cartao, importacao, [compraAVista])).Single();
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteNoCreditoAsync(fixture, cartao);
        DespesaAdiada despesa = await _banco.GravarDespesaLigadaAsync(recorrente, cartao, importacao, compra);

        DespesaFixaLida fixa = (await ListarAsync(importacao.Vencimento.Mes)).DespesasFixas.Single();

        fixa.DespesaDoMes.Id.Should().Be(despesa.Id.Value);
        fixa.AConferir.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_DespesaGravadaEmOutroMes_Deve_TrazerAPrevistaDoMes(MesReferencia mes, Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);
        await _banco.GravarDespesaDoMesAsync(recorrente, mes.Posterior());

        DespesasFixasDoMesLidas lidas = await ListarAsync(mes);

        lidas.DespesasFixas.Single().DespesaDoMes.Id.Should().Be(IdDespesa.DaRecorrente(recorrente.Id, mes).Value);
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public async Task Listar_Quando_DocumentoNaDescricao_Deve_SairMascaradoNaFixaENaDespesaDoMes(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        MesReferencia mes,
        Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        fixture.Inject((TextoObrigatorio)$"ALUGUEL {documentos.Em(forma)}");
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);
        await _banco.GravarDespesaDoMesAsync(recorrente, mes);

        DespesaFixaLida fixa = (await ListarAsync(mes)).DespesasFixas.Single();

        string esperada = $"ALUGUEL {documentos.Mascarado(forma)}";
        fixa.Descricao.Should().Be(esperada);
        fixa.DespesaDoMes.Descricao.Should().Be(esperada);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_RecorrenteDeOutroUsuario_Deve_NaoTrazerA(Usuario outroUsuario, MesReferencia mes, Fixture fixture)
    {
        await _banco.GravarUsuarioAsync(outroUsuario);
        fixture.Inject(outroUsuario.Id);
        await _banco.GravarRecorrenteAsync(fixture);

        DespesasFixasDoMesLidas lidas = await ListarAsync(mes);

        lidas.DespesasFixas.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_Quando_MesInvalido_Deve_DevolverSoOErroSemRepetirOMes()
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarDespesasFixas, mes: 13, ano: 2026);

        resultado.Json.Select(campo => campo.Key).Should().Equal("erro");
        resultado.Texto.Should().NotContain("13");
    }

    /// <summary>Um cartão do usuário do servidor e a importação de uma fatura dele, ainda não gravados.</summary>
    private (Cartao Cartao, ImportacaoFatura Importacao) MontarFatura(Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);

        // O Postgres só grava o instante em UTC, como o TimeProvider da aplicação o dá.
        fixture.Inject(fixture.Create<DateTimeOffset>().ToUniversalTime());

        return (fixture.Freeze<Cartao>(), fixture.Create<ImportacaoFatura>());
    }

    private async Task<DespesasFixasDoMesLidas> ListarAsync(MesReferencia mes)
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarDespesasFixas, mes.Mes, mes.Ano);
        return new DespesasFixasDoMesLidas(resultado.Json);
    }
}
