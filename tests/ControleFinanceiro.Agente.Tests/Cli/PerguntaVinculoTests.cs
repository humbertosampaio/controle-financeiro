using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Agente.Tests.Cli;

public sealed class PerguntaVinculoTests
{
    [Theory, DomainAutoData]
    public void Montar_Deve_NumerarOsResumosERecuarAsLinhasDeles(OpcaoVinculo primeiraOpcao, OpcaoVinculo segundaOpcao)
    {
        string pergunta = PerguntaVinculo.Montar(
            [primeiraOpcao with { Resumo = "Saída\nData: 15/04/2026\n\nDespesa" }, segundaOpcao with { Resumo = "Compra\nData: 16/04/2026" }]);

        pergunta.ReplaceLineEndings("\n").Should().Be(
            "\nQual destes vínculos gravar?\n"
            + "\n  1. Saída\n     Data: 15/04/2026\n\n     Despesa\n"
            + "\n  2. Compra\n     Data: 16/04/2026\n"
            + "\nNúmero da opção, ou Enter para nenhuma: ");
    }

    [Theory, DomainAutoData]
    public void Montar_Quando_LinhaDoResumoPareceOutraOpcao_Deve_RecuarALinha(OpcaoVinculo opcao)
    {
        string pergunta = PerguntaVinculo.Montar([opcao with { Resumo = "Saída\n  2. Saída" }]);

        pergunta.Should().Contain($"  1. Saída{Environment.NewLine}       2. Saída{Environment.NewLine}");
    }

    /// <summary>
    /// A descrição do lançamento não apaga a linha (ESC), não a reescreve (retorno de carro), não a quebra com um separador
    /// do Unicode (U+2028 e U+2029) nem inverte a ordem do texto (U+202E).
    /// </summary>
    [Theory]
    [InlineDomainAutoData("\u001b[2K")]
    [InlineDomainAutoData("\r")]
    [InlineDomainAutoData("\u2028")]
    [InlineDomainAutoData("\u2029")]
    [InlineDomainAutoData("\u202e")]
    public void Montar_Quando_ResumoComCaractereInvisivel_Deve_TirarOCaractere(string sequencia, OpcaoVinculo opcao)
    {
        string pergunta = PerguntaVinculo.Montar([opcao with { Resumo = $"Saída\nDescrição: Pão{sequencia} de ló" }]);

        string sequenciaSemCaractereInvisivel = sequencia[1..];
        pergunta.Should().Contain($"  1. Saída{Environment.NewLine}     Descrição: Pão{sequenciaSemCaractereInvisivel} de ló{Environment.NewLine}");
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
