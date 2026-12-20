using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using System.Collections;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// Todos os cartões de um usuário, e só os dele: o lugar das regras entre os cartões, um cartão por banco e final e um
/// só principal vigente por banco. Quem lê os cartões pelo repositório os junta aqui, e quem precisa dos cartões do
/// usuário recebe a coleção, já conferida, em vez de uma lista solta.
/// </summary>
/// <remarks>
/// A coleção reúne a regra, mas não impede duas requisições ao mesmo tempo: o índice único de banco e final e a exclusion
/// constraint <c>EX_cartoes_principal_banco</c> são a rede no banco.
/// </remarks>
public sealed class CartoesUsuario : IReadOnlyCollection<Cartao>
{
    private readonly List<Cartao> _cartoes;

    /// <summary>O dono de todos os cartões.</summary>
    public IdUsuario IdUsuario { get; }

    public int Count => _cartoes.Count;

    /// <summary>Confere que os cartões são do usuário e que nenhum banco tem mais de um principal.</summary>
    /// <param name="cartoes">Todos os cartões do usuário, como o repositório os lista.</param>
    /// <exception cref="ArgumentException">
    /// Quando um cartão é de outro usuário ou um banco tem dois principais: os dois são bug de quem chama, e o banco os
    /// recusa.
    /// </exception>
    public CartoesUsuario(IdUsuario idUsuario, IEnumerable<Cartao> cartoes)
    {
        List<Cartao> cartoesUsuario = cartoes.ToList();
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoes));

        bool bancoComDoisPrincipais = cartoesUsuario
            .Where(c => c.EhPrincipal)
            .GroupBy(c => c.Banco)
            .Any(principais => principais.Count() > 1);

        if (bancoComDoisPrincipais)
            throw new ArgumentException("Um banco tem mais de um cartão principal.", nameof(cartoes));

        IdUsuario = idUsuario;
        _cartoes = cartoesUsuario;
    }

    /// <summary>
    /// Confere que a coleção é do usuário. A coleção de outro usuário é bug de quem chama, e não falha prevista.
    /// </summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu a coleção, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando a coleção é de outro usuário.</exception>
    public void ConferirDono(IdUsuario idUsuario, string nomeParametro)
    {
        if (IdUsuario != idUsuario)
            throw new ArgumentException("Os cartões são de outro usuário.", nomeParametro);
    }

    /// <summary>
    /// O cartão que o usuário cadastra, com o ciclo e o papel dele, que entra na coleção. O cartão novo que é principal
    /// substitui o principal vigente do banco.
    /// </summary>
    public Result<Cartao, Erro> Criar(Banco banco, SufixoCartao sufixo, CicloFatura cicloFatura, PapelCartao papel)
    {
        if (ObterDoFinal(banco, sufixo).HasValue)
            return new ErroCartaoJaCadastrado(banco, sufixo);

        if (papel == PapelCartao.Principal)
            SubstituirPrincipal(banco, OrigemPapelCartao.Usuario);

        Cartao cartao = Cartao.Criar(IdUsuario, banco, sufixo, cicloFatura, OrigemCicloFatura.Usuario, papel, OrigemPapelCartao.Usuario);
        _cartoes.Add(cartao);

        return cartao;
    }

    /// <summary>
    /// A correção do papel pelo usuário, que passa a ser a origem dele. O cartão que vira principal substitui o principal
    /// vigente do banco.
    /// </summary>
    /// <exception cref="ArgumentException">Quando o cartão não está na coleção.</exception>
    public void AlterarPapel(Cartao cartao, PapelCartao papel)
    {
        if (!_cartoes.Contains(cartao))
            throw new ArgumentException("O cartão não está entre os cartões do usuário.", nameof(cartao));

        if (papel == PapelCartao.Principal && !cartao.EhPrincipal)
            SubstituirPrincipal(cartao.Banco, OrigemPapelCartao.Usuario);

        cartao.AlterarPapel(papel, OrigemPapelCartao.Usuario);
    }

    /// <summary>O principal vigente do banco, o dono do pagamento da fatura; vazio quando o banco não tem.</summary>
    public Maybe<Cartao> ObterPrincipal(Banco banco) =>
        _cartoes.TryFirst(c => c.Banco == banco && c.EhPrincipal);

    /// <summary>O cartão com o final no banco, o que a prévia usa para marcar os finais já cadastrados.</summary>
    public Maybe<Cartao> ObterDoFinal(Banco banco, SufixoCartao sufixo) =>
        _cartoes.TryFirst(c => c.PossuiBancoESufixo(banco, sufixo));

    /// <summary>
    /// Um cartão por final distinto, na ordem em que os finais aparecem, ou a falha
    /// <see cref="ErroCartoesNaoResolvidos"/> quando algum final não tem cartão no banco.
    /// </summary>
    public Result<IReadOnlyList<Cartao>, Erro> ObterDosFinais(Banco banco, IEnumerable<SufixoCartao> sufixos)
    {
        Maybe<Cartao>[] cartoes = sufixos
            .Distinct()
            .Select(sufixo => ObterDoFinal(banco, sufixo))
            .ToArray();

        if (cartoes.Any(cartao => cartao.HasNoValue))
            return ErroCartoesNaoResolvidos.Instancia;

        return cartoes
            .Select(cartao => cartao.Value)
            .ToArray();
    }

    public IEnumerator<Cartao> GetEnumerator() => _cartoes.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>O principal vigente do banco, quando há, vira substituído, com a origem de quem o substituiu.</summary>
    private void SubstituirPrincipal(Banco banco, OrigemPapelCartao origemPapel)
    {
        Maybe<Cartao> principal = ObterPrincipal(banco);

        if (principal.HasValue)
            principal.Value.AlterarPapel(PapelCartao.Substituido, origemPapel);
    }
}
