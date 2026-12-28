using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>
/// Uma transação da conta que é de uma empresa do usuário, com o que ela representa para ele. É calculado na hora e nunca
/// gravado: mudar os aliases ou o CNPJ da empresa muda os movimentos de todo o histórico.
/// </summary>
public sealed class MovimentoEmpresa : ValueObject
{
    public IdEmpresa IdEmpresa { get; }
    public IdTransacao IdTransacao { get; }
    public TipoMovimentoEmpresa Tipo { get; }

    /// <remarks>
    /// Interno porque só o <see cref="Services.MovimentosEmpresaService"/> reconhece a empresa e sabe se a transação já está
    /// em uso.
    /// </remarks>
    internal MovimentoEmpresa(IdEmpresa idEmpresa, IdTransacao idTransacao, TipoMovimentoEmpresa tipo)
    {
        IdEmpresa = idEmpresa;
        IdTransacao = idTransacao;
        Tipo = tipo;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return IdEmpresa;
        yield return IdTransacao;
        yield return Tipo;
    }
}
