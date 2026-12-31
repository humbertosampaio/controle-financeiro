using AutoFixture;
using ControleFinanceiro.Application;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

/// <summary>
/// O vínculo automático pelo processo real, com a <see cref="Features.VinculoAutomatico"/> ligada, chamado como o código do
/// agente o chama. Que a ferramenta não é anunciada sem a flag, quem confere é a lista do <c>ServidorMcpTests</c>.
/// </summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class VincularAutomaticamenteToolTests : IAsyncLifetime
{
    private static readonly string[] _criterios = [CriterioSugestao.AliasExtrato.Name, CriterioSugestao.Valor.Name];

    private readonly ServidorMcpFixture _servidor;
    private readonly BancoDeTeste _banco;
    private readonly VinculoDeTeste _vinculo;
    private readonly PagamentoFaturaDeTeste _fatura;
    private McpClient _clienteVinculoAutomatico = null!;

    public VincularAutomaticamenteToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
        _vinculo = new VinculoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
    }

    public async Task InitializeAsync()
    {
        await _servidor.ResetarBancoAsync();
        _clienteVinculoAutomatico = await _servidor.ObterClienteVinculoAutomaticoAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Esquema_Deve_TerOsDoisIdsOMesAConfiancaEOsCriterios()
    {
        McpClientTool ferramenta = await _clienteVinculoAutomatico.ObterFerramentaAsync(Tools.VincularAutomaticamente);

        ferramenta.ProtocolTool.InputSchema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().Equal("idTransacao", "idDespesa", "mes", "ano", "confianca", "criterios");
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_ParUnico_Deve_GravarOVinculoComORegistro(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);

        CallToolResult resultado = await VincularAsync(saida, despesa, NivelConfianca.Media);

        VinculoLido vinculo = new(resultado.Json);
        vinculo.Transacao.Id.Should().Be(saida.Id.Value);
        vinculo.Despesa.Id.Should().Be(despesa.Id.Value);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.PagamentosRealizadosPor(saida.Id).Should().ContainSingle().Which.MesReferencia.Should().Be(saida.MesDespesa);
        gravada.VinculoEhAutomatico(saida.Id).Should().BeTrue();
        VinculoAutomatico registro = gravada.VinculosAutomaticos.Should().ContainSingle().Which;
        registro.IdTransacao.Should().Be(saida.Id);
        registro.Confianca.Should().Be(NivelConfianca.Media);
        registro.Criterios.Itens.Should().Equal(CriterioSugestao.AliasExtrato, CriterioSugestao.Valor);

        // O momento vem do relógio do processo do servidor, que o teste não troca.
        registro.RegistradoEm.Should().BeCloseTo(DateTimeOffset.UtcNow, precision: TimeSpan.FromMinutes(1));
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_PrevistaNaoGravada_Deve_GravarComOMesmoIdEORegistro(Fixture fixture)
    {
        (Transacao saida, DespesaSimples prevista) = await _vinculo.GravarSaidaERecorrenteAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saida, prevista);

        CallToolResult resultado = await VincularAsync(saida, prevista);

        await DeveTerGravadoAsync(resultado, saida, prevista);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_CompraEstornada_Deve_GravarADespesaEstornadaComORegistro(Fixture fixture)
    {
        (TransacaoCartao compra, TransacaoCartao estorno, DespesaAdiada adiada) = await _fatura.GravarCompraEstornadaEDespesaPrevistaAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(compra, adiada);

        CallToolResult resultado = await VincularAsync(compra, adiada);

        new VinculoLido(resultado.Json).Despesa.Id.Should().Be(adiada.Id.Value);
        DespesaAdiada gravada = (DespesaAdiada)await _banco.LerDespesaAsync(adiada);
        gravada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        gravada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
        gravada.VinculoEhAutomatico(compra.Id).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_PrevistaNaoGravadaECompraEstornada_Deve_GravarAPrevistaEstornadaComORegistro(Fixture fixture)
    {
        (TransacaoCartao compra, TransacaoCartao estorno, DespesaAdiada prevista) = await _fatura.GravarCompraEstornadaERecorrenteAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(compra, prevista);

        CallToolResult resultado = await VincularAsync(compra, prevista);

        await DeveTerGravadoAsync(resultado, compra, prevista);
        DespesaAdiada gravada = (DespesaAdiada)await _banco.LerDespesaAsync(prevista);
        gravada.Pagamento.FoiEstornado.Should().BeTrue();
        gravada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        gravada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_CompraEmFaturaPaga_Deve_GravarOVinculoEDevolverADespesaPaga(Fixture fixture)
    {
        (Cartao cartao, TransacaoCartao compra, DespesaAdiada prevista) = await _fatura.GravarCompraERecorrenteAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(compra, prevista);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());
        await _fatura.PagarAsync(saida, cartao, prevista.MesReferencia);

        CallToolResult resultado = await VincularAsync(compra, prevista);

        await DeveTerGravadoAsync(resultado, compra, prevista);
        new VinculoLido(resultado.Json).Despesa.Status.Should().Be(StatusPagamento.Pago.Name);
    }

    // As duas compras são do mês anterior ao da fatura: quem disputa é a fatura, e não o mês da data.
    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraCompraDaMesmaFatura_Deve_DevolverVinculoAmbiguoSemGravar(Fixture fixture)
    {
        (TransacaoCartao compra, DespesaAdiada adiada) = await _fatura.GravarComprasIguaisMesAnteriorEDespesaPrevistaAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(compra, adiada);

        CallToolResult resultado = await VincularAsync(compra, adiada);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.VinculoAmbiguo.Mensagem);
        await DeveContinuarSemVinculoAsync(adiada, compra);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraSaidaLivreDoBeneficiario_Deve_DevolverVinculoAmbiguoSemGravar(Fixture fixture)
    {
        (Transacao saida, _, Despesa despesa) = await GravarDuasSaidasEDespesaAsync(fixture);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.VinculoAmbiguo.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraSaidaDoBeneficiarioJaVinculada_Deve_GravarOVinculo(Fixture fixture)
    {
        (Transacao saida, Transacao outraSaida, Despesa despesa) = await GravarDuasSaidasEDespesaAsync(fixture);
        Despesa outraDespesa = await _vinculo.GravarDespesaAsync(fixture, saida.MesDespesa);
        await _vinculo.GravarVinculoAsync(outraSaida, outraDespesa);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        await DeveTerGravadoAsync(resultado, saida, despesa);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraSaidaDoBeneficiarioPagouFatura_Deve_GravarOVinculo(Fixture fixture)
    {
        (Transacao saida, Transacao outraSaida, Despesa despesa) = await GravarDuasSaidasEDespesaAsync(fixture);
        Cartao cartao = fixture.Create<Cartao>();
        await _fatura.GravarFaturaImportadaAsync(fixture, cartao, cartao.ObterVencimentoNoMes(outraSaida.MesDespesa), valorCompra: outraSaida.Valor);
        await _fatura.PagarAsync(outraSaida, cartao, outraSaida.MesDespesa);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        await DeveTerGravadoAsync(resultado, saida, despesa);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraSaidaDoBeneficiarioEmTransferenciaPropria_Deve_GravarOVinculo(Fixture fixture)
    {
        LancamentoConta linha = _vinculo.MontarSaidaTransferencia(fixture);
        (Transacao saida, Transacao outraSaida, Despesa despesa) = await GravarDuasSaidasEDespesaAsync(
            fixture,
            linha,
            linha.ComIdentidade(fixture.Create<IdentidadeLancamento>()));
        await _vinculo.GravarTransferenciaPropriaAsync(outraSaida);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        await DeveTerGravadoAsync(resultado, saida, despesa);
    }

    // As duas saídas têm a contraparte do beneficiário, e só a outra traz o CNPJ da empresa.
    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraSaidaDoBeneficiarioEhAporte_Deve_GravarOVinculo(Fixture fixture)
    {
        (Empresa empresa, LancamentoConta linhaAporte) = _vinculo.MontarAporte(fixture);
        LancamentoConta linha = linhaAporte
            .ComTextos(fixture.Create<TextoObrigatorio>(), linhaAporte.Contraparte)
            .ComIdentidade(fixture.Create<IdentidadeLancamento>());
        (Transacao saida, _, Despesa despesa) = await GravarDuasSaidasEDespesaAsync(fixture, linha, linhaAporte);
        await _vinculo.GravarEmpresaAsync(empresa);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        await DeveTerGravadoAsync(resultado, saida, despesa);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraSaidaDoBeneficiarioEmOutroMes_Deve_GravarOVinculo(Fixture fixture)
    {
        LancamentoConta linha = fixture.Create<LancamentoConta>().SemCategoria().ComoSaida();
        LancamentoConta linhaOutroMes = linha
            .NaContaComValor(linha.Data.AddMonths(-1), linha.Valor)
            .ComIdentidade(fixture.Create<IdentidadeLancamento>());
        (Transacao saida, _, Despesa despesa) = await GravarDuasSaidasEDespesaAsync(fixture, linha, linhaOutroMes);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        await DeveTerGravadoAsync(resultado, saida, despesa);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraDespesaDoBeneficiarioJaPaga_Deve_GravarOVinculo(Fixture fixture)
    {
        (Transacao saida, Transacao outraSaida, Despesa despesa) = await GravarDuasSaidasEDespesaAsync(fixture);
        Despesa despesaPaga = await _vinculo.GravarDespesaMesmoBeneficiarioAsync(fixture, despesa, saida.MesDespesa);
        await _vinculo.GravarVinculoAsync(outraSaida, despesaPaga);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        await DeveTerGravadoAsync(resultado, saida, despesa);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_SaidaJaPagaOutraDespesa_Deve_DevolverTransacaoJaVinculadaSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);
        await _vinculo.GravarVinculoAsync(saida, await _vinculo.GravarDespesaAsync(fixture, saida.MesDespesa));

        CallToolResult resultado = await VincularAsync(saida, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoJaVinculada.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_SaidaEmTransferenciaPropria_Deve_DevolverAMensagemFixaSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture, _vinculo.MontarSaidaTransferencia(fixture));
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saida, despesa);
        await _vinculo.GravarTransferenciaPropriaAsync(saida);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoEmTransferenciaPropria.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_SaidaEhAporte_Deve_DevolverAMensagemComARazaoSocialSemGravar(Fixture fixture)
    {
        (Empresa empresa, LancamentoConta linha) = _vinculo.MontarAporte(fixture);
        (Transacao aporte, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture, linha);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(aporte, despesa);
        await _vinculo.GravarEmpresaAsync(empresa);

        CallToolResult resultado = await VincularAsync(aporte, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoEhAporte(empresa.RazaoSocial).Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, aporte);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraDespesaPendenteDoBeneficiario_Deve_DevolverVinculoAmbiguoSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);
        await _vinculo.GravarDespesaMesmoBeneficiarioAsync(fixture, despesa, saida.MesDespesa);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.VinculoAmbiguo.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraDespesaPrevistaDoBeneficiario_Deve_DevolverVinculoAmbiguoSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);
        await _vinculo.GravarRecorrenteMesmoBeneficiarioAsync(fixture, despesa);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.VinculoAmbiguo.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    // A fatura da compra já foi importada: a outra prevista está a conferir, e disputa a compra mesmo assim.
    [Theory, DomainAutoData]
    public async Task Vincular_Quando_OutraDespesaAConferirDoBeneficiario_Deve_DevolverVinculoAmbiguoSemGravar(Fixture fixture)
    {
        (Cartao cartao, TransacaoCartao compra, DespesaAdiada prevista) = await _fatura.GravarCompraERecorrenteAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(compra, prevista);
        await _vinculo.GravarRecorrenteNoCreditoMesmoBeneficiarioAsync(fixture, prevista, cartao);

        CallToolResult resultado = await VincularAsync(compra, prevista);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.VinculoAmbiguo.Mensagem);
        await _vinculo.DeveNaoEstarGravadaAsync(prevista);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_TextoNaoIdentificaOBeneficiario_Deve_DevolverBeneficiarioNaoIdentificadoSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.BeneficiarioNaoIdentificado.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    [Theory, DomainAutoData]
    public async Task Vincular_Quando_ParDesfeito_Deve_DevolverVinculoDesfeitoSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);
        await _vinculo.GravarVinculoDesfeitoAsync(saida, despesa);

        CallToolResult resultado = await VincularAsync(saida, despesa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.VinculoDesfeito.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    // As outras sugestões inválidas ficam no VinculoAutomaticoInformadoTests.
    [Theory, DomainAutoData]
    public async Task Vincular_Quando_ConfiancaBaixa_Deve_DevolverSugestaoInvalidaSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);

        CallToolResult resultado = await VincularAsync(saida, despesa, NivelConfianca.Baixa);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.SugestaoInvalida.Mensagem);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    /// <summary>Uma saída da conta que identifica o beneficiário de uma despesa pendente no mês dela, sem outra que dispute.</summary>
    private async Task<(Transacao Saida, Despesa Despesa)> GravarParUnicoAsync(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saida, despesa);
        return (saida, despesa);
    }

    /// <summary>Duas saídas do mesmo dia e com o mesmo texto, que identifica o beneficiário da despesa pendente no mês delas.</summary>
    private async Task<(Transacao Saida, Transacao OutraSaida, Despesa Despesa)> GravarDuasSaidasEDespesaAsync(Fixture fixture)
    {
        LancamentoConta linha = fixture.Create<LancamentoConta>().SemCategoria().ComoSaida();
        return await GravarDuasSaidasEDespesaAsync(fixture, linha, linha.ComIdentidade(fixture.Create<IdentidadeLancamento>()));
    }

    /// <summary>As duas saídas, com o mesmo texto, que identifica o beneficiário da despesa pendente no mês da primeira.</summary>
    private async Task<(Transacao Saida, Transacao OutraSaida, Despesa Despesa)> GravarDuasSaidasEDespesaAsync(
        Fixture fixture,
        LancamentoConta linha,
        LancamentoConta outraLinha)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, linha.Data);
        IReadOnlyList<TransacaoConta> saidas = await _vinculo.GravarExtratoAsync(fixture, [linha, outraLinha]);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saidas[0], despesa);

        return (saidas[0], saidas[1], despesa);
    }

    /// <param name="confianca">A confiança da sugestão, ou nulo para a alta.</param>
    private async Task<CallToolResult> VincularAsync(Transacao transacao, Despesa despesa, NivelConfianca? confianca = null)
    {
        return await _clienteVinculoAutomatico.VincularAutomaticamenteAsync(
            transacao,
            despesa,
            (confianca ?? NivelConfianca.Alta).Name,
            _criterios);
    }

    private async Task DeveTerGravadoAsync(CallToolResult resultado, Transacao saida, Despesa despesa)
    {
        new VinculoLido(resultado.Json).Despesa.Id.Should().Be(despesa.Id.Value);
        (await _banco.LerDespesaAsync(despesa)).VinculoEhAutomatico(saida.Id).Should().BeTrue();
    }

    private async Task DeveContinuarSemVinculoAsync(Despesa despesa, Transacao transacao)
    {
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.UsaTransacao(transacao.Id).Should().BeFalse();
        gravada.VinculosAutomaticos.Should().BeEmpty();
    }
}
