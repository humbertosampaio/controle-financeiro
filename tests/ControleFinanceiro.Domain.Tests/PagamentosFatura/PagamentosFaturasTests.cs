using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.PagamentosFatura;

public sealed class PagamentosFaturasTests
{
    [Theory, DomainAutoData]
    public void Construtor_Quando_PagamentoDeOutroUsuario_Deve_LancarExcecao(
        Cartao cartao,
        MesReferencia mesVencimento,
        SaidaConta saida,
        IdUsuario idOutroUsuario)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);

        Action act = () => _ = new PagamentosFaturas(idOutroUsuario, [pagamento]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentos");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_SaidaRepetida_Deve_LancarExcecao(Cartao cartao, MesReferencia mesVencimento, SaidaConta saida)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);
        PagamentoFatura pagamentoMesmaSaida = Pagar(cartao, mesVencimento.Posterior(), saida);

        Action act = () => _ = new PagamentosFaturas(cartao.IdUsuario, [pagamento, pagamentoMesmaSaida]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("pagamentos")
            .WithMessage("Uma saída está em mais de um pagamento de fatura.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_CartaoRepetidoNoMes_Deve_LancarExcecao(
        Cartao cartao,
        MesReferencia mesVencimento,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);
        PagamentoFatura pagamentoMesmoCartao = Pagar(cartao, mesVencimento, outraSaida);

        Action act = () => _ = new PagamentosFaturas(cartao.IdUsuario, [pagamento, pagamentoMesmoCartao]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("pagamentos")
            .WithMessage("Um cartão está pago mais de uma vez no mesmo mês de vencimento.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_MesmoCartaoEmMesesDiferentes_Deve_ReunirOsDois(
        Cartao cartao,
        MesReferencia mesVencimento,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);
        PagamentoFatura pagamentoMesSeguinte = Pagar(cartao, mesVencimento.Posterior(), outraSaida);

        PagamentosFaturas sut = new(cartao.IdUsuario, [pagamento, pagamentoMesSeguinte]);

        sut.Should().Equal(pagamento, pagamentoMesSeguinte);
        sut.Criados.Should().BeEmpty();
        sut.ObterDoCartao(cartao.Id, mesVencimento).Should().HaveValue(pagamento);
        sut.ObterDoCartao(cartao.Id, mesVencimento.Posterior()).Should().HaveValue(pagamentoMesSeguinte);
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_FaturaSemPagamento_Deve_CobrirTodosOsCartoesDela(
        Cartao cartao,
        SufixoCartao outroSufixo,
        MesReferencia mesVencimento,
        SaidaConta saida)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(outroFinal), mesVencimento);
        PagamentosFaturas sut = new(cartao.IdUsuario, pagamentos: []);

        Result<PagamentoFatura, Erro> result = sut.Registrar(saida.Id, saida.Data, fatura);

        result.Should().Succeed();
        PagamentoFatura pagamento = result.Value;
        pagamento.IdUsuario.Should().Be(cartao.IdUsuario);
        pagamento.IdSaida.Should().Be(saida.Id);
        pagamento.Data.Should().Be(saida.Data);
        pagamento.MesVencimento.Should().Be(mesVencimento);
        pagamento.Cartoes.Should().BeEquivalentTo(
            [CartaoFaturaPaga.Criar(cartao.Id, mesVencimento), CartaoFaturaPaga.Criar(outroFinal.Id, mesVencimento)]);
        sut.Should().Equal(pagamento);
        sut.Criados.Should().Equal(pagamento);
        sut.FaturaEstaPaga(fatura).Should().BeTrue();
        sut.UsaTransacao(saida.Id).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_FaturaSemCartao_Deve_LancarExcecao(Cartao cartao, VencimentoFatura vencimento, SaidaConta saida)
    {
        FaturaCartao faturaSemCartao = FaturaCartao.Importada(cartao.Banco, cartoesFatura: [], cartao.MontarCartoesUsuario(), vencimento);
        PagamentosFaturas sut = new(cartao.IdUsuario, pagamentos: []);

        Action act = () => sut.Registrar(saida.Id, saida.Data, faturaSemCartao);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("fatura");
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_OutraSaidaJaPagouAFatura_Deve_Falhar(
        Cartao cartao,
        MesReferencia mesVencimento,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);
        PagamentosFaturas sut = new(cartao.IdUsuario, [pagamento]);

        Result<PagamentoFatura, Erro> result = sut.Registrar(outraSaida.Id, outraSaida.Data, ObterFatura(cartao, mesVencimento));

        result.Should().Fail();
        result.Error.Should().BeOfType<ErroFaturaPagaPorOutraSaida>();
        sut.Should().Equal(pagamento);
        sut.UsaTransacao(outraSaida.Id).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_OutraSaidaJaPagouSoUmDosCartoes_Deve_Falhar(
        Cartao cartao,
        SufixoCartao outroSufixo,
        MesReferencia mesVencimento,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);
        PagamentosFaturas sut = new(cartao.IdUsuario, [pagamento]);
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        FaturaCartao faturaDosDois = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(outroFinal), mesVencimento);

        Result<PagamentoFatura, Erro> result = sut.Registrar(outraSaida.Id, outraSaida.Data, faturaDosDois);

        result.Should().Fail();
        result.Error.Should().BeOfType<ErroFaturaPagaPorOutraSaida>();
        sut.Should().Equal(pagamento);
        sut.Criados.Should().BeEmpty();
        sut.ObterDoCartao(outroFinal.Id, mesVencimento).Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_ASaidaJaPagouOutroMes_Deve_Falhar(Cartao cartao, MesReferencia mesVencimento, SaidaConta saida)
    {
        PagamentosFaturas sut = new(cartao.IdUsuario, [Pagar(cartao, mesVencimento, saida)]);
        FaturaCartao faturaMesSeguinte = ObterFatura(cartao, mesVencimento.Posterior());

        Result<PagamentoFatura, Erro> result = sut.Registrar(saida.Id, saida.Data, faturaMesSeguinte);

        result.Should().Fail();
        result.Error.Should().BeOfType<ErroTransacaoPagaOutraFatura>();
        sut.FaturaEstaPaga(faturaMesSeguinte).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_ASaidaJaPagouOutraFaturaDoMesmoMes_Deve_Falhar(Cartao cartao, MesReferencia mesVencimento, SaidaConta saida)
    {
        PagamentosFaturas sut = new(cartao.IdUsuario, [Pagar(cartao, mesVencimento, saida)]);
        FaturaCartao faturaOutroBanco = ObterFatura(cartao.EmOutroBanco(), mesVencimento);

        Result<PagamentoFatura, Erro> result = sut.Registrar(saida.Id, saida.Data, faturaOutroBanco);

        result.Should().Fail();
        result.Error.Should().BeOfType<ErroTransacaoPagaOutraFatura>();
        sut.FaturaEstaPaga(faturaOutroBanco).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_ASaidaEAFaturaTemPagamentosDiferentes_Deve_FalharPelaSaida(
        Cartao cartao,
        MesReferencia mesVencimento,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        PagamentosFaturas sut = new(
            cartao.IdUsuario,
            [Pagar(cartao, mesVencimento, saida), Pagar(cartaoOutroBanco, mesVencimento, outraSaida)]);

        Result<PagamentoFatura, Erro> result = sut.Registrar(saida.Id, saida.Data, ObterFatura(cartaoOutroBanco, mesVencimento));

        result.Should().Fail();
        result.Error.Should().BeOfType<ErroTransacaoPagaOutraFatura>();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_RepetidoComFinalNovo_Deve_IncluirOFinalNoMesmoPagamento(
        Cartao cartao,
        SufixoCartao outroSufixo,
        MesReferencia mesVencimento,
        SaidaConta saida)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);
        PagamentosFaturas sut = new(cartao.IdUsuario, [pagamento]);
        Cartao cartaoFinalNovo = cartao.OutroFinal(outroSufixo);
        FaturaCartao faturaComFinalNovo = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(cartaoFinalNovo), mesVencimento);

        Result<PagamentoFatura, Erro> result = sut.Registrar(saida.Id, saida.Data, faturaComFinalNovo);

        result.Should().SucceedWith(pagamento);
        pagamento.Cartoes.Should().Equal(
            CartaoFaturaPaga.Criar(cartao.Id, mesVencimento),
            CartaoFaturaPaga.Criar(cartaoFinalNovo.Id, mesVencimento));
        sut.Should().Equal(pagamento);
        sut.Criados.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_RepetidoSemNovidade_Deve_NaoMudarNada(Cartao cartao, MesReferencia mesVencimento, SaidaConta saida)
    {
        PagamentoFatura pagamento = Pagar(cartao, mesVencimento, saida);
        PagamentosFaturas sut = new(cartao.IdUsuario, [pagamento]);

        Result<PagamentoFatura, Erro> result = sut.Registrar(saida.Id, saida.Data, ObterFatura(cartao, mesVencimento));

        result.Should().SucceedWith(pagamento);
        pagamento.Cartoes.Should().Equal(CartaoFaturaPaga.Criar(cartao.Id, mesVencimento));
        sut.Should().Equal(pagamento);
        sut.Criados.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_CicloCorrigidoJuntaDuasFaturasPagas_Deve_ManterASaidaDeCadaCartao(
        Cartao cartao,
        SufixoCartao outroSufixo,
        CicloFatura outroCiclo,
        MesReferencia mesVencimento,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        Cartao cartaoOutroCiclo = cartao.OutroFinal(outroSufixo, outroCiclo);
        CartoesUsuario cartoesUsuario = cartao.MontarCartoesUsuario(cartaoOutroCiclo);
        PagamentosFaturas sut = new(cartao.IdUsuario, pagamentos: []);
        PagamentoFatura pagamento = sut.Registrar(saida.Id, saida.Data, FaturaCartao.DoCartao(cartao.Id, cartoesUsuario, mesVencimento)).Value;
        PagamentoFatura outroPagamento = sut.Registrar(outraSaida.Id, outraSaida.Data, FaturaCartao.DoCartao(cartaoOutroCiclo.Id, cartoesUsuario, mesVencimento)).Value;

        cartoesUsuario.AlterarCicloFatura(cartaoOutroCiclo, cartao.CicloFatura);
        FaturaCartao faturaUnida = FaturaCartao.DoCartao(cartao.Id, cartoesUsuario, mesVencimento);

        faturaUnida.Cartoes.Should().BeEquivalentTo([cartao.Id, cartaoOutroCiclo.Id]);
        sut.Registrar(saida.Id, saida.Data, faturaUnida).Should().SucceedWith(pagamento);
        sut.Registrar(outraSaida.Id, outraSaida.Data, faturaUnida).Should().SucceedWith(outroPagamento);
        sut.ObterDoCartao(cartao.Id, mesVencimento).Should().HaveValue(pagamento);
        sut.ObterDoCartao(cartaoOutroCiclo.Id, mesVencimento).Should().HaveValue(outroPagamento);
        pagamento.Cartoes.Should().ContainSingle();
        outroPagamento.Cartoes.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void Registrar_Quando_CicloCorrigidoSeparaOsCartoes_Deve_AceitarApenasASaidaQueOsPagou(
        Cartao cartao,
        SufixoCartao outroSufixo,
        MesReferencia mesVencimento,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        FaturaCartao faturaDosDois = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(outroFinal), mesVencimento);
        PagamentosFaturas sut = new(cartao.IdUsuario, pagamentos: []);
        PagamentoFatura pagamento = sut.Registrar(saida.Id, saida.Data, faturaDosDois).Value;
        FaturaCartao faturaSeparada = ObterFatura(outroFinal, mesVencimento);

        Result<PagamentoFatura, Erro> resultOutraSaida = sut.Registrar(outraSaida.Id, outraSaida.Data, faturaSeparada);

        resultOutraSaida.Should().Fail();
        resultOutraSaida.Error.Should().BeOfType<ErroFaturaPagaPorOutraSaida>();
        sut.Registrar(saida.Id, saida.Data, faturaSeparada).Should().SucceedWith(pagamento);
        sut.ObterDoCartao(outroFinal.Id, mesVencimento).Should().HaveValue(pagamento);
        pagamento.Cartoes.Should().HaveSameCount(faturaDosDois.Cartoes);
    }

    /// <summary>A fatura só do cartão, como o único do usuário.</summary>
    private static FaturaCartao ObterFatura(Cartao cartao, MesReferencia mesVencimento) =>
        FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), mesVencimento);

    /// <summary>O pagamento da fatura só do cartão, registrado numa coleção à parte, como o já gravado.</summary>
    private static PagamentoFatura Pagar(Cartao cartao, MesReferencia mesVencimento, SaidaConta saida) =>
        new PagamentosFaturas(cartao.IdUsuario, pagamentos: []).Registrar(saida.Id, saida.Data, ObterFatura(cartao, mesVencimento)).Value;

    /// <summary>O que o pagamento guarda da saída da conta.</summary>
    public sealed record SaidaConta(IdTransacao Id, DateOnly Data);
}
