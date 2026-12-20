namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>Enxerga só os cartões do usuário atual.</summary>
public interface ICartaoRepository
{
    /// <summary>Todos os cartões do usuário atual, na coleção que confere as regras entre eles.</summary>
    Task<CartoesUsuario> ListarAsync(CancellationToken cancellationToken);

    /// <summary>O cartão de outro usuário não é encontrado, como o que não existe.</summary>
    Task<Maybe<Cartao>> ObterAsync(IdCartao idCartao, CancellationToken cancellationToken);

    Task AdicionarAsync(Cartao cartao, CancellationToken cancellationToken);
}
