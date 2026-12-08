using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <summary>
/// As faturas importadas no teste: grava as compras de cada cartão pela <see cref="LoteTransacoesCartaoFactory"/>, com os
/// beneficiários e as categorias delas resolvidos antes, e guarda as importações, os mesmos que as factories das despesas
/// do cartão recebem.
/// </summary>
public class FaturasImportadasDeTeste
{
    private readonly LayoutArquivoImportacao _layout;
    private readonly Periodo _periodo;
    private readonly DateTimeOffset _importadaEm;
    private readonly List<Beneficiario> _beneficiarios = [];
    private readonly List<CategoriaDespesa> _categorias = [];
    private readonly List<ImportacaoFatura> _importacoes = [];

    protected IdUsuario IdUsuario { get; }
    public IReadOnlyList<Beneficiario> Beneficiarios => _beneficiarios;
    public IReadOnlyList<CategoriaDespesa> Categorias => _categorias;
    public IReadOnlyList<ImportacaoFatura> Importacoes => _importacoes;

    public FaturasImportadasDeTeste(IdUsuario idUsuario, LayoutArquivoImportacao layout, Periodo periodo, DateTimeOffset importadaEm)
    {
        IdUsuario = idUsuario;
        _layout = layout;
        _periodo = periodo;
        _importadaEm = importadaEm;
    }

    /// <summary>As compras importadas numa fatura do cartão que vence em <paramref name="vencimento"/>.</summary>
    public IReadOnlyList<TransacaoCartao> Importar(Cartao cartao, VencimentoFatura vencimento, params LancamentoCartao[] compras)
    {
        Resolver(compras);
        ImportacaoFatura importacao = ImportacaoArquivoFactory
            .Registrar(cartao, cartoesUsuario: [cartao], importacoesFaturaMes: [], _layout, _periodo, vencimento, compras.Length, _importadaEm)
            .Value;
        _importacoes.Add(importacao);

        return LoteTransacoesCartaoFactory.Criar(IdUsuario, _beneficiarios, _categorias, cartao, importacao, compras).Value;
    }

    /// <summary>O beneficiário que tem o alias da <paramref name="compra"/>, resolvida antes.</summary>
    public Beneficiario BeneficiarioDe(LancamentoCartao compra) => _beneficiarios.Single(b => b.PossuiAlias(compra.AliasTextoBeneficiario!));

    /// <summary>Os beneficiários e as categorias das compras que ainda não os têm.</summary>
    protected void Resolver(IReadOnlyCollection<LancamentoCartao> compras)
    {
        _beneficiarios.AddRange(BeneficiarioFactory.Resolver(IdUsuario, _beneficiarios, Novos(compras)).Value);
        _categorias.AddRange(CategoriaDespesaFactory.Resolver(IdUsuario, _categorias, NovasCategorias(compras)).Value);
    }

    private IEnumerable<BeneficiarioNovo> Novos(IReadOnlyCollection<LancamentoCartao> compras)
    {
        return AliasesBeneficiarioPendentes
            .Listar(IdUsuario, _beneficiarios, compras)
            .Select(alias => new BeneficiarioNovo((TextoObrigatorio)alias.TextoOriginal, alias));
    }

    private IEnumerable<CategoriaNova> NovasCategorias(IReadOnlyCollection<LancamentoCartao> compras)
    {
        return AliasesCategoriaPendentes
            .Listar(IdUsuario, _categorias, compras)
            .Select(alias => new CategoriaNova((TextoObrigatorio)alias.TextoOriginal, alias));
    }
}
