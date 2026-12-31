using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// As falhas previstas que vão ao modelo, agrupadas pelo contexto em que nascem. A mensagem é fixa, menos a do
/// <see cref="Vinculo.TransacaoEhAporte"/>, a única com dado do usuário.
/// </summary>
public static class ErrosParaModelo
{
    /// <summary>O que o modelo pediu e não existe, ou não é válido, em qualquer ferramenta.</summary>
    public static class Consulta
    {
        public static readonly ErroParaModelo MesInvalido = Fixo("Mês inválido: o mês vai de 1 a 12, e o ano, de 1 a 9999.");

        public static readonly ErroParaModelo UsuarioNaoEncontrado = Fixo("O usuário configurado no servidor não foi encontrado.");

        public static readonly ErroParaModelo TransacaoNaoEncontrada = Fixo($"A transação não foi encontrada: use o id de uma transação de {Tools.ListarTransacoes}.");

        public static readonly ErroParaModelo DespesaNaoEncontrada = Fixo($"A despesa não foi encontrada no mês informado: use o id de uma despesa de {Tools.ListarDespesasFixas}, com o mês e o ano dela.");

        public static readonly ErroParaModelo CartaoNaoEncontrado = Fixo($"O cartão não foi encontrado: use o id de um cartão de {Tools.ListarCartoes}.");
    }

    /// <summary>O vínculo entre uma transação e a despesa que ela paga ou cobra, também no pagamento da fatura.</summary>
    public static class Vinculo
    {
        public static readonly ErroParaModelo TransacaoJaVinculada = Fixo("A transação já paga ou cobra uma despesa, e cada transação é vinculada a uma só.");

        public static readonly ErroParaModelo TransacaoPagouFatura = Fixo("A transação já pagou a fatura de um cartão, e por isso não é despesa, e nada foi gravado: se ela não for o pagamento da fatura, o usuário precisa desfazer esse pagamento antes.");

        public static readonly ErroParaModelo TransacaoEmTransferenciaPropria = Fixo("A transação está numa transferência entre contas do próprio usuário, que não é despesa nem pagamento de fatura, e nada foi gravado: se ela não for uma transferência, o usuário precisa desfazer a transferência antes.");

        /// <summary>
        /// Leva a razão social, mascarada, porque sem ela o modelo não explica a recusa a quem tem mais de uma empresa.
        /// </summary>
        public static ErroParaModelo TransacaoEhAporte(TextoObrigatorio razaoSocial) =>
            new((DocumentoMascarado)$"A transação é um aporte na empresa \"{razaoSocial}\", do próprio usuário, que não é despesa nem pagamento de fatura, e nada foi gravado: se ela não for um aporte, o usuário precisa corrigir o CNPJ ou os aliases dessa empresa antes.");

        public static readonly ErroParaModelo DespesaJaPaga = Fixo("A despesa já foi paga por outra saída.");

        public static readonly ErroParaModelo DespesaJaCobrada = Fixo("A despesa já foi cobrada por outra compra do cartão.");

        public static readonly ErroParaModelo TransacaoNaoEhSaida = Fixo("A transação é uma entrada: só uma saída paga despesa.");

        public static readonly ErroParaModelo OrigemIncompativel = Fixo("A origem da transação não combina com a despesa: a despesa sem cartão é paga por uma saída da conta, a do crédito é cobrada por uma compra do cartão dela, e a fatura do cartão é paga por uma saída da conta.");

        public static readonly ErroParaModelo FaturaIncompativel = Fixo("A compra à vista é da fatura de outro mês: ela só cobra a despesa do crédito que vence na mesma fatura. Procure a despesa no mês seguinte ou no anterior, ou pergunte ao usuário em que mês a fatura da compra vence.");

        public static readonly ErroParaModelo ParcelaIncompativel = Fixo("A parcela da transação não combina com a despesa: só a despesa parcelada é cobrada por parcela, e só pela parcela da mesma compra.");

        public static readonly ErroParaModelo VinculoDesfeito = Fixo($"O usuário já desfez o vínculo desta transação com esta despesa. Só o refaça se ele pedir: nesse caso, chame {Tools.PreverVinculo} de novo com {Tools.Parametros.RefazerVinculoDesfeito} verdadeiro.");

