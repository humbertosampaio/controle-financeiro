using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>
/// As transações das contas de um usuário, as transferências dele e o <see cref="CandidatosTransferenciaPropriaService"/>
/// sobre elas. A mesma linha enviada e recebida é a mesma transferência, vista pelos dois bancos.
/// </summary>
public sealed class CenarioTransferencia
{
    private readonly Usuario _usuario;
    private readonly TransacoesDeTeste _transacoes;
    private readonly ContaBancaria _contaOrigem;
    private readonly List<ContaBancaria> _outrasContas = [];
    private readonly List<TransacaoConta> _importadas = [];

    /// <summary>A conta que recebe as transferências.</summary>
    public ContaBancaria ContaDestino { get; }

    public TransferenciasProprias Transferencias { get; }

    /// <summary>A conta de origem, a de destino e as outras em que o teste importou uma transação.</summary>
    public ContasUsuario Contas => new(_usuario.Id, [_contaOrigem, ContaDestino, .. _outrasContas]);

    public CenarioTransferencia(Usuario usuario, TransacoesDeTeste transacoes, ContaBancaria contaOrigem, ContaBancaria contaDestino)
    {
        _usuario = usuario;
        _transacoes = transacoes;
        _contaOrigem = contaOrigem;
        ContaDestino = contaDestino;
        Transferencias = new TransferenciasProprias(usuario.Id, transferencias: []);
    }

    /// <summary>A mesma linha com o nome do usuário no texto.</summary>
    public LancamentoConta Nomear(LancamentoConta linha) =>
        linha.ComTextos((TextoObrigatorio)$"PIX {_usuario.Nome}", linha.Contraparte.Texto);

    /// <summary>A mesma linha com o nome do usuário apenas na contraparte.</summary>
    public LancamentoConta NomearContraparte(LancamentoConta linha) => linha.ComTextos(linha.Descricao, _usuario.Nome);

    /// <summary>Importa a linha como saída da conta de origem, com o usuário na conta de destino como contraparte.</summary>
    public TransacaoConta Enviar(LancamentoConta linha) =>
        Importar(_contaOrigem, MontarSaida(linha).ComContrapartePropriaEm(ContaDestino.Banco));

    /// <summary>Como o outro, com a contraparte do caso no lugar da que comprova a transferência.</summary>
    public TransacaoConta Enviar(LancamentoConta linha, Contraparte contraparte) =>
        Importar(_contaOrigem, MontarSaida(linha).ComContraparte(contraparte));

    /// <summary>Importa a linha, com o valor dela, na conta de destino, a que recebe as transferências.</summary>
    public TransacaoConta ImportarNaContaDestino(LancamentoConta linha) => Importar(ContaDestino, linha);

    /// <summary>
    /// Importa, na conta de destino, a entrada da linha enviada, na mesma data, com o usuário na conta de origem como
    /// contraparte.
    /// </summary>
    public TransacaoConta Receber(LancamentoConta linha) => Receber(linha, diasDepois: 0);

    /// <summary>Como o outro, com a entrada tantos dias depois da linha enviada.</summary>
    public TransacaoConta Receber(LancamentoConta linha, int diasDepois)
    {
        return Importar(ContaDestino, MontarEntradaComprovada(linha, diasDepois));
    }

    /// <summary>Como o outro, na mesma data, com a contraparte do caso no lugar da que comprova a transferência.</summary>
    public TransacaoConta Receber(LancamentoConta linha, Contraparte contraparte) =>
        Importar(ContaDestino, MontarEntradaComprovada(linha, diasDepois: 0).ComContraparte(contraparte));

    /// <summary>Como o <see cref="Receber(LancamentoConta)"/>, em outra conta do usuário, que passa a ser uma das dele.</summary>
    public TransacaoConta ReceberEm(ContaBancaria outraConta, LancamentoConta linha)
    {
        _outrasContas.Add(outraConta);
        return Importar(outraConta, MontarEntradaComprovada(linha, diasDepois: 0));
    }

    /// <summary>Envia e recebe a linha, e registra a transferência, a única conclusiva.</summary>
    public TransferenciaPropria Transferir(LancamentoConta linha)
    {
        Enviar(linha);
        Receber(linha);

        return Transferencias.RegistrarConclusivas(Apontar()).Single();
    }

    public IReadOnlyList<CandidatoTransferenciaPropria> Apontar(params Despesa[] despesasPagas) =>
        Apontar(despesasPagas, CriarSemPagamentos(), CriarSemEmpresas());

    public IReadOnlyList<CandidatoTransferenciaPropria> Apontar(PagamentosFaturas pagamentosFaturas) =>
        Apontar(despesasPagas: [], pagamentosFaturas, CriarSemEmpresas());

    public IReadOnlyList<CandidatoTransferenciaPropria> Apontar(EmpresasUsuario empresasUsuario) =>
        Apontar(despesasPagas: [], CriarSemPagamentos(), empresasUsuario);

    /// <summary>A transação já importada com o id, como uma ponta da transferência.</summary>
    public TransacaoConta ObterTransacao(IdTransacao idTransacao) => _importadas.Single(t => t.Id == idTransacao);

    private IReadOnlyList<CandidatoTransferenciaPropria> Apontar(
        Despesa[] despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        EmpresasUsuario empresasUsuario)
    {
        return CandidatosTransferenciaPropriaService.Apontar(
            Contas,
            _importadas,
            despesasPagas,
            pagamentosFaturas,
            Transferencias,
            empresasUsuario);
    }

    private PagamentosFaturas CriarSemPagamentos() => new(_usuario.Id, pagamentos: []);

    private EmpresasUsuario CriarSemEmpresas() => new(_usuario.Id, empresas: []);

    private LancamentoConta MontarEntradaComprovada(LancamentoConta linha, int diasDepois) =>
        MontarSaida(linha).MontarEntradaTransferencia(diasDepois).ComContrapartePropriaEm(_contaOrigem.Banco);

    private static LancamentoConta MontarSaida(LancamentoConta linha) => linha.SemCategoria().ComoSaida();

    private TransacaoConta Importar(ContaBancaria conta, LancamentoConta linha)
    {
        TransacaoConta transacao = _transacoes.CopiarParaConta(conta).DaConta(linha);
        _importadas.Add(transacao);
        return transacao;
    }
}
