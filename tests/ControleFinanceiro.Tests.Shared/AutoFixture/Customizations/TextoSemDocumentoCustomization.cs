using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Security.Cryptography;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;

/// <summary>
/// Gera o texto só com letras. O CPF e o CNPJ terminam em dígitos, então ele nunca forma um documento, como o guid do
/// AutoFixture às vezes forma. É opt-in, para o teste que compara um texto aleatório depois do
/// <see cref="DocumentoMascarado"/>, que mascararia esse documento.
/// </summary>
public sealed class TextoSemDocumentoCustomization : ICustomization
{
    private const string Letras = "abcdefghijklmnopqrstuvwxyz";
    private const int QuantidadeLetras = 32;

    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new StringGenerator(() => RandomNumberGenerator.GetString(Letras, QuantidadeLetras)));
}
