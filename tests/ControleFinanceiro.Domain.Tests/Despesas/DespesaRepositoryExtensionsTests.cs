using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Transacoes;
using NSubstitute;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class DespesaRepositoryExtensionsTests
{
    [Theory, UsuarioUnicoAutoData]
    public async Task ListarQueUsamAsync_Quando_SaidaContaECompra_Deve_ListarAPagaPelaSaidaEACobradaPelaCompra(
        [Frozen] Cartao cartao,
        [Frozen] IDespesaRepository despesas,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste compra,
        DespesaSimples paga,
        DespesaAdiada cobrada)
    {
        TransacaoConta saidaConta = transacoes.DaConta(saida.AVista());
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        despesas
            .ListarPagasPorAsync(Arg.Is<IReadOnlyCollection<IdTransacao>>(ids => ids.SequenceEqual(new[] { saidaConta.Id })), Arg.Any<CancellationToken>())
            .Returns([paga]);
        despesas
            .ListarCobradasPorAsync(Arg.Is<IReadOnlyCollection<IdTransacao>>(ids => ids.SequenceEqual(new[] { transacaoCompra.Id })), Arg.Any<CancellationToken>())
            .Returns([cobrada]);

        IReadOnlyList<Despesa> usam = await despesas.ListarQueUsamAsync([saidaConta, transacaoCompra], CancellationToken.None);

        usam.Should().BeEquivalentTo(new Despesa[] { paga, cobrada });
    }

    [Theory, UsuarioUnicoAutoData]
    public async Task ListarQueUsamAsync_Quando_DespesaPagaECobrada_Deve_ListarUmaVez(
        [Frozen] Cartao cartao,
        [Frozen] IDespesaRepository despesas,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste compra,
        DespesaSimples despesa)
    {
        TransacaoConta saidaConta = transacoes.DaConta(saida.AVista());
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        despesas.ListarPagasPorAsync(Arg.Any<IReadOnlyCollection<IdTransacao>>(), Arg.Any<CancellationToken>()).Returns([despesa]);
        despesas.ListarCobradasPorAsync(Arg.Any<IReadOnlyCollection<IdTransacao>>(), Arg.Any<CancellationToken>()).Returns([despesa]);

        IReadOnlyList<Despesa> usam = await despesas.ListarQueUsamAsync([saidaConta, transacaoCompra], CancellationToken.None);

        usam.Should().ContainSingle().Which.Should().BeSameAs(despesa);
    }
}
