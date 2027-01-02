using Bogus;
using Bogus.DataSets;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Realistas;

/// <summary>
/// Troca os nomes aleatórios do AutoFixture por nomes de pessoa com acento, de usuários e de
/// beneficiários. Serve aos testes de integração, em que o valor atravessa JSON e Postgres e a falha
/// precisa ser legível.
/// </summary>
/// <remarks>
/// Opt-in: o <see cref="DomainFixture"/> não a aplica, porque os testes de domínio não precisam de um
/// nome com cara de real. Gera só nomes: nada de CPF, conta ou número de cartão completo. O Bogus entra
/// só onde o AutoFixture não dá conta, o nome de pessoa.
/// </remarks>
public sealed class RealistasCustomization : CompositeCustomization
{
    // Seed fixa: um teste que falha gera os mesmos dados ao rodar de novo.
    private const int Seed = 4;

    public RealistasCustomization()
        : this(new Name("pt_BR") { Random = new Randomizer(Seed) })
    {
    }

    private RealistasCustomization(Name nomes)
        : base(
            new UsuarioRealistaCustomization(nomes),
            new BeneficiarioRealistaCustomization(nomes))
    {
    }
}
