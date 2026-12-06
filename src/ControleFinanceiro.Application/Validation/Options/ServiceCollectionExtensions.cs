using ControleFinanceiro.Domain.Shared;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Application.Validation.Options;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Liga as opções à seção da configuração e as valida na partida, pelos <see cref="IValidator{T}"/> registrados
        /// para elas: configuração inválida impede o host de subir. As mensagens saem em pt-BR, a cultura do app, qualquer
        /// que seja a da máquina, como na WebApi.
        /// </summary>
        /// <remarks>
        /// A opção é a classe <c>&lt;Nome&gt;Options</c>, com a constante <c>Secao</c>, e o validador, o
        /// <c>&lt;Nome&gt;OptionsValidator</c>, que o host registra pela varredura do assembly dele
        /// (<c>AddValidatorsFromAssembly</c>, transiente). A propriedade que o validador obriga é <c>required</c>, e as
        /// mensagens são as padrão do FluentValidation, com <c>WithMessage</c> só onde não há padrão equivalente.
        /// </remarks>
        public IServiceCollection AddValidatedOptions<TOptions>(string secao)
            where TOptions : class
        {
            ValidatorOptions.Global.LanguageManager.Culture = AppDefaults.CulturaPtBr;

            services
                .AddOptions<TOptions>()
                .BindConfiguration(secao)
                .ValidateFluentValidation(secao)
                .ValidateOnStart();

            return services;
        }
    }
}
