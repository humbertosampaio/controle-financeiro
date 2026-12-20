using ControleFinanceiro.Domain.Cartoes;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Extensions;

/// <summary>O cartão adicional da conta-cartão na Pluggy.</summary>
internal static class AdditionalCardExtensions
{
    extension(AdditionalCard adicional)
    {
        /// <summary>
        /// Os 4 últimos dígitos do <c>number</c>, que pode vir com a máscara do número; menos de 4 quando ele não traz o
        /// final. O número inteiro nunca sai daqui.
        /// </summary>
        public string FinalNumero
        {
            get
            {
                string digitos = string.Concat((adicional.Number ?? string.Empty).Where(char.IsAsciiDigit));

                return digitos.Length >= SufixoCartao.QuantidadeDigitos ? digitos[^SufixoCartao.QuantidadeDigitos..] : digitos;
            }
        }
    }
}
