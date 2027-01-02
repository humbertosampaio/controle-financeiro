using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class FaturasNaoImportadasServiceTests
{
    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_ImportacaoDeOutroMes_Deve_ListarAFatura(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        MesReferencia outroMes,
        DiaVencimentoCartao dia,
        LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = cartao.FaturaCom(VencimentoFatura.Projetado(outroMes, dia), lancamento);

        IReadOnlyList<FaturaOpenFinance> result = FaturasNaoImportadasService.Listar(cartao.IdUsuario, [fatura], cartao.MontarCartoesUsuario(), [importacao]);

        result.Should().Equal(fatura);
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_ImportadaNoMesmoVencimento_Deve_PularAFatura(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = cartao.FaturaCom(importacao.Vencimento, lancamento);

        IReadOnlyList<FaturaOpenFinance> result = FaturasNaoImportadasService.Listar(cartao.IdUsuario, [fatura], cartao.MontarCartoesUsuario(), [importacao]);

        result.Should().BeEmpty();
    }

    // A importação é de outro final da mesma fatura, que não tem compra na fatura lida.
    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_ImportadaPorOutroCartaoDaMesmaFatura_Deve_PularAFatura(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        SufixoCartao outroSufixo,
        LancamentoCartao lancamento)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        FaturaOpenFinance fatura = outroFinal.FaturaCom(importacao.Vencimento, lancamento);

        IReadOnlyList<FaturaOpenFinance> result = FaturasNaoImportadasService.Listar(cartao.IdUsuario, [fatura], cartao.MontarCartoesUsuario(outroFinal), [importacao]);

        result.Should().BeEmpty();
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_ImportadaComOutroVencimentoNoMesmoMes_Deve_ListarAFatura(
        [Frozen] MesReferencia mes,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        DiaVencimentoCartao outroDia,
        LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = cartao.FaturaCom(VencimentoFatura.Projetado(mes, outroDia), lancamento);

        IReadOnlyList<FaturaOpenFinance> result = FaturasNaoImportadasService.Listar(cartao.IdUsuario, [fatura], cartao.MontarCartoesUsuario(), [importacao]);

        result.Should().Equal(fatura);
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_FaturaApenasComPagamentoAnterior_Deve_ReconhecerPeloPrincipal(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        PagamentoFaturaAnterior pagamento)
    {
        CartoesUsuario cartoesUsuario = cartao.MontarCartoesUsuario();
        cartoesUsuario.AlterarPapel(cartao, PapelCartao.Principal);
        FaturaOpenFinance fatura = FaturaOpenFinance.Criar(cartao.Banco, importacao.Vencimento, fechamento: null, totalCobrado: null, lancamentos: [], [pagamento]).Value;

        IReadOnlyList<FaturaOpenFinance> result = FaturasNaoImportadasService.Listar(cartao.IdUsuario, [fatura], cartoesUsuario, [importacao]);

        result.Should().BeEmpty();
    }

    // O outro final nunca foi cadastrado, então nenhuma importação é dele, mesmo com o banco e o vencimento da fatura.
    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_FinalSemCartaoCadastrado_Deve_ListarAFatura(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        SufixoCartao sufixoSemCartao,
        LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = cartao.OutroFinal(sufixoSemCartao).FaturaCom(importacao.Vencimento, lancamento);

        IReadOnlyList<FaturaOpenFinance> result = FaturasNaoImportadasService.Listar(cartao.IdUsuario, [fatura], cartao.MontarCartoesUsuario(), [importacao]);

        result.Should().Equal(fatura);
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_ImportacaoDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, ImportacaoFatura importacaoOutroUsuario, FaturaOpenFinance fatura)
    {
        Action act = () => FaturasNaoImportadasService.Listar(cartao.IdUsuario, [fatura], cartao.MontarCartoesUsuario(), [importacaoOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFatura");
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void Listar_Quando_CartoesDeOutroUsuario_Deve_LancarExcecao(Cartao cartaoOutroUsuario, FaturaOpenFinance fatura)
    {
        Action act = () => FaturasNaoImportadasService.Listar(IdUsuario.FromNewVersion7Guid(), [fatura], cartaoOutroUsuario.MontarCartoesUsuario(), importacoesFatura: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }
}
