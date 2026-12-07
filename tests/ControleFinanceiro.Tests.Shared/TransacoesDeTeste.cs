using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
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
    private readonly LayoutArquivoImportacao _layout;
    private readonly Periodo _periodo;
    private readonly VencimentoFatura _vencimentoFatura;
    private readonly DateTimeOffset _importadaEm;

    /// <param name="vencimentoFatura">O vencimento da fatura que traz as transações do cartão.</param>
    public TransacoesDeTeste(
        IdUsuario idUsuario,
        ContaBancaria conta,
        LayoutArquivoImportacao layout,
        Periodo periodo,
        VencimentoFatura vencimentoFatura,
        DateTimeOffset importadaEm)
    {
        _idUsuario = idUsuario;
        _conta = conta;
        _layout = layout;
        _periodo = periodo;
        _vencimentoFatura = vencimentoFatura;
        _importadaEm = importadaEm;
    }

    /// <param name="linha">Vira uma linha de extrato: os casos de origem incompatível usam a mesma saída na conta e no cartão.</param>
    public TransacaoConta DaConta(Lancamento linha)
    {
        LancamentoConta lancamento = linha.NaConta();
        IReadOnlyList<Beneficiario> beneficiarios = BeneficiariosResolvidos.Dos(_idUsuario, [lancamento]);
        ImportacaoExtrato importacao = ImportacaoArquivoFactory.Registrar(_conta, _layout, _periodo, lidas: 1, _importadaEm);
        return LoteTransacoesContaFactory.Criar(_idUsuario, beneficiarios, categoriasDoUsuario: [], _conta, importacao, [lancamento]).Value.Single();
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
        IReadOnlyList<Beneficiario> beneficiarios = BeneficiariosResolvidos.Dos(_idUsuario, [lancamento]);
        ImportacaoFatura importacao = ImportacaoArquivoFactory
            .Registrar(cartao, cartoesUsuario: [cartao], importacoesFaturaMes: [], _layout, _periodo, _vencimentoFatura, lidas: 1, _importadaEm)
            .Value;
        return LoteTransacoesCartaoFactory.Criar(_idUsuario, beneficiarios, categoriasDoUsuario: [], cartao, importacao, [lancamento]).Value.Single();
    }
}
