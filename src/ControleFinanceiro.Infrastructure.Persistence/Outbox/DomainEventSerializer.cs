using ControleFinanceiro.Domain;
using ControleFinanceiro.Domain.Shared;
using System.Reflection;
using System.Text.Json;

namespace ControleFinanceiro.Infrastructure.Persistence.Outbox;

/// <summary>
/// Leva o evento de domínio ao conteúdo da <see cref="MensagemOutbox"/>. O tipo é o nome estável que o evento declara no
/// <see cref="DomainEventNameAttribute"/>, e não o da classe, e os ids Vogen vão como o <see cref="Guid"/>, pelo
/// conversor que o Vogen gera para o System.Text.Json. A volta acha a classe pelo nome entre os eventos do domínio.
/// </summary>
internal static class DomainEventSerializer
{
    private static readonly Dictionary<string, Type> _tiposPorNome = typeof(DomainAssemblyMarker).Assembly
        .GetExportedTypes()
        .Where(tipo => tipo.IsClass && !tipo.IsAbstract && tipo.IsAssignableTo(typeof(IDomainEvent)))
        .ToDictionary(NomeDeclarado);

    /// <exception cref="InvalidOperationException">O evento não declara o <see cref="DomainEventNameAttribute"/>.</exception>
    public static string GetTypeName(IDomainEvent evento) =>
        NomeDeclarado(evento.GetType());

    public static string Serialize(IDomainEvent evento) =>
        JsonSerializer.Serialize(evento, evento.GetType());

    /// <exception cref="InvalidOperationException">Nenhum evento do domínio declara o tipo, ou o conteúdo é nulo.</exception>
    public static IDomainEvent Deserialize(string tipo, string conteudo)
    {
        if (!_tiposPorNome.TryGetValue(tipo, out Type? tipoEvento))
            throw new InvalidOperationException($"Nenhum evento do domínio declara o tipo {tipo}.");

        return JsonSerializer.Deserialize(conteudo, tipoEvento) as IDomainEvent
            ?? throw new InvalidOperationException($"O conteúdo da mensagem do tipo {tipo} é nulo.");
    }

    private static string NomeDeclarado(Type tipo)
    {
        return tipo.GetCustomAttribute<DomainEventNameAttribute>()?.Name
            ?? throw new InvalidOperationException($"O evento {tipo.Name} não declara o {nameof(DomainEventNameAttribute)}.");
    }
}
