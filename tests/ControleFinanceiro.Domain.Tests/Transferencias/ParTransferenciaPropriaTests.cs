using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Transferencias;

public sealed class ParTransferenciaPropriaTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_TransacoesDiferentes_Deve_GuardarCadaUma(IdTransacao idSaida, IdTransacao idEntrada)
    {
        Result<ParTransferenciaPropria> result = ParTransferenciaPropria.Criar(idSaida, idEntrada);

        result.Should().Succeed();
        result.Value.IdSaida.Should().Be(idSaida);
        result.Value.IdEntrada.Should().Be(idEntrada);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SaidaEEntradaSaoAMesmaTransacao_Deve_Falhar(IdTransacao idTransacao)
    {
        Result<ParTransferenciaPropria> result = ParTransferenciaPropria.Criar(idTransacao, idTransacao);

        result.Should().FailWith("A saída e a entrada da transferência são a mesma transação.");
    }

    [Theory, DomainAutoData]
    public void Igualdade_Quando_MesmaSaidaEEntrada_Deve_SerIgual(IdTransacao idSaida, IdTransacao idEntrada)
    {
        ParTransferenciaPropria par = ParTransferenciaPropria.Criar(idSaida, idEntrada).Value;
        ParTransferenciaPropria outroPar = ParTransferenciaPropria.Criar(idSaida, idEntrada).Value;

        (par == outroPar).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Igualdade_Quando_SaidaEEntradaInvertidas_Deve_SerDiferente(IdTransacao idSaida, IdTransacao idEntrada)
    {
        ParTransferenciaPropria par = ParTransferenciaPropria.Criar(idSaida, idEntrada).Value;
        ParTransferenciaPropria parInvertido = ParTransferenciaPropria.Criar(idEntrada, idSaida).Value;

        (par == parInvertido).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Igualdade_Quando_ApenasUmaTransacaoIgual_Deve_SerDiferente(IdTransacao idSaida, IdTransacao idEntrada, IdTransacao idOutraTransacao)
    {
        ParTransferenciaPropria par = ParTransferenciaPropria.Criar(idSaida, idEntrada).Value;

        (par == ParTransferenciaPropria.Criar(idSaida, idOutraTransacao).Value).Should().BeFalse();
        (par == ParTransferenciaPropria.Criar(idOutraTransacao, idEntrada).Value).Should().BeFalse();
    }
}
