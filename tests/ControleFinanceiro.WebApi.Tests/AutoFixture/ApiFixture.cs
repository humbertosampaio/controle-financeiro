using ControleFinanceiro.Tests.Shared.AutoFixture;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Realistas;
using ControleFinanceiro.WebApi.Tests.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Tests.Beneficiarios.RemoverAlias;
using ControleFinanceiro.WebApi.Tests.Beneficiarios.Renomear;
using ControleFinanceiro.WebApi.Tests.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Tests.Categorias.RemoverAlias;
using ControleFinanceiro.WebApi.Tests.Categorias.Renomear;
using ControleFinanceiro.WebApi.Tests.Despesas.AlterarCategoria;
using ControleFinanceiro.WebApi.Tests.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Tests.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Empresas.Alterar;
using ControleFinanceiro.WebApi.Tests.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Tests.Usuarios.AdicionarConta;
using ControleFinanceiro.WebApi.Tests.Usuarios.AlterarCicloFaturaCartao;
using ControleFinanceiro.WebApi.Tests.Usuarios.AlterarPapelCartao;
using ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar;

namespace ControleFinanceiro.WebApi.Tests.AutoFixture;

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
            .Customize(new RenomearCategoriaRequestCustomization())
            .Customize(new RemoverAliasCategoriaRequestCustomization())
            .Customize(new CadastrarLoteBeneficiariosRequestCustomization())
            .Customize(new RenomearBeneficiarioRequestCustomization())
            .Customize(new RemoverAliasBeneficiarioRequestCustomization())
            .Customize(new CadastrarDespesaRecorrenteRequestCustomization())
            .Customize(new AlterarDespesaRecorrenteRequestCustomization())
            .Customize(new GerarDespesasDoMesRequestCustomization())
            .Customize(new AlterarCategoriaDespesaRequestCustomization())
            .Customize(new VincularTransacaoRequestCustomization())
            .Customize(new PagarFaturaRequestCustomization())
            .Customize(new CadastrarEmpresaRequestCustomization())
            .Customize(new AlterarEmpresaRequestCustomization());
    }

    public static new ApiFixture Create() => new();
}
