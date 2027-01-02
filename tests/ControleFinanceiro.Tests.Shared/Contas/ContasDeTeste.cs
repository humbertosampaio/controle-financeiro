using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Tests.Shared.Contas;

/// <summary>
/// Outra conta do mesmo usuário, montada pela <see cref="ContasUsuario"/> a partir de uma conta do fixture, trocando só o
/// que o teste escolhe.
/// </summary>
public static class ContasDeTeste
{
    extension(ContaBancaria conta)
    {
        /// <summary>As contas do dono desta, que só tem ela.</summary>
        public ContasUsuario MontarContasUsuario() => new(conta.IdUsuario, [conta]);

        /// <summary>O mesmo final e o mesmo tipo, num banco diferente do dela.</summary>
        public ContaBancaria EmOutroBanco() => conta.Copiar(Banco.List.First(b => b != conta.Banco), conta.Tipo, conta.Sufixo);

        /// <summary>O mesmo banco e o mesmo final, com um tipo diferente do dela.</summary>
        public ContaBancaria ComOutroTipo() => conta.Copiar(conta.Banco, TipoConta.List.First(t => t != conta.Tipo), conta.Sufixo);

        /// <summary>Outro final do mesmo banco, com o mesmo tipo.</summary>
        public ContaBancaria OutroFinal(SufixoConta sufixo) => conta.Copiar(conta.Banco, conta.Tipo, sufixo);

        private ContaBancaria Copiar(Banco banco, TipoConta tipo, SufixoConta sufixo) =>
            new ContasUsuario(conta.IdUsuario, contas: []).Criar(banco, tipo, sufixo).Value;
    }
}
