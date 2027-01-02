using AutoFixture;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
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

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

/// <summary>A prévia do vínculo pelo processo real: devolve o vínculo e o resumo, e nunca grava.</summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class PreverVinculoToolTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly VinculoDeTeste _vinculo;
    private readonly PagamentoFaturaDeTeste _fatura;
    private readonly BancoDeTeste _banco;

    public PreverVinculoToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _vinculo = new VinculoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
        _banco = new BancoDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // O serviço é ligado pelo SDK: aparecendo aqui, o modelo teria de preenchê-lo.
    [Fact]
    public async Task Esquema_Deve_TerOsDoisIdsEOMesObrigatoriosEORefazerOpcional()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.PreverVinculo);

        JsonElement esquema = ferramenta.ProtocolTool.InputSchema;
        esquema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().BeEquivalentTo("idTransacao", "idDespesa", "mes", "ano", "refazerVinculoDesfeito");
        esquema
            .GetProperty("required")
            .EnumerateArray()
            .Select(p => p.GetString())
            .Should().BeEquivalentTo("idTransacao", "idDespesa", "mes", "ano");
    }

    // Só a ferramenta que grava pede a aprovação do usuário: a prévia corre sem interrupção.
    [Fact]
    public async Task Meta_Deve_NaoPedirAInteracaoDoUsuario()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.PreverVinculo);

        (ferramenta.ProtocolTool.Meta?.ContainsKey(ServidorMcpFixture.MetaInteracaoDoUsuario) ?? false).Should().BeFalse();
    }

    [Theory, TextoSemDocumentoAutoData]
    public async Task Prever_Deve_DevolverOVinculoComOResumo(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(transacao, despesa);

        VinculoLido vinculo = new(resultado.Json);
        vinculo.Transacao.Id.Should().Be(transacao.Id.Value);
        vinculo.Despesa.Id.Should().Be(despesa.Id.Value);
        vinculo.Despesa.Status.Should().Be(StatusPagamento.Pago.Name);
        vinculo.ValorProjetado.Should().Be(despesa.PagamentoDoMes(mes).Value.ValorProjetado);
        vinculo.Resumo.Should().Contain(despesa.Descricao).And.NotContain(transacao.Id.Value.ToString());
    }

    [Theory, DomainAutoData]
    public async Task Prever_Deve_NaoGravar(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);

        await _servidor.ClienteMcp.PreverVinculoAsync(transacao, despesa);

        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_PrevistaNaoGravada_Deve_DevolverOVinculoSemGravar(Fixture fixture)
    {
        (Transacao transacao, DespesaSimples prevista) = await _vinculo.GravarSaidaERecorrenteAsync(fixture);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(transacao, prevista);

        VinculoLido vinculo = new(resultado.Json);
        vinculo.Despesa.Id.Should().Be(prevista.Id.Value);
        vinculo.Despesa.Status.Should().Be(StatusPagamento.Pago.Name);
        await _vinculo.DeveNaoEstarGravadaAsync(prevista);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_CompraLigadaOcupouOLugarDaPrevista_Deve_DevolverDespesaNaoEncontrada(Fixture fixture)
    {
        DespesaAdiada substituida = await _fatura.GravarCompraLigadaAsync(fixture);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(saida, substituida);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.DespesaNaoEncontrada.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_DespesaDeOutroMes_Deve_DevolverDespesaNaoEncontrada(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(transacao.Id, despesa.Id, mes.Posterior());

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.DespesaNaoEncontrada.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_MesInvalido_Deve_DevolverMesInvalido(IdTransacao idTransacao, IdDespesa idDespesa, MesReferencia mes)
    {
        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(idTransacao, idDespesa, mes: 13, mes.Ano);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.MesInvalido.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_CompraEstornada_Deve_DevolverADespesaEstornadaSemGravar(Fixture fixture)
    {
        (TransacaoCartao compra, _, DespesaAdiada adiada) = await _fatura.GravarCompraEstornadaEDespesaPrevistaAsync(fixture);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(compra, adiada);

        VinculoLido vinculo = new(resultado.Json);
        vinculo.Despesa.Status.Should().Be(StatusPagamento.Estornado.Name);
        vinculo.Resumo.Should().EndWith("A compra foi estornada na mesma fatura, e a despesa fica estornada.");
        await _fatura.DeveEstarPendenteAsync(adiada);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_CompraEmFaturaPaga_Deve_DevolverADespesaPaga(Fixture fixture)
    {
        (Cartao cartao, TransacaoCartao compra, DespesaAdiada prevista) = await _fatura.GravarCompraERecorrenteAsync(fixture);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());
        await _fatura.PagarAsync(saida, cartao, prevista.MesReferencia);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(compra, prevista);

        new VinculoLido(resultado.Json).Despesa.Status.Should().Be(StatusPagamento.Pago.Name);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_VinculoDesfeito_Deve_DevolverVinculoDesfeito(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoDesfeitoAsync(transacao, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(transacao, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.VinculoDesfeito.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_RefazVinculoDesfeito_Deve_AvisarNoResumo(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoDesfeitoAsync(transacao, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverRefazendoVinculoDesfeitoAsync(transacao, despesa);

        new VinculoLido(resultado.Json).Resumo.Should().EndWith("este vínculo já tinha sido desfeito e está sendo refeito.");
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_TransacaoNaoExiste_Deve_DevolverTransacaoNaoEncontrada(
        MesReferencia mes,
        Fixture fixture,
        IdTransacao inexistente)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(inexistente, despesa.Id, mes);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.TransacaoNaoEncontrada.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_DespesaNaoExiste_Deve_DevolverDespesaNaoEncontrada(MesReferencia mes, Fixture fixture, IdDespesa inexistente)
    {
        (Transacao transacao, _) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(transacao.Id, inexistente, mes);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.DespesaNaoEncontrada.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_DespesaDeOutroUsuario_Deve_DevolverDespesaNaoEncontrada(
        Usuario outroUsuario,
        MesReferencia mes,
        Fixture fixture)
    {
        (Transacao transacao, _) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        Despesa deOutroUsuario = await _vinculo.GravarDespesaDeOutroUsuarioAsync(fixture, outroUsuario, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(transacao, deOutroUsuario);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.DespesaNaoEncontrada.Mensagem);
    }

    // O lançamento gerado tem valor positivo: é uma entrada.
    [Theory, DomainAutoData]
    public async Task Prever_Quando_TransacaoDeEntrada_Deve_DevolverErroDaRegra(MesReferencia mes, Fixture fixture)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);
        Transacao entrada = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria());

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(entrada, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoNaoEhSaida.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Prever_Quando_PrevistaVenceNaFaturaSeguinte_Deve_DevolverFaturaIncompativelSemGravar(Fixture fixture)
    {
        (_, TransacaoCartao compra, DespesaAdiada prevista) = await _fatura.GravarCompraERecorrenteAsync(fixture);
        MesReferencia mesSeguinte = compra.MesDespesa.Posterior();
        IdDespesa idPrevistaSeguinte = IdDespesa.DaRecorrente(prevista.IdDespesaRecorrente!.Value, mesSeguinte);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(compra.Id, idPrevistaSeguinte, mesSeguinte);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.FaturaIncompativel.Mensagem);
        (await _banco.ContarDespesasAsync(compra.IdUsuario)).Should().Be(0);
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public async Task Prever_Deve_DevolverOResumoSemODocumento(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        MesReferencia mes,
        Fixture fixture)
    {
        fixture.Inject((TextoObrigatorio)$"LOJA {documentos.Em(forma)}");
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.PreverVinculoAsync(transacao, despesa);

        new VinculoLido(resultado.Json).Resumo
            .Should().NotContain(documentos.Em(forma))
            .And.Contain($"LOJA {documentos.Mascarado(forma)}");
    }
}
