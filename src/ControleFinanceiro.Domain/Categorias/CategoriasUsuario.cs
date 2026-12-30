using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using System.Collections;
using AtribuicaoAlias = (ControleFinanceiro.Domain.Categorias.CategoriaDespesa Destino, ControleFinanceiro.Domain.Shared.ValueObjects.Alias Alias);

namespace ControleFinanceiro.Domain.Categorias;

/// <summary>
/// Todas as categorias de um usuário, e só as dele: o lugar das regras entre elas, um nome por categoria (sem contar
/// caixa, acentos e espaços repetidos) e uma categoria por alias.
/// </summary>
public sealed class CategoriasUsuario : IReadOnlyCollection<CategoriaDespesa>
{
    private readonly List<CategoriaDespesa> _categorias;

    /// <summary>O dono de todas as categorias.</summary>
    public IdUsuario IdUsuario { get; }

    public int Count => _categorias.Count;

    /// <summary>Confere que as categorias são do usuário e que nenhum alias está em duas.</summary>
    /// <remarks>
    /// Aceita o nome repetido, que não tem índice no banco e que duas requisições ao mesmo tempo podem gravar: recusá-lo aqui
    /// impediria até renomear uma delas para consertar. O <see cref="Resolver"/> e o <see cref="Renomear"/> o recusam.
    /// </remarks>
    /// <param name="categorias">Todas as categorias do usuário, como o repositório as lista.</param>
    /// <exception cref="ArgumentException">
    /// Quando uma categoria é de outro usuário, que é bug de quem chama, ou um alias está em duas. O banco recusa o alias
    /// repetido, mas uma operação que lê as categorias mais de uma vez pode vê-lo no lugar antigo e no novo, se o usuário o
    /// passar de uma categoria a outra entre as leituras. É um risco aceito: ela falha, e a próxima o lê num lugar só.
    /// </exception>
    public CategoriasUsuario(IdUsuario idUsuario, IEnumerable<CategoriaDespesa> categorias)
    {
        List<CategoriaDespesa> categoriasUsuario = categorias.ToList();
        categoriasUsuario.ConferirDono(idUsuario, nameof(categorias));

        bool existeAliasRepetido = categoriasUsuario
            .SelectMany(c => c.Aliases.Select(a => a.Alias).Distinct())
            .CountBy(alias => alias)
            .Any(quantidadeAlias => quantidadeAlias.Value > 1);

        if (existeAliasRepetido)
            throw new ArgumentException("Um alias está em mais de uma categoria.", nameof(categorias));

        IdUsuario = idUsuario;
        _categorias = categoriasUsuario;
    }

    /// <summary>
    /// Confere que a coleção é do usuário. A coleção de outro usuário é bug de quem chama, e não falha prevista.
    /// </summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu a coleção, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando a coleção é de outro usuário.</exception>
    public void ConferirDono(IdUsuario idUsuario, string nomeParametro)
    {
        if (IdUsuario != idUsuario)
            throw new ArgumentException("As categorias são de outro usuário.", nomeParametro);
    }

    /// <summary>A categoria com o id; vazio quando ela não é do usuário.</summary>
    public Maybe<CategoriaDespesa> Obter(IdCategoriaDespesa idCategoria) =>
        _categorias.TryFirst(c => c.Id == idCategoria);

    /// <summary>
    /// A categoria que tem o <paramref name="alias"/>, a categoria do banco de um lançamento; vazio quando o banco não a dá
    /// ou quando nenhuma categoria tem o alias.
    /// </summary>
    public Maybe<CategoriaDespesa> ObterDoAlias(Alias? alias)
    {
        if (alias is null)
            return Maybe<CategoriaDespesa>.None;

        return _categorias.TryFirst(c => c.PossuiAlias(alias));
    }

    /// <summary>
    /// As categorias do banco de um extrato ou de uma fatura que ainda não são alias de nenhuma categoria: o que o usuário
    /// precisa resolver antes de importar. Vale para todo lançamento, inclusive a entrada e o estorno, que abate o gasto da
    /// categoria no balanço.
    /// </summary>
    /// <param name="lancamentos">Os lançamentos, na ordem da fonte.</param>
    /// <returns>
    /// Um alias por forma normalizada, com o texto original da primeira vez que ela aparece, na ordem dos lançamentos. O
    /// lançamento sem categoria do banco fica de fora, assim como o texto que fica vazio depois de normalizado.
    /// </returns>
    public IReadOnlyList<Alias> ListarAliasesPendentes(IEnumerable<Lancamento> lancamentos)
    {
        return lancamentos
            .Select(l => l.AliasCategoriaBanco)
            .OfType<Alias>()
            .Distinct()
            .Where(alias => ObterDoAlias(alias).HasNoValue)
            .ToList();
    }

