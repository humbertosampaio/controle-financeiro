namespace ControleFinanceiro.Application.IA;

/// <summary>
/// O nome publicado de cada ferramenta do servidor MCP. O valor é contrato: mudá-lo quebra o cliente MCP e as regras
/// <c>ask</c> do <c>.claude/settings.json</c>, que o <c>FerramentasQueGravamTests</c> confere.
/// </summary>
public static class Tools
{
    public const string VerificarServidor = "verificar_servidor";
    public const string VerificarProcessamento = "verificar_processamento";

    public const string ListarTransacoes = "listar_transacoes";
    public const string ListarDespesasFixas = "listar_despesas_fixas";
    public const string BalancoMensal = "balanco_mensal";

    public const string ListarTransacoesSemVinculo = "listar_transacoes_sem_vinculo";
    public const string ListarDespesasPendentes = "listar_despesas_pendentes";

    public const string PreverVinculo = "prever_vinculo";
    public const string ConfirmarVinculo = "confirmar_vinculo";

    /// <summary>
    /// O vínculo que o agente grava sem perguntar: só com a <see cref="Features.VinculoAutomatico"/> ligada, e nunca vai ao
    /// modelo.
    /// </summary>
    public const string VincularAutomaticamente = "vincular_automaticamente";

    /// <summary>O gabarito da avaliação do agente: só no modo de avaliação do servidor, e nunca vai ao modelo.</summary>
    public const string ListarVinculosConfirmados = "listar_vinculos_confirmados";

    public const string ListarCartoes = "listar_cartoes";
    public const string ListarCandidatosPagamentoFatura = "listar_candidatos_pagamento_fatura";
    public const string PreverPagamentoFatura = "prever_pagamento_fatura";
    public const string ConfirmarPagamentoFatura = "confirmar_pagamento_fatura";

    public const string SincronizarOpenFinance = "sincronizar_open_finance";

    /// <summary>
    /// Os nomes dos parâmetros que o agente manda às ferramentas do servidor, ou que uma mensagem ao modelo cita. O servidor
    /// os declara nos parâmetros dos métodos das ferramentas, que não aceitam constante: um rename lá quebra os testes com
    /// o servidor real.
    /// </summary>
    public static class Parametros
    {
        public const string Ano = "ano";
        public const string Mes = "mes";
        public const string IdTransacao = "idTransacao";
        public const string IdDespesa = "idDespesa";
        public const string RefazerVinculoDesfeito = "refazerVinculoDesfeito";
        public const string Confianca = "confianca";
        public const string Criterios = "criterios";
        public const string Resumo = "resumo";
    }
}
