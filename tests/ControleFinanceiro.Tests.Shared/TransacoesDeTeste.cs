using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>Cria as transações pela <see cref="LoteTransacoesContaFactory"/> e pela <see cref="LoteTransacoesCartaoFactory"/>, as únicas entradas, do usuário que o fixture der.</summary>
public sealed class TransacoesDeTeste
{
    private readonly IdUsuario _idUsuario;
    private readonly ContaBancaria _conta;
    private readonly Periodo _periodo;
    private readonly VencimentoFatura _vencimentoFatura;
    private readonly DateTimeOffset _importadaEm;

    /// <summary>O banco da conta que dá as transações da conta.</summary>
    public Banco BancoConta => _conta.Banco;

    /// <param name="vencimentoFatura">O vencimento da fatura que traz as transações do cartão.</param>
    public TransacoesDeTeste(
        IdUsuario idUsuario,
        ContaBancaria conta,
        Periodo periodo,
        VencimentoFatura vencimentoFatura,
        DateTimeOffset importadaEm)
    {
        _idUsuario = idUsuario;
        _conta = conta;
        _periodo = periodo;
        _vencimentoFatura = vencimentoFatura;
        _importadaEm = importadaEm;
    }

    /// <summary>As mesmas origens, com as transações do cartão vindas da fatura que vence no mês seguinte.</summary>
    public TransacoesDeTeste CopiarParaFaturaSeguinte() => CopiarParaFatura((VencimentoFatura)_vencimentoFatura.Value.AddMonths(1));

    /// <summary>As mesmas origens, com as transações do cartão vindas da fatura com o vencimento do caso.</summary>
    public TransacoesDeTeste CopiarParaFatura(VencimentoFatura vencimentoFatura) =>
        new(_idUsuario, _conta, _periodo, vencimentoFatura, _importadaEm);

    /// <summary>As mesmas origens, com as transações da conta vindas do extrato de outra.</summary>
    public TransacoesDeTeste CopiarParaConta(ContaBancaria outraConta) =>
        new(_idUsuario, outraConta, _periodo, _vencimentoFatura, _importadaEm);

    /// <param name="linha">Vira uma linha de extrato: os casos de origem incompatível usam a mesma saída na conta e no cartão.</param>
    public TransacaoConta DaConta(Lancamento linha)
    {
        LancamentoConta lancamento = linha.NaConta();
        ImportacaoExtrato importacao = ImportacaoFactory.Registrar(_conta, _periodo, lidas: 1, _importadaEm);
        return LoteTransacoesContaFactory.Criar(_idUsuario, new CategoriasUsuario(_idUsuario, categorias: []), _conta, importacao, [lancamento]).Value.Single();
    }

    /// <summary>
    /// Uma saída da conta com a descrição e a contraparte do caso, para o caso cujo assunto são esses textos. O resto da
    /// linha vem do lançamento gerado, sem categoria do banco.
    /// </summary>
    public TransacaoConta SaidaDaConta(LancamentoConta linha, string descricao, string? contraparte) =>
        DaConta(linha.SemCategoria().ComoSaida().ComTextos((TextoObrigatorio)descricao, contraparte));

    /// <param name="linha">Vira uma linha de fatura: os casos de origem incompatível usam a mesma saída na conta e no cartão.</param>
    public TransacaoCartao DoCartao(Cartao cartao, Lancamento linha)
    {
        LancamentoCartao lancamento = linha.NoCartao();
        ImportacaoFatura importacao = ImportacaoFactory
            .Registrar(cartao, cartoesUsuario: cartao.MontarCartoesUsuario(), importacoesFaturaMes: [], _periodo, _vencimentoFatura, lidas: 1, pagamentosAnteriores: [], _importadaEm)
            .Value;
        return LoteTransacoesCartaoFactory.Criar(_idUsuario, new CategoriasUsuario(_idUsuario, categorias: []), cartao, importacao, [lancamento]).Value.Single();
    }
}
