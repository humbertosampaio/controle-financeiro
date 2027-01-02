using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <summary>As saídas que identificam o beneficiário do fixture e o registro de cada uma como vínculo automático.</summary>
public sealed class CenarioVinculoAutomatico
{
    private readonly TransacoesDeTeste _transacoes;
    private readonly LancamentoConta _linha;
    private readonly VinculoAutomatico _modelo;

    public Beneficiario Beneficiario { get; }

    /// <summary>Uma saída da conta com o alias do beneficiário.</summary>
    public TransacaoConta Saida { get; }

    /// <summary>Outra saída da conta com o mesmo alias.</summary>
    public TransacaoConta OutraSaida { get; }

    /// <summary>Uma saída da conta com um texto que não é alias do beneficiário.</summary>
    public TransacaoConta SaidaNaoIdentificada { get; }

    private string TextoAlias => Beneficiario.Aliases[0].Alias.TextoOriginal;

    private LancamentoCartao LinhaCompra =>
        _linha.NoCartao().SemCategoria().ComoSaida().ComTextos((TextoObrigatorio)TextoAlias, contraparte: null);

    public CenarioVinculoAutomatico(
        Beneficiario beneficiario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        LancamentoConta outraLinha,
        VinculoAutomatico modelo)
    {
        Beneficiario = beneficiario;
        _transacoes = transacoes;
        _linha = linha;
        _modelo = modelo;
        Saida = transacoes.SaidaDaConta(linha, linha.Descricao, TextoAlias);
        OutraSaida = transacoes.SaidaDaConta(outraLinha, outraLinha.Descricao, TextoAlias);
        SaidaNaoIdentificada = transacoes.SaidaDaConta(outraLinha, outraLinha.Descricao, outraLinha.Contraparte.Texto);
    }

    /// <summary>Uma compra à vista do cartão com o alias do beneficiário, na fatura que vence no mês das despesas.</summary>
    public TransacaoCartao CriarCompra(Cartao cartao) => _transacoes.DoCartao(cartao, LinhaCompra);

    /// <summary>A <see cref="CriarCompra"/> trazida pela fatura do mês seguinte, com a mesma data.</summary>
    public TransacaoCartao CriarCompraFaturaSeguinte(Cartao cartao) => _transacoes.CopiarParaFaturaSeguinte().DoCartao(cartao, LinhaCompra);

    /// <summary>
    /// Uma compra parcelada do cartão com o alias do beneficiário, e a despesa que a fatura dela cria: a parcela da compra e
    /// as seguintes ficam pendentes.
    /// </summary>
    public (DespesaParcelada Despesa, TransacaoCartao Compra) CriarParcelada(Cartao cartao, Parcela parcela)
    {
        LancamentoCartao linha = LinhaCompra.NaFatura(LinhaCompra.Data, parcela);
        VencimentoFatura vencimento = cartao.ObterVencimentoNoMes(linha.PrimeiroMesVencimentoPossivel);
        DespesaParcelada despesa = DespesaParceladaFactory
            .CriarDaFatura(cartao.IdUsuario, Beneficiario.MontarBeneficiariosUsuario(), new CategoriasUsuario(cartao.IdUsuario, categorias: []), cartao, cartao.FaturaCom(vencimento, linha), parceladasDoUsuario: [])
            .Single();

        return (despesa, _transacoes.CopiarParaFatura(vencimento).DoCartao(cartao, linha));
    }

    public VinculoAutomatico CriarRegistro(Transacao transacao) =>
        VinculoAutomatico.Criar(transacao.Id, _modelo.Confianca, _modelo.Criterios, _modelo.RegistradoEm).Value;

    /// <summary>Vincula o par único sem perguntar, para o teste cujo assunto é o que vem depois.</summary>
    /// <returns>O registro guardado na despesa.</returns>
    public VinculoAutomatico Vincular(Transacao transacao, Despesa despesa, params Cartao[] cartoes)
    {
        VinculoAutomatico registro = CriarRegistro(transacao);
        VinculoAutomaticoService
            .Vincular(
                transacao,
                despesa,
                Beneficiario,
                saidasLivresMes: [transacao],
                despesasPendentesMes: [despesa],
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
                cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes),
                registro)
            .Should().Succeed();
        return registro;
    }

    /// <summary>Vincula a pedido do usuário, refazendo o par desfeito.</summary>
    public static void VincularAMao(Transacao transacao, Despesa despesa)
    {
        VinculoTransacaoService
            .Vincular(
                transacao,
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
                cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
                refazerVinculoDesfeito: true)
            .Should().Succeed();
    }
}

/// <summary>
/// Tudo sai do mesmo usuário e do mesmo beneficiário, o do <see cref="CenarioVinculoAutomatico"/>, e na mesma data: as saídas
/// caem no mês das despesas.
/// </summary>
public sealed class VinculoAutomaticoAutoDataAttribute : UsuarioUnicoAutoDataAttribute
{
    public VinculoAutomaticoAutoDataAttribute()
        : base(fixture =>
        {
            fixture.Inject(fixture.Freeze<Beneficiario>().Id);
            fixture.Freeze<DateOnly>();
        })
    {
    }
}
