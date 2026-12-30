using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>
/// As importações e as transações de um usuário, montadas pelas factories, e o <see cref="CandidatosPagamentoFaturaService"/>
/// sobre elas. Com <c>[Frozen] IdUsuario</c> no teste, tudo sai desse usuário.
/// </summary>
public sealed class CenarioPagamentoFatura
{
    private readonly IdUsuario _idUsuario;
    private readonly ContaBancaria _conta;
    private readonly Periodo _periodo;
    private readonly DateTimeOffset _importadaEm;
    private readonly List<ImportacaoFatura> _importacoes = [];
    private readonly List<TransacaoCartao> _transacoesFaturas = [];
    private readonly List<TransacaoConta> _saidasConta = [];

    public IReadOnlyList<ImportacaoFatura> Importacoes => _importacoes;
    public IReadOnlyList<TransacaoCartao> TransacoesFaturas => _transacoesFaturas;

    public CenarioPagamentoFatura(IdUsuario idUsuario, ContaBancaria conta, Periodo periodo, DateTimeOffset importadaEm)
    {
        _idUsuario = idUsuario;
        _conta = conta;
        _periodo = periodo;
        _importadaEm = importadaEm;
    }

    /// <returns>As transações da fatura, na ordem das linhas.</returns>
    public IReadOnlyList<TransacaoCartao> ImportarFatura(Cartao cartao, VencimentoFatura vencimento, params LancamentoCartao[] linhas)
    {
        ImportacaoFatura importacao = ImportacaoFactory
            .Registrar(cartao, cartoesUsuario: cartao.MontarCartoesUsuario(), importacoesFaturaMes: [], _periodo, vencimento, linhas.Length, pagamentosAnteriores: [], _importadaEm)
            .Value;
        IReadOnlyList<TransacaoCartao> transacoes = LoteTransacoesCartaoFactory
            .Criar(_idUsuario, new CategoriasUsuario(_idUsuario, categorias: []), cartao, importacao, linhas)
            .Value;

        _importacoes.Add(importacao);
        _transacoesFaturas.AddRange(transacoes);
        return transacoes;
    }

    /// <summary>Uma saída da conta na data e no valor do caso, com os textos e a identidade da linha gerada.</summary>
    public TransacaoConta Saida(Lancamento linha, DateOnly data, ReaisNaoNegativo valor)
    {
        LancamentoConta lancamento = linha.NaContaComValor(data, -valor);
        ImportacaoExtrato importacao = ImportacaoFactory.Registrar(_conta, _periodo, lidas: 1, _importadaEm);
        TransacaoConta saida = LoteTransacoesContaFactory
            .Criar(_idUsuario, new CategoriasUsuario(_idUsuario, categorias: []), _conta, importacao, [lancamento])
            .Value
            .Single();

        _saidasConta.Add(saida);
        return saida;
    }

    /// <summary>Guarda entre as saídas uma transação da conta montada por outro cenário do mesmo usuário.</summary>
    public void Incluir(TransacaoConta saida) => _saidasConta.Add(saida);

    public IReadOnlyList<CandidatoPagamentoFatura> Apontar(CartoesUsuario cartoesUsuario, MesReferencia mesVencimento) =>
        Apontar(cartoesUsuario, mesVencimento, despesasMeses: [], despesasPagasSaidas: []);

    public IReadOnlyList<CandidatoPagamentoFatura> Apontar(
        CartoesUsuario cartoesUsuario,
        MesReferencia mesVencimento,
        TransferenciasProprias transferenciasProprias)
    {
        return Apontar(
            cartoesUsuario,
            mesVencimento,
            despesasMeses: [],
            despesasPagasSaidas: [],
            CriarSemPagamentos(),
            transferenciasProprias,
            new EmpresasUsuario(_idUsuario, empresas: []));
    }

    public IReadOnlyList<CandidatoPagamentoFatura> Apontar(
        CartoesUsuario cartoesUsuario,
        MesReferencia mesVencimento,
        PagamentosFaturas pagamentosFaturas)
    {
        return Apontar(
            cartoesUsuario,
            mesVencimento,
            despesasMeses: [],
            despesasPagasSaidas: [],
            pagamentosFaturas,
            new TransferenciasProprias(_idUsuario, transferencias: []),
            new EmpresasUsuario(_idUsuario, empresas: []));
    }

    public IReadOnlyList<CandidatoPagamentoFatura> Apontar(
        CartoesUsuario cartoesUsuario,
        MesReferencia mesVencimento,
        EmpresasUsuario empresasUsuario)
    {
        return Apontar(
            cartoesUsuario,
            mesVencimento,
            despesasMeses: [],
            despesasPagasSaidas: [],
            CriarSemPagamentos(),
            new TransferenciasProprias(_idUsuario, transferencias: []),
            empresasUsuario);
    }

    public IReadOnlyList<CandidatoPagamentoFatura> Apontar(
        CartoesUsuario cartoesUsuario,
        MesReferencia mesVencimento,
        IReadOnlyCollection<Despesa> despesasMeses,
        IReadOnlyCollection<Despesa> despesasPagasSaidas)
    {
        return Apontar(
            cartoesUsuario,
            mesVencimento,
            despesasMeses,
            despesasPagasSaidas,
            CriarSemPagamentos(),
            new TransferenciasProprias(_idUsuario, transferencias: []),
            new EmpresasUsuario(_idUsuario, empresas: []));
    }

    private IReadOnlyList<CandidatoPagamentoFatura> Apontar(
        CartoesUsuario cartoesUsuario,
        MesReferencia mesVencimento,
        IReadOnlyCollection<Despesa> despesasMeses,
        IReadOnlyCollection<Despesa> despesasPagasSaidas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        return CandidatosPagamentoFaturaService.Apontar(
            _idUsuario,
            [mesVencimento],
            cartoesUsuario,
            _importacoes,
            _transacoesFaturas,
            _saidasConta,
            despesasMeses,
            despesasPagasSaidas,
            pagamentosFaturas,
            transferenciasProprias,
            empresasUsuario);
    }

    private PagamentosFaturas CriarSemPagamentos() => new(_idUsuario, pagamentos: []);
}