        public static readonly ErroParaModelo ResumoDivergente = Fixo($"O resumo não corresponde ao vínculo desses ids, e nada foi gravado: chame {Tools.PreverVinculo} de novo, mostre o novo resumo ao usuário e confirme com ele sem alteração.");

        public static readonly ErroParaModelo BeneficiarioNaoIdentificado = Fixo("O texto da transação não identifica o beneficiário da despesa, e nada foi gravado: o vínculo depende da confirmação do usuário.");

        public static readonly ErroParaModelo DespesaNaoAguardaVinculo = Fixo("A despesa não aguarda vínculo no mês da transação, por ser de outro mês, já estar paga ou já ter sido cobrada, e nada foi gravado: o vínculo depende da confirmação do usuário.");

        public static readonly ErroParaModelo VinculoAmbiguo = Fixo("Outra saída ou outra despesa do mesmo beneficiário disputa o vínculo no mês, e nada foi gravado: a escolha depende do usuário.");

        public static readonly ErroParaModelo SugestaoInvalida = Fixo(
            $"A sugestão não serve para o vínculo automático, e nada foi gravado: a confiança precisa ser uma destas ({string.Join(", ", NivelConfianca.List.Where(nivel => nivel.PermiteVinculoAutomatico).Order())}), "
            + $"e os critérios, ao menos um destes ({string.Join(", ", CriterioSugestao.List.Order())}).");
    }

    /// <summary>O pagamento da fatura do cartão por uma saída da conta.</summary>
    public static class PagamentoFatura
    {
        public static readonly ErroParaModelo TransacaoPagaOutraFatura = Fixo("A saída já pagou a fatura de outro cartão ou de outro mês de vencimento, e cada saída paga uma fatura só.");

        public static readonly ErroParaModelo FaturaPagaPorOutraSaida = Fixo("A fatura já foi paga por outra saída, e cada fatura é paga por uma saída só: desfaça esse pagamento antes de trocar a saída.");

        public static readonly ErroParaModelo FaturaSemCobrancaPendente = Fixo("A fatura não tem cobrança pendente nesse mês de vencimento: confira o cartão e o mês em que a fatura vence, e se a fatura já foi importada. Se todas as compras dela foram estornadas, não há o que pagar.");

        public static readonly ErroParaModelo ResumoDivergente = Fixo($"O resumo não corresponde ao pagamento da fatura com essa saída, esse cartão e esse mês, e nada foi gravado: chame {Tools.PreverPagamentoFatura} de novo, mostre o novo resumo ao usuário e confirme com ele sem alteração.");
    }

    /// <summary>A sincronização com o Open Finance: o período pedido pelo modelo e a falha da sincronização inteira.</summary>
    public static class Sincronizacao
    {
        public static readonly ErroParaModelo PeriodoIncompleto = Fixo("Informe o início e o fim do período juntos, ou nenhum dos dois para o período padrão de cada conta e cartão.");

        public static readonly ErroParaModelo DataInvalida = Fixo("Data inválida: o início e o fim do período vão no formato AAAA-MM-DD.");

        public static readonly ErroParaModelo PeriodoInvalido = Fixo("O início do período vem depois do fim: informe o início até o fim.");

        public static readonly ErroParaModelo PeriodoFuturo = Fixo("O período precisa terminar até hoje, e nada foi sincronizado: informe um fim até hoje, ou deixe o início e o fim vazios para o período padrão.");

        public static readonly ErroParaModelo Autenticacao = Fixo("A Pluggy recusou as credenciais do servidor MCP, e nada foi sincronizado: confira as credenciais da Pluggy nos User Secrets do servidor.");

        public static readonly ErroParaModelo ConexaoExpirada = Fixo("Uma conexão configurada no servidor MCP não existe mais na Pluggy, porque a autorização foi renovada ou revogada, e nada foi sincronizado: atualize os itens da Pluggy nos User Secrets do servidor.");

        public static readonly ErroParaModelo Indisponivel = Fixo("A Pluggy está fora do ar, demorou demais ou recusou o pedido por excesso de chamadas, e nada foi sincronizado: tente de novo mais tarde.");

