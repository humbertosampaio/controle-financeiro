using Npgsql;
using OpenTelemetry.Trace;

namespace ControleFinanceiro.Infrastructure.Persistence;

public static class RastreioBancoExtensions
{
    extension(TracerProviderBuilder tracing)
    {
        /// <summary>
        /// Rastreia as consultas ao banco: um span por comando, filho de quem o fez, com o SQL parametrizado e sem os
        /// valores dos parâmetros. Na falha, o Npgsql grava a exceção no span. Fica a critério do host: o worker não o
        /// registra, para a consulta ao outbox a cada volta do laço não virar um trace raiz.
        /// </summary>
        public TracerProviderBuilder AddConsultasBanco() => tracing.AddNpgsql();
    }
}
