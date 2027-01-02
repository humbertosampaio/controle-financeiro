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
using ControleFinanceiro.Tests.Shared.AutoFixture;
using ControleFinanceiro.Tests.Shared.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;

namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Monta no banco o cenário das ferramentas do vínculo, do usuário do servidor: a despesa é Pix, paga por uma saída da
/// conta. Gravado ou não, o que vale é o que se lê de volta do banco.
/// </summary>
internal sealed class VinculoDeTeste
{
    private readonly ServidorMcpFixture _servidor;
    private readonly BancoDeTeste _banco;

    public VinculoDeTeste(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
    }

    /// <summary>Uma despesa Pix do usuário do servidor, pendente no mês, e uma saída da conta dele que pode pagá-la.</summary>
    public async Task<(Transacao Transacao, Despesa Despesa)> GravarSaidaEDespesaAsync(IFixture fixture, MesReferencia mes)
    {
        Despesa despesa = await GravarDespesaAsync(fixture, mes);
        Transacao saida = await GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());
        return (saida, despesa);
    }

    /// <summary>
    /// Uma saída da conta do usuário do servidor e a despesa Pix que uma recorrente dele prevê para o mês dela, sem nenhuma
    /// linha gravada.
    /// </summary>
    public async Task<(Transacao Transacao, DespesaSimples Prevista)> GravarSaidaERecorrenteAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteAsync(fixture);
        Transacao saida = await GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());

        return (saida, ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, saida.MesDespesa));
    }

    /// <summary>
    /// Uma saída da conta do usuário do servidor e uma despesa Pix dele, pendente no mês dela, como o vínculo automático
    /// exige.
    /// </summary>
    public Task<(Transacao Transacao, Despesa Despesa)> GravarSaidaEDespesaDoMesmoMesAsync(IFixture fixture) =>
        GravarSaidaEDespesaDoMesmoMesAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());

    /// <summary>Como o outro, com a saída do caso.</summary>
    public async Task<(Transacao Transacao, Despesa Despesa)> GravarSaidaEDespesaDoMesmoMesAsync(IFixture fixture, LancamentoConta saida)
    {
        Despesa despesa = await GravarDespesaAsync(fixture, saida.Data);
        return (await GravarExtratoAsync(fixture, saida), despesa);
    }

    /// <summary>
    /// Uma saída da conta que o usuário do servidor enviou para a conta dele num banco qualquer, com ele como contraparte,
    /// como a <see cref="GravarTransferenciaPropriaAsync"/> exige.
    /// </summary>
    public LancamentoConta MontarSaidaTransferencia(IFixture fixture)
    {
        return fixture
            .Create<LancamentoConta>()
            .SemCategoria()
            .ComoSaida()
            .ComContrapartePropriaEm(fixture.Create<Banco>());
    }

    /// <summary>
    /// Grava a entrada da saída em outra conta do usuário do servidor, na mesma data, e registra a transferência própria das
    /// duas, como o worker faria.
    /// </summary>
    /// <param name="saida">Uma saída gravada, da linha do <see cref="MontarSaidaTransferencia"/>.</param>
    public Task<TransferenciaPropria> GravarTransferenciaPropriaAsync(Transacao saida) =>
        GravarTransferenciaPropriaAsync(saida, new DomainFixture().Create<LancamentoConta>());

    /// <summary>Como o outro, com os textos da linha do caso na entrada.</summary>
    public async Task<TransferenciaPropria> GravarTransferenciaPropriaAsync(Transacao saida, LancamentoConta linha)
    {
        // Um fixture próprio, porque a conta de origem fica congelada no do teste.
        DomainFixture fixtureDestino = new();
        fixtureDestino.Inject(saida.IdUsuario);
        ContaBancaria contaOrigem = await ObterContaAsync((TransacaoConta)saida);
        ContaBancaria contaDestino = MontarContaDestino(fixtureDestino, contaOrigem, saida.Contraparte);
        fixtureDestino.Inject(contaDestino);
        LancamentoConta linhaEntrada = linha
            .SemCategoria()
            .NaContaComValor(saida.Data, saida.ValorAbsoluto)
            .ComContrapartePropriaEm(contaOrigem.Banco);
        Transacao entrada = await GravarExtratoAsync(fixtureDestino, linhaEntrada);

        TransferenciasProprias transferencias = new(saida.IdUsuario, transferencias: []);
        TransferenciaPropria transferencia = transferencias
            .RegistrarConclusivas(CandidatosTransferenciaPropriaService.Apontar(
                new ContasUsuario(saida.IdUsuario, [contaOrigem, contaDestino]),
                [(TransacaoConta)saida, (TransacaoConta)entrada],
                despesasPagas: [],
                new PagamentosFaturas(saida.IdUsuario, pagamentos: []),
                transferencias,
                new EmpresasUsuario(saida.IdUsuario, empresas: [])))
            .Single();

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(saida.IdUsuario);
        await dbContext.TransferenciasProprias.AddAsync(transferencia);
        await dbContext.SaveChangesAsync();

        return transferencia;
    }

    private async Task<ContaBancaria> ObterContaAsync(TransacaoConta transacao)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(transacao.IdUsuario);
        return await dbContext.Contas.SingleAsync(c => c.Id == transacao.IdConta);
    }

    /// <summary>
    /// Uma conta no banco da contraparte da saída, que o usuário pode ter junto com a de origem: não repete o banco e o final
    /// dela.
    /// </summary>
    private static ContaBancaria MontarContaDestino(DomainFixture fixtureDestino, ContaBancaria contaOrigem, Contraparte contraparteSaida)
    {
        Banco banco = Banco.List.Single(b => b.Ispb == contraparteSaida.Ispb);
        fixtureDestino.Inject(banco);

        return fixtureDestino
            .Create<Generator<ContaBancaria>>()
            .First(c => !c.PossuiBancoESufixo(contaOrigem.Banco, contaOrigem.Sufixo));
    }

    /// <summary>Desfaz pelo domínio, como a API faria, a transferência já gravada.</summary>
    public async Task DesfazerTransferenciaPropriaAsync(TransferenciaPropria transferencia)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(transferencia.IdUsuario);
        TransferenciaPropria gravada = await dbContext.TransferenciasProprias.SingleAsync(t => t.Id == transferencia.Id);
        gravada.Desfazer().Should().Succeed();
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Uma empresa do usuário do servidor, ainda sem gravar, e uma saída da conta com o CNPJ dela na descrição, que só é
    /// aporte depois do <see cref="GravarEmpresaAsync"/>.
    /// </summary>
    public (Empresa Empresa, LancamentoConta Aporte) MontarAporte(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario);
        Empresa empresa = fixture.Create<Empresa>();
        LancamentoConta saida = fixture.Create<LancamentoConta>().SemCategoria().ComoSaida();

        return (empresa, saida.ComTextos((TextoObrigatorio)$"PIX {empresa.Cnpj}", saida.Contraparte.Texto));
    }

    public async Task GravarEmpresaAsync(Empresa empresa)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(empresa.IdUsuario);
        await dbContext.Empresas.AddAsync(empresa);
        await dbContext.SaveChangesAsync();
    }

    /// <summary>Uma despesa Pix do usuário do servidor, pendente no mês.</summary>
    public async Task<Despesa> GravarDespesaAsync(IFixture fixture, MesReferencia mes)
    {
        fixture.Inject(_servidor.Usuario.Id);
        return await _banco.GravarDespesaDoMesAsync(await _banco.GravarRecorrenteAsync(fixture), mes);
    }

    /// <summary>Uma despesa pendente no mês de outro usuário, que o servidor não enxerga.</summary>
    public async Task<Despesa> GravarDespesaDeOutroUsuarioAsync(IFixture fixture, Usuario outroUsuario, MesReferencia mes)
    {
        await _banco.GravarUsuarioAsync(outroUsuario);
        fixture.Inject(outroUsuario.Id);
        return await _banco.GravarDespesaDoMesAsync(await _banco.GravarRecorrenteAsync(fixture), mes);
    }

    /// <summary>Grava o lançamento como um extrato de uma conta nova do usuário injetado no <paramref name="fixture"/>.</summary>
    public async Task<Transacao> GravarExtratoAsync(IFixture fixture, LancamentoConta lancamento) =>
        (await GravarExtratoAsync(fixture, [lancamento])).Single();

    /// <summary>
    /// Grava os lançamentos como um extrato de uma conta nova do usuário injetado no <paramref name="fixture"/>. Uma vez
    /// por teste: a conta fica congelada no fixture.
    /// </summary>
    public async Task<IReadOnlyList<TransacaoConta>> GravarExtratoAsync(IFixture fixture, IReadOnlyList<LancamentoConta> lancamentos)
    {
        ContaBancaria conta = fixture.Freeze<ContaBancaria>();

        // O Postgres só grava o instante em UTC, como o TimeProvider da aplicação o dá.
        fixture.Inject(fixture.Create<DateTimeOffset>().ToUniversalTime());

        return await _banco.GravarExtratoAsync(conta, fixture.Create<ImportacaoExtrato>(), lancamentos);
    }

    /// <summary>Grava um vínculo pelas duas etapas, como outra conversa faria antes da chamada do teste.</summary>
    public async Task GravarVinculoAsync(Transacao transacao, Despesa despesa)
    {
        CallToolResult previa = await _servidor.ClienteMcp.PreverVinculoAsync(transacao, despesa);
        string resumo = new VinculoLido(previa.Json).Resumo;

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarVinculoAsync(transacao, despesa, resumo);
        resultado.Json.Should().NotContainKey("erro");
    }

    /// <summary>Grava o vínculo e depois o desfaz pelo domínio, como a API faria: a despesa volta a pendente, com o registro.</summary>
    public async Task GravarVinculoDesfeitoAsync(Transacao transacao, Despesa despesa)
    {
        await GravarVinculoAsync(transacao, despesa);
        await DesfazerVinculoAsync(transacao, despesa);
    }

    /// <summary>Desfaz pelo domínio, como a API faria, o vínculo já gravado.</summary>
    public async Task DesfazerVinculoAsync(Transacao transacao, Despesa despesa)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(despesa.IdUsuario);
        Despesa vinculada = await dbContext.Despesas.SingleAsync(d => d.Id == despesa.Id);
        VinculoTransacaoService
            .DesfazerVinculo(transacao, vinculada, new PagamentosFaturas(vinculada.IdUsuario, pagamentos: []))
            .Should().Succeed();
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Faz o texto da transação ser alias do beneficiário da despesa, e não mais do beneficiário que o extrato ou a fatura
    /// criou para ele: a transação passa a identificar quem recebe a despesa.
    /// </summary>
    public async Task AtribuirAliasAoBeneficiarioAsync(Transacao transacao, Despesa despesa)
    {
        Alias alias = transacao.AliasTextoBeneficiario!;

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(despesa.IdUsuario);
        Beneficiario[] beneficiarios = await dbContext.Beneficiarios.ToArrayAsync();
        beneficiarios.Single(b => b.PossuiAlias(alias)).RemoverAlias(alias);
        await dbContext.SaveChangesAsync();

        BeneficiariosUsuario beneficiariosUsuario = new(despesa.IdUsuario, beneficiarios);
        BeneficiariosResolvidos.AtribuirAlias(beneficiariosUsuario, beneficiarios.Single(b => b.Id == despesa.IdBeneficiario), alias.TextoOriginal);
        await dbContext.SaveChangesAsync();
    }

    /// <summary>Outra despesa Pix do beneficiário da despesa, pendente no mês: disputa com ela a saída que o identifica.</summary>
    public async Task<Despesa> GravarDespesaMesmoBeneficiarioAsync(IFixture fixture, Despesa despesa, MesReferencia mes) =>
        await _banco.GravarDespesaDoMesAsync(await GravarRecorrenteMesmoBeneficiarioAsync(fixture, despesa), mes);

    /// <summary>
    /// Outra recorrente no Pix do beneficiário da despesa, sem despesa gravada: a que ela prevê para o mês disputa com a despesa
    /// a saída que o identifica.
    /// </summary>
    public Task<DespesaRecorrente> GravarRecorrenteMesmoBeneficiarioAsync(IFixture fixture, Despesa despesa)
    {
        return GravarRecorrenteMesmoBeneficiarioAsync(despesa, (beneficiario, categoria) => DespesaRecorrenteFactory
            .CriarSemCartao(
                despesa.IdUsuario,
                recorrentesDoUsuario: [],
                beneficiario,
                fixture.Create<TextoObrigatorio>(),
                categoria,
                FormaPagamento.Pix,
                fixture.Create<ReaisPositivo>(),
                fixture.Create<MargemValor>(),
                fixture.Create<DiaOcorrenciaRecorrente>(),
                fixture.Create<MesInicioRecorrente>())
            .Value);
    }

    /// <summary>Como a do Pix, no crédito do cartão, já gravado.</summary>
    public Task<DespesaRecorrente> GravarRecorrenteNoCreditoMesmoBeneficiarioAsync(IFixture fixture, Despesa despesa, Cartao cartao)
    {
        return GravarRecorrenteMesmoBeneficiarioAsync(despesa, (beneficiario, categoria) => DespesaRecorrenteFactory
            .CriarNoCredito(
                despesa.IdUsuario,
                recorrentesDoUsuario: [],
                beneficiario,
                fixture.Create<TextoObrigatorio>(),
                categoria,
                cartao,
                fixture.Create<ReaisPositivo>(),
                fixture.Create<MargemValor>(),
                fixture.Create<DiaOcorrenciaRecorrente>(),
                fixture.Create<MesInicioRecorrente>())
            .Value);
    }

    private async Task<DespesaRecorrente> GravarRecorrenteMesmoBeneficiarioAsync(
        Despesa despesa,
        Func<Beneficiario, CategoriaDespesa, DespesaRecorrente> criar)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(despesa.IdUsuario);
        DespesaRecorrente recorrente = criar(
            await dbContext.Beneficiarios.SingleAsync(b => b.Id == despesa.IdBeneficiario),
            await dbContext.Categorias.FirstAsync());
        await dbContext.DespesasRecorrentes.AddAsync(recorrente);
        await dbContext.SaveChangesAsync();

        return recorrente;
    }

    /// <summary>
    /// Grava o vínculo como o agente o faz sem perguntar, pelo domínio: o texto da transação passa a ser alias do
    /// beneficiário da despesa, e as duas, do mesmo mês, são o par único dele.
    /// </summary>
    /// <returns>O registro que a despesa guarda.</returns>
    public async Task<VinculoAutomatico> GravarVinculoAutomaticoAsync(IFixture fixture, Transacao transacao, Despesa despesa)
    {
        fixture.Inject(transacao.Id);
        VinculoAutomatico registro = fixture.Create<VinculoAutomatico>();
        await AtribuirAliasAoBeneficiarioAsync(transacao, despesa);

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(despesa.IdUsuario);
        Beneficiario beneficiario = await dbContext.Beneficiarios.SingleAsync(b => b.Id == despesa.IdBeneficiario);
        Despesa pendente = await dbContext.Despesas.SingleAsync(d => d.Id == despesa.Id);
        VinculoAutomaticoService
            .Vincular(
                transacao,
                pendente,
                beneficiario,
                saidasLivresMes: [transacao],
                despesasPendentesMes: [pendente],
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(pendente.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(pendente.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(pendente.IdUsuario, empresas: []),
                cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
                registro)
            .Should().Succeed();
        await dbContext.SaveChangesAsync();

        return registro;
    }

    /// <summary>A prevista continua sem linha no banco.</summary>
    public async Task DeveNaoEstarGravadaAsync(Despesa prevista)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(prevista.IdUsuario);
        (await dbContext.Despesas.AnyAsync(d => d.Id == prevista.Id)).Should().BeFalse();
    }

    public async Task DeveEstarPendenteAsync(Despesa despesa, MesReferencia mes)
    {
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        gravada.PagamentoDoMes(mes).Value.Status.Should().Be(StatusPagamento.Pendente);
    }
}
