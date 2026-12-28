using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// Uma falha prevista, com a mensagem que diz ao modelo o que corrigir. Nunca repete a entrada nem o erro de quem
/// falhou. As mensagens ficam no <see cref="ErrosParaModelo"/>, agrupadas por contexto, e são fixas, menos a do
/// <see cref="ErrosParaModelo.Vinculo.TransacaoEhAporte"/>.
/// </summary>
public sealed record ErroParaModelo : ISaidaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        /// <summary>A chave com que os tipos de saída trazem a falha.</summary>
        public const string Erro = "erro";
        public const string Mensagem = "mensagem";
    }

    [JsonPropertyName(Campos.Mensagem)]
    public string Mensagem { get; }

    internal ErroParaModelo(DocumentoMascarado mensagem)
    {
        Mensagem = mensagem;
    }
}
