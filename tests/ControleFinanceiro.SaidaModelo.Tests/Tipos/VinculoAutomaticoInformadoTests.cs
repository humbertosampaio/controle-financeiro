using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class VinculoAutomaticoInformadoTests
{
    [Theory, DomainAutoData]
    public void Ler_Quando_NomesDoDominio_Deve_RetornarORegistro(VinculoAutomatico registro)
    {
        Result<VinculoAutomatico, ErroParaModelo> resultado = VinculoAutomaticoInformado.Ler(
            registro.IdTransacao,
            registro.Confianca.Name,
            ListarNomes(registro.Criterios),
            registro.RegistradoEm);

        resultado.Should().Succeed().Which.Should().Be(registro);
    }

    [Theory]
    [InlineDomainAutoData("Baixa")]
    [InlineDomainAutoData("Media")]
    [InlineDomainAutoData("Altíssima")]
    [InlineDomainAutoData("")]
    public void Ler_Quando_ConfiancaBaixaOuDesconhecida_Deve_RecusarASugestao(
        string confianca,
        IdTransacao idTransacao,
        CriteriosSugestao criterios,
        DateTimeOffset registradoEm)
    {
        Result<VinculoAutomatico, ErroParaModelo> resultado = VinculoAutomaticoInformado.Ler(idTransacao, confianca, ListarNomes(criterios), registradoEm);

        resultado.Should().FailWith(ErrosParaModelo.Vinculo.SugestaoInvalida);
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_SemCriterio_Deve_RecusarASugestao(IdTransacao idTransacao, DateTimeOffset registradoEm)
    {
        Result<VinculoAutomatico, ErroParaModelo> resultado = VinculoAutomaticoInformado.Ler(idTransacao, NivelConfianca.Alta.Name, criterios: [], registradoEm);

        resultado.Should().FailWith(ErrosParaModelo.Vinculo.SugestaoInvalida);
    }

    [Theory]
    [InlineDomainAutoData("Palpite")]
    [InlineDomainAutoData("")]
    public void Ler_Quando_UmCriterioDesconhecido_Deve_RecusarASugestao(string criterioDesconhecido, IdTransacao idTransacao, DateTimeOffset registradoEm)
    {
        Result<VinculoAutomatico, ErroParaModelo> resultado = VinculoAutomaticoInformado.Ler(
            idTransacao,
            NivelConfianca.Alta.Name,
            [CriterioSugestao.Valor.Name, criterioDesconhecido],
            registradoEm);

        resultado.Should().FailWith(ErrosParaModelo.Vinculo.SugestaoInvalida);
    }

    private static string[] ListarNomes(CriteriosSugestao criterios) => criterios.Itens.Select(criterio => criterio.Name).ToArray();
}
