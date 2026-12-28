using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>A entrada que o usuário marcou como a empresa devolvendo um aporte dele, e não como renda.</summary>
public sealed class DevolucaoAporte : SimpleValueObject<IdTransacao>
{
    private DevolucaoAporte(IdTransacao value) : base(value)
    {
    }

    public static explicit operator DevolucaoAporte(IdTransacao idTransacao) => new(idTransacao);
}
