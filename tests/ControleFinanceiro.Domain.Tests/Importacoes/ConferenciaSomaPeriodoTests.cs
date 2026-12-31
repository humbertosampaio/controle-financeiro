using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Tests.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class ConferenciaSomaPeriodoTests
{
    [Theory, LancamentosNoPeriodoAutoData]
    public void Conferir_Quando_PrimeiraImportacao_Deve_RetornarSucesso(
        Extrato extrato,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao)
    {
        Result result = ConferenciaSomaPeriodo.Conferir(extrato, gravadasNoPeriodo: [], Lote(conta, importacao, extrato.Lancamentos));

        result.Should().Succeed();
    }

    [Theory, LancamentosNoPeriodoAutoData]
    public void Conferir_Quando_ParteDoPeriodoJaGravada_Deve_SomarAsGravadasEAsNovas(
        Extrato extrato,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao)
    {
        TransacaoConta[] lote = Lote(conta, importacao, extrato.Lancamentos);

        Result result = ConferenciaSomaPeriodo.Conferir(extrato, lote.Take(1), lote.Skip(1));

        result.Should().Succeed();
    }

    [Theory, LancamentosNoPeriodoAutoData]
    public void Conferir_Quando_GravadaQueOExtratoNaoTraz_Deve_RetornarFalhaComOPeriodo(
        [Frozen] Periodo periodo,
        Extrato extrato,
        [Frozen] ContaBancaria conta,
        ImportacaoExtrato importacao,
        LancamentoConta naoReconhecido)
    {
        TransacaoConta[] gravadas = Lote(conta, importacao, [.. extrato.Lancamentos, naoReconhecido]);

        Result result = ConferenciaSomaPeriodo.Conferir(extrato, gravadas, novas: []);

        result.Should().FailWith(
            $"A soma das transações gravadas de {Formatar(periodo.Inicio)} a {Formatar(periodo.Fim)} não fecha com a soma dos lançamentos do extrato.");
    }

    private static TransacaoConta[] Lote(ContaBancaria conta, ImportacaoExtrato importacao, IReadOnlyList<LancamentoConta> lancamentos)
    {
        CategoriasUsuario categorias = CategoriasResolvidas.Dos(conta.IdUsuario, lancamentos);
        return LoteTransacoesContaFactory.Criar(conta.IdUsuario, categorias, conta, importacao, lancamentos).Value.ToArray();
    }

    private static string Formatar(DateOnly data) => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// O extrato traz três lançamentos no primeiro dia do próprio período, e todo lançamento pedido à parte cai
    /// no primeiro dia de um período. Com <c>[Frozen] Periodo</c> no teste, os dois ficam no mesmo período.
    /// </summary>
    private sealed class LancamentosNoPeriodoAutoDataAttribute : DomainAutoDataAttribute
    {
        public LancamentosNoPeriodoAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Register((Periodo periodo, Reais valor, TextoObrigatorio descricao) => NoInicio(periodo, valor, descricao));

                fixture.Register((Banco banco, TipoConta tipo, SufixoConta sufixo, Periodo periodo) => Extrato.Criar(
                    banco,
                    tipo,
                    sufixo,
                    periodo,
                    Enumerable.Range(start: 0, count: 3)
                        .Select(_ => NoInicio(periodo, fixture.Create<Reais>(), fixture.Create<TextoObrigatorio>()))).Value);
            })
        {
        }

        private static LancamentoConta NoInicio(Periodo periodo, Reais valor, TextoObrigatorio descricao)
        {
            IdentidadeLancamento identidade = IdentidadeLancamento.Composta(periodo.Inicio).ComValor(valor).ComTexto(descricao);
            return LancamentoConta.Criar(periodo.Inicio, hora: null, valor, descricao, Contraparte.DoTexto(texto: null), categoriaBanco: null, identidade);
        }
    }
}
