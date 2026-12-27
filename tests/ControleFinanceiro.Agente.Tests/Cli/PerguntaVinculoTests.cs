using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Agente.Tests.Cli;

public sealed class PerguntaVinculoTests
{
    [Theory, DomainAutoData]
    public void Montar_Deve_NumerarOsResumosNaOrdemDasOpcoes(OpcaoVinculo primeiraOpcao, OpcaoVinculo segundaOpcao)
    {
        string pergunta = PerguntaVinculo.Montar([primeiraOpcao, segundaOpcao]);

        pergunta.ReplaceLineEndings("\n").Should().Be(
            $"\nQual destes vínculos gravar?\n  1. {primeiraOpcao.Resumo}\n  2. {segundaOpcao.Resumo}\nNúmero da opção, ou Enter para nenhuma: ");
    }

    /// <summary>
    /// A descrição do lançamento não apaga a linha (ESC), não a reescreve (retorno de carro), não cria outra opção (quebras
    /// de linha) nem inverte a ordem do texto (U+202E).
    /// </summary>
    [Theory]
    [InlineDomainAutoData("\u001b[2K")]
    [InlineDomainAutoData("\r")]
    [InlineDomainAutoData("\n")]
    [InlineDomainAutoData("\u2028")]
    [InlineDomainAutoData("\u2029")]
    [InlineDomainAutoData("\u202e")]
    public void Montar_Quando_ResumoComCaractereInvisivel_Deve_TirarOCaractere(string sequencia, OpcaoVinculo opcao)
    {
        string pergunta = PerguntaVinculo.Montar([opcao with { Resumo = $"Pão{sequencia} de ló" }]);

        string sequenciaSemCaractereInvisivel = sequencia[1..];
        pergunta.Should().Contain($"  1. Pão{sequenciaSemCaractereInvisivel} de ló{Environment.NewLine}");
    }

    [Theory, DomainAutoData]
    public void LerResposta_Quando_NumeroUm_Deve_DevolverAPrimeiraOpcao(OpcaoVinculo primeiraOpcao, OpcaoVinculo segundaOpcao) =>
        PerguntaVinculo.LerResposta("1", [primeiraOpcao, segundaOpcao]).Should().HaveValue(primeiraOpcao);

    [Theory]
    [InlineDomainAutoData("2")]
    [InlineDomainAutoData(" 2 ")]
    public void LerResposta_Quando_NumeroDaLista_Deve_DevolverAOpcao(string resposta, OpcaoVinculo primeiraOpcao, OpcaoVinculo segundaOpcao)
    {
        PerguntaVinculo.LerResposta(resposta, [primeiraOpcao, segundaOpcao]).Should().HaveValue(segundaOpcao);
    }

    /// <summary>O nulo é a leitura interrompida, pelo Ctrl+C ou pelo fim da entrada.</summary>
    [Theory]
    [InlineDomainAutoData(null)]
    [InlineDomainAutoData("")]
    [InlineDomainAutoData("0")]
    [InlineDomainAutoData("3")]
    [InlineDomainAutoData("-1")]
    [InlineDomainAutoData("1,2")]
    [InlineDomainAutoData("sim")]
    [InlineDomainAutoData("99999999999")]
    public void LerResposta_Quando_NaoEhNumeroDaLista_Deve_NaoEscolher(string? resposta, OpcaoVinculo primeiraOpcao, OpcaoVinculo segundaOpcao)
    {
        PerguntaVinculo.LerResposta(resposta, [primeiraOpcao, segundaOpcao]).Should().HaveNoValue();
    }
}
