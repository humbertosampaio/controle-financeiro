using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria o cartão do usuário e troca o papel dele garantindo um só cartão por banco e final e um só principal vigente por
/// banco, ou obtém os cartões dos finais de uma fatura. O índice único da tabela é a rede para duas requisições ao
/// mesmo tempo no mesmo final.
/// </summary>
public static class CartaoFactory
{
    /// <summary>
    /// O cartão que o usuário cadastra, com o ciclo e o papel dele. O cartão novo que é principal substitui o principal
    /// vigente do banco.
    /// </summary>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz um cartão de outro usuário.</exception>
    public static Result<Cartao, Erro> Criar(
        IdUsuario idUsuario,
        IReadOnlyCollection<Cartao> cartoesDoUsuario,
        Banco banco,
        SufixoCartao sufixo,
        CicloFatura cicloFatura,
        PapelCartao papel)
    {
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));

        if (DoFinal(cartoesDoUsuario, banco, sufixo).HasValue)
            return new ErroCartaoJaCadastrado(banco, sufixo);

        if (papel == PapelCartao.Principal)
            SubstituirPrincipal(cartoesDoUsuario, banco, OrigemPapelCartao.Usuario);

        return Cartao.Criar(idUsuario, banco, sufixo, cicloFatura, OrigemCicloFatura.Usuario, papel, OrigemPapelCartao.Usuario);
    }

    /// <summary>
    /// A correção do papel pelo usuário, que passa a ser a origem dele. O cartão que vira principal substitui o principal
    /// vigente do banco.
    /// </summary>
    /// <param name="cartoesDoUsuario">Todos os cartões do dono do <paramref name="cartao"/>, e só os dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz um cartão de outro usuário.</exception>
    public static void AlterarPapel(IReadOnlyCollection<Cartao> cartoesDoUsuario, Cartao cartao, PapelCartao papel)
    {
        cartoesDoUsuario.ConferirDono(cartao.IdUsuario, nameof(cartoesDoUsuario));

        if (papel == PapelCartao.Principal)
            SubstituirPrincipal(cartoesDoUsuario.Where(c => c != cartao), cartao.Banco, OrigemPapelCartao.Usuario);

        cartao.AlterarPapel(papel, OrigemPapelCartao.Usuario);
    }

    /// <summary>
    /// Devolve um cartão por final distinto, na ordem em que os finais aparecem, ou falha com
    /// <see cref="ErroCartoesNaoResolvidos"/> quando algum final não tem cartão do usuário no mesmo banco.
    /// </summary>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz um cartão de outro usuário.</exception>
    public static Result<IReadOnlyList<Cartao>, Erro> ObterDosFinais(
        IdUsuario idUsuario,
        IReadOnlyCollection<Cartao> cartoesDoUsuario,
        Banco banco,
        IEnumerable<SufixoCartao> sufixos)
    {
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));

        Maybe<Cartao>[] cartoes = sufixos
            .Distinct()
            .Select(sufixo => DoFinal(cartoesDoUsuario, banco, sufixo))
            .ToArray();

        if (cartoes.Any(cartao => cartao.HasNoValue))
            return ErroCartoesNaoResolvidos.Instancia;

        return cartoes
            .Select(cartao => cartao.Value)
            .ToArray();
    }

    /// <summary>O cartão do usuário com o final no mesmo banco, o que a prévia usa para marcar os finais já cadastrados.</summary>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz um cartão de outro usuário.</exception>
    public static Maybe<Cartao> ObterDoFinal(
        IdUsuario idUsuario,
        IReadOnlyCollection<Cartao> cartoesDoUsuario,
        Banco banco,
        SufixoCartao sufixo)
    {
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));
        return DoFinal(cartoesDoUsuario, banco, sufixo);
    }

    /// <summary>O principal vigente do banco, o dono do pagamento da fatura; vazio quando o banco não tem.</summary>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <exception cref="ArgumentException">Quando a lista traz um cartão de outro usuário.</exception>
    public static Maybe<Cartao> ObterPrincipal(IdUsuario idUsuario, IReadOnlyCollection<Cartao> cartoesDoUsuario, Banco banco)
    {
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));
        return Principal(cartoesDoUsuario, banco);
    }

    /// <summary>
    /// O principal vigente do banco, quando há, vira substituído, com a origem de quem o substituiu.
    /// </summary>
    private static void SubstituirPrincipal(IEnumerable<Cartao> cartoes, Banco banco, OrigemPapelCartao origemPapel)
    {
        Maybe<Cartao> principal = Principal(cartoes, banco);

        if (principal.HasValue)
            principal.Value.AlterarPapel(PapelCartao.Substituido, origemPapel);
    }

    /// <summary>O banco tem no máximo um principal, regra que só esta factory mantém.</summary>
    private static Maybe<Cartao> Principal(IEnumerable<Cartao> cartoes, Banco banco) =>
        cartoes.TryFirst(c => c.Banco == banco && c.Papel == PapelCartao.Principal);

    private static Maybe<Cartao> DoFinal(IReadOnlyCollection<Cartao> cartoes, Banco banco, SufixoCartao sufixo)
    {
        return cartoes.TryFirst(c => c.PossuiBancoESufixo(banco, sufixo));
    }
}
