using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>Cria as empresas pelo <see cref="EmpresaFactory"/>, a única entrada, com o que o teste escolhe.</summary>
public static class EmpresasDeTeste
{
    extension(Usuario usuario)
    {
        /// <summary>
        /// Uma empresa do usuário com o CNPJ e os aliases do caso, cadastrada sem conferir as outras dele, para o caso que
        /// junta duas em conflito.
        /// </summary>
        public Empresa CadastrarEmpresa(Cnpj cnpj, params AliasEmpresa[] aliases)
        {
            EmpresasUsuario semEmpresas = new(usuario.Id, empresas: []);
            return EmpresaFactory.Criar(usuario, semEmpresas, cnpj, (TextoObrigatorio)"Empresa Fictícia", aliases).Value;
        }
    }

    extension(Empresa empresa)
    {
        /// <summary>As empresas do dono desta: ela e as <paramref name="outras"/>, na ordem.</summary>
        public EmpresasUsuario MontarEmpresasUsuario(params IEnumerable<Empresa> outras) => new(empresa.IdUsuario, [empresa, .. outras]);

        /// <summary>A mesma linha com o CNPJ da empresa na contraparte, sem categoria do banco.</summary>
        public LancamentoConta MontarLinhaComCnpj(LancamentoConta linha) =>
            linha.SemCategoria().ComTextos(linha.Descricao, empresa.Cnpj);
    }
}
