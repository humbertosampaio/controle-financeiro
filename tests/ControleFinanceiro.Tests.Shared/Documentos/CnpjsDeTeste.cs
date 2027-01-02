using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Tests.Shared.Documentos;

/// <summary>Outro CNPJ derivado de um do fixture, para o caso cujo assunto é a raiz, comum à matriz e às filiais.</summary>
public static class CnpjsDeTeste
{
    private const int QuantidadeCaracteresRaiz = 8;

    extension(Cnpj cnpj)
    {
        /// <summary>O CNPJ de outro estabelecimento da mesma empresa: a mesma raiz, com outra ordem e os verificadores dela.</summary>
        public Cnpj MontarFilial()
        {
            string raiz = cnpj.Value[..QuantidadeCaracteresRaiz];

            return new[] { "0002", "0003" }
                .SelectMany(ordem => Enumerable
                    .Range(start: 0, count: 100)
                    .Select(verificadores => Cnpj.Criar(string.Create(CultureInfo.InvariantCulture, $"{raiz}{ordem}{verificadores:D2}"))))
                .Where(filial => filial.IsSuccess)
                .Select(filial => filial.Value)
                .First(filial => filial != cnpj);
        }

        /// <summary>O CNPJ de outra empresa, com a raiz diferente só no último caractere.</summary>
        public Cnpj MontarComOutroFimDeRaiz()
        {
            string inicioRaiz = cnpj.Value[..(QuantidadeCaracteresRaiz - 1)];
            char fimRaiz = cnpj.Value[QuantidadeCaracteresRaiz - 1] == '1' ? '2' : '1';

            return Enumerable
                .Range(start: 0, count: 100)
                .Select(verificadores => Cnpj.Criar(string.Create(CultureInfo.InvariantCulture, $"{inicioRaiz}{fimRaiz}0001{verificadores:D2}")))
                .First(outro => outro.IsSuccess)
                .Value;
        }
    }
}
