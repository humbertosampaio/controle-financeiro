using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using System.Collections;
using AtribuicaoAlias = (ControleFinanceiro.Domain.Beneficiarios.Beneficiario Destino, ControleFinanceiro.Domain.Shared.ValueObjects.Alias Alias);

namespace ControleFinanceiro.Domain.Beneficiarios;

/// <summary>
/// Todos os beneficiários de um usuário, e só os dele: o lugar da regra entre eles, um beneficiário por alias.
/// </summary>
/// <remarks>
/// O nome pode repetir, porque a busca casa só com os aliases. Duas pessoas podem ter o mesmo nome no mundo real, e cabe
/// ao usuário, se quiser, dar a elas nomes diferentes no sistema.
/// </remarks>
public sealed class BeneficiariosUsuario : IReadOnlyCollection<Beneficiario>
{
    private readonly List<Beneficiario> _beneficiarios;

    /// <summary>O dono de todos os beneficiários.</summary>
    public IdUsuario IdUsuario { get; }

    public int Count => _beneficiarios.Count;

    /// <summary>O beneficiário com o id de um agregado já gravado. Para o id que pode não ser do usuário, há o <see cref="Obter"/>.</summary>
    /// <exception cref="ArgumentException">Quando o beneficiário não está na coleção: é bug de quem chama.</exception>
    public Beneficiario this[IdBeneficiario idBeneficiario] =>
        Obter(idBeneficiario).GetValueOrThrow(new ArgumentException("O beneficiário não está na coleção.", nameof(idBeneficiario)));

    /// <summary>Confere que os beneficiários são do usuário e que nenhum alias está em dois.</summary>
    /// <param name="beneficiarios">Todos os beneficiários do usuário, como o repositório os lista.</param>
    /// <exception cref="ArgumentException">
    /// Quando um beneficiário é de outro usuário, que é bug de quem chama, ou um alias está em dois. O banco recusa o alias
    /// repetido, mas uma operação que lê os beneficiários mais de uma vez pode vê-lo no lugar antigo e no novo, se o usuário
    /// o passar de um beneficiário a outro entre as leituras. É um risco aceito: ela falha, e a próxima o lê num lugar só.
    /// </exception>
    public BeneficiariosUsuario(IdUsuario idUsuario, IEnumerable<Beneficiario> beneficiarios)
    {
        List<Beneficiario> beneficiariosUsuario = beneficiarios.ToList();
        beneficiariosUsuario.ConferirDono(idUsuario, nameof(beneficiarios));

        bool existeAliasRepetido = beneficiariosUsuario
            .SelectMany(b => b.Aliases.Select(a => a.Alias).Distinct())
            .CountBy(alias => alias)
            .Any(quantidadeAlias => quantidadeAlias.Value > 1);

        if (existeAliasRepetido)
            throw new ArgumentException("Um alias está em mais de um beneficiário.", nameof(beneficiarios));

        IdUsuario = idUsuario;
        _beneficiarios = beneficiariosUsuario;
    }

    /// <summary>
    /// Confere que a coleção é do usuário. A coleção de outro usuário é bug de quem chama, e não falha prevista.
    /// </summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu a coleção, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando a coleção é de outro usuário.</exception>
    public void ConferirDono(IdUsuario idUsuario, string nomeParametro)
    {
        if (IdUsuario != idUsuario)
            throw new ArgumentException("Os beneficiários são de outro usuário.", nomeParametro);
    }

    /// <summary>O beneficiário com o id; vazio quando ele não é do usuário.</summary>
    public Maybe<Beneficiario> Obter(IdBeneficiario idBeneficiario) =>
        _beneficiarios.TryFirst(b => b.Id == idBeneficiario);

    /// <summary>
    /// O beneficiário que tem o <paramref name="alias"/>, o texto de beneficiário de um lançamento ou de uma transação; vazio
    /// quando não há texto ou quando nenhum beneficiário tem o alias.
    /// </summary>
    public Maybe<Beneficiario> ObterDoAlias(Alias? alias)
    {
        if (alias is null)
            return Maybe<Beneficiario>.None;

        return _beneficiarios.TryFirst(b => b.PossuiAlias(alias));
    }

