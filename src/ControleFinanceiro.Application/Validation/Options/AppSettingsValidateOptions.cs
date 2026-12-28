using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace ControleFinanceiro.Application.Validation.Options;

/// <summary>
/// Junta os <see cref="IValidator{T}"/> registrados para as opções e devolve cada falha com a chave da configuração que
/// a causou (<c>&lt;Secao&gt;:&lt;Propriedade&gt;: &lt;mensagem&gt;</c>), que é o que se corrige no <c>appsettings.json</c> ou
/// nos User Secrets. A mensagem vai ao log, e a falha de um value object, pelo <see cref="CustomValidators"/>, pode
/// repetir o valor encontrado: o validator de uma opção secreta, como uma chave, não usa uma regra dessas.
/// </summary>
public sealed class AppSettingsValidateOptions<TOptions> : IValidateOptions<TOptions>
    where TOptions : class
{
    private readonly string _secao;
    private readonly IValidator<TOptions>[] _validators;

    public AppSettingsValidateOptions(string secao, IEnumerable<IValidator<TOptions>> validators)
    {
        _secao = secao;
        _validators = validators.ToArray();
    }

    public ValidateOptionsResult Validate(string? name, TOptions options)
    {
        string[] falhas = _validators
            .SelectMany(validator => validator.Validate(options).Errors)
            .Select(Formatar)
            .ToArray();

        return falhas.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(falhas);
    }

    /// <summary>A propriedade aninhada vem do FluentValidation separada por ponto, e a configuração separa por dois-pontos.</summary>
    private string Formatar(ValidationFailure falha)
    {
        string chave = ConfigurationPath.Combine(_secao, falha.PropertyName.Replace('.', ':'));
        return $"{chave}: {falha.ErrorMessage}";
    }
}
