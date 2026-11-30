using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ControleFinanceiro.Application.Validation.Options;

public static class OptionsBuilderExtensions
{
    extension<TOptions>(OptionsBuilder<TOptions> builder)
        where TOptions : class
    {
        /// <summary>
        /// Valida as opções pelos <see cref="IValidator{T}"/> registrados para elas. A seção é a mesma do bind, para a falha
        /// apontar a chave da configuração.
        /// </summary>
        public OptionsBuilder<TOptions> ValidateFluentValidation(string secao)
        {
            builder.Services.AddSingleton<IValidateOptions<TOptions>>(provider =>
                new AppSettingsValidateOptions<TOptions>(secao, provider.GetServices<IValidator<TOptions>>()));
            return builder;
        }
    }
}
