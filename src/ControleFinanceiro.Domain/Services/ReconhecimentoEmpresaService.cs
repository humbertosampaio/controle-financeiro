using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Reconhece a empresa do usuário numa transação da conta, pelo CNPJ ou por um alias na descrição ou na contraparte. A
/// compra no cartão nunca é da empresa.
/// </summary>
public static class ReconhecimentoEmpresaService
{
    /// <summary>
    /// A empresa de onde veio ou para onde foi o dinheiro; vazio quando a transação não é de nenhuma. Com mais de uma no
    /// texto, vence a do CNPJ e, sem ele, a que a <see cref="EmpresasUsuario.ObterMencionadaEm"/> escolhe.
    /// </summary>
    /// <exception cref="ArgumentException">Quando as empresas são de outro usuário: é bug de quem chama.</exception>
    public static Maybe<Empresa> Reconhecer(Transacao transacao, EmpresasUsuario empresasUsuario)
    {
        empresasUsuario.ConferirDono(transacao.IdUsuario, nameof(empresasUsuario));

        if (transacao is not TransacaoConta)
            return Maybe<Empresa>.None;

        return empresasUsuario
            .TryFirst(empresa => transacao.MencionaCnpj(empresa.Cnpj))
            .Or(() => empresasUsuario.ObterMencionadaEm(transacao.DescricaoEContraparteSemDocumentos));
    }

    /// <summary>A empresa que recebeu o aporte, a <see cref="Reconhecer"/> da saída; vazio quando a transação não é saída.</summary>
    /// <exception cref="ArgumentException">Quando as empresas são de outro usuário: é bug de quem chama.</exception>
    public static Maybe<Empresa> ReconhecerAporte(Transacao transacao, EmpresasUsuario empresasUsuario) =>
        Reconhecer(transacao, empresasUsuario).Where(_ => transacao.EhSaida);
}
