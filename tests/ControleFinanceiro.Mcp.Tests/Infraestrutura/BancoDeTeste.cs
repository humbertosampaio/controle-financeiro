using AutoFixture;
using ControleFinanceiro.Domain.Beneficiarios;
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
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Tests.Shared.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Cartoes;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Grava pelo <c>DbContext</c>, fora do processo do servidor, o que as ferramentas de leitura vão ler. Cada agregado
/// nasce pela factory do domínio, como na aplicação, e é gravado com tudo de que depende pelas FKs.
/// </summary>
internal sealed class BancoDeTeste
{
    private readonly ServidorMcpFixture _servidor;

    public BancoDeTeste(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
    }

    public async Task GravarUsuarioAsync(Usuario usuario)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(usuario.Id);
        await dbContext.Usuarios.AddAsync(usuario);
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Grava a conta, a importação, os beneficiários das saídas e as transações dos lançamentos, como um extrato
    /// importado. Os lançamentos não podem ter categoria do banco.
    /// </summary>
    /// <param name="importacao">A importação da mesma conta.</param>
    public async Task<IReadOnlyList<TransacaoConta>> GravarExtratoAsync(
        ContaBancaria conta,
        ImportacaoExtrato importacao,
        IReadOnlyList<LancamentoConta> lancamentos)
    {
        BeneficiariosUsuario beneficiarios = BeneficiariosResolvidos.Dos(conta.IdUsuario, lancamentos);
        IReadOnlyList<TransacaoConta> transacoes = LoteTransacoesContaFactory
            .Criar(conta.IdUsuario, new CategoriasUsuario(conta.IdUsuario, categorias: []), conta, importacao, lancamentos)
            .Value;

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(conta.IdUsuario);
        await dbContext.Contas.AddAsync(conta);
        await dbContext.Importacoes.AddAsync(importacao);
        await dbContext.Beneficiarios.AddRangeAsync(beneficiarios);
        await dbContext.Transacoes.AddRangeAsync(transacoes);
        await dbContext.SaveChangesAsync();

        return transacoes;
    }

    /// <summary>Grava um cartão, sem fatura importada.</summary>
    public async Task GravarCartaoAsync(Cartao cartao)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(cartao.IdUsuario);
        await dbContext.Cartoes.AddAsync(cartao);
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Grava o cartão, a importação, os beneficiários das compras e as transações dos lançamentos, como uma fatura
    /// importada. Os lançamentos não podem ter categoria do banco.
    /// </summary>
    /// <param name="importacao">A importação do mesmo cartão.</param>
    public async Task<IReadOnlyList<TransacaoCartao>> GravarFaturaAsync(
        Cartao cartao,
        ImportacaoFatura importacao,
        IReadOnlyList<LancamentoCartao> lancamentos)
    {
        BeneficiariosUsuario beneficiarios = BeneficiariosResolvidos.Dos(cartao.IdUsuario, lancamentos);
        IReadOnlyList<TransacaoCartao> transacoes = LoteTransacoesCartaoFactory
            .Criar(cartao.IdUsuario, new CategoriasUsuario(cartao.IdUsuario, categorias: []), cartao, importacao, lancamentos)
            .Value;

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(cartao.IdUsuario);
        if (!await dbContext.Cartoes.AnyAsync(c => c.Id == cartao.Id))
            await dbContext.Cartoes.AddAsync(cartao);

        await dbContext.Importacoes.AddAsync(importacao);
        await dbContext.Beneficiarios.AddRangeAsync(beneficiarios);
        await dbContext.Transacoes.AddRangeAsync(transacoes);
        await dbContext.SaveChangesAsync();

        return transacoes;
    }

