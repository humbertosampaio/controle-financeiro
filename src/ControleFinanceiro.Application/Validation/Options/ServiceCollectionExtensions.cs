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
