using AutoFixture;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

/// <summary>Os candidatos a pagamento de fatura pelo processo real, como o modelo os recebe para pagar a fatura.</summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class ListarCandidatosPagamentoFaturaToolTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly PagamentoFaturaDeTeste _fatura;

    public ListarCandidatosPagamentoFaturaToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _fatura = new PagamentoFaturaDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Anotacoes_Deve_SerDeLeituraIdempotenteEFechada()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.ListarCandidatosPagamentoFatura);

        ToolAnnotations anotacoes = ferramenta.ProtocolTool.Annotations!;
        anotacoes.ReadOnlyHint.Should().BeTrue();
        anotacoes.IdempotentHint.Should().BeTrue();
        anotacoes.OpenWorldHint.Should().BeFalse();
    }

    [Fact]
    public async Task Esquema_Deve_PedirOAnoEOMes()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.ListarCandidatosPagamentoFatura);

        ferramenta.ProtocolTool.InputSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("mes", "ano");
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaComOTotalNoVencimento_Deve_DevolverOCandidato(Fixture fixture)
    {
        CandidatoPagamentoFaturaGravado candidatoGravado = await _fatura.GravarCandidatoPagamentoFaturaAsync(fixture);

        CallToolResult resultado = await _servidor.ClienteMcp.ListarCandidatosPagamentoFaturaAsync(candidatoGravado.Vencimento.Mes);

        CandidatosPagamentoFaturaLidos lidos = new(resultado.Json);
        lidos.Mes.Should().Be(candidatoGravado.Vencimento.Mes.ToString());
        CandidatoPagamentoFaturaLido lido = lidos.Candidatos.Should().ContainSingle().Subject;
        lido.Transacao.Id.Should().Be(candidatoGravado.Saida.Id.Value);
        lido.IdCartao.Should().Be(candidatoGravado.Cartao.Id.Value);
        lido.Banco.Should().Be(candidatoGravado.Cartao.Banco.Name);
        lido.Vencimento.Should().Be(candidatoGravado.Vencimento);
        lido.Total.Should().Be(100m);
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaEmTransferenciaPropria_Deve_OmitirOCandidato(Fixture fixture)
    {
        VinculoDeTeste vinculo = new(_servidor);
        CandidatoPagamentoFaturaGravado candidatoGravado = await _fatura.GravarCandidatoPagamentoFaturaAsync(fixture, vinculo.MontarSaidaTransferencia(fixture));
        await vinculo.GravarTransferenciaPropriaAsync(candidatoGravado.Saida);

        CallToolResult resultado = await _servidor.ClienteMcp.ListarCandidatosPagamentoFaturaAsync(candidatoGravado.Vencimento.Mes);

        new CandidatosPagamentoFaturaLidos(resultado.Json).Candidatos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_SaidaEhAporte_Deve_OmitirOCandidato(Fixture fixture)
    {
        VinculoDeTeste vinculo = new(_servidor);
        (Empresa empresa, LancamentoConta linha) = vinculo.MontarAporte(fixture);
        CandidatoPagamentoFaturaGravado candidatoGravado = await _fatura.GravarCandidatoPagamentoFaturaAsync(fixture, linha);
        await vinculo.GravarEmpresaAsync(empresa);

        CallToolResult resultado = await _servidor.ClienteMcp.ListarCandidatosPagamentoFaturaAsync(candidatoGravado.Vencimento.Mes);

        new CandidatosPagamentoFaturaLidos(resultado.Json).Candidatos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Listar_Quando_FaturaJaPaga_Deve_OmitirOCandidato(Fixture fixture)
    {
        CandidatoPagamentoFaturaGravado candidatoGravado = await _fatura.GravarCandidatoPagamentoFaturaAsync(fixture);
        await _fatura.PagarAsync(candidatoGravado.Saida, candidatoGravado.Cartao, candidatoGravado.Vencimento.Mes);

        CallToolResult resultado = await _servidor.ClienteMcp.ListarCandidatosPagamentoFaturaAsync(candidatoGravado.Vencimento.Mes);

        new CandidatosPagamentoFaturaLidos(resultado.Json).Candidatos.Should().BeEmpty();
    }

    // O final do cartão fica de fora: o prever_pagamento_fatura pede só o id de um cartão da fatura.
    [Theory, DomainAutoData]
    public async Task Listar_Deve_NaoMandarOFinalDoCartao(Fixture fixture)
    {
        CandidatoPagamentoFaturaGravado candidatoGravado = await _fatura.GravarCandidatoPagamentoFaturaAsync(fixture);

        CallToolResult resultado = await _servidor.ClienteMcp.ListarCandidatosPagamentoFaturaAsync(candidatoGravado.Vencimento.Mes);

        JsonObject candidato = resultado.Json["candidatos"]!.AsArray().Single()!.AsObject();
        candidato.Select(campo => campo.Key).Should().NotContain("final");
        candidato["transacao"]!.AsObject().Select(campo => campo.Key).Should().NotContain("final");
    }

    [Fact]
    public async Task Listar_Quando_MesInvalido_Deve_DevolverApenasOErroSemRepetirOMes()
    {
        CallToolResult resultado = await _servidor.ClienteMcp.ChamarDoMesAsync(Tools.ListarCandidatosPagamentoFatura, mes: 13, ano: 2026);

        resultado.IsError.Should().NotBe(true);
        resultado.Json.Select(campo => campo.Key).Should().Equal("erro");
        resultado.Texto.Should().NotContain("13");
    }
}
