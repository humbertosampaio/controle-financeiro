using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.Respostas;
using CSharpFunctionalExtensions;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class ContaSincronizadaParaModeloTests
{
    [Theory, ContaSincronizadaAutoData]
    public void Serializar_Quando_Gravada_Deve_TerSomenteOsCamposPermitidos(ContaOpenFinance conta, ExtratoImportadoDto importado)
    {
        JsonObject json = ContaSincronizadaParaModelo.De(new ContaSincronizadaDto(conta, importado)).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo(
            "tipo", "final", "contaCriada", "periodo", "lidas", "novas", "jaExistentes", "beneficiariosSemAlias");
    }

    [Theory, ContaSincronizadaAutoData]
    public void Serializar_Quando_Gravada_Deve_LevarOTipoEOFinalDaConta(ContaOpenFinance conta, ExtratoImportadoDto importado)
    {
        JsonObject json = ContaSincronizadaParaModelo.De(new ContaSincronizadaDto(conta, importado)).Serializar();

        json.Texto("tipo").Should().Be(conta.TipoConta.Name);
        json.Texto("final").Should().Be(conta.SufixoConta);
    }

    [Theory, ContaSincronizadaAutoData]
    public void Serializar_Quando_PeriodoNaoImportadoESomaNaoFecha_Deve_LevarOPeriodoEOAviso(
        ContaOpenFinance conta,
        ExtratoImportadoDto importado,
        Periodo naoImportado,
        string avisoSomaPeriodo)
    {
        ExtratoImportadoDto comBuraco = importado with { PeriodoNaoImportado = naoImportado, SomaPeriodo = Result.Failure(avisoSomaPeriodo) };

        JsonObject json = ContaSincronizadaParaModelo.De(new ContaSincronizadaDto(conta, comBuraco)).Serializar();

        JsonObject periodoNaoImportado = json["periodoNaoImportado"]!.AsObject();
        DateOnly.ParseExact(periodoNaoImportado.Texto("inicio"), "yyyy-MM-dd").Should().Be(naoImportado.Inicio);
        DateOnly.ParseExact(periodoNaoImportado.Texto("fim"), "yyyy-MM-dd").Should().Be(naoImportado.Fim);
        json["avisos"]!.AsArray().Select(aviso => aviso!.GetValue<string>()).Should().Equal(avisoSomaPeriodo);
    }

    [Theory, ContaSincronizadaAutoData]
    public void Serializar_Quando_Recusada_Deve_TerApenasOTipoOFinalEOCodigoDaRecusa(ContaOpenFinance conta, RecusaOrigemDto recusa)
    {
        JsonObject json = ContaSincronizadaParaModelo.De(new ContaSincronizadaDto(conta, recusa)).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("tipo", "final", "recusa");
        json.Texto("recusa").Should().Be(recusa.Codigo);
        json.ToJsonString().Should().NotContain(recusa.Mensagem);
    }

    /// <summary>
    /// A importação gravada sem buraco desde a anterior e com a soma do período fechando: o caso que muda um dos dois
    /// parte dela com <c>with</c>.
    /// </summary>
    private sealed class ContaSincronizadaAutoDataAttribute : DomainAutoDataAttribute
    {
        public ContaSincronizadaAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Customize(new TextoSemDocumentoCustomization());
                fixture.Customize(new RecusaOrigemDtoCustomization());
                fixture.Register(() => Maybe<Periodo>.None);
                fixture.Register(Result.Success);
            })
        {
        }
    }
}
