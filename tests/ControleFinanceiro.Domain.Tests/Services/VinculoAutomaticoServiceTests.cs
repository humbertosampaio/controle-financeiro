using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.Tests.Shared.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class VinculoAutomaticoServiceTests
{
    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_ParUnico_Deve_PagarERegistrar(DespesaSimples despesa, CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico registro = cenario.CriarRegistro(cenario.Saida);

        UnitResult<Erro> result = Vincular(cenario, despesa, saidasLivresMes: [cenario.Saida], despesasPendentesMes: [despesa], registro);

        result.Should().Succeed();
        despesa.Pagamento.IdTransacao.Should().Be(cenario.Saida.Id);
        despesa.Pagamento.ValorEfetivo.Should().Be(cenario.Saida.ValorAbsoluto);
        despesa.VinculosAutomaticos.Should().Equal(registro);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_PendenteEOutraInstanciaDaMesmaPrevista_Deve_Vincular(DespesaSimples despesa, CenarioVinculoAutomatico cenario)
    {
        DespesaSimples outraInstancia = despesa.PrevistaDeNovo();

        UnitResult<Erro> result = Vincular(cenario, despesa, saidasLivresMes: [cenario.Saida], despesasPendentesMes: [outraInstancia]);

        result.Should().Succeed();
        despesa.Pagamento.IdTransacao.Should().Be(cenario.Saida.Id);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_AdiadaECompraDoCartao_Deve_CobrarERegistrar(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        CenarioVinculoAutomatico cenario)
    {
        TransacaoCartao compra = cenario.CriarCompra(cartao);

        VinculoAutomatico registro = cenario.Vincular(compra, despesa, cartao);

        despesa.Cobranca.Should().Be(new Cobranca(compra.Id, compra.ValorAbsoluto));
        despesa.VinculosAutomaticos.Should().Equal(registro);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_OutrosDoMesSaoDeOutroBeneficiario_Deve_Vincular(
        DespesaSimples despesa,
        CenarioVinculoAutomatico cenario,
        Fixture fixture)
    {
        fixture.Inject(IdBeneficiario.FromNewVersion7Guid());
        DespesaSimples despesaOutroBeneficiario = fixture.Create<DespesaSimples>();

        UnitResult<Erro> result = Vincular(
            cenario,
            despesa,
            saidasLivresMes: [cenario.Saida, cenario.SaidaNaoIdentificada],
            despesasPendentesMes: [despesa, despesaOutroBeneficiario]);

        result.Should().Succeed();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_TextoNaoIdentificaOBeneficiario_Deve_RetornarErroSemMudarNada(
        DespesaSimples despesa,
        CenarioVinculoAutomatico cenario)
    {
        Pagamento pendente = despesa.Pagamento;
        TransacaoConta saida = cenario.SaidaNaoIdentificada;

        UnitResult<Erro> result = VinculoAutomaticoService.Vincular(
            saida,
            despesa,
            cenario.Beneficiario,
            saidasLivresMes: [saida],
            despesasPendentesMes: [despesa],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            cenario.CriarRegistro(saida));

        result.Should().FailWith(ErroBeneficiarioNaoIdentificado.Instancia);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_DespesaDeOutroMes_Deve_RetornarNaoAguardaVinculoSemMudarNada(
        DateOnly data,
        CenarioVinculoAutomatico cenario,
        Fixture fixture)
    {
        fixture.Inject(data.AddMonths(1));
        DespesaSimples despesaMesSeguinte = fixture.Create<DespesaSimples>();
        Pagamento pendente = despesaMesSeguinte.Pagamento;

        UnitResult<Erro> result = Vincular(cenario, despesaMesSeguinte, saidasLivresMes: [cenario.Saida], despesasPendentesMes: []);

        result.Should().FailWith(ErroDespesaNaoAguardaVinculo.Instancia);
        DeveContinuarComo(despesaMesSeguinte, pendente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_AvulsaPagaSemTransacao_Deve_RetornarNaoAguardaVinculoSemMudarNada(
        DespesaSimples modelo,
        CenarioVinculoAutomatico cenario)
    {
        DespesaSimples despesa = modelo.SemRecorrente();
        Pagamento pago = despesa.Pagamento;

        UnitResult<Erro> result = Vincular(cenario, despesa, saidasLivresMes: [cenario.Saida], despesasPendentesMes: []);

        result.Should().FailWith(ErroDespesaNaoAguardaVinculo.Instancia);
        DeveContinuarComo(despesa, pago);
    }

    // A compra é do mês da despesa pela data, e a fatura que a trouxe vence no seguinte.
    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_CompraDeOutraFatura_Deve_RetornarNaoAguardaVinculoSemMudarNada(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        CenarioVinculoAutomatico cenario)
    {
        TransacaoCartao compra = cenario.CriarCompraFaturaSeguinte(cartao);

        UnitResult<Erro> result = VinculoAutomaticoService.Vincular(
            compra,
            despesa,
            cenario.Beneficiario,
            saidasLivresMes: [compra],
            despesasPendentesMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: cartao.MontarCartoesUsuario(),
            cenario.CriarRegistro(compra));

        result.Should().FailWith(ErroDespesaNaoAguardaVinculo.Instancia);
        despesa.Cobranca.Should().BeNull();
        despesa.VinculosAutomaticos.Should().BeEmpty();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_OutraSaidaIdentificaOBeneficiario_Deve_RetornarAmbiguoSemMudarNada(
        DespesaSimples despesa,
        CenarioVinculoAutomatico cenario)
    {
        Pagamento pendente = despesa.Pagamento;

        UnitResult<Erro> result = Vincular(
            cenario,
            despesa,
            saidasLivresMes: [cenario.Saida, cenario.OutraSaida],
            despesasPendentesMes: [despesa]);

        result.Should().FailWith(ErroVinculoAmbiguo.Instancia);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_OutraDespesaDoBeneficiarioPendente_Deve_RetornarAmbiguoSemMudarNada(
        DespesaSimples despesa,
        DespesaSimples outraDespesa,
        CenarioVinculoAutomatico cenario)
    {
        Pagamento pendente = despesa.Pagamento;

        UnitResult<Erro> result = Vincular(
            cenario,
            despesa,
            saidasLivresMes: [cenario.Saida],
            despesasPendentesMes: [despesa, outraDespesa]);

        result.Should().FailWith(ErroVinculoAmbiguo.Instancia);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_TransacaoJaUsada_Deve_RetornarErroComADespesaSemMudarNada(
        DespesaSimples despesa,
        DespesaSimples despesaQueUsa,
        CenarioVinculoAutomatico cenario)
    {
        Pagamento pendente = despesa.Pagamento;
        CenarioVinculoAutomatico.VincularAMao(cenario.Saida, despesaQueUsa);

        UnitResult<Erro> result = VinculoAutomaticoService.Vincular(
            cenario.Saida,
            despesa,
            cenario.Beneficiario,
            saidasLivresMes: [],
            despesasPendentesMes: [despesa],
            despesaQueUsaATransacao: despesaQueUsa,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            cenario.CriarRegistro(cenario.Saida));

        result.Should().Fail();
        result.Error.Should().BeOfType<ErroTransacaoJaVinculada>().Which.IdDespesa.Should().Be(despesaQueUsa.Id);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_SaidaPagouFatura_Deve_RetornarErroComOPagamentoSemMudarNada(
        DespesaSimples despesa,
        Cartao cartao,
        MesReferencia mesFatura,
        CenarioVinculoAutomatico cenario)
    {
        Pagamento pendente = despesa.Pagamento;
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesFatura, cenario.Saida.Id, cenario.Saida.Data);

        UnitResult<Erro> result = VinculoAutomaticoService.Vincular(
            cenario.Saida,
            despesa,
            cenario.Beneficiario,
            saidasLivresMes: [],
            despesasPendentesMes: [despesa],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            cenario.CriarRegistro(cenario.Saida));

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoPagouFatura>()
            .Which.IdPagamentoFatura.Should().Be(pagamentosFaturas.Criados.Single().Id);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, TransferenciaBeneficiarioUnicoAutoData]
    public void Vincular_Quando_SaidaEmTransferenciaPropria_Deve_RetornarErroComATransferenciaSemMudarNada(
        DespesaSimples despesa,
        CenarioTransferencia cenarioTransferencia,
        CenarioVinculoAutomatico cenario,
        LancamentoConta linha)
    {
        Pagamento pendente = despesa.Pagamento;
        string textoAlias = cenario.Beneficiario.Aliases[0].Alias.TextoOriginal;
        TransferenciaPropria transferencia = cenarioTransferencia.Transferir(linha.ComTextos(linha.Descricao, textoAlias));
        TransacaoConta saida = cenarioTransferencia.ObterTransacao(transferencia.IdSaida);

        UnitResult<Erro> result = VinculoAutomaticoService.Vincular(
            saida,
            despesa,
            cenario.Beneficiario,
            saidasLivresMes: [],
            despesasPendentesMes: [despesa],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            cenarioTransferencia.Transferencias,
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            cenario.CriarRegistro(saida));

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEmTransferenciaPropria>()
            .Which.IdTransferenciaPropria.Should().Be(transferencia.Id);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, TransferenciaBeneficiarioUnicoAutoData]
    public void Vincular_Quando_SaidaEhAporte_Deve_RetornarErroComAEmpresaSemMudarNada(
        DespesaSimples despesa,
        Empresa empresa,
        CenarioVinculoAutomatico cenario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        Pagamento pendente = despesa.Pagamento;
        TransacaoConta aporte = transacoes.SaidaDaConta(
            linha,
            (TextoObrigatorio)$"PIX {empresa.Cnpj}",
            cenario.Beneficiario.Aliases[0].Alias.TextoOriginal);

        UnitResult<Erro> result = VinculoAutomaticoService.Vincular(
            aporte,
            despesa,
            cenario.Beneficiario,
            saidasLivresMes: [],
            despesasPendentesMes: [despesa],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario(),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            cenario.CriarRegistro(aporte));

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEhAporte>()
            .Which.IdEmpresa.Should().Be(empresa.Id);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_ParFoiDesfeito_Deve_RetornarVinculoDesfeitoSemMudarNada(
        DespesaSimples despesa,
        CenarioVinculoAutomatico cenario)
    {
        Pagamento pendente = despesa.Pagamento;
        CenarioVinculoAutomatico.VincularAMao(cenario.Saida, despesa);
        VinculoTransacaoService
            .DesfazerVinculo(cenario.Saida, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        UnitResult<Erro> result = Vincular(cenario, despesa, saidasLivresMes: [cenario.Saida], despesasPendentesMes: [despesa]);

        result.Should().FailWith(ErroVinculoDesfeito.Instancia);
        DeveContinuarComo(despesa, pendente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_BeneficiarioNaoEhODaDespesa_Deve_LancarExcecao(CenarioVinculoAutomatico cenario, Fixture fixture)
    {
        fixture.Inject(IdBeneficiario.FromNewVersion7Guid());
        DespesaSimples despesaOutroBeneficiario = fixture.Create<DespesaSimples>();

        Action vincular = () => Vincular(cenario, despesaOutroBeneficiario, saidasLivresMes: [], despesasPendentesMes: []);

        vincular.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiario");
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_RegistroDeOutraTransacao_Deve_LancarExcecao(DespesaSimples despesa, CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico registroOutraSaida = cenario.CriarRegistro(cenario.OutraSaida);

        Action vincular = () => Vincular(cenario, despesa, saidasLivresMes: [], despesasPendentesMes: [], registroOutraSaida);

        vincular.Should().ThrowExactly<ArgumentException>().WithParameterName("vinculoAutomatico");
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_DespesaPendenteDeOutroUsuario_Deve_LancarExcecao(
        DespesaSimples despesa,
        CenarioVinculoAutomatico cenario,
        Fixture fixture)
    {
        fixture.Inject(IdUsuario.FromNewVersion7Guid());
        DespesaSimples despesaOutroUsuario = fixture.Create<DespesaSimples>();

        Action vincular = () => Vincular(cenario, despesa, saidasLivresMes: [], despesasPendentesMes: [despesaOutroUsuario]);

        vincular.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasPendentesMes");
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(CenarioVinculoAutomatico cenario, Fixture fixture)
    {
        fixture.Inject(IdUsuario.FromNewVersion7Guid());
        DespesaSimples despesaOutroUsuario = fixture.Create<DespesaSimples>();

        Action vincular = () => Vincular(cenario, despesaOutroUsuario, saidasLivresMes: [], despesasPendentesMes: []);

        vincular.Should().ThrowExactly<ArgumentException>().WithParameterName("transacao");
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_SaidaLivreDeOutroUsuario_Deve_LancarExcecao(
        DespesaSimples despesa,
        CenarioVinculoAutomatico cenario,
        Fixture fixture)
    {
        fixture.Inject(IdUsuario.FromNewVersion7Guid());
        TransacaoConta saidaOutroUsuario = fixture.Create<CenarioVinculoAutomatico>().Saida;

        Action vincular = () => Vincular(cenario, despesa, saidasLivresMes: [saidaOutroUsuario], despesasPendentesMes: []);

        vincular.Should().ThrowExactly<ArgumentException>().WithParameterName("saidasLivresMes");
    }

    /// <summary>Chama o serviço com a saída do cenário, livre, e com o registro dela quando o caso não escolhe outro.</summary>
    private static UnitResult<Erro> Vincular(
        CenarioVinculoAutomatico cenario,
        DespesaSimples despesa,
        IReadOnlyCollection<Transacao> saidasLivresMes,
        IReadOnlyCollection<Despesa> despesasPendentesMes,
        VinculoAutomatico? registro = null)
    {
        return VinculoAutomaticoService.Vincular(
            cenario.Saida,
            despesa,
            cenario.Beneficiario,
            saidasLivresMes,
            despesasPendentesMes,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            registro ?? cenario.CriarRegistro(cenario.Saida));
    }

    private static void DeveContinuarComo(DespesaSimples despesa, Pagamento pagamento)
    {
        despesa.Pagamento.Should().Be(pagamento);
        despesa.VinculosAutomaticos.Should().BeEmpty();
    }

    /// <summary>Como o <see cref="TransferenciaAutoDataAttribute"/>, com a despesa do beneficiário do cenário.</summary>
    private sealed class TransferenciaBeneficiarioUnicoAutoDataAttribute : TransferenciaAutoDataAttribute
    {
        public TransferenciaBeneficiarioUnicoAutoDataAttribute()
            : base(fixture => fixture.Inject(fixture.Freeze<Beneficiario>().Id))
        {
        }
    }
}
