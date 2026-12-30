using ControleFinanceiro.Domain.Shared;
using System.Collections;

namespace ControleFinanceiro.Domain.Usuarios;

/// <summary>
/// Todos os agregados de um tipo que um usuário tem, e só os dele: a base das coleções que guardam as regras entre agregados
/// do mesmo tipo.
/// </summary>
public abstract class ColecaoUsuario<TAgregado, TId> : IReadOnlyCollection<TAgregado>
    where TAgregado : AggregateRoot<TId>, IPertenceAoUsuario
    where TId : IComparable, IComparable<TId>
{
    private const string ErroForaColecao = "O agregado não está na coleção.";

    private readonly List<TAgregado> _itens;

    /// <summary>O dono de todos os itens.</summary>
    public IdUsuario IdUsuario { get; }

    public int Count => _itens.Count;

    protected IReadOnlyList<TAgregado> Itens => _itens;

    /// <summary>O item com o id de um agregado já gravado. Para o id que pode não ser do usuário, há o <see cref="Obter"/>.</summary>
    /// <exception cref="ArgumentException">Quando o item não está na coleção: é bug de quem chama.</exception>
    public TAgregado this[TId id] =>
        Obter(id).GetValueOrThrow(new ArgumentException(ErroForaColecao, nameof(id)));

    /// <summary>Confere que os itens são do usuário.</summary>
    /// <param name="itens">Todos os itens do usuário, como o repositório os lista.</param>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu os itens, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando um item é de outro usuário: é bug de quem chama.</exception>
    protected ColecaoUsuario(IdUsuario idUsuario, IEnumerable<TAgregado> itens, string nomeParametro)
    {
        List<TAgregado> itensUsuario = itens.ToList();
        itensUsuario.ConferirDono(idUsuario, nomeParametro);

        IdUsuario = idUsuario;
        _itens = itensUsuario;
    }

    /// <summary>
    /// Confere que a coleção é do usuário. A coleção de outro usuário é bug de quem chama, e não falha prevista.
    /// </summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu a coleção, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando a coleção é de outro usuário.</exception>
    public void ConferirDono(IdUsuario idUsuario, string nomeParametro)
    {
        if (IdUsuario != idUsuario)
            throw new ArgumentException("A coleção é de outro usuário.", nomeParametro);
    }

    /// <summary>O item com o id; vazio quando ele não é do usuário.</summary>
    public Maybe<TAgregado> Obter(TId id) => _itens.TryFirst(item => item.Id.Equals(id));

    public IEnumerator<TAgregado> GetEnumerator() => _itens.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    protected void Adicionar(TAgregado item) => _itens.Add(item);

    /// <summary>Confere que o item a alterar está na coleção: o de fora dela é bug de quem chama.</summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu o item, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando o item não está na coleção.</exception>
    protected void ConferirPresenca(TAgregado item, string nomeParametro)
    {
        if (!_itens.Contains(item))
            throw new ArgumentException(ErroForaColecao, nomeParametro);
    }
}
