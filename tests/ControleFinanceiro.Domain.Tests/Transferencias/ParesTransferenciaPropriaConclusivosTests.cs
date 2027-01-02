using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Transferencias;

// Os pares chegam já comprovados: o banco de cada conta não importa aqui, só quais contas e datas estão em disputa.
public sealed class ParesTransferenciaPropriaConclusivosTests
{
    [Theory]
    [InlineUsuarioUnicoAutoData(-5)]
    [InlineUsuarioUnicoAutoData(0)]
    [InlineUsuarioUnicoAutoData(5)]
    public void Construtor_Quando_UmaSaidaEUmaEntrada_Deve_GuardarOPar(
        int diasDepois,
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacaoConta saida = Enviar(transacoesOrigem, linha);
        TransacaoConta entrada = Receber(transacoesOrigem.CopiarParaConta(contaDestino), linha, diasDepois);

        ParesTransferenciaPropriaConclusivos sut = new([CriarPar(saida, entrada)], paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(CriarPar(saida, entrada));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_UmaSaidaEUmaEntradaEmCadaConta_Deve_FicarVazio(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        ContaBancaria outraContaDestino,
        LancamentoConta linha)
    {
        TransacaoConta saida = Enviar(transacoesOrigem, linha);
        TransacaoConta entrada = Receber(transacoesOrigem.CopiarParaConta(contaDestino), linha);
        TransacaoConta outraEntrada = Receber(transacoesOrigem.CopiarParaConta(outraContaDestino), linha);

        ParesTransferenciaPropriaConclusivos sut = new([CriarPar(saida, entrada), CriarPar(saida, outraEntrada)], paresDesfeitos: []);

        sut.AsEnumerable().Should().BeEmpty();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_DuasSaidasDaMesmaContaEUmaEntradaEmCadaConta_Deve_CasarNaOrdemDosIds(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        ContaBancaria outraContaDestino,
        LancamentoConta linha)
    {
        TransacaoConta[] saidas = Ordenar(Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha));
        TransacaoConta[] entradas = Ordenar(
            Receber(transacoesOrigem.CopiarParaConta(contaDestino), linha),
            Receber(transacoesOrigem.CopiarParaConta(outraContaDestino), linha));

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(
            CriarPar(saidas[0], entradas[0]),
            CriarPar(saidas[1], entradas[1]));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_ParesEmOrdemInversa_Deve_CasarNaOrdemDosIds(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta[] saidas = Ordenar(Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha));
        TransacaoConta[] entradas = Ordenar(Receber(transacoesDestino, linha), Receber(transacoesDestino, linha));

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas).Reverse(), paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(
            CriarPar(saidas[0], entradas[0]),
            CriarPar(saidas[1], entradas[1]));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_UmaSaidaDeCadaContaEDuasEntradasNaMesmaConta_Deve_GuardarOsDoisPares(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria outraContaOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta[] saidas = Ordenar(Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem.CopiarParaConta(outraContaOrigem), linha));
        TransacaoConta[] entradas = Ordenar(Receber(transacoesDestino, linha), Receber(transacoesDestino, linha));

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(
            CriarPar(saidas[0], entradas[0]),
            CriarPar(saidas[1], entradas[1]));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_DuasContasDeOrigemEDuasDeDestino_Deve_FicarVazio(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria outraContaOrigem,
        ContaBancaria contaDestino,
        ContaBancaria outraContaDestino,
        LancamentoConta linha)
    {
        TransacaoConta[] saidas = [Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem.CopiarParaConta(outraContaOrigem), linha)];
        TransacaoConta[] entradas =
        [
            Receber(transacoesOrigem.CopiarParaConta(contaDestino), linha),
            Receber(transacoesOrigem.CopiarParaConta(outraContaDestino), linha),
        ];

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().BeEmpty();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_MaisSaidasQueEntradasNasMesmasContas_Deve_FicarVazio(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacaoConta[] saidas = [Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha)];
        TransacaoConta[] entradas = [Receber(transacoesOrigem.CopiarParaConta(contaDestino), linha)];

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().BeEmpty();
    }

    // As duas saídas são da mesma conta e da mesma data: tanto faz qual fica com a entrada do dia seguinte.
    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_SaidasDeMesmosDadosEUmaEntradaEmOutraData_Deve_GuardarOsDoisPares(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta[] saidas = Ordenar(Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha));
        TransacaoConta[] entradas = [Receber(transacoesDestino, linha), Receber(transacoesDestino, linha, diasDepois: 1)];

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(
            CriarPar(saidas[0], entradas[0]),
            CriarPar(saidas[1], entradas[1]));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_SaidasNumDiaEEntradasNoSeguinteNasMesmasContas_Deve_GuardarOsDoisPares(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta[] saidas = Ordenar(Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha));
        TransacaoConta[] entradas = Ordenar(
            Receber(transacoesDestino, linha, diasDepois: 1),
            Receber(transacoesDestino, linha, diasDepois: 1));

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(
            CriarPar(saidas[0], entradas[0]),
            CriarPar(saidas[1], entradas[1]));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_TransferenciasEmDiasVizinhos_Deve_CasarAsDatasMaisProximas(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria outraContaOrigem,
        ContaBancaria contaDestino,
        ContaBancaria outraContaDestino,
        LancamentoConta linha)
    {
        TransacaoConta[] saidas =
        [
            Enviar(transacoesOrigem, linha),
            Enviar(transacoesOrigem.CopiarParaConta(outraContaOrigem), linha, diasDepois: 1),
        ];
        TransacaoConta[] entradas =
        [
            Receber(transacoesOrigem.CopiarParaConta(contaDestino), linha),
            Receber(transacoesOrigem.CopiarParaConta(outraContaDestino), linha, diasDepois: 1),
        ];

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(
            CriarPar(saidas[0], entradas[0]),
            CriarPar(saidas[1], entradas[1]));
    }

    // Cada uma pode ter levado um dia para cair, ou a segunda saída pode ter caído no mesmo dia: a soma dos dias é a mesma.
    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_SegundaSaidaNoDiaDaPrimeiraEntrada_Deve_FicarVazio(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta[] saidas = [Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha, diasDepois: 1)];
        TransacaoConta[] entradas =
        [
            Receber(transacoesDestino, linha, diasDepois: 1),
            Receber(transacoesDestino, linha, diasDepois: 2),
        ];

        ParesTransferenciaPropriaConclusivos sut = new(CombinarTodas(saidas, entradas), paresDesfeitos: []);

        sut.AsEnumerable().Should().BeEmpty();
    }