    /// <summary>
    /// Falha quando o <see cref="ListarAliasesPendentes"/> traz algum texto: nenhum lançamento é importado.
    /// </summary>
    public UnitResult<Erro> ConferirCategoriasBanco(IEnumerable<Lancamento> lancamentos)
    {
        return ListarAliasesPendentes(lancamentos).Count == 0
            ? UnitResult.Success<Erro>()
            : ErroCategoriasBancoNaoResolvidas.Instancia;
    }

    /// <summary>
    /// Aplica o lote inteiro ou nada: cria as categorias novas, que entram na coleção, e adiciona os aliases, às novas e às
    /// existentes. O alias que a categoria de destino já tem não muda nada.
    /// </summary>
    /// <returns>As categorias novas, na ordem do lote, que quem chama ainda precisa gravar.</returns>
    /// <exception cref="ArgumentException">Quando um item aponta para uma categoria que não está na coleção.</exception>
    public Result<IReadOnlyList<CategoriaDespesa>, Erro> Resolver(IEnumerable<IItemLoteCategorias> itens)
    {
        List<CategoriaDespesa> novas = [];
        List<AtribuicaoAlias> atribuicoes = [];

        foreach (IItemLoteCategorias item in itens)
        {
            switch (item)
            {
                case CategoriaNova nova:
                    if (ObterDoNome(_categorias.Concat(novas), nova.Nome).TryGetValue(out CategoriaDespesa? categoriaMesmoNome))
                        return new ErroCategoriaJaCadastrada(categoriaMesmoNome.Id);

                    CategoriaDespesa categoriaCriada = CategoriaDespesa.Criar(IdUsuario, nova.Nome);
                    novas.Add(categoriaCriada);
                    if (nova.Alias is not null)
                        atribuicoes.Add((categoriaCriada, nova.Alias));
                    break;

                case AliasCategoriaExistente existente:
                    ConferirPresenca(existente.Categoria, nameof(itens));
                    atribuicoes.Add((existente.Categoria, existente.Alias));
                    break;

                default:
                    throw ItemLoteDesconhecido.CriarExcecao(item, nameof(itens));
            }
        }

        if (ObterOutraCategoriaDoAlias(atribuicoes).TryGetValue(out CategoriaDespesa? outraCategoria))
            return new ErroAliasCategoriaJaAtribuido(outraCategoria.Id);

        foreach ((CategoriaDespesa destino, Alias alias) in atribuicoes)
            destino.AdicionarAlias(alias);

        _categorias.AddRange(novas);
        return novas;
    }

    /// <summary>
    /// Renomear a categoria para o próprio nome, com outra caixa ou acentuação, é permitido. A
    /// <see cref="CategoriaDespesa.NomeOutros"/> não é renomeada, regra que o próprio agregado guarda.
    /// </summary>
    /// <exception cref="ArgumentException">Quando a categoria não está na coleção.</exception>
    public UnitResult<Erro> Renomear(CategoriaDespesa categoria, TextoObrigatorio nome)
    {
        ConferirPresenca(categoria, nameof(categoria));

        return ObterDoNome(_categorias.Where(c => c != categoria), nome).TryGetValue(out CategoriaDespesa? categoriaMesmoNome)
            ? new ErroCategoriaJaCadastrada(categoriaMesmoNome.Id)
            : categoria.Renomear(nome);
    }

    public IEnumerator<CategoriaDespesa> GetEnumerator() => _categorias.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private static Maybe<CategoriaDespesa> ObterDoNome(IEnumerable<CategoriaDespesa> categorias, TextoObrigatorio nome) =>
        categorias.TryFirst(c => c.PossuiNome(nome));

    private void ConferirPresenca(CategoriaDespesa categoria, string nomeParametro)
    {
        if (!_categorias.Contains(categoria))
            throw new ArgumentException("A categoria não está entre as categorias do usuário.", nomeParametro);
    }

    /// <summary>
    /// A categoria que já tem o alias de uma atribuição, ou que o recebe numa atribuição anterior do lote, quando não é o
    /// destino dela; vazio quando nenhum alias está em disputa.
    /// </summary>
    private Maybe<CategoriaDespesa> ObterOutraCategoriaDoAlias(List<AtribuicaoAlias> atribuicoes)
    {
        Dictionary<Alias, CategoriaDespesa> categoriasPorAlias = [];

        foreach ((CategoriaDespesa destino, Alias alias) in atribuicoes)
        {
            CategoriaDespesa? categoriaAlias = categoriasPorAlias.GetValueOrDefault(alias) ?? ObterDoAlias(alias).GetValueOrDefault();
            if (categoriaAlias is not null && categoriaAlias != destino)
                return categoriaAlias;

            categoriasPorAlias[alias] = destino;
        }

        return Maybe<CategoriaDespesa>.None;
    }
}