    /// <summary>
    /// Grava a fatura com uma compra parcelada, como a importação: a transação da parcela, a despesa parcelada que a fatura
    /// cria e a parcela cobrada por ela. O lançamento não pode ter categoria do banco.
    /// </summary>
    /// <param name="importacao">A importação do mesmo cartão, com o vencimento da fatura.</param>
    /// <param name="parcela">A linha da compra parcelada.</param>
    public async Task<(TransacaoCartao Compra, DespesaParcelada Parcelada)> GravarFaturaComParceladaCobradaAsync(
        Cartao cartao,
        ImportacaoFatura importacao,
        LancamentoCartao parcela)
    {
        BeneficiariosUsuario beneficiarios = BeneficiariosResolvidos.Dos(cartao.IdUsuario, [parcela]);
        TransacaoCartao compra = LoteTransacoesCartaoFactory
            .Criar(cartao.IdUsuario, new CategoriasUsuario(cartao.IdUsuario, categorias: []), cartao, importacao, [parcela])
            .Value
            .Single();
        DespesaParcelada parcelada = DespesaParceladaFactory
            .CriarDaFatura(cartao.IdUsuario, beneficiarios, new CategoriasUsuario(cartao.IdUsuario, categorias: []), cartao, cartao.FaturaCom(importacao.Vencimento, parcela), parceladasDoUsuario: [])
            .Single();
        VinculoTransacaoService.Vincular(compra, parcelada, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(parcelada.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(parcelada.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(parcelada.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(cartao.IdUsuario);
        await dbContext.Cartoes.AddAsync(cartao);
        await dbContext.Importacoes.AddAsync(importacao);
        await dbContext.Beneficiarios.AddRangeAsync(beneficiarios);
        await dbContext.Transacoes.AddAsync(compra);
        await dbContext.Despesas.AddAsync(parcelada);
        await dbContext.SaveChangesAsync();

        return (compra, parcelada);
    }

    /// <summary>Grava a despesa e o beneficiário dela, montados pelo teste.</summary>
    public async Task GravarDespesaAsync(Despesa despesa, Beneficiario beneficiario)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(despesa.IdUsuario);
        await dbContext.Beneficiarios.AddAsync(beneficiario);
        await dbContext.Despesas.AddAsync(despesa);
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Grava uma despesa recorrente no Pix, com o beneficiário dela e a categoria Outros do usuário, criada na primeira
    /// recorrente dele. O usuário, a descrição, o valor e o dia vêm do <paramref name="fixture"/>.
    /// </summary>
    public Task<DespesaRecorrente> GravarRecorrenteAsync(IFixture fixture)
    {
        return GravarRecorrenteAsync(fixture, (beneficiario, descricao, outros) => DespesaRecorrenteFactory
            .CriarSemCartao(
                beneficiario.IdUsuario,
                recorrentesDoUsuario: [],
                beneficiario,
                descricao,
                outros,
                FormaPagamento.Pix,
                fixture.Create<ReaisPositivo>(),
                fixture.Create<MargemValor>(),
                fixture.Create<DiaOcorrenciaRecorrente>(),
                fixture.Create<MesInicioRecorrente>())
            .Value);
    }

    /// <summary>Como a do Pix, no crédito do cartão, já gravado.</summary>
    public Task<DespesaRecorrente> GravarRecorrenteNoCreditoAsync(IFixture fixture, Cartao cartao)
    {
        return GravarRecorrenteAsync(fixture, (beneficiario, descricao, outros) => DespesaRecorrenteFactory
            .CriarNoCredito(
                beneficiario.IdUsuario,
                recorrentesDoUsuario: [],
                beneficiario,
                descricao,
                outros,
                cartao,
                fixture.Create<ReaisPositivo>(),
                fixture.Create<MargemValor>(),
                fixture.Create<DiaOcorrenciaRecorrente>(),
                fixture.Create<MesInicioRecorrente>())
            .Value);
    }

    private async Task<DespesaRecorrente> GravarRecorrenteAsync(
        IFixture fixture,
        Func<Beneficiario, TextoObrigatorio, CategoriaDespesa, DespesaRecorrente> criar)
    {
        IdUsuario idUsuario = fixture.Create<IdUsuario>();

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(idUsuario);
        CategoriaDespesa? outros = await dbContext.Categorias.FirstOrDefaultAsync();
        if (outros is null)
        {
            outros = CategoriaDespesa.CriarOutros(idUsuario);
            await dbContext.Categorias.AddAsync(outros);
        }

        TextoObrigatorio descricao = fixture.Create<TextoObrigatorio>();
        Beneficiario beneficiario = new BeneficiariosUsuario(idUsuario, beneficiarios: [])
            .Resolver([new BeneficiarioNovo(descricao, alias: null)])
            .Value[0];
        DespesaRecorrente recorrente = criar(beneficiario, descricao, outros);

        await dbContext.Beneficiarios.AddAsync(beneficiario);
        await dbContext.DespesasRecorrentes.AddAsync(recorrente);
        await dbContext.SaveChangesAsync();

        return recorrente;
    }

    /// <summary>
    /// Grava a despesa da compra que a fatura trouxe, já ligada à recorrente, como o worker a liga depois da importação.
    /// </summary>
    /// <param name="compra">Uma compra à vista gravada, da mesma importação, com o valor da recorrente.</param>
    public async Task<DespesaAdiada> GravarDespesaLigadaAsync(
        DespesaRecorrente recorrente,
        Cartao cartao,
        ImportacaoFatura importacao,
        TransacaoCartao compra)
    {
        CartoesUsuario cartoes = cartao.MontarCartoesUsuario();
        DespesaAdiada despesa = DespesaAdiada.Criar(
            cartao.IdUsuario,
            recorrente.IdBeneficiario,
            compra.Descricao,
            idCategoria: null,
            dataOcorrencia: importacao.Vencimento,
            recorrente.Valor,
            cartao.Id,
            importacao.Vencimento);
        VinculoTransacaoService
            .Vincular(
                compra,
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []),
                cartoes,
                refazerVinculoDesfeito: false)
            .Should()
            .Succeed();
        LigacaoRecorrenteService
            .LigarCompras(cartao.IdUsuario, [recorrente], cartoes, [despesa], [importacao])
            .Should().Equal(despesa);

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(cartao.IdUsuario);
        await dbContext.Despesas.AddAsync(despesa);
        await dbContext.SaveChangesAsync();

        return despesa;
    }

    /// <summary>Lê a despesa como está no banco, num contexto novo, para conferir o que o servidor gravou.</summary>
    public async Task<Despesa> LerDespesaAsync(Despesa despesa)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(despesa.IdUsuario);
        return await dbContext.Despesas.AsNoTracking().SingleAsync(d => d.Id == despesa.Id);
    }

    /// <summary>Quantas despesas do usuário estão gravadas, para conferir que uma consulta não gravou nenhuma.</summary>
    public async Task<int> ContarDespesasAsync(IdUsuario idUsuario)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(idUsuario);
        return await dbContext.Despesas.CountAsync();
    }

    /// <summary>Grava a despesa que a recorrente prevê para o mês, ainda pendente e sem vínculo.</summary>
    public async Task<Despesa> GravarDespesaDoMesAsync(DespesaRecorrente recorrente, MesReferencia mes)
    {
        Despesa despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(recorrente.IdUsuario);
        await dbContext.Despesas.AddAsync(despesa);
        await dbContext.SaveChangesAsync();

        return despesa;
    }
}
