using AutoFixture;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using CSharpFunctionalExtensions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

/// <summary>
/// A confirmação do vínculo pelo processo real, chamada como o cliente a envia depois que o usuário aprova: grava só
/// quando o resumo é o da prévia e nada mudou entre as duas etapas.
/// </summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class ConfirmarVinculoToolTests : IAsyncLifetime
{
    private readonly ServidorMcpFixture _servidor;
    private readonly BancoDeTeste _banco;
    private readonly VinculoDeTeste _vinculo;
    private readonly PagamentoFaturaDeTeste _fatura;

    public ConfirmarVinculoToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
        _vinculo = new VinculoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // O resumo vem primeiro, para ser o que o usuário lê primeiro no pedido de aprovação.
    [Fact]
    public async Task Esquema_Deve_TerOResumoOsDoisIdsEOMes()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.ConfirmarVinculo);

        ferramenta.ProtocolTool.InputSchema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().Equal("resumo", "idTransacao", "idDespesa", "mes", "ano");
    }

    [Fact]
    public async Task Meta_Deve_PedirAInteracaoDoUsuario()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.ConfirmarVinculo);

        ferramenta.ProtocolTool.Meta![ServidorMcpFixture.MetaInteracaoDoUsuario]!.GetValue<bool>().Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_ResumoDaPrevia_Deve_GravarEDevolverOVinculo(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        string resumo = await PreverAsync(transacao, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        VinculoLido vinculo = new(resultado.Json);
        vinculo.Transacao.Id.Should().Be(transacao.Id.Value);
        vinculo.Despesa.Id.Should().Be(despesa.Id.Value);
        vinculo.Resumo.Should().Be(resumo);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.PagamentosRealizadosPor(transacao.Id).Should().ContainSingle().Which.MesReferencia.Should().Be(mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_PrevistaNaoGravada_Deve_GravarComOMesmoId(Fixture fixture)
    {
        (Transacao transacao, DespesaSimples prevista) = await _vinculo.GravarSaidaERecorrenteAsync(fixture);
        string resumo = await PreverAsync(transacao, prevista);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, prevista, resumo);

        new VinculoLido(resultado.Json).Despesa.Id.Should().Be(prevista.Id.Value);
        DespesaSimples gravada = (DespesaSimples)await _banco.LerDespesaAsync(prevista);
        gravada.IdDespesaRecorrente.Should().Be(prevista.IdDespesaRecorrente);
        gravada.MesReferencia.Should().Be(prevista.MesReferencia);
        gravada.Pagamento.IdTransacao.Should().Be(transacao.Id);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_PrevistaNaoGravadaECompraEstornada_Deve_GravarEstornada(Fixture fixture)
    {
        (TransacaoCartao compra, TransacaoCartao estorno, DespesaAdiada prevista) = await _fatura.GravarCompraEstornadaERecorrenteAsync(fixture);
        string resumo = await PreverAsync(compra, prevista);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(compra, prevista, resumo);

        new VinculoLido(resultado.Json).Despesa.Status.Should().Be(StatusPagamento.Estornado.Name);
        DespesaAdiada gravada = (DespesaAdiada)await _banco.LerDespesaAsync(prevista);
        gravada.Pagamento.FoiEstornado.Should().BeTrue();
        gravada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        gravada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_ResumoDaPrevistaAlterado_Deve_NaoGravarAPrevista(Fixture fixture, string resumoAlterado)
    {
        (Transacao transacao, DespesaSimples prevista) = await _vinculo.GravarSaidaERecorrenteAsync(fixture);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, prevista, resumoAlterado);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.ResumoDivergente.Mensagem);
        await _vinculo.DeveNaoEstarGravadaAsync(prevista);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_DespesaDeOutroMes_Deve_DevolverDespesaNaoEncontradaSemGravar(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        string resumo = await PreverAsync(transacao, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao.Id, despesa.Id, mes.Posterior(), resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.DespesaNaoEncontrada.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_CompraEstornada_Deve_GravarADespesaEstornada(Fixture fixture)
    {
        (TransacaoCartao compra, TransacaoCartao estorno, DespesaAdiada adiada) = await _fatura.GravarCompraEstornadaEDespesaPrevistaAsync(fixture);
        string resumo = await PreverAsync(compra, adiada);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(compra, adiada, resumo);

        new VinculoLido(resultado.Json).Resumo.Should().Be(resumo);
        DespesaAdiada gravada = (DespesaAdiada)await _banco.LerDespesaAsync(adiada);
        gravada.Pagamento.FoiEstornado.Should().BeTrue();
        gravada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        gravada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_ResumoAlterado_Deve_DevolverResumoDivergenteSemGravar(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        string resumo = await PreverAsync(transacao, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(
            transacao,
            despesa,
            resumo.Replace("despesa", "despesas", StringComparison.Ordinal));

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.ResumoDivergente.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_ResumoComOAvisoDoVinculoDesfeito_Deve_GravarETirarORegistro(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        await _vinculo.GravarVinculoDesfeitoAsync(transacao, despesa);
        CallToolResult previa = await _servidor.ClienteMcp.PreverRefazendoVinculoDesfeitoAsync(transacao, despesa);
        string resumo = new VinculoLido(previa.Json).Resumo;

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        new VinculoLido(resultado.Json).Resumo.Should().Be(resumo);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.PagamentosRealizadosPor(transacao.Id).Should().ContainSingle().Which.MesReferencia.Should().Be(mes);
        gravada.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_SaidaEntrouEmTransferenciaPropria_Deve_DevolverAMensagemFixaSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture, _vinculo.MontarSaidaTransferencia(fixture));
        string resumo = await PreverAsync(saida, despesa);
        await _vinculo.GravarTransferenciaPropriaAsync(saida);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(saida, despesa, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoEmTransferenciaPropria.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, saida.MesDespesa);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_SaidaPassouASerAporte_Deve_DevolverAMensagemComARazaoSocialSemGravar(Fixture fixture)
    {
        (Empresa empresa, LancamentoConta linha) = _vinculo.MontarAporte(fixture);
        (Transacao aporte, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture, linha);
        string resumo = await PreverAsync(aporte, despesa);
        await _vinculo.GravarEmpresaAsync(empresa);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(aporte, despesa, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoEhAporte(empresa.RazaoSocial).Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, aporte.MesDespesa);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_TransacaoVinculadaPeloAgente_Deve_DevolverTransacaoJaVinculadaEManterORegistro(Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture);
        string resumo = await PreverAsync(transacao, despesa);
        VinculoAutomatico registro = await _vinculo.GravarVinculoAutomaticoAsync(fixture, transacao, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoJaVinculada.Mensagem);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.VinculosAutomaticos.Should().Equal(registro);
        gravada.VinculoEhAutomatico(transacao.Id).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_VinculoDoAgenteFoiDesfeito_Deve_GravarETirarORegistroAutomatico(Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaDoMesmoMesAsync(fixture);
        await _vinculo.GravarVinculoAutomaticoAsync(fixture, transacao, despesa);
        await _vinculo.DesfazerVinculoAsync(transacao, despesa);
        CallToolResult previa = await _servidor.ClienteMcp.PreverRefazendoVinculoDesfeitoAsync(transacao, despesa);
        string resumo = new VinculoLido(previa.Json).Resumo;

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        new VinculoLido(resultado.Json).Resumo.Should().Be(resumo);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.UsaTransacao(transacao.Id).Should().BeTrue();
        gravada.VinculosAutomaticos.Should().BeEmpty();
    }

    // A prévia é de antes de o vínculo ser desfeito: o usuário não leu o aviso.
    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_ResumoSemOAvisoDoVinculoDesfeito_Deve_DevolverResumoDivergenteSemGravar(
        MesReferencia mes,
        Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        string resumoSemAviso = await PreverAsync(transacao, despesa);
        await _vinculo.GravarVinculoDesfeitoAsync(transacao, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumoSemAviso);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.ResumoDivergente.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.VinculoFoiDesfeito(transacao.Id).Should().BeTrue();
    }

    // O resumo de uma despesa não serve para confirmar outra, mesmo que o usuário tenha aprovado o texto.
    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_ResumoDeOutraDespesa_Deve_DevolverResumoDivergenteSemGravar(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        Despesa outra = await _vinculo.GravarDespesaAsync(fixture, mes);
        string resumoDaOutra = await PreverAsync(transacao, outra);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumoDaOutra);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.ResumoDivergente.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
        await _vinculo.DeveEstarPendenteAsync(outra, mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_DespesaPagaPorOutraSaidaDepoisDaPrevia_Deve_DevolverDespesaJaPagaSemGravar(
        MesReferencia mes,
        Fixture fixture)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);
        IReadOnlyList<Transacao> saidas = await _vinculo.GravarExtratoAsync(
            fixture,
            fixture.CreateMany<LancamentoConta>(2).Select(lancamento => lancamento.SemCategoria().ComoSaida()).ToArray());
        (Transacao transacao, Transacao outraSaida) = (saidas[0], saidas[1]);
        string resumo = await PreverAsync(transacao, despesa);
        await _vinculo.GravarVinculoAsync(outraSaida, despesa);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.DespesaJaPaga.Mensagem);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.PagamentosRealizadosPor(transacao.Id).Should().BeEmpty();
        gravada.PagamentosRealizadosPor(outraSaida.Id).Should().ContainSingle().Which.MesReferencia.Should().Be(mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_TransacaoVinculadaAOutraDespesaDepoisDaPrevia_Deve_DevolverTransacaoJaVinculadaSemGravar(
        MesReferencia mes,
        Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        Despesa outra = await _vinculo.GravarDespesaAsync(fixture, mes);
        string resumo = await PreverAsync(transacao, despesa);
        await _vinculo.GravarVinculoAsync(transacao, outra);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoJaVinculada.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_DuasVezes_Deve_DevolverTransacaoJaVinculada(MesReferencia mes, Fixture fixture)
    {
        (Transacao transacao, Despesa despesa) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        string resumo = await PreverAsync(transacao, despesa);
        await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoJaVinculada.Mensagem);
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.PagamentosRealizadosPor(transacao.Id).Should().ContainSingle().Which.MesReferencia.Should().Be(mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_TransacaoNaoExiste_Deve_DevolverTransacaoNaoEncontrada(
        MesReferencia mes,
        Fixture fixture,
        IdTransacao inexistente,
        string resumo)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(inexistente, despesa.Id, mes, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.TransacaoNaoEncontrada.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_DespesaNaoExiste_Deve_DevolverDespesaNaoEncontrada(
        MesReferencia mes,
        Fixture fixture,
        IdDespesa inexistente,
        string resumo)
    {
        (Transacao transacao, _) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao.Id, inexistente, mes, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.DespesaNaoEncontrada.Mensagem);
    }

    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_DespesaDeOutroUsuario_Deve_DevolverDespesaNaoEncontradaSemGravar(
        Usuario outroUsuario,
        MesReferencia mes,
        Fixture fixture,
        string resumo)
    {
        (Transacao transacao, _) = await _vinculo.GravarSaidaEDespesaAsync(fixture, mes);
        Despesa deOutroUsuario = await _vinculo.GravarDespesaDeOutroUsuarioAsync(fixture, outroUsuario, mes);

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, deOutroUsuario, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Consulta.DespesaNaoEncontrada.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(deOutroUsuario, mes);
    }

    // O lançamento gerado tem valor positivo: é uma entrada.
    [Theory, DomainAutoData]
    public async Task Confirmar_Quando_TransacaoDeEntrada_Deve_DevolverErroDaRegraSemGravar(MesReferencia mes, Fixture fixture, string resumo)
    {
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, mes);
        Transacao entrada = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria());

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(entrada, despesa, resumo);

        ErroLido.DoEnvelope(resultado.Json).Mensagem.Should().Be(ErrosParaModelo.Vinculo.TransacaoNaoEhSaida.Mensagem);
        await _vinculo.DeveEstarPendenteAsync(despesa, mes);
    }


    private async Task<string> PreverAsync(Transacao transacao, Despesa despesa)
    {
        CallToolResult previa = await _servidor.ClienteMcp.PreverVinculoAsync(transacao, despesa);
        return new VinculoLido(previa.Json).Resumo;
    }
}
