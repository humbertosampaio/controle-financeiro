using Ardalis.SmartEnum.AutoFixture;
using AutoFixture.AutoNSubstitute;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Shared;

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
            .Customize(new ReaisPositivoCustomization())
            .Customize(new CpfCustomization())
            .Customize(new CnpjCustomization())
            .Customize(new CnpjNumericoCustomization())
            .Customize(new MesReferenciaCustomization())
            .Customize(new DiaVencimentoCartaoCustomization())
            .Customize(new DiaFechamentoCartaoCustomization())
            .Customize(new SufixoCartaoCustomization())
            .Customize(new SufixoContaCustomization())
            .Customize(new CartaoCustomization())
            .Customize(new BeneficiarioCustomization())
            .Customize(new CategoriaDespesaCustomization())
            .Customize(new ContaBancariaCustomization())
            .Customize(new DespesaRecorrenteCustomization())
            .Customize(new DespesaSimplesCustomization())
            .Customize(new DespesaAdiadaCustomization())
            .Customize(new DespesaParceladaCustomization())
            .Customize(new ParcelaCustomization())
            .Customize(new LancamentoCustomization())
            .Customize(new IdentidadeLancamentoCustomization())
            .Customize(new PeriodoCustomization())
            .Customize(new ExtratoArquivoCustomization())
            .Customize(new ExtratoOpenFinanceCustomization())
            .Customize(new ReferenciaOpenFinanceCustomization())
            .Customize(new FaturaCustomization())
            .Customize(new ImportacaoCustomization())
            .Customize(new FaturaCartaoAbertaCustomization())
            .Customize(new SugestaoVinculoCustomization())
            .Customize(new DiaOcorrenciaRecorrenteCustomization())
            .Customize(new TextoObrigatorioCustomization())
            .Customize(new AliasCustomization());
    }

    public static DomainFixture Create() => new();
}
