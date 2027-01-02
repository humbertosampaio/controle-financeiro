using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Cartoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Importacoes;

/// <summary>
/// Monta a <see cref="ImportacaoFatura"/> pela <see cref="ImportacaoFactory"/>, a única entrada, como a primeira
/// da fatura. Com <c>[Frozen] Cartao</c> no teste, a importação sai desse cartão, e com <c>[Frozen] VencimentoFatura</c>,
/// com esse vencimento.
/// </summary>
public sealed class ImportacaoFaturaGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(ImportacaoFatura))
            return new NoSpecimen();

        Cartao cartao = context.Create<Cartao>();

        return ImportacaoFactory
            .Registrar(
                cartao,
                cartoesUsuario: cartao.MontarCartoesUsuario(),
                importacoesFaturaMes: [],
                context.Create<Periodo>(),
                context.Create<VencimentoFatura>(),
                context.Create<byte>(),
                pagamentosAnteriores: [],
                context.Create<DateTimeOffset>())
            .Value;
    }
}
