using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Importacoes;

/// <summary>
/// Monta a <see cref="FaturaOpenFinance"/> pelo <c>Criar</c>, que devolve <c>Result</c>, com o vencimento e os lançamentos do contexto,
/// o fechamento uma semana antes do vencimento, um total sem relação com os lançamentos e sem pagamento
/// da fatura anterior. Com <c>[Frozen] SufixoCartao</c> no teste, todos os lançamentos são do mesmo cartão.
/// </summary>
public sealed class FaturaOpenFinanceGenerator : ISpecimenBuilder
{
    private const int DiasFechamentoAteVencimento = 7;

    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(FaturaOpenFinance))
            return new NoSpecimen();

        VencimentoFatura vencimento = context.Create<VencimentoFatura>();

        return FaturaOpenFinance
            .Criar(
                context.Create<Banco>(),
                vencimento,
                vencimento.Value.AddDays(-DiasFechamentoAteVencimento),
                context.Create<Reais>(),
                context.CreateMany<LancamentoFatura>(),
                pagamentosAnteriores: [])
            .Value;
    }
}
