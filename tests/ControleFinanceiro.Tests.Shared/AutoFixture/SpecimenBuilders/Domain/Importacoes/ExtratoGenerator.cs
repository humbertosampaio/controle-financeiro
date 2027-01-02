using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Importacoes;

/// <summary>
/// Monta o <see cref="Extrato"/> pelo <c>Criar</c>, que devolve <c>Result</c>. O período vai da menor
/// data de lançamento à maior, e o extrato é sempre válido.
/// </summary>
public sealed class ExtratoGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(Extrato))
            return new NoSpecimen();

        LancamentoConta[] lancamentos = context.CreateMany<LancamentoConta>().ToArray();
        Periodo periodo = Periodo.Criar(lancamentos.Min(l => l.Data), lancamentos.Max(l => l.Data)).Value;

        return Extrato
            .Criar(context.Create<Banco>(), context.Create<TipoConta>(), context.Create<SufixoConta>(), periodo, lancamentos)
            .Value;
    }
}
