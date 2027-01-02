extern alias webapi;

using Microsoft.AspNetCore.Mvc.Testing;

namespace ControleFinanceiro.Tests.Shared.Api.Infraestrutura;

public static class WebApplicationFactoryExtensions
{
    extension(WebApplicationFactory<webapi::Program> factory)
    {
        /// <summary>
        /// Um cliente novo que se autentica como o usuário, o único ponto por onde os testes chamam a API como alguém.
        /// A factory descarta os clientes que cria.
        /// </summary>
        public HttpClient CriarCliente(Guid idUsuario)
        {
            HttpClient cliente = factory.CreateClient();
            cliente.DefaultRequestHeaders.Add("Id-Usuario", idUsuario.ToString());
            return cliente;
        }
    }
}
