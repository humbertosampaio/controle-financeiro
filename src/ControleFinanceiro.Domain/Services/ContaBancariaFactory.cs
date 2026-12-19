using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria a conta do usuário garantindo uma só conta por banco e final, no cadastro ou na importação do extrato, que obtém
/// a conta de onde ele veio e a cria quando falta. O índice único da tabela é a rede para duas requisições ao mesmo tempo.
/// </summary>
public static class ContaBancariaFactory
{
    /// <param name="contasDoUsuario">Todas as contas do usuário, e só as dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz uma conta de outro usuário.</exception>
    public static Result<ContaBancaria, Erro> Criar(
        IdUsuario idUsuario,
        IReadOnlyCollection<ContaBancaria> contasDoUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        contasDoUsuario.ConferirDono(idUsuario, nameof(contasDoUsuario));

        if (DoFinal(contasDoUsuario, banco, sufixo).HasValue)
            return new ErroContaJaCadastrada(banco, sufixo);

        return ContaBancaria.Criar(idUsuario, banco, tipo, sufixo);
    }

    /// <summary>
    /// A conta de onde veio um extrato, o que a importação usa: a que o usuário já tem no banco com o final, ou uma nova,
    /// com o banco, o tipo e o final do extrato e o apelido padrão. Falha com <see cref="ErroContaDeOutroTipo"/> quando
    /// o usuário tem a conta com outro tipo.
    /// </summary>
    /// <param name="contasDoUsuario">Todas as contas do usuário, e só as dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz uma conta de outro usuário.</exception>
    public static Result<ContaObtida, Erro> ObterOuCriar(
        IdUsuario idUsuario,
        IReadOnlyCollection<ContaBancaria> contasDoUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        return ObterDoFinal(idUsuario, contasDoUsuario, banco, tipo, sufixo)
            .Map(conta => conta.TryGetValue(out ContaBancaria? existente)
                ? new ContaObtida(existente, Criada: false)
                : new ContaObtida(ContaBancaria.Criar(idUsuario, banco, tipo, sufixo), Criada: true));
    }

    /// <summary>
    /// A conta de onde veio um extrato, o que a importação usa: falha com <see cref="ErroContaNaoResolvida"/> quando o
    /// usuário não a tem, e com <see cref="ErroContaDeOutroTipo"/> quando a tem com outro tipo.
    /// </summary>
    /// <param name="contasDoUsuario">Todas as contas do usuário, e só as dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz uma conta de outro usuário.</exception>
    public static Result<ContaBancaria, Erro> Obter(
        IdUsuario idUsuario,
        IReadOnlyCollection<ContaBancaria> contasDoUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        return ObterDoFinal(idUsuario, contasDoUsuario, banco, tipo, sufixo)
            .Bind(conta => conta.ToResult<ContaBancaria, Erro>(ErroContaNaoResolvida.Instancia));
    }

    /// <summary>
    /// A conta do usuário com o banco e o final de um extrato, o que a prévia usa para dizer se a conta está cadastrada.
    /// Vazia quando o usuário não tem conta no banco com o final; falha com <see cref="ErroContaDeOutroTipo"/> quando a
    /// tem, mas de outro tipo.
    /// </summary>
    /// <param name="contasDoUsuario">Todas as contas do usuário, e só as dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz uma conta de outro usuário.</exception>
    public static Result<Maybe<ContaBancaria>, Erro> ObterDoFinal(
        IdUsuario idUsuario,
        IReadOnlyCollection<ContaBancaria> contasDoUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        contasDoUsuario.ConferirDono(idUsuario, nameof(contasDoUsuario));

        Maybe<ContaBancaria> conta = DoFinal(contasDoUsuario, banco, sufixo);
        if (conta.TryGetValue(out ContaBancaria? existente) && existente.Tipo != tipo)
            return new ErroContaDeOutroTipo(banco, sufixo, existente.Tipo);

        return conta;
    }

    private static Maybe<ContaBancaria> DoFinal(IReadOnlyCollection<ContaBancaria> contas, Banco banco, SufixoConta sufixo)
    {
        return contas.TryFirst(c => c.PossuiBancoESufixo(banco, sufixo));
    }
}
