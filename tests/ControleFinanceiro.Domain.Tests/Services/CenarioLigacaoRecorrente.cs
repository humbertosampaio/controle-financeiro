using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <summary>
/// As recorrentes no crédito e as compras de um beneficiário na fatura de um cartão, com os valores que o caso escolhe. Pede o
/// <see cref="CreditoAutoDataAttribute"/>, para o cartão, o vencimento e o beneficiário serem do mesmo usuário.
/// </summary>
public sealed class CenarioLigacaoRecorrente
{
    private readonly Cartao _cartao;
    private readonly VencimentoFatura _vencimento;
    private readonly ImportacaoFatura _importacao;
    private readonly List<ImportacaoFatura> _importacoes;
    private readonly Beneficiario _beneficiario;
    private readonly CategoriaDespesa _categoria;
    private readonly DiaOcorrenciaRecorrente _diaOcorrencia;
    private readonly MesInicioRecorrente _mesInicio;
    private readonly LancamentoCartao _linha;
    private readonly TextoObrigatorio _descricaoRecorrente;
    private readonly ReaisNaoNegativo _valor;
    private readonly CenarioEstorno _cenarioEstorno;
    private readonly List<Cartao> _outrosCartoes = [];

    public CenarioLigacaoRecorrente(
        Cartao cartao,
        VencimentoFatura vencimento,
        ImportacaoFatura importacao,
        Beneficiario beneficiario,
        CategoriaDespesa categoria,
        DiaOcorrenciaRecorrente diaOcorrencia,
        MesInicioRecorrente mesInicio,
        LancamentoCartao linha,
        TextoObrigatorio descricaoRecorrente,
        ReaisNaoNegativo valor,
        CenarioEstorno cenarioEstorno)
    {
        _cartao = cartao;
        _vencimento = vencimento;
        _importacao = importacao;
        _importacoes = [importacao];
        _beneficiario = beneficiario;
        _categoria = categoria;
        _diaOcorrencia = diaOcorrencia;
        _mesInicio = mesInicio;
        _linha = linha.NaFatura(linha.Data, parcela: null);
        _descricaoRecorrente = descricaoRecorrente;
        _valor = valor;
        _cenarioEstorno = cenarioEstorno;
    }

    public DespesaRecorrente CriarRecorrente(decimal valor, decimal margem) => CriarRecorrente(valor, margem, _mesInicio);

    public DespesaRecorrente CriarRecorrente(decimal valor, decimal margem, MesInicioRecorrente mesInicio)
    {
        return DespesaRecorrenteFactory
            .CriarNoCredito(
                _cartao.IdUsuario,
                recorrentesDoUsuario: [],
                _beneficiario,
                _descricaoRecorrente,
                _categoria,
                _cartao,
                (ReaisPositivo)valor,
                (MargemValor)margem,
                _diaOcorrencia,
                mesInicio)
            .Value;
    }

    /// <summary>A despesa que a fatura trouxe, já cobrada pela compra, com um valor qualquer.</summary>
    public DespesaAdiada Comprar() => Comprar(_valor);

    /// <summary>A despesa que a fatura trouxe, já cobrada pela compra.</summary>
    public DespesaAdiada Comprar(decimal valor) => Comprar(valor, _beneficiario.Id);

    public DespesaAdiada Comprar(decimal valor, IdBeneficiario idBeneficiario)
    {
        return Cobrar(Prever(valor, idBeneficiario), valor);
    }

    /// <summary>A compra da mesma fatura feita dias antes das outras do cenário.</summary>
    public DespesaAdiada ComprarAntes(int dias, decimal valor)
    {
        DateOnly dataOcorrencia = _vencimento.Value.AddDays(-dias);
        return Cobrar(Prever(valor, _beneficiario.Id, _cartao.Id, _vencimento, dataOcorrencia), valor);
    }

    /// <summary>A compra do beneficiário noutro cartão do usuário, que passa a contar com o do cenário.</summary>
    public DespesaAdiada ComprarNoCartao(Cartao outroCartao, decimal valor)
    {
        _outrosCartoes.Add(outroCartao);
        DespesaAdiada despesa = Prever(valor, _beneficiario.Id, outroCartao.Id, _vencimento);
        _cenarioEstorno.Cobrar(despesa, _cenarioEstorno.ImportarNoFinal(outroCartao, MontarLinha(valor)));
        return despesa;
    }

    /// <summary>A despesa que a fatura do mês seguinte trouxe, já cobrada pela compra: essa fatura passa a contar como importada.</summary>
    public DespesaAdiada ComprarNaFaturaSeguinte(decimal valor)
    {
        VencimentoFatura vencimentoSeguinte = (VencimentoFatura)_vencimento.Value.AddMonths(1);
        _importacoes.Add(ImportacaoFactory
            .Registrar(
                _cartao,
                _cartao.MontarCartoesUsuario(),
                importacoesFaturaMes: [],
                _importacao.Periodo,
                vencimentoSeguinte,
                lidas: 1,
                pagamentosAnteriores: [],
                _importacao.ImportadaEm)
            .Value);

        DespesaAdiada despesa = Prever(valor, _beneficiario.Id, _cartao.Id, vencimentoSeguinte);
        _cenarioEstorno.Cobrar(despesa, _cenarioEstorno.ImportarNaFaturaSeguinte(MontarLinha(valor)));
        return despesa;
    }

    /// <summary>A despesa lançada com um valor e cobrada pela fatura com outro.</summary>
    public DespesaAdiada ComprarAvulsa(decimal valorPrevisto, decimal valorCobrado) => Cobrar(Prever(valorPrevisto), valorCobrado);

