using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Cartoes;

public sealed class FaturaCartaoTests
{
    [Theory, DomainAutoData]
    public void DoCartao_Deve_JuntarOCartaoEOsFinaisDaMesmaFatura(Cartao cartao, SufixoCartao outroSufixo, MesReferencia mesVencimento)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        Cartao deOutroBanco = cartao.EmOutroBanco();

        FaturaCartao result = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(outroFinal, deOutroBanco), mesVencimento);

        result.Cartoes.Should().BeEquivalentTo([cartao.Id, outroFinal.Id]);
        result.Vencimento.Should().Be(cartao.ObterVencimentoNoMes(mesVencimento));
    }

    [Theory, DomainAutoData]
    public void DoCartao_Quando_CartaoForaDaLista_Deve_LancarExcecao(Cartao cartao, MesReferencia mesVencimento)
    {
        Action act = () => FaturaCartao.DoCartao(cartao.Id, cartoesUsuario: new CartoesUsuario(cartao.IdUsuario, cartoes: []), mesVencimento);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("id");
    }

    [Theory, DomainAutoData]
    public void Importada_Deve_JuntarOsCartoesImportadosEOsDaMesmaFatura(
        Cartao cartao,
        SufixoCartao outroSufixo,
        VencimentoFatura vencimento)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();

        FaturaCartao result = FaturaCartao.Importada(cartao.Banco, [cartao], outroFinal.MontarCartoesUsuario(cartaoOutroBanco), vencimento);

        result.Cartoes.Should().BeEquivalentTo([cartao.Id, outroFinal.Id]);
        result.Vencimento.Should().Be(vencimento);
    }

    [Theory, DomainAutoData]
    public void Importada_Quando_SemCartoesFatura_Deve_FicarSemCartoes(Cartao cartao, VencimentoFatura vencimento)
    {
        FaturaCartao result = FaturaCartao.Importada(cartao.Banco, cartoesFatura: [], cartao.MontarCartoesUsuario(), vencimento);

        result.Cartoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Importada_Quando_CartaoFaturaDeOutroBanco_Deve_LancarExcecao(Cartao cartao, VencimentoFatura vencimento)
    {
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();

        Action act = () => FaturaCartao.Importada(cartao.Banco, [cartao, cartaoOutroBanco], cartoesUsuario: new CartoesUsuario(cartao.IdUsuario, cartoes: []), vencimento);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesFatura");
    }

    [Theory, DomainAutoData]
    public void Contem_Quando_CartaoDeOutraFatura_Deve_SerFalso(Cartao cartao, MesReferencia mesVencimento)
    {
        Cartao deOutroBanco = cartao.EmOutroBanco();

        FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(deOutroBanco), mesVencimento).Contem(deOutroBanco.Id).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Igualdade_Quando_MesmosCartoesEmOutraOrdem_Deve_SerIgual(Cartao cartao, SufixoCartao outroSufixo, MesReferencia mesVencimento)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);

        FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(outroFinal), mesVencimento)
            .Should().Be(FaturaCartao.DoCartao(outroFinal.Id, outroFinal.MontarCartoesUsuario(cartao), mesVencimento));
    }

    [Theory, DomainAutoData]
    public void DoCartao_Deve_TerOBancoDoCartao(Cartao cartao, MesReferencia mesVencimento)
    {
        FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), mesVencimento).Banco.Should().Be(cartao.Banco);
    }

    [Theory, DomainAutoData]
    public void Importada_Quando_SemCartoesFatura_Deve_TerOBancoInformado(Banco banco, Cartao cartao, VencimentoFatura vencimento)
    {
        FaturaCartao.Importada(banco, cartoesFatura: [], cartao.MontarCartoesUsuario(), vencimento).Banco.Should().Be(banco);
    }

    [Theory, DomainAutoData]
    public void Igualdade_Quando_OutroBanco_Deve_SerDiferente(Cartao cartao, VencimentoFatura vencimento)
    {
        Banco outroBanco = Banco.List.First(b => b != cartao.Banco);

        FaturaCartao.Importada(cartao.Banco, cartoesFatura: [], cartao.MontarCartoesUsuario(), vencimento)
            .Should().NotBe(FaturaCartao.Importada(outroBanco, cartoesFatura: [], cartao.MontarCartoesUsuario(), vencimento));
    }

    [Theory, DomainAutoData]
    public void TodasVencendoEm_Deve_JuntarOsFinaisDaMesmaFaturaESepararOsBancos(Cartao cartao, SufixoCartao outroSufixo, MesReferencia mesVencimento)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        CartoesUsuario cartoes = cartao.MontarCartoesUsuario(outroFinal, cartaoOutroBanco);

        IReadOnlyList<FaturaCartao> result = FaturaCartao.TodasVencendoEm(cartoes, mesVencimento);

        result.Should().BeEquivalentTo([
            FaturaCartao.DoCartao(cartao.Id, cartoes, mesVencimento),
            FaturaCartao.DoCartao(cartaoOutroBanco.Id, cartoes, mesVencimento)]);
    }

    [Theory, DomainAutoData]
    public void CalcularTotal_Quando_CompraEEstorno_Deve_DescontarOEstornoDaCompra(
        [Frozen] IdUsuario idUsuario,
        [Frozen] VencimentoFatura vencimento,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        LancamentoCartao linha)
    {
        CartoesUsuario cartoesUsuario = new(idUsuario, [cartao]);
        FaturaCartao sut = FaturaCartao.Importada(cartao.Banco, [cartao], cartoesUsuario, vencimento);
        TransacaoCartao compra = transacoes.DoCartao(cartao, linha.NoCartaoComValor(-150m));
        TransacaoCartao estorno = transacoes.DoCartao(cartao, linha.NoCartaoComValor(20m));

        Reais result = sut.CalcularTotal([compra, estorno]);

        result.Should().Be((Reais)130m);
    }

    [Theory, DomainAutoData]
    public void CalcularTotal_Quando_TransacaoDeOutroMesOuDeOutroCartao_Deve_IgnorarATransacao(
        [Frozen] IdUsuario idUsuario,
        [Frozen] VencimentoFatura vencimento,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        LancamentoCartao linha)
    {
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        CartoesUsuario cartoesUsuario = new(idUsuario, [cartao, cartaoOutroBanco]);
        FaturaCartao sut = FaturaCartao.Importada(cartao.Banco, [cartao], cartoesUsuario, vencimento);
        LancamentoCartao linhaCompra = linha.NoCartaoComValor(-150m);
        TransacaoCartao compra = transacoes.DoCartao(cartao, linhaCompra);
        TransacaoCartao compraFaturaSeguinte = transacoes.CopiarParaFaturaSeguinte().DoCartao(cartao, linhaCompra);
        TransacaoCartao compraOutroCartao = transacoes.DoCartao(cartaoOutroBanco, linhaCompra);

        Reais result = sut.CalcularTotal([compra, compraFaturaSeguinte, compraOutroCartao]);

        result.Should().Be((Reais)150m);
    }

    [Theory, DomainAutoData]
    public void CalcularTotal_Quando_SemTransacoes_Deve_SerZero(Cartao cartao, MesReferencia mesVencimento)
    {
        FaturaCartao sut = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), mesVencimento);

        Reais result = sut.CalcularTotal([]);

        result.Should().Be((Reais)0m);
    }
}
