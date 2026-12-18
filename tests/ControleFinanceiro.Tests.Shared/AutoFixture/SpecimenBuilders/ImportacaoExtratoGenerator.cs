using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders;

/// <summary>
/// Monta a <see cref="ImportacaoExtrato"/> pela <see cref="ImportacaoFactory"/>, a única entrada, a
/// partir de uma conta, com uma das fontes de conta. Com <c>[Frozen] ContaBancaria</c> no teste, a importação sai dessa
/// conta.
/// </summary>
public sealed class ImportacaoExtratoGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(ImportacaoExtrato))
            return new NoSpecimen();

        return ImportacaoFactory.Registrar(
            context.Create<ContaBancaria>(),
            FonteImportacao.Contas[context.Create<int>() % FonteImportacao.Contas.Count],
            context.Create<Periodo>(),
            context.Create<byte>(),
            context.Create<DateTimeOffset>());
    }
}
