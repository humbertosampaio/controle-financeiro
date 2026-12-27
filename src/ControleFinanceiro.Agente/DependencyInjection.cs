using Anthropic;
using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Agente.Servidor;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Application.Validation.Options;
using FluentValidation;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ControleFinanceiro.Agente;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra o agente de conciliação: as opções validadas na partida, o <see cref="IChatClient"/> da Claude API, a
        /// <see cref="AgenteConciliacao"/> e a <see cref="AvaliacaoConciliacao"/>. O host registra o
        /// <see cref="Application.Conciliacao.IDestinoSugestoes"/>, o <see cref="IDestinoVinculos"/> e a
        /// <see cref="IConfirmacaoVinculo"/> da conciliação; a avaliação guarda as sugestões em memória e não grava vínculo. É o
        /// único lugar que conhece o SDK da Anthropic.
        /// </summary>
        public IServiceCollection AddAgente()
        {
            return services
                .AddValidatedOptions<AgenteOptions>(AgenteOptions.Secao)
                .AddValidatedOptions<ServidorMcpOptions>(ServidorMcpOptions.Secao)
                .AddValidatedOptions<AnthropicOptions>(AnthropicOptions.Secao)
                .AddValidatorsFromAssembly(typeof(AgenteAssemblyMarker).Assembly, ServiceLifetime.Transient)
                .AddSingleton(CriarChatClient)
                .AddTransient<ServidorConciliacao>()
                .AddTransient<ConversaConciliacao>()
                .AddTransient<VinculadorSugestoes>()
                .AddTransient<ConfirmadorSugestoes>()
                .AddTransient<AgenteConciliacao>()
                .AddTransient<AvaliacaoConciliacao>();
        }
    }

    /// <summary>Singleton: o cliente guarda só o <see cref="HttpClient"/> da API, que se reaproveita entre as chamadas.</summary>
    private static IChatClient CriarChatClient(IServiceProvider provider)
    {
        AgenteOptions agente = provider.GetRequiredService<IOptions<AgenteOptions>>().Value;
        AnthropicOptions anthropic = provider.GetRequiredService<IOptions<AnthropicOptions>>().Value;

        return new AnthropicClient { ApiKey = anthropic.ApiKey }.AsIChatClient(agente.Modelo, agente.MaximoTokens);
    }
}
