using AutoFixture.AutoNSubstitute;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Beneficiarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Cartoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Categorias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Contas;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Despesas;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Empresas;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Importacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Sugestoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture;

public class DomainFixture : Fixture
{
    public DomainFixture() : base()
    {
        this.Customize(new AutoNSubstituteCustomization() { ConfigureMembers = true })
            .Customize(new SmartEnumCustomization())
            .Customize(new DateOnlyCustomization())
            .Customize(new TimeProviderCustomization())
            .Customize(new AsyncEnumerableCustomization())
            .Customize(new StrictDecimalCustomization())
            .Customize(new VogenCustomization())
            .Customize(new ReaisNaoNegativoCustomization())
            .Customize(new ReaisPositivoCustomization())
            .Customize(new CpfCustomization())
            .Customize(new CnpjCustomization())
            .Customize(new CnpjNumericoCustomization())
            .Customize(new MesReferenciaCustomization())
            .Customize(new DiaVencimentoCartaoCustomization())
            .Customize(new DiaFechamentoCartaoCustomization())
            .Customize(new SufixoCartaoCustomization())
            .Customize(new SufixoContaCustomization())
            .Customize(new IspbCustomization())
            .Customize(new CartaoCustomization())
            .Customize(new BeneficiarioCustomization())
            .Customize(new EmpresaCustomization())
            .Customize(new CategoriaDespesaCustomization())
            .Customize(new ContaBancariaCustomization())
            .Customize(new DespesaRecorrenteCustomization())
            .Customize(new DespesaSimplesCustomization())
            .Customize(new DespesaAdiadaCustomization())
            .Customize(new DespesaParceladaCustomization())
            .Customize(new ParcelaCustomization())
            .Customize(new ContraparteCustomization())
            .Customize(new LancamentoCustomization())
            .Customize(new IdentidadeLancamentoCustomization())
            .Customize(new PeriodoCustomization())
            .Customize(new ExtratoCustomization())
            .Customize(new ReferenciaOpenFinanceCustomization())
            .Customize(new FaturaOpenFinanceCustomization())
            .Customize(new DiferencaTotalFaturaCustomization())
            .Customize(new ImportacaoCustomization())
            .Customize(new FaturaCartaoAbertaCustomization())
            .Customize(new CriteriosSugestaoCustomization())
            .Customize(new SugestaoVinculoCustomization())
            .Customize(new VinculoAutomaticoCustomization())
            .Customize(new DiaOcorrenciaRecorrenteCustomization())
            .Customize(new MesInicioRecorrenteCustomization())
            .Customize(new MargemValorCustomization())
            .Customize(new TextoObrigatorioCustomization())
            .Customize(new AliasCustomization());
    }

    public static DomainFixture Create() => new();
}