    /// <summary>Verdadeiro quando o alias é de um dos beneficiários.</summary>
    public bool PossuiAlias(Alias alias) => ObterDoAlias(alias).HasValue;

    /// <summary>
    /// Os textos de beneficiário das saídas de um extrato ou de uma fatura que ainda não são alias de nenhum beneficiário. Eles
    /// não impedem a importação: a transação entra assim mesmo, e a despesa do cartão espera o alias.
    /// </summary>
    /// <param name="lancamentos">Os lançamentos, na ordem da fonte.</param>
    /// <returns>
    /// Um alias por forma normalizada, com o texto original da primeira vez que ela aparece, na ordem dos lançamentos. O
    /// lançamento sem texto (a entrada, o boleto) fica de fora, assim como o texto que fica vazio depois de normalizado.
    /// </returns>
    public IReadOnlyList<Alias> ListarAliasesPendentes(IEnumerable<Lancamento> lancamentos)
    {
        return lancamentos
            .Select(l => l.AliasTextoBeneficiario)
            .OfType<Alias>()
            .Distinct()
            .Where(alias => !PossuiAlias(alias))
            .ToList();
    }

    /// <summary>
    /// Aplica o lote inteiro ou nada: cria os beneficiários novos, que entram na coleção, e adiciona os aliases, aos novos e
    /// aos existentes. O alias que o beneficiário de destino já tem não muda nada.
    /// </summary>
    /// <returns>Os beneficiários novos, na ordem do lote, que quem chama ainda precisa gravar.</returns>
    /// <exception cref="ArgumentException">Quando um item aponta para um beneficiário que não está na coleção.</exception>
    public Result<IReadOnlyList<Beneficiario>, Erro> Resolver(IEnumerable<IItemLoteBeneficiarios> itens)
    {
        List<Beneficiario> novos = [];
        List<AtribuicaoAlias> atribuicoes = [];

        foreach (IItemLoteBeneficiarios item in itens)
        {
            switch (item)
            {
                case BeneficiarioNovo novo:
                    Beneficiario beneficiarioCriado = Beneficiario.Criar(IdUsuario, novo.Nome);
                    novos.Add(beneficiarioCriado);
                    if (novo.Alias is not null)
                        atribuicoes.Add((beneficiarioCriado, novo.Alias));
                    break;

                case AliasBeneficiarioExistente existente:
                    if (!_beneficiarios.Contains(existente.Beneficiario))
                        throw new ArgumentException("O beneficiário não está entre os beneficiários do usuário.", nameof(itens));

                    atribuicoes.Add((existente.Beneficiario, existente.Alias));
                    break;

                default:
                    throw ItemLoteDesconhecido.CriarExcecao(item, nameof(itens));
            }
        }

        if (ObterOutroBeneficiarioDoAlias(atribuicoes).TryGetValue(out Beneficiario? outroBeneficiario))
            return new ErroAliasBeneficiarioJaAtribuido(outroBeneficiario.Id);

        foreach ((Beneficiario destino, Alias alias) in atribuicoes)
            destino.AdicionarAlias(alias);

        _beneficiarios.AddRange(novos);
        return novos;
    }

    public IEnumerator<Beneficiario> GetEnumerator() => _beneficiarios.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// O beneficiário que já tem o alias de uma atribuição, ou que o recebe numa atribuição anterior do lote, quando não é
    /// o destino dela; vazio quando nenhum alias está em disputa.
    /// </summary>
    private Maybe<Beneficiario> ObterOutroBeneficiarioDoAlias(List<AtribuicaoAlias> atribuicoes)
    {
        Dictionary<Alias, Beneficiario> beneficiariosPorAlias = [];

        foreach ((Beneficiario destino, Alias alias) in atribuicoes)
        {
            Beneficiario? beneficiarioAlias = beneficiariosPorAlias.GetValueOrDefault(alias) ?? ObterDoAlias(alias).GetValueOrDefault();
            if (beneficiarioAlias is not null && beneficiarioAlias != destino)
                return beneficiarioAlias;

            beneficiariosPorAlias[alias] = destino;
        }

        return Maybe<Beneficiario>.None;
    }
}
