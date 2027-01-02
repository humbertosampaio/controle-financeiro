using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using SaidaConta = ControleFinanceiro.Domain.Tests.PagamentosFatura.PagamentosFaturasTests.SaidaConta;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class BalancoMensalServiceTests
{
    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_SemEntradasNemDespesas_Deve_ZerarTudo(Usuario usuario, MesReferencia mesReferencia)
    {
        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(mesReferencia));

        result.Mes.Should().Be(mesReferencia);
        result.Entradas.Total.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
        result.ReceitaAReceber.Should().Be(ReaisNaoNegativo.Zero);
        result.SaldoPrevisto.Value.Should().Be(0m);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_UmaEntradaDeCadaTipo_Deve_SomarCadaUmaNaSuaParte(EntradasDeTeste entradas, TransacoesDeTeste transacoes)
    {
        ComposicaoEntradas result = Calcular(entradas, entradas.Importar(transacoes)).Entradas;

        result.RendaEmpresas.Should().Be(entradas.RendaEmpresa.Valor.Absoluto);
        result.Rendimentos.Should().Be(entradas.Rendimento.Valor.Absoluto);
        result.Terceiros.Should().Be(entradas.Terceiro.Valor.Absoluto);
        result.ContasProprias.Should().Be(entradas.ContaPropria.Valor.Absoluto);
        result.DevolucoesAporte.Should().Be(entradas.DevolucaoAporte.Valor.Absoluto);
        result.CapitalInvestimento.Should().Be(entradas.CapitalInvestimento.Valor.Absoluto);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_UmaEntradaDeCadaTipo_Deve_TerNaReceitaSoOQueEDinheiroNovo(EntradasDeTeste entradas, TransacoesDeTeste transacoes)
    {
        ComposicaoEntradas result = Calcular(entradas, entradas.Importar(transacoes)).Entradas;

        Reais receita = entradas.RendaEmpresa.Valor + entradas.Rendimento.Valor + entradas.Terceiro.Valor;
        result.Receita.Value.Should().Be(receita);
        result.Total.Value.Should().Be(
            receita + entradas.ContaPropria.Valor + entradas.DevolucaoAporte.Valor + entradas.CapitalInvestimento.Valor);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_DuasEntradasDoMesmoTipo_Deve_SomarAsDuasNaMesmaParte(
        Usuario usuario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        LancamentoConta outraLinha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());
        TransacaoConta outraEntrada = transacoes.DaConta(outraLinha.SemCategoria().ComoEntrada());

        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(entrada.Data), entrada, outraEntrada);

        result.Entradas.Terceiros.Value.Should().Be(entrada.Valor + outraEntrada.Valor);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_Saida_Deve_FicarForaDasEntradas(Usuario usuario, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(linha.SemCategoria().ComoSaida());

        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(saida.Data), saida);

        result.Entradas.Total.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_EntradasEDespesa_Deve_DescontarADespesaDaReceita(
        EntradasDeTeste entradas,
        TransacoesDeTeste transacoes,
        DespesaSimples despesa)
    {
        BalancoMensal result = Calcular(entradas, entradas.Importar(transacoes), despesa);

        Reais receita = entradas.RendaEmpresa.Valor + entradas.Rendimento.Valor + entradas.Terceiro.Valor;
        result.SaldoPrevisto.Should().Be(receita - despesa.Pagamento.ValorProjetado);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_TransacaoDeOutroMes_Deve_LancarExcecao(Usuario usuario, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta transacao = transacoes.DaConta(linha.SemCategoria());
        MesReferencia mesTransacao = transacao.Data;

        Action act = () => Calcular(usuario, usuario.Id.MontarDespesasMes(mesTransacao.Posterior()), transacao);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesContaMes");
    }

    // O UsuarioUnicoAutoData deixa o Usuario com outro id.
    [Theory, UsuarioUnicoAutoData]
    public void Calcular_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        Usuario usuario,
        TransacoesDeTeste transacoesOutroUsuario,
        LancamentoConta linha)
    {
        TransacaoConta transacaoOutroUsuario = transacoesOutroUsuario.DaConta(linha.SemCategoria());

        Action act = () => Calcular(usuario, usuario.Id.MontarDespesasMes(transacaoOutroUsuario.Data), transacaoOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesContaMes");
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, IdUsuario idOutroUsuario, MesReferencia mes)
    {
        Action act = () => BalancoMensalService.Calcular(
            usuario.Id.MontarDespesasMes(mes),
            mesCorrente: mes,
            transacoesContaMes: [],
            transacoesContaMesesReferencia: [],
            new TransferenciasProprias(idOutroUsuario, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferencias");
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_SoDespesasPagas_Deve_SomarOsValoresNoPago(Usuario usuario, Fixture fixture)
    {
        fixture.Inject((Parcela)(3, 10));
        DespesaParcelada[] despesas = fixture.CreateMany<DespesaParcelada>(count: 2).ToArray();
        ParcelaDespesa primeira = despesas[0].Parcelas[0];

        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(primeira.MesReferencia, despesas));

        result.TotalPago.Should().Be(despesas.Sum(d => d.Parcelas[0].ValorVigente));
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_SoDespesasPendentes_Deve_SomarOsValoresNoPendente(Usuario usuario, DespesaSimples[] despesas)
    {
        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(despesas[0].MesReferencia, despesas));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(despesas.Sum(d => d.Pagamento.ValorProjetado));
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_ParceladaPagaEPendenteNoMes_Deve_SomarCadaUmaNoSeuTotal(Usuario usuario, Fixture fixture)
    {
        fixture.Inject((Parcela)(2, 10));
        DespesaParcelada paga = fixture.Create<DespesaParcelada>();
        fixture.Inject((Parcela)(1, 10));
        DespesaParcelada pendente = fixture.Create<DespesaParcelada>();
        ParcelaDespesa parcelaPaga = paga.Parcelas[0];
        ParcelaDespesa parcelaPendente = pendente.Parcelas[0];

        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(parcelaPaga.MesReferencia, paga, pendente));

        result.TotalPago.Should().Be(parcelaPaga.ValorVigente);
        result.TotalPendente.Should().Be(parcelaPendente.ValorVigente);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_AdiadaCobradaENaoPaga_Deve_SomarOValorCobradoNoPendente(
        Usuario usuario,
        Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        VinculoTransacaoServiceTests.SaidaDeTeste saida)
    {
        Transacao compra = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(compra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, despesa));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(saida.ValorPago);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_AdiadaCobradaEmFaturaPaga_Deve_SomarOValorCobradoNoPago(
        Usuario usuario,
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        VinculoTransacaoServiceTests.SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.AVista()));
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.MesReferencia, saida.Id, saida.Data);

        BalancoMensal result = Calcular(
            usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, pagamentosFaturas, despesa));

        result.TotalPago.Should().Be(compra.ValorPago);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_DespesaEstornada_Deve_FicarForaDosDoisTotais(
        Usuario usuario,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        VinculoTransacaoServiceTests.SaidaDeTeste saida)
    {
        cenario.CobrarEEstornar(despesa, saida.AVista());

        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, despesa));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_ParcelaCancelada_Deve_FicarForaDosDoisTotais(
        Usuario usuario,
        CenarioEstorno cenario,
        VinculoTransacaoServiceTests.SaidaDeTeste saida,
        Fixture fixture)
    {
        fixture.Inject((Parcela)(1, 10));
        DespesaParcelada despesa = fixture.Create<DespesaParcelada>();
        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 1));
        MesReferencia mesParcelaCancelada = despesa.Parcelas[1].MesReferencia;

        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(mesParcelaCancelada, despesa));

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_SemEntradas_Deve_TerSaldoNegativoNoValorDasDespesas(Usuario usuario, DespesaSimples despesa)
    {
        BalancoMensal result = Calcular(usuario, usuario.Id.MontarDespesasMes(despesa.MesReferencia, despesa));

        result.SaldoPrevisto.Value.Should().Be(-despesa.Pagamento.ValorProjetado);
    }

    [Theory, DomainAutoData]
    public void Calcular_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(Usuario usuario, DespesaSimples despesaDeOutroUsuario)
    {
        DespesasMes despesasMes = despesaDeOutroUsuario.IdUsuario.MontarDespesasMes(despesaDeOutroUsuario.MesReferencia, despesaDeOutroUsuario);

        Action act = () => Calcular(usuario, despesasMes);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasMes");
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_ProjetadaAConferir_Deve_FicarForaDosDoisTotais(
        Usuario usuario,
        Cartao cartao,
        ImportacaoFatura importacao,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesasMes despesasMes = ProjecaoDespesasRecorrentesService.ProjetarMes(
            usuario.Id,
            [fixture.Create<DespesaRecorrente>()],
            cartao.MontarCartoesUsuario(),
            gravadasMes: [],
            [importacao],
            new PagamentosFaturas(usuario.Id, pagamentos: []),
            importacao.MesVencimento);
        despesasMes.Should().ContainSingle().Which.Situacao.Should().Be(SituacaoDespesaMes.AConferir);

        BalancoMensal result = Calcular(usuario, despesasMes);

        result.TotalPago.Should().Be(ReaisNaoNegativo.Zero);
        result.TotalPendente.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_RendaNumDosDoisMesesComExtrato_Deve_PreverAMetadeNoSaldo(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        MesReferencia mes)
    {
        LancamentoConta linhaEmpresa = empresa.MontarLinhaComCnpj(linha);
        TransacaoConta renda = transacoes.DaConta(linhaEmpresa.NaContaComValor(mes.Anterior(1).Inicio, valor: 100m));
        TransacaoConta saidaMesSemRenda = transacoes.DaConta(linhaEmpresa.NaContaComValor(mes.Anterior(3).Fim, valor: -40m));

        BalancoMensal result = CalcularComReferencia(empresa, mes, renda, saidaMesSemRenda);

        result.ReceitaAReceber.Value.Should().Be(50m);
        result.SaldoPrevisto.Value.Should().Be(50m);
        result.Entradas.Total.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_DuasRendasNoMesmoMesDeReferencia_Deve_SomarAsDuasNaPrevisao(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        MesReferencia mes)
    {
        LancamentoConta linhaEmpresa = empresa.MontarLinhaComCnpj(linha);
        MesReferencia mesAnterior = mes.Anterior();
        TransacaoConta renda = transacoes.DaConta(linhaEmpresa.NaContaComValor(mesAnterior.Inicio, valor: 100m));
        TransacaoConta outraRenda = transacoes.DaConta(linhaEmpresa.NaContaComValor(mesAnterior.Fim, valor: 20m));

        CalcularComReferencia(empresa, mes, renda, outraRenda).ReceitaAReceber.Value.Should().Be(120m);
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_TransacaoDeReferenciaDoProprioMes_Deve_LancarExcecao(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        MesReferencia mes)
    {
        TransacaoConta transacaoMesBalanco = transacoes.DaConta(linha.NaContaComValor(mes.Inicio, linha.Valor));

        Action act = () => CalcularComReferencia(empresa, mes, transacaoMesBalanco);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesContaMesesReferencia");
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_TransacaoAnteriorAosMesesDeReferencia_Deve_LancarExcecao(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        MesReferencia mes)
    {
        TransacaoConta transacaoAntiga = transacoes.DaConta(linha.NaContaComValor(mes.Anterior(4).Fim, linha.Valor));

        Action act = () => CalcularComReferencia(empresa, mes, transacaoAntiga);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesContaMesesReferencia");
    }

    [Theory, DespesasDoUsuarioAutoData]
    public void Calcular_Quando_MesPassadoComTransacaoDeReferencia_Deve_LancarExcecao(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        MesReferencia mes)
    {
        TransacaoConta transacaoMesAnterior = transacoes.DaConta(linha.NaContaComValor(mes.Anterior().Inicio, linha.Valor));

        Action act = () => CalcularComReferencia(empresa, mes, mesCorrente: mes.Posterior(), transacaoMesAnterior);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesContaMesesReferencia");
    }

    // O UsuarioUnicoAutoData deixa o Usuario, e com ele a Empresa, com outro id.
    [Theory, UsuarioUnicoAutoData]
    public void Calcular_Quando_TransacaoDeReferenciaDeOutroUsuario_Deve_LancarExcecao(
        Empresa empresa,
        TransacoesDeTeste transacoesOutroUsuario,
        LancamentoConta linha)
    {
        TransacaoConta transacaoOutroUsuario = transacoesOutroUsuario.DaConta(linha.SemCategoria());
        MesReferencia mesTransacao = transacaoOutroUsuario.Data;

        Action act = () => CalcularComReferencia(empresa, mesTransacao.Posterior(), transacaoOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesContaMesesReferencia");
    }

    /// <summary>O balanço de um mês sem despesas nem transações, do dono da empresa, com as transações dos meses de referência.</summary>
    private static BalancoMensal CalcularComReferencia(Empresa empresa, MesReferencia mes, params TransacaoConta[] transacoesReferencia) =>
        CalcularComReferencia(empresa, mes, mesCorrente: mes, transacoesReferencia);

    /// <summary>Como o outro, com o mês corrente do caso no lugar do próprio mês do balanço.</summary>
    private static BalancoMensal CalcularComReferencia(
        Empresa empresa,
        MesReferencia mes,
        MesReferencia mesCorrente,
        params TransacaoConta[] transacoesReferencia)
    {
        return BalancoMensalService.Calcular(
            empresa.IdUsuario.MontarDespesasMes(mes),
            mesCorrente,
            transacoesContaMes: [],
            transacoesReferencia,
            new TransferenciasProprias(empresa.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());
    }

    /// <summary>O balanço do usuário sem empresas nem transferências.</summary>
    private static BalancoMensal Calcular(Usuario usuario, DespesasMes despesasMes, params TransacaoConta[] transacoesMes)
    {
        return BalancoMensalService.Calcular(
            despesasMes,
            mesCorrente: despesasMes.Mes,
            transacoesMes,
            transacoesContaMesesReferencia: [],
            new TransferenciasProprias(usuario.Id, transferencias: []),
            new EmpresasUsuario(usuario.Id, empresas: []));
    }

    /// <summary>O balanço do mês das entradas, com a empresa delas.</summary>
    private static BalancoMensal Calcular(EntradasDeTeste entradas, IReadOnlyList<TransacaoConta> importadas, params Despesa[] despesas)
    {
        IdUsuario idUsuario = entradas.EmpresasUsuario.IdUsuario;

        return BalancoMensalService.Calcular(
            idUsuario.MontarDespesasMes(importadas[0].Data, despesas),
            mesCorrente: importadas[0].Data,
            importadas,
            transacoesContaMesesReferencia: [],
            new TransferenciasProprias(idUsuario, transferencias: []),
            entradas.EmpresasUsuario);
    }

    /// <summary>
    /// As despesas saem do usuário pedido no teste e caem no mesmo mês: as simples na mesma data, e as parceladas na
    /// mesma compra do mesmo cartão.
    /// </summary>
    private sealed class DespesasDoUsuarioAutoDataAttribute : DomainAutoDataAttribute
    {
        public DespesasDoUsuarioAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Inject(fixture.Freeze<Usuario>().Id);
                fixture.Freeze<Cartao>();
                fixture.Freeze<DateOnly>();
            })
        {
        }
    }
}
