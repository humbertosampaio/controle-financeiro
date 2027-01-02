using ControleFinanceiro.Tests.Shared.Api.Beneficiarios.Alterar;
using ControleFinanceiro.Tests.Shared.Api.Beneficiarios.CadastrarLote;
using ControleFinanceiro.Tests.Shared.Api.Beneficiarios.RemoverAlias;
using ControleFinanceiro.Tests.Shared.Api.Cartoes.Adicionar;
using ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarCicloFatura;
using ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarPapel;
using ControleFinanceiro.Tests.Shared.Api.Categorias.Alterar;
using ControleFinanceiro.Tests.Shared.Api.Categorias.CadastrarLote;
using ControleFinanceiro.Tests.Shared.Api.Categorias.RemoverAlias;
using ControleFinanceiro.Tests.Shared.Api.Contas.Adicionar;
using ControleFinanceiro.Tests.Shared.Api.Despesas.Alterar;
using ControleFinanceiro.Tests.Shared.Api.Despesas.AlterarRecorrente;
using ControleFinanceiro.Tests.Shared.Api.Despesas.CadastrarRecorrente;
using ControleFinanceiro.Tests.Shared.Api.Despesas.PagarFatura;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Empresas.Alterar;
using ControleFinanceiro.Tests.Shared.Api.Empresas.Cadastrar;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Usuarios.Cadastrar;
using ControleFinanceiro.Tests.Shared.AutoFixture;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Realistas;

namespace ControleFinanceiro.Tests.Shared.Api.AutoFixture;

/// <summary>
/// O <see cref="DomainFixture"/> com o que os testes de integração acrescentam: valores realistas, o extrato de teste e
/// requisições válidas montadas a partir das entidades.
/// </summary>
public sealed class ApiFixture : DomainFixture
{
    public ApiFixture()
    {
        this.Customize(new RealistasCustomization())
            .Customize(new ExtratoDeTesteCustomization())
            .Customize(new CadastrarUsuarioRequestCustomization())
            .Customize(new AdicionarCartaoRequestCustomization())
            .Customize(new AdicionarContaRequestCustomization())
            .Customize(new AlterarCicloFaturaCartaoRequestCustomization())
            .Customize(new AlterarPapelCartaoRequestCustomization())
            .Customize(new CadastrarLoteCategoriasRequestCustomization())
            .Customize(new AlterarCategoriaRequestCustomization())
            .Customize(new RemoverAliasCategoriaRequestCustomization())
            .Customize(new CadastrarLoteBeneficiariosRequestCustomization())
            .Customize(new AlterarBeneficiarioRequestCustomization())
            .Customize(new RemoverAliasBeneficiarioRequestCustomization())
            .Customize(new CadastrarDespesaRecorrenteRequestCustomization())
            .Customize(new AlterarDespesaRecorrenteRequestCustomization())
            .Customize(new AlterarDespesaRequestCustomization())
            .Customize(new VincularTransacaoRequestCustomization())
            .Customize(new PagarFaturaRequestCustomization())
            .Customize(new CadastrarEmpresaRequestCustomization())
            .Customize(new AlterarEmpresaRequestCustomization());
    }

    public static new ApiFixture Create() => new();
}
