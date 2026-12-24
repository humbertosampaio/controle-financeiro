namespace ControleFinanceiro.Application.IA.Saida;

public static class EnvelopeParaModeloExtensions
{
    extension(IEnvelopeParaModelo envelope)
    {
        /// <summary>Verdadeiro quando a resposta traz os dados, e não o erro.</summary>
        /// <remarks>Extensão, e não propriedade do tipo, para não virar um campo do JSON que vai ao modelo.</remarks>
        public bool EhSucesso => envelope.Erro is null;
    }
}
