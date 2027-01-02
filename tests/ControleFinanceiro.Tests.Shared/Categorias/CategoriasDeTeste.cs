using ControleFinanceiro.Domain.Categorias;

namespace ControleFinanceiro.Tests.Shared.Categorias;

/// <summary>Junta as categorias do teste na <see cref="CategoriasUsuario"/> do dono delas.</summary>
public static class CategoriasDeTeste
{
    extension(CategoriaDespesa categoria)
    {
        /// <summary>As categorias do dono desta: ela e as <paramref name="outras"/>, na ordem.</summary>
        public CategoriasUsuario MontarCategoriasUsuario(params IEnumerable<CategoriaDespesa> outras) => new(categoria.IdUsuario, [categoria, .. outras]);
    }
}