        public static readonly ErroParaModelo RespostaInvalida = Fixo("A Pluggy respondeu algo que a sincronização não entende, e nada foi sincronizado: sincronize pela API para ver o detalhe.");
    }

    /// <summary>
    /// A mensagem de um erro do domínio, sem a descrição dele nem a despesa ou a transferência que já usa a transação. Só a
    /// do aporte não é fixa: traz a razão social da empresa.
    /// </summary>
    /// <exception cref="InvalidOperationException">Quando o erro não tem mensagem mapeada.</exception>
    public static ErroParaModelo De(Erro erro)
    {
        return erro switch
        {
            ErroTransacaoJaVinculada => Vinculo.TransacaoJaVinculada,
            ErroTransacaoPagouFatura => Vinculo.TransacaoPagouFatura,
            ErroTransacaoEmTransferenciaPropria => Vinculo.TransacaoEmTransferenciaPropria,
            ErroTransacaoEhAporte aporte => Vinculo.TransacaoEhAporte(aporte.RazaoSocial),
            ErroDespesaJaPaga => Vinculo.DespesaJaPaga,
            ErroDespesaJaCobrada => Vinculo.DespesaJaCobrada,
            ErroTransacaoNaoEhSaida => Vinculo.TransacaoNaoEhSaida,
            ErroOrigemIncompativelComDespesa => Vinculo.OrigemIncompativel,
            ErroFaturaIncompativelComDespesa => Vinculo.FaturaIncompativel,
            ErroParcelaIncompativelComDespesa => Vinculo.ParcelaIncompativel,
            ErroVinculoDesfeito => Vinculo.VinculoDesfeito,
            ErroBeneficiarioNaoIdentificado => Vinculo.BeneficiarioNaoIdentificado,
            ErroDespesaNaoAguardaVinculo => Vinculo.DespesaNaoAguardaVinculo,
            ErroVinculoAmbiguo => Vinculo.VinculoAmbiguo,
            ErroTransacaoPagaOutraFatura => PagamentoFatura.TransacaoPagaOutraFatura,
            ErroFaturaPagaPorOutraSaida => PagamentoFatura.FaturaPagaPorOutraSaida,
            ErroFaturaSemCobrancaPendente => PagamentoFatura.FaturaSemCobrancaPendente,
            ErroPeriodoFuturo => Sincronizacao.PeriodoFuturo,
            _ => throw new InvalidOperationException($"Erro sem mensagem mapeada: {erro}"),
        };
    }

    /// <summary>
    /// A mensagem fixa de por que a sincronização inteira não aconteceu: a do período recusado ou a do tipo da falha da
    /// listagem das conexões, sem a mensagem da fonte.
    /// </summary>
    /// <exception cref="InvalidOperationException">Quando a falha não tem mensagem mapeada.</exception>
    public static ErroParaModelo De(FalhaSincronizacao falha)
    {
        return falha switch
        {
            FalhaSincronizacao.PeriodoRecusado recusado => De(recusado.Erro),
            FalhaSincronizacao.ListagemConexoesFalhou listagem => De(listagem.Falha.Tipo),
            _ => throw new InvalidOperationException($"Falha da sincronização sem mensagem mapeada: {falha}"),
        };
    }

    private static ErroParaModelo De(TipoFalhaOpenFinance tipo)
    {
        return tipo switch
        {
            _ when tipo == TipoFalhaOpenFinance.Autenticacao => Sincronizacao.Autenticacao,
            _ when tipo == TipoFalhaOpenFinance.ConexaoExpirada => Sincronizacao.ConexaoExpirada,
            _ when tipo == TipoFalhaOpenFinance.Indisponivel => Sincronizacao.Indisponivel,
            _ when tipo == TipoFalhaOpenFinance.RespostaInvalida => Sincronizacao.RespostaInvalida,
            _ => throw new InvalidOperationException($"Falha do Open Finance sem mensagem mapeada: {tipo}"),
        };
    }

    /// <summary>Para mensagem escrita aqui, sem dado do usuário: ela passa pela máscara como qualquer texto.</summary>
    private static ErroParaModelo Fixo(string mensagem) => new((DocumentoMascarado)mensagem);
}
