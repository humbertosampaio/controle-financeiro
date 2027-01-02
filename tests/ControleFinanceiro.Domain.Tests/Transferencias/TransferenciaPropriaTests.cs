using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Transferencias;

public sealed class TransferenciaPropriaTests
{
    [Theory, TransferenciaAutoData]
    public void UsaTransacao_Quando_Vigente_Deve_SerVerdadeiroNaSaidaENaEntrada(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria sut = cenario.Transferir(linha);

        sut.UsaTransacao(sut.IdSaida).Should().BeTrue();
        sut.UsaTransacao(sut.IdEntrada).Should().BeTrue();
    }

    [Theory, TransferenciaAutoData]
    public void UsaTransacao_Quando_OutraTransacao_Deve_SerFalso(CenarioTransferencia cenario, LancamentoConta linha, IdTransacao idOutraTransacao)
    {
        TransferenciaPropria sut = cenario.Transferir(linha);

        sut.UsaTransacao(idOutraTransacao).Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Desfazer_Quando_Vigente_Deve_LiberarAsTransacoesEManterOPar(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria sut = cenario.Transferir(linha);
        ParTransferenciaPropria par = sut.Par;

        UnitResult<Erro> result = sut.Desfazer();

        result.Should().Succeed();
        sut.EhVigente.Should().BeFalse();
        sut.UsaTransacao(sut.IdSaida).Should().BeFalse();
        sut.UsaTransacao(sut.IdEntrada).Should().BeFalse();
        sut.Par.Should().Be(par);
    }

    [Theory, TransferenciaAutoData]
    public void Desfazer_Quando_JaDesfeita_Deve_Falhar(CenarioTransferencia cenario, LancamentoConta linha)
    {
        TransferenciaPropria sut = cenario.Transferir(linha);
        sut.Desfazer().Should().Succeed();

        UnitResult<Erro> result = sut.Desfazer();

        result.Should().Fail().Which.Should().Be(ErroTransferenciaPropriaJaDesfeita.Instancia);
        sut.EhVigente.Should().BeFalse();
    }
}