    /// <summary>A despesa prevista da recorrente, já gravada e cobrada pela compra.</summary>
    public DespesaAdiada ComprarPrevista(DespesaRecorrente recorrente) =>
        Cobrar(Prever(recorrente.Valor, recorrente.IdBeneficiario).PrevistaPor(recorrente.Id), recorrente.Valor);

    public DespesaAdiada ComprarELigar() => ComprarELigar(_valor);

    /// <summary>A despesa que a fatura trouxe, já ligada a uma recorrente do mesmo valor.</summary>
    public DespesaAdiada ComprarELigar(decimal valor)
    {
        DespesaAdiada despesa = Comprar(valor);
        Ligar([CriarRecorrente(valor, margem: 0m)], despesa).Should().Equal(despesa);
        return despesa;
    }

    public DespesaAdiada ComprarEEstornar(decimal valor)
    {
        DespesaAdiada despesa = Prever(valor);
        _cenarioEstorno.CobrarEEstornar(despesa, MontarLinha(valor));
        return despesa;
    }

    /// <summary>Desfaz o vínculo da compra que cobrou a despesa e a vincula a outra compra, do mesmo valor.</summary>
    public void TrocarCompra(DespesaAdiada despesa)
    {
        TransacaoCartao compra = _cenarioEstorno.Importadas.Single(transacao => transacao.Id == despesa.Cobranca!.IdTransacao);
        VinculoTransacaoService
            .DesfazerVinculo(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();
        Cobrar(despesa, despesa.ValorVigente);
    }

    /// <summary>Paga a fatura em que a despesa foi cobrada.</summary>
    public void PagarFatura(DespesaAdiada despesa, TransacaoConta saida)
    {
        PagamentoFaturaService
            .Pagar(
                saida,
                _cartao,
                despesa.MesReferencia,
                _cartao.MontarCartoesUsuario(),
                [despesa],
                despesasPagasPelaSaida: [],
                transferenciasProprias: new TransferenciasProprias(_cartao.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(_cartao.IdUsuario, empresas: []))
            .Should()
            .Succeed();
    }

    /// <summary>A despesa lançada avulsa, que nenhuma compra cobrou.</summary>
    public DespesaAdiada Prever(decimal valor) => Prever(valor, _beneficiario.Id);

    /// <summary>As despesas do mês em que vence a fatura do cenário, já importada.</summary>
    public DespesasMes Projetar(IReadOnlyCollection<DespesaRecorrente> recorrentes, params DespesaAdiada[] gravadasMes)
    {
        return ProjecaoDespesasRecorrentesService.ProjetarMes(
            _cartao.IdUsuario,
            recorrentes,
            _cartao.MontarCartoesUsuario(_outrosCartoes),
            gravadasMes,
            [_importacao],
            new PagamentosFaturas(_cartao.IdUsuario, pagamentos: []),
            _vencimento.Mes);
    }

    /// <summary>Liga as compras de todas as faturas importadas no cenário.</summary>
    public IReadOnlyList<DespesaAdiada> Ligar(IReadOnlyCollection<DespesaRecorrente> recorrentes, params DespesaAdiada[] adiadas)
    {
        return LigacaoRecorrenteService.LigarCompras(
            _cartao.IdUsuario,
            recorrentes,
            _cartao.MontarCartoesUsuario(_outrosCartoes),
            adiadas,
            _importacoes);
    }

    /// <summary>Confirma que a despesa é da recorrente, com as despesas que ela já tem gravadas.</summary>
    public UnitResult<Erro> Confirmar(Despesa despesa, DespesaRecorrente recorrente, params DespesaInteira[] despesasGravadas)
    {
        return ConfirmacaoLigacaoRecorrenteService.Confirmar(
            despesa,
            recorrente,
            _cartao.MontarCartoesUsuario(_outrosCartoes),
            despesasGravadas);
    }

    public IReadOnlyList<DespesaAdiada> ListarComprasCandidatas(DespesaRecorrente recorrente, params DespesaAdiada[] adiadas)
    {
        return ConfirmacaoLigacaoRecorrenteService.ListarComprasCandidatas(
            recorrente,
            _cartao.MontarCartoesUsuario(_outrosCartoes),
            adiadas);
    }

    private DespesaAdiada Cobrar(DespesaAdiada despesa, decimal valor)
    {
        _cenarioEstorno.Cobrar(despesa, _cenarioEstorno.Importar(MontarLinha(valor)));
        return despesa;
    }

    private DespesaAdiada Prever(decimal valor, IdBeneficiario idBeneficiario) => Prever(valor, idBeneficiario, _cartao.Id, _vencimento);

    private DespesaAdiada Prever(decimal valor, IdBeneficiario idBeneficiario, IdCartao idCartao, VencimentoFatura vencimento) =>
        Prever(valor, idBeneficiario, idCartao, vencimento, dataOcorrencia: vencimento);

    private DespesaAdiada Prever(
        decimal valor,
        IdBeneficiario idBeneficiario,
        IdCartao idCartao,
        VencimentoFatura vencimento,
        DateOnly dataOcorrencia)
    {
        return DespesaAdiada.Criar(
            _cartao.IdUsuario,
            idBeneficiario,
            _linha.Descricao,
            idCategoria: null,
            dataOcorrencia,
            (ReaisNaoNegativo)valor,
            idCartao,
            vencimento);
    }

    private LancamentoCartao MontarLinha(decimal valor) => _linha.NoCartaoComValor(-valor);
}
