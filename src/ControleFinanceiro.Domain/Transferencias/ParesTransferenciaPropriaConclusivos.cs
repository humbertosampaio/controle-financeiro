using ControleFinanceiro.Domain.Transacoes;
using System.Collections;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// Os pares certos o bastante para virar transferência sem perguntar ao usuário: só os que têm a saída e a entrada comprovadas.
/// Nenhuma transação aparece em dois deles. Quando mais de um par disputa uma transação, a proximidade das datas desempata, e o
/// empate que ela não resolve fica de fora, porque escolher seria palpite.
/// </summary>
public sealed class ParesTransferenciaPropriaConclusivos : IReadOnlyCollection<ParPossivelTransferenciaPropria>
{
    private readonly IReadOnlyList<ParPossivelTransferenciaPropria> _pares;

    public int Count => _pares.Count;

    /// <param name="paresPossiveis">
    /// Todos os pares possíveis, comprovados ou não, inclusive os que o usuário desfez: sem um deles, o empate não aparece.
    /// </param>
    /// <param name="paresDesfeitos">Os pares que o usuário desfez: nenhum par com os mesmos dados é conclusivo.</param>
    public ParesTransferenciaPropriaConclusivos(
        IEnumerable<ParPossivelTransferenciaPropria> paresPossiveis,
        IReadOnlyCollection<ParPossivelTransferenciaPropria> paresDesfeitos)
    {
        _pares = Agrupar(paresPossiveis.Where(par => par.Prova.EhComprovada))
            .SelectMany(grupo => EscolherSemDesfeitos(grupo, paresDesfeitos))
            .ToArray();
    }

    /// <summary>Verdadeiro quando o par não é conclusivo e a saída ou a entrada dele já está num que é.</summary>
    public bool DisputaTransacaoCom(ParPossivelTransferenciaPropria par)
    {
        return !_pares.Contains(par)
            && _pares.Any(conclusivo => conclusivo.Saida == par.Saida || conclusivo.Entrada == par.Entrada);
    }

    /// <summary>
    /// O par desfeito disputa com os outros, mas não é escolhido: quando ele é o das datas mais próximas, os pares cruzados que
    /// sobram perdem para ele. Sem ele, desfazer duas transferências de dias vizinhos registraria as cruzadas. No grupo em que
    /// sobra saída ou entrada, não há combinação a comparar, e ele sai antes da escolha.
    /// </summary>
    private static IEnumerable<ParPossivelTransferenciaPropria> EscolherSemDesfeitos(
        GrupoPares grupo,
        IReadOnlyCollection<ParPossivelTransferenciaPropria> paresDesfeitos)
    {
        if (grupo.TemTantasSaidasQuantoEntradas)
            return grupo.Escolher().Where(par => !par.TemMesmosDadosQueAlgum(paresDesfeitos));

        return Agrupar(grupo.Pares.Where(par => !par.TemMesmosDadosQueAlgum(paresDesfeitos)))
            .SelectMany(grupoSemDesfeitos => grupoSemDesfeitos.Escolher());
    }

    /// <summary>Junta no mesmo grupo os pares ligados, direta ou indiretamente, por uma transação em comum.</summary>
    private static List<GrupoPares> Agrupar(IEnumerable<ParPossivelTransferenciaPropria> pares)
    {
        List<GrupoPares> grupos = [];

        foreach (ParPossivelTransferenciaPropria par in pares)
        {
            GrupoPares[] gruposLigados = grupos.Where(grupo => grupo.TemTransacaoDo(par)).ToArray();
            grupos.RemoveAll(gruposLigados.Contains);
            grupos.Add(new GrupoPares([.. gruposLigados.SelectMany(grupo => grupo.Pares), par]));
        }

        return grupos;
    }

    public IEnumerator<ParPossivelTransferenciaPropria> GetEnumerator() => _pares.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Os pares que disputam as mesmas transações, com as saídas e as entradas em ordem de data e, nela, de id.</summary>
    private sealed class GrupoPares
    {
        private readonly TransacaoConta[] _saidas;
        private readonly TransacaoConta[] _entradas;

        public IReadOnlyList<ParPossivelTransferenciaPropria> Pares { get; }

        public bool TemTantasSaidasQuantoEntradas => _saidas.Length == _entradas.Length;

        public GrupoPares(IReadOnlyList<ParPossivelTransferenciaPropria> pares)
        {
            Pares = pares;
            _saidas = Ordenar(pares.Select(par => par.Saida));
            _entradas = Ordenar(pares.Select(par => par.Entrada));
        }

        public bool TemTransacaoDo(ParPossivelTransferenciaPropria par) =>
            _saidas.Contains(par.Saida) || _entradas.Contains(par.Entrada);

        /// <summary>
        /// A combinação que casa todas as saídas com todas as entradas e tem a menor soma dos dias entre as datas de cada par;
        /// vazio quando sobra uma transação, outra combinação empata ou a menor soma casa uma saída e uma entrada que não formam
        /// par, por serem da mesma conta ou de datas distantes demais. Casar na ordem das datas dá sempre a menor soma.
        /// </summary>
        public ParPossivelTransferenciaPropria[] Escolher()
        {
            if (!TemTantasSaidasQuantoEntradas)
                return [];

            ParPossivelTransferenciaPropria[] combinacao = _saidas
                .Zip(_entradas, (saida, entrada) => Pares.FirstOrDefault(par => par.Saida == saida && par.Entrada == entrada))
                .OfType<ParPossivelTransferenciaPropria>()
                .ToArray();

            return combinacao.Length == _saidas.Length && !TemEmpate(combinacao) ? combinacao : [];
        }

        private static bool TemEmpate(ParPossivelTransferenciaPropria[] combinacao) =>
            combinacao.Index().Any(item => combinacao.Skip(item.Index + 1).Any(outro => EmpataAoTrocarEntradas(item.Item, outro)));

        /// <summary>
        /// Verdadeiro quando trocar as entradas dos dois pares mantém a soma dos dias e descreve outros movimentos. Entre saídas,
        /// ou entradas, de mesmos dados, a troca não muda nada, e a que deixa um par com as datas distantes demais não poderia ter
        /// acontecido. A que junta a saída e a entrada da mesma conta conta como empate: na dúvida, o grupo fica para o usuário.
        /// </summary>
        private static bool EmpataAoTrocarEntradas(ParPossivelTransferenciaPropria par, ParPossivelTransferenciaPropria outro)
        {
            if (par.Saida.TemMesmosDadosQue(outro.Saida) || par.Entrada.TemMesmosDadosQue(outro.Entrada))
                return false;

            if (!par.Saida.OcorreuEmDataProximaDe(outro.Entrada) || !outro.Saida.OcorreuEmDataProximaDe(par.Entrada))
                return false;

            int quantidadeDias = par.Saida.ContarDiasEntre(par.Entrada) + outro.Saida.ContarDiasEntre(outro.Entrada);
            int quantidadeDiasTrocados = par.Saida.ContarDiasEntre(outro.Entrada) + outro.Saida.ContarDiasEntre(par.Entrada);

            return quantidadeDias == quantidadeDiasTrocados;
        }

        private static TransacaoConta[] Ordenar(IEnumerable<TransacaoConta> transacoes) =>
            transacoes.Distinct().OrderBy(transacao => transacao.Data).ThenBy(transacao => transacao).ToArray();
    }
}
