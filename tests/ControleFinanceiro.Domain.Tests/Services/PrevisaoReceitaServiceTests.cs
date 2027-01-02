using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <remarks>Os valores são o assunto: cada mediana é calculada à mão.</remarks>
public sealed class PrevisaoReceitaServiceTests
{
    [Fact]
    public void ListarMesesReferencia_Quando_MesCorrente_Deve_TrazerOsTresAnteriores()
    {
        MesReferencia mesCorrente = (MesReferencia)(2, 2026);

        IReadOnlyList<MesReferencia> result = PrevisaoReceitaService.ListarMesesReferencia(mesCorrente, mesCorrente);

        result.Should().Equal((MesReferencia)(11, 2025), (MesReferencia)(12, 2025), (MesReferencia)(1, 2026));
    }

    [Theory, DomainAutoData]
    public void ListarMesesReferencia_Quando_MesFuturo_Deve_TrazerOsAnterioresAoCorrente(MesReferencia mesCorrente)
    {
        IReadOnlyList<MesReferencia> result = PrevisaoReceitaService.ListarMesesReferencia(mesCorrente.Posterior(), mesCorrente);

        result.Should().Equal(mesCorrente.Anterior(3), mesCorrente.Anterior(2), mesCorrente.Anterior(1));
    }

    [Theory, DomainAutoData]
    public void ListarMesesReferencia_Quando_MesPassado_Deve_SerVazia(MesReferencia mesCorrente)
    {
        PrevisaoReceitaService.ListarMesesReferencia(mesCorrente.Anterior(), mesCorrente).Should().BeEmpty();
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_SemMesDeReferencia_Deve_SerZero(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(rendaEmpresa: 100m),
            entradasMesesReferencia: []);

        result.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_UmMesDeReferencia_Deve_EsperarOValorDele(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(rendaEmpresa: 30m),
            [entradas.Compor(rendaEmpresa: 100m)]);

        result.Value.Should().Be(70m);
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_DoisMesesDeReferencia_Deve_EsperarAMedia(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(),
            [entradas.Compor(rendaEmpresa: 100m), entradas.Compor(rendaEmpresa: 300m)]);

        result.Value.Should().Be(200m);
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_TresMesesComUmAtipico_Deve_EsperarOValorDoMeio(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(rendaEmpresa: 20m),
            [entradas.Compor(rendaEmpresa: 9_000m), entradas.Compor(rendaEmpresa: 100m), entradas.Compor(rendaEmpresa: 120m)]);

        result.Value.Should().Be(100m);
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_MesDeReferenciaSemAEntrada_Deve_ValerZeroNaMediana(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(),
            [entradas.Compor(rendaEmpresa: 100m), entradas.Compor()]);

        result.Value.Should().Be(50m);
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_JaEntrouMaisQueAMediana_Deve_SerZero(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(rendaEmpresa: 150m),
            [entradas.Compor(rendaEmpresa: 100m)]);

        result.Should().Be(ReaisNaoNegativo.Zero);
    }

    // A sobra de 50 nas empresas não desconta os 10 que faltam nos rendimentos.
    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_SobraNasEmpresasEFaltaNosRendimentos_Deve_PreverCadaUmEmSeparado(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(rendaEmpresa: 150m, rendimento: 5m),
            [entradas.Compor(rendaEmpresa: 100m, rendimento: 15m)]);

        result.Value.Should().Be(10m);
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_FaltamEmpresasERendimentos_Deve_SomarOsDois(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(),
            [entradas.Compor(rendaEmpresa: 100m, rendimento: 15m)]);

        result.Value.Should().Be(115m);
    }

    [Theory, EmpresaAutoData]
    public void CalcularReceitaAReceber_Quando_SoTerceirosNosMesesDeReferencia_Deve_SerZero(EntradasMes entradas)
    {
        ReaisNaoNegativo result = PrevisaoReceitaService.CalcularReceitaAReceber(
            entradas.Compor(),
            [entradas.Compor(terceiro: 100m)]);

        result.Should().Be(ReaisNaoNegativo.Zero);
    }

    /// <summary>
    /// As entradas de um mês com o valor do caso em cada parte, pelo <see cref="BalancoMensalService"/>, a única entrada. O zero
    /// é a parte que não teve entrada.
    /// </summary>
    public sealed class EntradasMes
    {
        private readonly Empresa _empresa;
        private readonly TransacoesDeTeste _transacoes;
        private readonly LancamentoConta _linha;

        public EntradasMes(Empresa empresa, TransacoesDeTeste transacoes, LancamentoConta linha)
        {
            _empresa = empresa;
            _transacoes = transacoes;
            _linha = linha;
        }

        public ComposicaoEntradas Compor(decimal rendaEmpresa = 0m, decimal rendimento = 0m, decimal terceiro = 0m)
        {
            LancamentoConta linhaRendimento = _linha.ComoEntradaInvestimento(OperacaoInvestimento.Rendimento);

            return BalancoMensalService
                .Calcular(
                    _empresa.IdUsuario.MontarDespesasMes(_linha.Data),
                    mesCorrente: _linha.Data,
                    [
                        Importar(_empresa.MontarLinhaComCnpj(_linha), rendaEmpresa),
                        Importar(linhaRendimento, rendimento),
                        Importar(_linha, terceiro)
                    ],
                    transacoesContaMesesReferencia: [],
                    new TransferenciasProprias(_empresa.IdUsuario, transferencias: []),
                    _empresa.MontarEmpresasUsuario())
                .Entradas;
        }

        private TransacaoConta Importar(LancamentoConta linha, decimal valor) =>
            _transacoes.DaConta(linha.NaContaComValor(linha.Data, valor));
    }
}
