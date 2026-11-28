using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Worker.Autenticacao;
using System.Reflection;

namespace ControleFinanceiro.Worker.Eventos;

/// <summary>
/// Entrega o evento a cada <see cref="IEventHandler{TEvent}"/> do tipo concreto dele, achado pela DI, sem
/// <c>switch</c>: evento novo é só a classe do evento e a do tratador. Antes, define o usuário do evento no escopo.
/// </summary>
internal sealed class EventDispatcher : IEventDispatcher
{
    private readonly IServiceProvider _serviceProvider;
    private readonly UsuarioAtualEvento _usuarioAtualEvento;

    public EventDispatcher(IServiceProvider serviceProvider, UsuarioAtualEvento usuarioAtualEvento)
    {
        _serviceProvider = serviceProvider;
        _usuarioAtualEvento = usuarioAtualEvento;
    }

    public async Task DispatchAsync(IDomainEvent evento, CancellationToken ct)
    {
        if (evento is IPertenceAoUsuario eventoUsuario)
            _usuarioAtualEvento.Definir(eventoUsuario.IdUsuario);

        Type tipoTratador = typeof(IEventHandler<>).MakeGenericType(evento.GetType());
        MethodInfo handleAsync = tipoTratador.GetMethod(nameof(IEventHandler<IDomainEvent>.HandleAsync))!;
        object?[] argumentos = [evento, ct];

        // Sem embrulhar a exceção do tratador, para a falha gravada ser a dele, e não a da reflexão.
        foreach (object? tratador in _serviceProvider.GetServices(tipoTratador))
            await (Task)handleAsync.Invoke(tratador, BindingFlags.DoNotWrapExceptions, binder: null, argumentos, culture: null)!;
    }
}
