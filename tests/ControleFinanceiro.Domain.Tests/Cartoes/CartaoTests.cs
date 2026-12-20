using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Cartoes;

public sealed class CartaoTests
{
    [Theory, DomainAutoData]
    public void AlterarCicloFatura_Deve_TrocarOCicloDaFatura(Cartao sut, CicloFatura outroCiclo)
    {
        sut.AlterarCicloFatura(outroCiclo);

        sut.CicloFatura.Should().Be(outroCiclo);
    }

    [Theory, DomainAutoData]
    public void AlterarCicloFatura_Quando_CicloDaFonte_Deve_MarcarOCicloComoDoUsuario(
        IdUsuario idUsuario,
        Fatura fatura,
        ReferenciaOpenFinance referencia,
        CicloFatura outroCiclo)
    {
        CartaoOpenFinance cartaoOpenFinance = CartaoOpenFinance.Criar(fatura.Banco, referencia, sufixoPrincipal: null, sufixosAdicionais: []);
        Cartao sut = new CartoesUsuario(idUsuario, cartoes: []).ObterOuCriarCartoesFatura(cartaoOpenFinance, fatura, CicloFatura.Estimar([fatura])).Value.Cartoes[0];

        sut.AlterarCicloFatura(outroCiclo);

        sut.OrigemCicloFatura.Should().Be(OrigemCicloFatura.Usuario);
    }

    [Theory]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(Cartao.ToleranciaDiasVencimento)]
    public void ConferirVencimento_Quando_DoDiaCadastradoAteATolerancia_Deve_TerSucesso(int diasDepois, Cartao sut, MesReferencia mes)
    {
        DateOnly vencimento = mes.NoDia(sut.CicloFatura.DiaVencimento).Value.AddDays(diasDepois);

        Result result = sut.ConferirVencimento((VencimentoFatura)vencimento);

        result.Should().Succeed();
    }

    [Theory]
    [InlineDomainAutoData(-1)]
    [InlineDomainAutoData(Cartao.ToleranciaDiasVencimento + 1)]
    public void ConferirVencimento_Quando_AntesDoDiaCadastradoOuDepoisDaTolerancia_Deve_FalharComOAviso(int diasDepois, Cartao sut, MesReferencia mes)
    {
        DateOnly vencimento = mes.NoDia(sut.CicloFatura.DiaVencimento).Value.AddDays(diasDepois);

        Result result = sut.ConferirVencimento((VencimentoFatura)vencimento);

        result.Should().FailWith("O vencimento da fatura não fecha com o dia de vencimento cadastrado no cartão: confira a data do vencimento e o ciclo do cartão.");
    }

    [Theory, DomainAutoData]
    public void ObterVencimentoNoMes_Deve_SerOVencimentoDoCicloNoMes(Cartao sut, MesReferencia mesVencimento)
    {
        VencimentoFatura result = sut.ObterVencimentoNoMes(mesVencimento);

        result.Should().Be(sut.CicloFatura.ObterVencimentoNoMes(mesVencimento));
    }

    [Theory, DomainAutoData]
    public void DataOcorrenciaQueVenceEm_Deve_SerADataDoCiclo(Cartao sut, MesReferencia mesVencimento, DiaOcorrenciaRecorrente dia)
    {
        DateOnly result = sut.DataOcorrenciaQueVenceEm(mesVencimento, dia);

        result.Should().Be(sut.CicloFatura.DataOcorrenciaQueVenceEm(mesVencimento, dia));
    }

    [Theory, DomainAutoData]
    public void PossuiBancoESufixo_Quando_OsDoisIguais_Deve_SerVerdadeiro(Cartao sut)
    {
        sut.PossuiBancoESufixo(sut.Banco, sut.Sufixo).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void PossuiBancoESufixo_Quando_OutroBanco_Deve_SerFalso(Cartao sut)
    {
        Banco outroBanco = Banco.List.First(b => b != sut.Banco);

        sut.PossuiBancoESufixo(outroBanco, sut.Sufixo).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void PossuiBancoESufixo_Quando_OutroSufixo_Deve_SerFalso(Cartao sut)
    {
        SufixoCartao outroSufixo = sut.Sufixo == (SufixoCartao)"0000" ? (SufixoCartao)"0001" : (SufixoCartao)"0000";

        sut.PossuiBancoESufixo(sut.Banco, outroSufixo).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void EhDaMesmaFaturaQue_Quando_OutroFinalComOMesmoBancoEOMesmoCiclo_Deve_SerVerdadeiro(Cartao sut, SufixoCartao outroSufixo)
    {
        sut.EhDaMesmaFaturaQue(sut.OutroFinal(outroSufixo)).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void EhDaMesmaFaturaQue_Quando_OutroBanco_Deve_SerFalso(Cartao sut)
    {
        sut.EhDaMesmaFaturaQue(sut.EmOutroBanco()).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void EhDaMesmaFaturaQue_Quando_OutroVencimento_Deve_SerFalso(Cartao sut, SufixoCartao outroSufixo, DiaVencimentoCartao outroVencimento)
    {
        Cartao outro = sut.OutroFinal(outroSufixo);
        outro.AlterarCicloFatura(CicloFatura.Criar(outroVencimento, sut.CicloFatura.DiaFechamento));

        sut.EhDaMesmaFaturaQue(outro).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void EhDaMesmaFaturaQue_Quando_OutroFechamento_Deve_SerFalso(Cartao sut, SufixoCartao outroSufixo, DiaFechamentoCartao outroFechamento)
    {
        Cartao outro = sut.OutroFinal(outroSufixo);
        outro.AlterarCicloFatura(CicloFatura.Criar(sut.CicloFatura.DiaVencimento, outroFechamento));

        sut.EhDaMesmaFaturaQue(outro).Should().BeFalse();
    }
}
