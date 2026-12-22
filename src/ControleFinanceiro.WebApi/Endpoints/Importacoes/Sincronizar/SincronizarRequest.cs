namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

/// <summary>Sem o período, cada conta lê o seu período padrão.</summary>
public sealed record class SincronizarRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>O início do período escolhido para todas as contas; vem junto com o <see cref="Fim"/>.</summary>
    public DateOnly? Inicio { get; init; }

    /// <summary>O fim do período escolhido para todas as contas; vem junto com o <see cref="Inicio"/>.</summary>
    public DateOnly? Fim { get; init; }
}
