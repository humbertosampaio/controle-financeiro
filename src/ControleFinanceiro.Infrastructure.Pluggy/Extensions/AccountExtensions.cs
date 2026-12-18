using ControleFinanceiro.Domain.Contas;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Extensions;

/// <summary>A conta ou o cartão da Pluggy.</summary>
internal static class AccountExtensions
{
    extension(Account conta)
    {
        public bool EhCartao => conta.Type == AccountType.CREDIT;

        public bool EhContaBanco => conta.Type == AccountType.BANK;

        /// <summary>
        /// Os 4 últimos caracteres do <c>number</c>, com o dígito verificador, sem separadores; menos de 4 quando o número
        /// é curto. O número inteiro nunca sai daqui.
        /// </summary>
        public string FinalNumero
        {
            get
            {
                string semSeparadores = string.Concat((conta.Number ?? string.Empty).Where(char.IsAsciiLetterOrDigit));

                return semSeparadores.Length >= SufixoConta.QuantidadeCaracteres
                    ? semSeparadores[^SufixoConta.QuantidadeCaracteres..]
                    : semSeparadores;
            }
        }
    }
}
