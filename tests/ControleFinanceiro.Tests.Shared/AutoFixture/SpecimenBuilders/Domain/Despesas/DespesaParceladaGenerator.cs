using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Cartoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Despesas;

/// <summary>
/// Monta a <see cref="DespesaParcelada"/> pela <see cref="DespesaParceladaFactory"/>, a única entrada, a partir de uma
/// compra sem categoria do banco, numa fatura que vence no mês seguinte ao primeiro em que a parcela pode vencer, no dia
/// do cartão. O usuário é o do cartão: com <c>[Frozen] IdUsuario</c> no teste, a despesa sai desse
/// usuário, e com <c>[Frozen] Cartao</c>, desse cartão.
/// </summary>
public sealed class DespesaParceladaGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(DespesaParcelada))
            return new NoSpecimen();

        Cartao cartao = context.Create<Cartao>();
        TextoObrigatorio descricao = context.Create<TextoObrigatorio>();
        LancamentoCartao compra = LancamentoCartao.Criar(
            context.Create<DateOnly>(),
            hora: null,
            valor: (Math.Abs(context.Create<int>()) + 1m) * -1,
            descricao,
            textoContraparte: null,
            context.Create<Parcela>(),
            categoriaBanco: null,
            context.Create<IdentidadeLancamento>());

        VencimentoFatura vencimento = cartao.ObterVencimentoNoMes(compra.PrimeiroMesVencimentoPossivel.Posterior());

        BeneficiariosUsuario beneficiarios = new(cartao.IdUsuario, beneficiarios: []);
        _ = beneficiarios.Resolver([new BeneficiarioNovo(descricao, (Alias)(string)descricao)]).Value;

        return DespesaParceladaFactory
            .CriarDaFatura(cartao.IdUsuario, beneficiarios, new CategoriasUsuario(cartao.IdUsuario, categorias: []), cartao, cartao.FaturaCom(vencimento, compra), parceladasDoUsuario: [])
            .Single();
    }
}
