using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Empresas;

namespace ControleFinanceiro.Tests.Shared.Transacoes;

/// <summary>
/// Uma linha de extrato de cada <see cref="TipoEntrada"/>, com a empresa da renda e da devolução de aporte. Com a data
/// congelada no fixture, são todas do mesmo mês.
/// </summary>
public sealed class EntradasDeTeste
{
    public EmpresasUsuario EmpresasUsuario { get; }

    public LancamentoConta RendaEmpresa { get; }

    /// <summary>Só é devolução depois do <see cref="MarcarDevolucaoAporte"/>; antes, é renda.</summary>
    public LancamentoConta DevolucaoAporte { get; }

    public LancamentoConta Rendimento { get; }
    public LancamentoConta CapitalInvestimento { get; }

    /// <summary>De mesma titularidade, sem transferência registrada.</summary>
    public LancamentoConta ContaPropria { get; }

    public LancamentoConta Terceiro { get; }

    public IReadOnlyList<LancamentoConta> Linhas =>
        [RendaEmpresa, DevolucaoAporte, Rendimento, CapitalInvestimento, ContaPropria, Terceiro];

    public EntradasDeTeste(
        Empresa empresa,
        LancamentoConta rendaEmpresa,
        LancamentoConta devolucaoAporte,
        LancamentoConta rendimento,
        LancamentoConta capitalInvestimento,
        LancamentoConta contaPropria,
        Banco bancoContaPropria,
        LancamentoConta terceiro)
    {
        EmpresasUsuario = empresa.MontarEmpresasUsuario();
        RendaEmpresa = empresa.MontarLinhaComCnpj(rendaEmpresa).ComoEntrada();
        DevolucaoAporte = empresa.MontarLinhaComCnpj(devolucaoAporte).ComoEntrada();
        Rendimento = rendimento.SemCategoria().ComoEntradaInvestimento(OperacaoInvestimento.Rendimento);
        CapitalInvestimento = capitalInvestimento.SemCategoria().ComoEntradaInvestimento(OperacaoInvestimento.Capital);
        ContaPropria = contaPropria.SemCategoria().ComoEntrada().ComContrapartePropriaEm(bancoContaPropria);
        Terceiro = terceiro.SemCategoria().ComoEntrada();
    }

    /// <summary>As transações das <see cref="Linhas"/>, com a devolução de aporte já marcada.</summary>
    public IReadOnlyList<TransacaoConta> Importar(TransacoesDeTeste transacoes)
    {
        TransacaoConta[] importadas = Linhas.Select(transacoes.DaConta).ToArray();
        MarcarDevolucaoAporte(importadas);
        return importadas;
    }

    /// <summary>Marca na empresa, pelo domínio, a transação que veio da linha da <see cref="DevolucaoAporte"/>.</summary>
    public void MarcarDevolucaoAporte(IEnumerable<TransacaoConta> importadas)
    {
        TransacaoConta devolucao = importadas.Single(t => t.Descricao == DevolucaoAporte.Descricao);

        if (DevolucaoAporteService.Registrar(EmpresasUsuario, devolucao).IsFailure)
            throw new InvalidOperationException("A linha da devolução não é uma entrada da empresa.");
    }
}
