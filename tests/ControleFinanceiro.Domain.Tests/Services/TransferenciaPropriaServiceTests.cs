using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.Tests.Shared.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class TransferenciaPropriaServiceTests
{
    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_DesfeitaComTransacoesLivres_Deve_VoltarAVigorar(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);

        UnitResult<Erro> result = Refazer(transferencia, cenario.Transferencias);

        result.Should().Succeed();
        transferencia.EhVigente.Should().BeTrue();
        cenario.Transferencias.ObterDaTransacao(transferencia.IdSaida).Should().HaveValue(transferencia);
        cenario.Transferencias.ObterDaTransacao(transferencia.IdEntrada).Should().HaveValue(transferencia);
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_JaVigente_Deve_ManterVigente(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);

        UnitResult<Erro> result = Refazer(transferencia, cenario.Transferencias);

        result.Should().Succeed();
        transferencia.EhVigente.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_SaidaPagouUmaDespesa_Deve_FalharComADespesa(
        CenarioTransferencia cenario,
        DespesaSimples despesa,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);
        CenarioVinculoAutomatico.VincularAMao(cenario.ObterTransacao(transferencia.IdSaida), despesa);

        UnitResult<Erro> result = TransferenciaPropriaService.Refazer(
            transferencia,
            [despesa],
            new PagamentosFaturas(transferencia.IdUsuario, pagamentos: []),
            cenario.Transferencias);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(despesa.Id);
        transferencia.FoiDesfeita.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_SaidaPagouUmaFatura_Deve_FalharComOPagamento(
        CenarioTransferencia cenario,
        Cartao cartao,
        MesReferencia mesVencimento,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesVencimento, transferencia.IdSaida, linha.Data);

        UnitResult<Erro> result = TransferenciaPropriaService.Refazer(
            transferencia,
            despesasPagas: [],
            pagamentosFaturas,
            cenario.Transferencias);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoPagouFatura>()
            .Which.IdPagamentoFatura.Should().Be(pagamentosFaturas.Single().Id);
        transferencia.FoiDesfeita.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_SaidaEmOutraVigente_Deve_FalharComAOutra(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);
        cenario.Receber(linha, diasDepois: 1);
        TransferenciaPropria outraTransferencia = cenario.Transferencias.RegistrarConclusivas(cenario.Apontar()).Single();

        UnitResult<Erro> result = Refazer(transferencia, cenario.Transferencias);

        outraTransferencia.IdSaida.Should().Be(transferencia.IdSaida);
        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEmTransferenciaPropria>()
            .Which.IdTransferenciaPropria.Should().Be(outraTransferencia.Id);
        transferencia.FoiDesfeita.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_EntradaEmOutraVigente_Deve_FalharComAOutra(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);
        cenario.Enviar(linha.NaContaComValor(linha.Data.AddDays(-1), linha.Valor));
        TransferenciaPropria outraTransferencia = cenario.Transferencias.RegistrarConclusivas(cenario.Apontar()).Single();

        UnitResult<Erro> result = Refazer(transferencia, cenario.Transferencias);

        outraTransferencia.IdEntrada.Should().Be(transferencia.IdEntrada);
        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEmTransferenciaPropria>()
            .Which.IdTransferenciaPropria.Should().Be(outraTransferencia.Id);
        transferencia.FoiDesfeita.Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_SaidaPagouDespesaEEntradaEmOutraVigente_Deve_FalharPrimeiroComOUsoDaSaida(
        CenarioTransferencia cenario,
        DespesaSimples despesa,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);
        CenarioVinculoAutomatico.VincularAMao(cenario.ObterTransacao(transferencia.IdSaida), despesa);
        cenario.Enviar(linha.NaContaComValor(linha.Data.AddDays(-1), linha.Valor));
        TransferenciaPropria outraTransferencia = cenario.Transferencias.RegistrarConclusivas(cenario.Apontar(despesa)).Single();

        UnitResult<Erro> result = TransferenciaPropriaService.Refazer(
            transferencia,
            [despesa],
            new PagamentosFaturas(transferencia.IdUsuario, pagamentos: []),
            cenario.Transferencias);

        outraTransferencia.IdEntrada.Should().Be(transferencia.IdEntrada);
        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>();
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_TransferenciaForaDaColecao_Deve_LancarExcecao(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);

        Action act = () => Refazer(transferencia, new TransferenciasProprias(transferencia.IdUsuario, transferencias: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencia");
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);

        Action act = () => Refazer(transferencia, new TransferenciasProprias(IdUsuario.FromNewVersion7Guid(), transferencias: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencias");
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_PagamentosFaturasDeOutroUsuario_Deve_LancarExcecao(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);

        Action act = () => TransferenciaPropriaService.Refazer(
            transferencia,
            despesasPagas: [],
            new PagamentosFaturas(IdUsuario.FromNewVersion7Guid(), pagamentos: []),
            cenario.Transferencias);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, TransferenciaAutoData]
    public void Refazer_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(CenarioTransferencia cenario, LancamentoConta linha, Fixture fixture)
    {
        TransferenciaPropria transferencia = TransferirEDesfazer(cenario, linha);
        fixture.Inject(IdUsuario.FromNewVersion7Guid());
        DespesaSimples despesaOutroUsuario = fixture.Create<DespesaSimples>();

        Action act = () => TransferenciaPropriaService.Refazer(
            transferencia,
            [despesaOutroUsuario],
            new PagamentosFaturas(transferencia.IdUsuario, pagamentos: []),
            cenario.Transferencias);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasPagas");
    }

    private static TransferenciaPropria TransferirEDesfazer(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        transferencia.Desfazer().Should().Succeed();

        return transferencia;
    }

    /// <summary>Refaz sem despesa nem fatura paga pelas transações.</summary>
    private static UnitResult<Erro> Refazer(TransferenciaPropria transferencia, TransferenciasProprias transferencias)
    {
        return TransferenciaPropriaService.Refazer(
            transferencia,
            despesasPagas: [],
            new PagamentosFaturas(transferencia.IdUsuario, pagamentos: []),
            transferencias);
    }
}
