using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.WebApi.Endpoints;

public static class ErroLoggerExtensions
{
    extension(ILogger logger)
    {
        /// <summary>Registra o <paramref name="erro"/> que recusou o pedido, com o código e a descrição.</summary>
        public void RegistrarErro(Erro erro) =>
            logger.LogWarning("Pedido recusado: {Codigo}, {Descricao}", erro.Codigo, erro.Descricao);
    }
}
