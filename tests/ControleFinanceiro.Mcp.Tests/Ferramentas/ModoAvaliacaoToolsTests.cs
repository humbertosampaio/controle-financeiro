using AutoFixture;
using ControleFinanceiro.Application;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

/// <summary>
/// O servidor em modo de avaliação, no processo que a fixture liga pela flag <see cref="Features.ModoAvaliacao"/> e divide
/// entre os testes, contra o banco da fixture. O vínculo do cenário é gravado pelo servidor da fixture, no modo normal, como
/// a conciliação de verdade.
/// </summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class ModoAvaliacaoToolsTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly VinculoDeTeste _vinculo;
    private readonly PagamentoFaturaDeTeste _fatura;
    private readonly BancoDeTeste _banco;
    private McpClient _clienteAvaliacao = null!;

    public ModoAvaliacaoToolsTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _vinculo = new VinculoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
        _banco = new BancoDeTeste(servidor);
    }

    public async Task InitializeAsync()
    {
        await _servidor.ResetarBancoAsync();
        _clienteAvaliacao = await _servidor.ObterClienteAvaliacaoAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Ferramentas_Deve_SerApenasDeLeitura()
    {
        IList<McpClientTool> ferramentas = await _clienteAvaliacao.ListToolsAsync();

        ferramentas.Should().NotBeEmpty();
        ferramentas.Should().OnlyContain(f => f.ProtocolTool.Annotations!.ReadOnlyHint == true);
        ferramentas.Select(f => f.Name).Should().NotContain(nome => nome.StartsWith("confirmar_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Ferramentas_Quando_VinculoAutomaticoTambemLigado_Deve_SerApenasDeLeitura()
    {
        await using McpClient cliente = await _servidor.IniciarClienteComFeaturesAsync(Features.ModoAvaliacao, Features.VinculoAutomatico);

        IList<McpClientTool> ferramentas = await cliente.ListToolsAsync();

        ferramentas.Should().NotBeEmpty();
        ferramentas.Should().OnlyContain(f => f.ProtocolTool.Annotations!.ReadOnlyHint == true);
    }

    [Theory, DomainAutoData]
    public async Task ListarTransacoesSemVinculo_Quando_SaidaComVinculoConfirmado_Deve_TrazerASaida(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoAsync(saida, despesa);
        MesReferencia mesSaida = saida.Data;

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mesSaida.Mes, mesSaida.Ano);

        new TransacoesDoMesLidas(resultado.Json).Transacoes.Select(t => t.Id).Should().Equal(saida.Id.Value);
    }

    // A compra cobrou a adiada lançada sem recorrente: esse vínculo não é da conciliação da despesa prevista.
    [Theory, DomainAutoData]
    public async Task ListarTransacoesSemVinculo_Quando_CompraCobrouDespesaSemRecorrente_Deve_OmitirACompra(Fixture fixture)
    {
        FaturaDeTeste fatura = await _fatura.GravarAsync(fixture);
        MesReferencia mes = fatura.Saida.Data;

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mes.Mes, mes.Ano);

        new TransacoesDoMesLidas(resultado.Json).Transacoes.Select(t => t.Id).Should().Equal(fatura.Saida.Id.Value);
    }

    [Theory, DomainAutoData]
    public async Task ListarTransacoesSemVinculo_Quando_SaidaVinculadaPeloAgente_Deve_OmitirASaida(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture);
        await _vinculo.GravarVinculoAutomaticoAsync(fixture, saida, despesa);
        MesReferencia mesSaida = saida.MesDespesa;

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mesSaida.Mes, mesSaida.Ano);

        new TransacoesDoMesLidas(resultado.Json).Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task ListarTransacoesSemVinculo_Quando_SaidaPagouFatura_Deve_OmitirASaida(Fixture fixture)
    {
        FaturaDeTeste fatura = await _fatura.GravarAsync(fixture);
        await _fatura.PagarAsync(fatura.Saida, fatura.Cartao, fatura.Adiada.MesReferencia);
        MesReferencia mesSaida = fatura.Saida.MesDespesa;

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mesSaida.Mes, mesSaida.Ano);

        new TransacoesDoMesLidas(resultado.Json).Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task ListarTransacoesSemVinculo_Quando_SaidaEmTransferenciaPropria_Deve_OmitirASaida(Fixture fixture)
    {
        (Transacao saida, _) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture, _vinculo.MontarSaidaTransferencia(fixture));
        await _vinculo.GravarTransferenciaPropriaAsync(saida);
        MesReferencia mesSaida = saida.MesDespesa;

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mesSaida.Mes, mesSaida.Ano);

        new TransacoesDoMesLidas(resultado.Json).Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task ListarTransacoesSemVinculo_Quando_SaidaEhAporte_Deve_OmitirASaida(Fixture fixture)
    {
        (Empresa empresa, LancamentoConta linha) = _vinculo.MontarAporte(fixture);
        (Transacao aporte, _) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture, linha);
        await _vinculo.GravarEmpresaAsync(empresa);
        MesReferencia mesAporte = aporte.MesDespesa;

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarTransacoesSemVinculo, mesAporte.Mes, mesAporte.Ano);

        new TransacoesDoMesLidas(resultado.Json).Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task ListarDespesasPendentes_Quando_DespesaComVinculoConfirmado_Deve_TrazerADespesa(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoAsync(saida, despesa);

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarDespesasPendentes, mes.Mes, mes.Ano);

        new DespesasPendentesDoMesLidas(resultado.Json).DespesasPendentes.Select(d => d.Despesa.Id).Should().Equal(despesa.Id.Value);
    }

    // Antes do vínculo, a fatura já importada deixava a despesa a conferir.
    [Theory, DomainAutoData]
    public async Task ListarDespesasPendentes_Quando_DespesaDoCartaoComVinculoConfirmado_Deve_TrazerADespesaAConferir(Fixture fixture)
    {
        (_, TransacaoCartao compra, DespesaAdiada prevista) = await _fatura.GravarCompraERecorrenteAsync(fixture);
        await _vinculo.GravarVinculoAsync(compra, prevista);
        MesReferencia mes = prevista.MesReferencia;

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarDespesasPendentes, mes.Mes, mes.Ano);

        DespesaPendenteLida pendente = new DespesasPendentesDoMesLidas(resultado.Json).DespesasPendentes.Should().ContainSingle().Subject;
        pendente.Despesa.Id.Should().Be(prevista.Id.Value);
        pendente.AConferir.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public async Task ListarDespesasPendentes_Quando_DespesaVinculadaPeloAgente_Deve_OmitirADespesa(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture);
        MesReferencia mes = saida.MesDespesa;
        await _vinculo.GravarVinculoAutomaticoAsync(fixture, saida, despesa);

        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarDespesasPendentes, mes.Mes, mes.Ano);

        new DespesasPendentesDoMesLidas(resultado.Json).DespesasPendentes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task PreverVinculo_Quando_ParComVinculoConfirmado_Deve_AceitarOParSemGravar(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoAsync(saida, despesa);

        CallToolResult resultado = await _clienteAvaliacao.PreverVinculoAsync(saida, despesa);

        VinculoLido vinculo = new(resultado.Json);
        vinculo.Transacao.Id.Should().Be(saida.Id.Value);
        vinculo.Despesa.Id.Should().Be(despesa.Id.Value);
        await DeveContinuarPagaPelaSaidaAsync(despesa, saida);
    }

    [Theory, DomainAutoData]
    public async Task PreverVinculo_Quando_SaidaComVinculoConfirmadoComOutraDespesa_Deve_AceitarOParSemGravar(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, Despesa despesaVinculada) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoAsync(saida, despesaVinculada);
        Despesa outraDespesa = await _vinculo.GravarDespesaAsync(fixture, mes);

        CallToolResult resultado = await _clienteAvaliacao.PreverVinculoAsync(saida, outraDespesa);

        new VinculoLido(resultado.Json).Despesa.Id.Should().Be(outraDespesa.Id.Value);
        await DeveContinuarPagaPelaSaidaAsync(despesaVinculada, saida);
        await _vinculo.DeveEstarPendenteAsync(outraDespesa, mes);
    }

    [Theory, DomainAutoData]
    public async Task PreverVinculo_Quando_VinculoDesfeito_Deve_AceitarOPar(MesReferencia mes, Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoDesfeitoAsync(saida, despesa);

        CallToolResult resultado = await _clienteAvaliacao.PreverVinculoAsync(saida, despesa);

        new VinculoLido(resultado.Json).Despesa.Id.Should().Be(despesa.Id.Value);
    }

    [Theory, DomainAutoData]
    public async Task PreverVinculo_Quando_CompraCobrouDespesaSemRecorrente_Deve_DevolverTransacaoJaVinculada(MesReferencia mes, Fixture fixture)
    {
        FaturaDeTeste fatura = await _fatura.GravarAsync(fixture);
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);

        CallToolResult resultado = await _clienteAvaliacao.PreverVinculoAsync(fatura.Adiada.Cobranca!.IdTransacao, despesa.Id, mes);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoJaVinculada.Mensagem);
    }

    [Fact]
    public async Task ListarVinculosConfirmados_Quando_ModoNormal_Deve_NaoSerAnunciada()
    {
        IList<McpClientTool> ferramentas = await _servidor.ClienteMcp.ListToolsAsync();

        ferramentas.Select(f => f.Name).Should().NotContain(Tools.ListarVinculosConfirmados);
    }

    [Theory, DomainAutoData]
    public async Task ListarVinculosConfirmados_Quando_ParNoMesApenasPeloDocumento_Deve_TrazerOParComAsMarcas(
        MesReferencia mes,
        DocumentosDeTeste documentos,
        Fixture fixture)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);
        LancamentoConta linha = fixture
            .Create<LancamentoConta>()
            .NaContaComValor(mes.Inicio, valor: -100m)
            .ComTextos((TextoObrigatorio)$"PIX ENVIADO {documentos.Em(FormaDocumento.CpfComPontuacao)}", contraparte: null);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, linha);
        await _vinculo.GravarVinculoAsync(saida, despesa);

        VinculoConfirmadoLido vinculo = (await ListarGabaritoAsync(mes)).Vinculos.Single();

        vinculo.IdTransacao.Should().Be(saida.Id.Value);
        vinculo.IdDespesa.Should().Be(despesa.Id.Value);
        vinculo.DespesaNoMes.Should().BeTrue();
        vinculo.TransacaoNoMes.Should().BeTrue();
        vinculo.ApenasDocumento.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public async Task ListarVinculosConfirmados_Quando_SaidaEmOutroMes_Deve_TrazerOParForaDoMesNosDoisMeses(MesReferencia mes, Fixture fixture)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);
        MesReferencia mesSaida = mes.Posterior();
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().NaContaComValor(mesSaida.Inicio, valor: -100m));
        await _vinculo.GravarVinculoAsync(saida, despesa);

        VinculoConfirmadoLido noMesDespesa = (await ListarGabaritoAsync(mes)).Vinculos.Single();
        VinculoConfirmadoLido noMesSaida = (await ListarGabaritoAsync(mesSaida)).Vinculos.Single();

        noMesDespesa.IdTransacao.Should().Be(saida.Id.Value);
        noMesDespesa.DespesaNoMes.Should().BeTrue();
        noMesDespesa.TransacaoNoMes.Should().BeFalse();
        noMesSaida.IdDespesa.Should().Be(despesa.Id.Value);
        noMesSaida.DespesaNoMes.Should().BeFalse();
        noMesSaida.TransacaoNoMes.Should().BeTrue();
    }

    // A compra cobrou a adiada lançada sem recorrente: o vínculo não é da conciliação da despesa prevista.
    [Theory, DomainAutoData]
    public async Task ListarVinculosConfirmados_Quando_CompraCobrouDespesaSemRecorrente_Deve_DeixarOParDeFora(Fixture fixture)
    {
        FaturaDeTeste fatura = await _fatura.GravarAsync(fixture);

        VinculosConfirmadosDoMesLidos lidos = await ListarGabaritoAsync(fatura.Saida.Data);

        lidos.Vinculos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task ListarVinculosConfirmados_Quando_VinculadoPeloAgente_Deve_DeixarOParDeFora(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture);
        MesReferencia mes = saida.MesDespesa;
        await _vinculo.GravarVinculoAutomaticoAsync(fixture, saida, despesa);

        VinculosConfirmadosDoMesLidos lidos = await ListarGabaritoAsync(mes);

        lidos.Vinculos.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarVinculosConfirmados_Quando_MesInvalido_Deve_DevolverApenasOErro()
    {
        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarVinculosConfirmados, mes: 13, ano: 2026);

        resultado.Json.Select(campo => campo.Key).Should().Equal("erro");
    }

    private async Task<VinculosConfirmadosDoMesLidos> ListarGabaritoAsync(MesReferencia mes)
    {
        CallToolResult resultado = await _clienteAvaliacao.ChamarDoMesAsync(Tools.ListarVinculosConfirmados, mes.Mes, mes.Ano);
        return new VinculosConfirmadosDoMesLidos(resultado.Json);
    }

    private async Task DeveContinuarPagaPelaSaidaAsync(Despesa despesa, Transacao saida)
    {
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.TransacaoVinculoConfirmado.Should().HaveValue(saida.Id);
    }
}