    // A troca teria a mesma soma, mas deixaria seis dias entre a primeira saída e a segunda entrada, e elas não formam par.
    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_TrocaEmpatadaPassaDaTolerancia_Deve_GuardarOsDoisPares(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta saida = Enviar(transacoesOrigem, linha);
        TransacaoConta outraSaida = Enviar(transacoesOrigem, linha, diasDepois: 5);
        TransacaoConta entrada = Receber(transacoesDestino, linha, diasDepois: 5);
        TransacaoConta outraEntrada = Receber(transacoesDestino, linha, diasDepois: 6);

        ParesTransferenciaPropriaConclusivos sut = new(
            [CriarPar(saida, entrada), CriarPar(outraSaida, entrada), CriarPar(outraSaida, outraEntrada)],
            paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(CriarPar(saida, entrada), CriarPar(outraSaida, outraEntrada));
    }

    // A primeira saída e a segunda entrada não formam par: só a segunda saída as liga no mesmo grupo.
    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_ParesEncadeadosEmDatasDiferentes_Deve_CasarAsDatasMaisProximas(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta saida = Enviar(transacoesOrigem, linha);
        TransacaoConta outraSaida = Enviar(transacoesOrigem, linha, diasDepois: 3);
        TransacaoConta entrada = Receber(transacoesDestino, linha);
        TransacaoConta outraEntrada = Receber(transacoesDestino, linha, diasDepois: 6);

        ParesTransferenciaPropriaConclusivos sut = new(
            [CriarPar(saida, entrada), CriarPar(outraSaida, outraEntrada), CriarPar(outraSaida, entrada)],
            paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(CriarPar(saida, entrada), CriarPar(outraSaida, outraEntrada));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_ParesDeDiasVizinhosDesfeitos_Deve_NaoGuardarOsCruzados(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta[] saidas = [Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha, diasDepois: 1)];
        TransacaoConta[] entradas = [Receber(transacoesDestino, linha), Receber(transacoesDestino, linha, diasDepois: 1)];

        ParesTransferenciaPropriaConclusivos sut = new(
            CombinarTodas(saidas, entradas),
            paresDesfeitos: [CriarPar(saidas[0], entradas[0]), CriarPar(saidas[1], entradas[1])]);

        sut.AsEnumerable().Should().BeEmpty();
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_ParesCruzadosDesfeitos_Deve_CasarAsDatasMaisProximas(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta[] saidas = [Enviar(transacoesOrigem, linha), Enviar(transacoesOrigem, linha, diasDepois: 1)];
        TransacaoConta[] entradas = [Receber(transacoesDestino, linha), Receber(transacoesDestino, linha, diasDepois: 1)];

        ParesTransferenciaPropriaConclusivos sut = new(
            CombinarTodas(saidas, entradas),
            paresDesfeitos: [CriarPar(saidas[0], entradas[1]), CriarPar(saidas[1], entradas[0])]);

        sut.AsEnumerable().Should().Equal(
            CriarPar(saidas[0], entradas[0]),
            CriarPar(saidas[1], entradas[1]));
    }

    // Só o par desfeito liga o primeiro par aos outros dois, que disputam a mesma entrada.
    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_ParDesfeitoLigaParUnicoAUmaDisputa_Deve_GuardarApenasOParUnico(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta saida = Enviar(transacoesOrigem, linha);
        TransacaoConta saidaDesfeita = Enviar(transacoesOrigem, linha, diasDepois: 5);
        TransacaoConta outraSaida = Enviar(transacoesOrigem, linha, diasDepois: 6);
        TransacaoConta entrada = Receber(transacoesDestino, linha);
        TransacaoConta entradaDisputada = Receber(transacoesDestino, linha, diasDepois: 6);
        ParPossivelTransferenciaPropria parDesfeito = CriarPar(saidaDesfeita, entrada);

        ParesTransferenciaPropriaConclusivos sut = new(
            [CriarPar(saida, entrada), parDesfeito, CriarPar(saidaDesfeita, entradaDisputada), CriarPar(outraSaida, entradaDisputada)],
            paresDesfeitos: [parDesfeito]);

        sut.AsEnumerable().Should().Equal(CriarPar(saida, entrada));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_EmpateAoLadoDeParUnico_Deve_GuardarApenasOParUnico(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha,
        LancamentoConta outraLinha)
    {
        TransacoesDeTeste transacoesDestino = transacoesOrigem.CopiarParaConta(contaDestino);
        TransacaoConta saidaEmpatada = Enviar(transacoesOrigem, linha);
        TransacaoConta[] entradasEmpatadas = [Receber(transacoesDestino, linha), Receber(transacoesDestino, linha)];
        TransacaoConta saida = Enviar(transacoesOrigem, outraLinha);
        TransacaoConta entrada = Receber(transacoesDestino, outraLinha);

        ParesTransferenciaPropriaConclusivos sut = new([.. CombinarTodas([saidaEmpatada], entradasEmpatadas), CriarPar(saida, entrada)], paresDesfeitos: []);

        sut.AsEnumerable().Should().Equal(CriarPar(saida, entrada));
    }

    [Theory, UsuarioUnicoAutoData]
    public void Construtor_Quando_EntradaNaoComprovada_Deve_FicarVazio(
        TransacoesDeTeste transacoesOrigem,
        ContaBancaria contaDestino,
        LancamentoConta linha)
    {
        ProvaTransferenciaPropria semTitularidadeDaEntrada = new(
            EvidenciaContaPropria.Comprovada,
            EvidenciaContaPropria.TitularidadeNaoInformada);
        ParPossivelTransferenciaPropria par = new(
            Enviar(transacoesOrigem, linha),
            Receber(transacoesOrigem.CopiarParaConta(contaDestino), linha),
            semTitularidadeDaEntrada);

        ParesTransferenciaPropriaConclusivos sut = new([par], paresDesfeitos: []);

        sut.AsEnumerable().Should().BeEmpty();
    }

    private static TransacaoConta Enviar(TransacoesDeTeste transacoes, LancamentoConta linha, int diasDepois = 0) =>
        transacoes.DaConta(linha.SemCategoria().NaContaComValor(linha.Data.AddDays(diasDepois), linha.Valor).ComoSaida());

    private static TransacaoConta Receber(TransacoesDeTeste transacoes, LancamentoConta linha, int diasDepois = 0) =>
        transacoes.DaConta(linha.SemCategoria().ComoSaida().MontarEntradaTransferencia(diasDepois));

    /// <summary>Dois ids criados no mesmo milissegundo não saem na ordem de criação.</summary>
    private static TransacaoConta[] Ordenar(params TransacaoConta[] transacoes) => transacoes.Order().ToArray();

    private static ParPossivelTransferenciaPropria[] CombinarTodas(TransacaoConta[] saidas, TransacaoConta[] entradas) =>
        saidas.SelectMany(saida => entradas.Select(entrada => CriarPar(saida, entrada))).ToArray();

    private static ParPossivelTransferenciaPropria CriarPar(TransacaoConta saida, TransacaoConta entrada) =>
        new(saida, entrada, new ProvaTransferenciaPropria(EvidenciaContaPropria.Comprovada, EvidenciaContaPropria.Comprovada));
}
