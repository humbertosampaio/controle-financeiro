using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.Transacoes;

/// <summary>Deriva de um lançamento gerado o que o caso precisa, sem o teste repetir a lista de campos.</summary>
public static class LancamentoDeTeste
{
    extension(Lancamento lancamento)
    {
        /// <summary>
        /// A mesma linha no extrato de uma conta, sem a parcela e a marca de pagamento, que ele nunca traz. Já da conta, a
        /// própria linha.
        /// </summary>
        public LancamentoConta NaConta()
        {
            return lancamento as LancamentoConta
                ?? LancamentoConta.Criar(
                    lancamento.Data,
                    lancamento.Hora,
                    lancamento.Valor,
                    lancamento.Descricao,
                    lancamento.Contraparte,
                    lancamento.CategoriaBanco,
                    OperacaoInvestimento.NaoInformada,
                    lancamento.Identidade);
        }

        /// <summary>
        /// A mesma linha na fatura de um cartão; a da conta vira uma linha sem parcela. Já do cartão, a própria linha.
        /// </summary>
        public LancamentoCartao NoCartao()
        {
            return lancamento as LancamentoCartao
                ?? LancamentoCartao.Criar(
                    lancamento.Data,
                    lancamento.Hora,
                    lancamento.Valor,
                    lancamento.Descricao,
                    lancamento.Contraparte.Texto,
                    parcela: null,
                    lancamento.CategoriaBanco,
                    lancamento.Identidade);
        }

        /// <summary>
        /// A mesma linha na fatura de um cartão, como compra ou estorno, com o valor do caso e sem categoria, para o caso cujo
        /// assunto é o total da fatura.
        /// </summary>
        public LancamentoCartao NoCartaoComValor(decimal valor)
        {
            return LancamentoCartao.Criar(
                lancamento.Data,
                lancamento.Hora,
                valor,
                lancamento.Descricao,
                lancamento.Contraparte.Texto,
                (lancamento as LancamentoCartao)?.Parcela,
                categoriaBanco: null,
                lancamento.Identidade);
        }

        /// <summary>
        /// A mesma linha no extrato de uma conta, na data e com o valor do caso e sem categoria, para o caso cujo assunto é a
        /// saída que paga a fatura.
        /// </summary>
        public LancamentoConta NaContaComValor(DateOnly data, decimal valor)
        {
            return LancamentoConta.Criar(
                data,
                lancamento.Hora,
                valor,
                lancamento.Descricao,
                lancamento.Contraparte,
                categoriaBanco: null,
                (lancamento as LancamentoConta)?.OperacaoInvestimento ?? OperacaoInvestimento.NaoInformada,
                lancamento.Identidade);
        }
    }

    /// <remarks>
    /// Remontam a linha pelo tipo dela: a do cartão mantém a parcela.
    /// </remarks>
    extension<T>(T lancamento)
        where T : Lancamento
    {
        /// <summary>A mesma linha sem categoria do banco: o lote não precisa de categorias do usuário.</summary>
        public T SemCategoria() => lancamento.Montar(lancamento.Valor, lancamento.Descricao, lancamento.Contraparte, categoriaBanco: null, lancamento.Identidade);

        /// <summary>A mesma linha com outra descrição e outro texto da contraparte, sem a titularidade dela, para o caso cujo assunto são esses textos.</summary>
        public T ComTextos(TextoObrigatorio descricao, string? contraparte) =>
            lancamento.Montar(lancamento.Valor, descricao, Contraparte.DoTexto(contraparte is null ? null : (TextoObrigatorio)contraparte), lancamento.CategoriaBanco, lancamento.Identidade);

        /// <summary>A mesma linha com outra identidade, para o caso cujo assunto é o identificador que o banco atribui.</summary>
        public T ComIdentidade(IdentidadeLancamento identidade) =>
            lancamento.Montar(lancamento.Valor, lancamento.Descricao, lancamento.Contraparte, lancamento.CategoriaBanco, identidade);

        /// <summary>A mesma linha como saída de dinheiro, com o valor negativo e nunca zero: só uma saída paga despesa.</summary>
        public T ComoSaida()
        {
            return lancamento.Montar(
                (decimal.Abs(lancamento.Valor) + 1m) * -1,
                lancamento.Descricao,
                lancamento.Contraparte,
                lancamento.CategoriaBanco,
                lancamento.Identidade);
        }

        /// <summary>A mesma linha como entrada de dinheiro, com o valor positivo e nunca zero, como o estorno.</summary>
        public T ComoEntrada()
        {
            return lancamento.Montar(
                decimal.Abs(lancamento.Valor) + 1m,
                lancamento.Descricao,
                lancamento.Contraparte,
                lancamento.CategoriaBanco,
                lancamento.Identidade);
        }

        private T Montar(Reais valor, TextoObrigatorio descricao, Contraparte contraparte, string? categoriaBanco, IdentidadeLancamento identidade)
        {
            Lancamento montado = lancamento switch
            {
                LancamentoCartao cartao => LancamentoCartao.Criar(cartao.Data, cartao.Hora, valor, descricao, contraparte.Texto, cartao.Parcela, categoriaBanco, identidade),
                LancamentoConta conta => LancamentoConta.Criar(conta.Data, conta.Hora, valor, descricao, contraparte, categoriaBanco, conta.OperacaoInvestimento, identidade),
                _ => throw new ArgumentOutOfRangeException(nameof(lancamento), lancamento, message: null),
            };

            return (T)montado;
        }
    }

