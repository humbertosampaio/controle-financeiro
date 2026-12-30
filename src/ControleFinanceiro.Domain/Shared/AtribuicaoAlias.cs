using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Shared;

/// <summary>Um alias a acrescentar a um agregado, ainda não conferido contra os aliases dos outros.</summary>
/// <param name="Destino">O agregado que recebe o alias.</param>
internal sealed record AtribuicaoAlias<TAgregado>(TAgregado Destino, Alias Alias)
    where TAgregado : class, IAggregateRoot;
