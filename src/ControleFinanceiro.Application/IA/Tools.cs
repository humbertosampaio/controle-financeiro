namespace ControleFinanceiro.Application.IA;

/// <summary>
/// O nome publicado de cada ferramenta do servidor MCP. O valor é contrato: mudá-lo quebra o cliente MCP e as regras
/// <c>ask</c> do <c>.claude/settings.json</c>, que o <c>FerramentasQueGravamTests</c> confere.
/// </summary>
public static class Tools
{
    public const string VerificarServidor = "verificar_servidor";

    public const string ListarTransacoes = "listar_transacoes";
    public const string ListarDespesasFixas = "listar_despesas_fixas";
    public const string BalancoMensal = "balanco_mensal";

    public const string ListarTransacoesSemVinculo = "listar_transacoes_sem_vinculo";
    public const string ListarDespesasPendentes = "listar_despesas_pendentes";

    public const string PreverVinculo = "prever_vinculo";
    public const string ConfirmarVinculo = "confirmar_vinculo";

    /// <summary>O gabarito da avaliação do agente: só no modo de avaliação do servidor, e nunca vai ao modelo.</summary>
    public const string ListarVinculosConciliados = "listar_vinculos_conciliados";

    public const string ListarCartoes = "listar_cartoes";
    public const string ListarCandidatosPagamentoFatura = "listar_candidatos_pagamento_fatura";
    public const string PreverPagamentoFatura = "prever_pagamento_fatura";
    public const string ConfirmarPagamentoFatura = "confirmar_pagamento_fatura";

    public const string PreverImportacaoC6ContaCsv = "prever_importacao_c6_conta_csv";
    public const string ConfirmarImportacaoC6ContaCsv = "confirmar_importacao_c6_conta_csv";
    public const string PreverImportacaoMercadoPagoContaCsv = "prever_importacao_mercado_pago_conta_csv";
    public const string ConfirmarImportacaoMercadoPagoContaCsv = "confirmar_importacao_mercado_pago_conta_csv";
    public const string PreverImportacaoC6CartaoCsv = "prever_importacao_c6_cartao_csv";
    public const string ConfirmarImportacaoC6CartaoCsv = "confirmar_importacao_c6_cartao_csv";
    public const string PreverImportacaoMercadoPagoCartaoCsv = "prever_importacao_mercado_pago_cartao_csv";
    public const string ConfirmarImportacaoMercadoPagoCartaoCsv = "confirmar_importacao_mercado_pago_cartao_csv";

    /// <summary>
    /// Os nomes dos parâmetros que o agente manda às ferramentas do servidor. O servidor os declara nos parâmetros dos
    /// métodos das ferramentas, que não aceitam constante: um rename lá quebra o teste do agente com o servidor real.
    /// </summary>
    public static class Parametros
    {
        public const string Ano = "ano";
        public const string Mes = "mes";
        public const string IdTransacao = "idTransacao";
        public const string IdDespesa = "idDespesa";
    }
}