    extension(LancamentoConta lancamento)
    {
        /// <summary>
        /// A entrada da transferência que a saída enviou, como o banco de destino a lança: o mesmo valor, de volta ao
        /// positivo, tantos dias depois dela (negativo, antes).
        /// </summary>
        public LancamentoConta MontarEntradaTransferencia(int diasDepois) =>
            lancamento.NaContaComValor(lancamento.Data.AddDays(diasDepois), decimal.Abs(lancamento.Valor));

        /// <summary>A mesma linha com outra hora, para o caso em que ela não pode contar.</summary>
        public LancamentoConta ComHora(TimeOnly hora)
        {
            return LancamentoConta.Criar(
                lancamento.Data,
                hora,
                lancamento.Valor,
                lancamento.Descricao,
                lancamento.Contraparte,
                lancamento.CategoriaBanco,
                lancamento.OperacaoInvestimento,
                lancamento.Identidade);
        }

        /// <summary>A mesma linha como entrada da <paramref name="operacao"/> de investimento que a fonte informou.</summary>
        public LancamentoConta ComoEntradaInvestimento(OperacaoInvestimento operacao)
        {
            LancamentoConta entrada = lancamento.ComoEntrada();

            return LancamentoConta.Criar(
                entrada.Data,
                entrada.Hora,
                entrada.Valor,
                entrada.Descricao,
                entrada.Contraparte,
                entrada.CategoriaBanco,
                operacao,
                entrada.Identidade);
        }

        /// <summary>A mesma linha com outra <see cref="Contraparte"/>, para o caso cujo assunto é a titularidade ou o banco dela.</summary>
        public LancamentoConta ComContraparte(Contraparte contraparte) =>
            lancamento.Montar(lancamento.Valor, lancamento.Descricao, contraparte, lancamento.CategoriaBanco, lancamento.Identidade);

        /// <summary>A mesma linha com o próprio titular do outro lado, numa conta do <paramref name="banco"/>, como na transferência própria.</summary>
        public LancamentoConta ComContrapartePropriaEm(Banco banco) =>
            lancamento.ComContraparte(Contraparte.DeMesmaTitularidade(lancamento.Contraparte.Texto, banco.Ispb));
    }

    extension(LancamentoCartao lancamento)
    {
        /// <summary>
        /// O estorno integral da compra, como o banco o lança: a mesma linha, com o valor de volta. O caso que muda uma das
        /// condições parte dele.
        /// </summary>
        public LancamentoCartao MontarEstorno() => lancamento.NoCartaoComValor(decimal.Abs(lancamento.Valor));

        /// <summary>
        /// A mesma linha na fatura, na data e com a parcela do caso, para o caso cujo assunto é a data da compra diante do
        /// vencimento.
        /// </summary>
        public LancamentoCartao NaFatura(DateOnly data, Parcela? parcela)
        {
            return LancamentoCartao.Criar(
                data,
                lancamento.Hora,
                lancamento.Valor,
                lancamento.Descricao,
                lancamento.Contraparte.Texto,
                parcela,
                lancamento.CategoriaBanco,
                lancamento.Identidade);
        }
    }
}
