using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria a conta do usuário garantindo uma só conta por banco e final, ou acha a conta de onde veio um extrato. O
/// índice único da tabela é a rede para duas requisições ao mesmo tempo.
/// </summary>
/// <remarks>
/// Do <see cref="ObterOuCriar"/>, só a conta nova precisa ser adicionada ao repositório: quem chama sabe que ela é
/// nova porque não está na lista que passou (<c>!contasDoUsuario.Contains(conta)</c>).
/// </remarks>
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

    /// <param name="contasDoUsuario">Todas as contas do usuário, e só as dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz uma conta de outro usuário.</exception>
    public static Result<ContaBancaria, Erro> ObterOuCriar(
        IdUsuario idUsuario,
        IReadOnlyCollection<ContaBancaria> contasDoUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        contasDoUsuario.ConferirDono(idUsuario, nameof(contasDoUsuario));

        ContaBancaria? existente = contasDoUsuario.FirstOrDefault(c => c.PossuiBancoESufixo(banco, sufixo));
        if (existente is null)
            return ContaBancaria.Criar(idUsuario, banco, tipo, sufixo);

        if (existente.Tipo != tipo)
            return new ErroContaDeOutroTipo(banco, sufixo, existente.Tipo);

        return existente;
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
