using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

/// <summary>
/// O <see cref="FaturaOpenFinance.ConferirTotalCom"/> é a única entrada: a fatura vence em 10/03/2026 e cobra R$ 150,00, e o
/// caso escolhe o gravado.
/// </summary>
public sealed class DiferencaTotalFaturaTests
{
    private const decimal TotalCobrado = 150m;
    private const decimal GravadoComFalta = 130m;
    private const decimal GravadoComSobra = 170m;

    [Theory, DomainAutoData]
    public void Aviso_Quando_Falta_Deve_DizerOTotalCobradoEQuantoFalta(FaturaOpenFinance modelo)
    {
        DiferencaTotalFatura sut = Conferir(modelo, GravadoComFalta);

        sut.Aviso.Should().Be("A fatura que vence em 10/03/2026 não fecha com o total de R$ 150,00 cobrado pelo banco: faltam R$ 20,00 nos lançamentos gravados.");
    }

    [Theory, DomainAutoData]
    public void Aviso_Quando_Sobra_Deve_DizerOTotalCobradoEQuantoSobra(FaturaOpenFinance modelo)
    {
        DiferencaTotalFatura sut = Conferir(modelo, GravadoComSobra);

        sut.Aviso.Should().Be("A fatura que vence em 10/03/2026 não fecha com o total de R$ 150,00 cobrado pelo banco: sobram R$ 20,00 nos lançamentos gravados.");
    }

    [Theory, DomainAutoData]
    public void AvisoSemValor_Quando_Falta_Deve_DizerSoOVencimentoEOSentido(FaturaOpenFinance modelo)
    {
        DiferencaTotalFatura sut = Conferir(modelo, GravadoComFalta);

        sut.AvisoSemValor.Should().Be("A fatura que vence em 10/03/2026 não fecha com o total cobrado pelo banco: os lançamentos gravados somam menos que ele.");
    }

    [Theory, DomainAutoData]
    public void AvisoSemValor_Quando_Sobra_Deve_DizerSoOVencimentoEOSentido(FaturaOpenFinance modelo)
    {
        DiferencaTotalFatura sut = Conferir(modelo, GravadoComSobra);

        sut.AvisoSemValor.Should().Be("A fatura que vence em 10/03/2026 não fecha com o total cobrado pelo banco: os lançamentos gravados somam mais que ele.");
    }

    // O valor não pode chegar ao log por uma interpolação do objeto.
    [Theory, DomainAutoData]
    public void ToString_Deve_NaoTrazerValor(FaturaOpenFinance modelo)
    {
        DiferencaTotalFatura sut = Conferir(modelo, GravadoComFalta);

        sut.ToString().Should().NotContainAny("150", "20");
    }

    [Theory, DomainAutoData]
    public void ValorAbsoluto_Quando_Falta_Deve_SerOTamanhoDaDiferenca(FaturaOpenFinance modelo)
    {
        DiferencaTotalFatura sut = Conferir(modelo, GravadoComFalta);

        sut.EhFalta.Should().BeTrue();
        sut.ValorAbsoluto.Should().Be((ReaisNaoNegativo)20m);
    }

    [Theory, DomainAutoData]
    public void ValorAbsoluto_Quando_Sobra_Deve_SerOTamanhoDaDiferencaSemOSinal(FaturaOpenFinance modelo)
    {
        DiferencaTotalFatura sut = Conferir(modelo, GravadoComSobra);

        sut.EhFalta.Should().BeFalse();
        sut.ValorAbsoluto.Should().Be((ReaisNaoNegativo)20m);
    }

    private static DiferencaTotalFatura Conferir(FaturaOpenFinance modelo, Reais totalGravado)
    {
        VencimentoFatura vencimento = (VencimentoFatura)new DateOnly(2026, 3, 10);

        return FaturaOpenFinance
            .Criar(modelo.Banco, vencimento, modelo.Fechamento, TotalCobrado, modelo.Lancamentos, modelo.PagamentosAnteriores)
            .Value
            .ConferirTotalCom(totalGravado)
            .Error;
    }
}
