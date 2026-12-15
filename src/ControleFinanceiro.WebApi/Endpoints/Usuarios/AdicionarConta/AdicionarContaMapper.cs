using ControleFinanceiro.Domain.Contas;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;

/// <summary>
/// Só monta a resposta: a conta nasce na <see cref="Domain.Services.ContaBancariaFactory"/>, que precisa das contas
/// do usuário.
/// </summary>
/// <remarks>
/// Herda o <see cref="Mapper{TRequest, TResponse, TEntity}"/> completo, sem o <c>ToEntity</c>, porque o
/// <c>SendMapped</c> do endpoint faz cast para ele: um <c>ResponseMapper</c> compila e responde 500.
/// </remarks>
public sealed class AdicionarContaMapper : Mapper<AdicionarContaRequest, AdicionarContaResponse, ContaBancaria>
{
    public override AdicionarContaResponse FromEntity(ContaBancaria e) => new(e.Id);
}
