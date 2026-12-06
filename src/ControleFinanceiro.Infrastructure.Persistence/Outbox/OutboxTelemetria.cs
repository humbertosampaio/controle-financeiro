using System.Diagnostics;

namespace ControleFinanceiro.Infrastructure.Persistence.Outbox;

/// <summary>
/// O rastreio do processamento do outbox: um span por mensagem tratada, com o id e o tipo dela. O <c>Conteudo</c> nunca
/// vai ao span, porque traz dados do arquivo importado.
/// </summary>
public static class OutboxTelemetria
{
    /// <summary>A fonte que o host do worker registra no OpenTelemetry.</summary>
    public const string NomeFonte = "ControleFinanceiro.Outbox";

    private const string NomeSpanProcessarMensagem = "ProcessarMensagem";
    private const string TagIdMensagem = "IdMensagem";
    private const string TagTipoEvento = "TipoEvento";

    private static readonly ActivitySource _fonte = new(NomeFonte);

    /// <summary>Abre o span da mensagem; nulo quando ninguém ouve a fonte.</summary>
    internal static Activity? IniciarProcessamento(MensagemOutbox mensagem)
    {
        return _fonte.StartActivity(NomeSpanProcessarMensagem, ActivityKind.Consumer)
            ?.SetTag(TagIdMensagem, mensagem.Id.ToString())
            .SetTag(TagTipoEvento, mensagem.Tipo);
    }
}
