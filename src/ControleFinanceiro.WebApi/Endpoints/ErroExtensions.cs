using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.WebApi.Endpoints;

public static class ErroExtensions
{
    extension(Erro erro)
    {
        /// <summary>
        /// Cria a exceção do <c>default</c> do <c>switch</c> que dá o status de cada <see cref="Erro"/>. Chegar
        /// ali é bug: falta um <c>case</c> para o tipo do erro.
        /// </summary>
        public InvalidOperationException CriarExcecaoStatusNaoMapeado() =>
            new($"Erro sem status mapeado: {erro}");
    }
}
