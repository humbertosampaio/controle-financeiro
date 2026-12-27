using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>A transação não é uma entrada da conta que veio de uma empresa do usuário, e por isso não devolve um aporte.</summary>
public sealed class ErroTransacaoNaoEhEntradaEmpresa : Erro
{
    public static readonly ErroTransacaoNaoEhEntradaEmpresa Instancia = new();

    internal ErroTransacaoNaoEhEntradaEmpresa()
        : base(
            "Empresas.TransacaoNaoEhEntrada",
            "Só a entrada que veio de uma empresa do usuário pode ser devolução de aporte.")
    {
    }
}
