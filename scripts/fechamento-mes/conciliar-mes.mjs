// Roda o agente de conciliação num mês e imprime só o que a skill fechar-mes pode ler: ids, confiança,
// critérios, alternativas, contagens e a falha de cada pendente. O motivo que o modelo escreveu cita o que
// ele leu das transações, e por isso não sai daqui, nem o log, nem nada que o agente não tenha escrito como
// sugestão, vínculo ou relato.
//
// Uso: node scripts/fechamento-mes/conciliar-mes.mjs <mes> <ano>
// Saída: um objeto JSON. Sai com 0 e a conciliação, com 1 e a falha do agente (com os vínculos que ele já
// tinha gravado) ou com 2 e o uso, sem rodar o agente, quando os argumentos não são um mês e um ano.

import { spawn } from "node:child_process";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const USO = "Uso: node scripts/fechamento-mes/conciliar-mes.mjs <mes> <ano>, com o mês de 1 a 12 e o ano de quatro dígitos";
const MENSAGEM_FALHA =
  "O agente não terminou a conciliação. Para ver o erro, rode o comando no terminal, na raiz do repositório.";
const AGENTE = { comando: "dotnet", argumentosIniciais: [] };

/**
 * @param {string[]} argumentos
 * @returns {{ mes: number, ano: number } | null} nulo quando não são exatamente um mês e um ano
 */
export function lerArgumentos(argumentos) {
  const [mes, ano] = argumentos;
  if (argumentos.length !== 2 || !/^(0?[1-9]|1[0-2])$/.test(mes) || !/^[1-9]\d{3}$/.test(ano)) return null;
  return { mes: Number(mes), ano: Number(ano) };
}

/** Os argumentos do dotnet que rodam o agente no mês. */
export function argumentosAgente({ mes, ano }) {
  return ["run", "--project", "src/ControleFinanceiro.Agente.Cli", "--", String(mes), String(ano)];
}

/**
 * @param {number | null} codigo o código de saída do agente; nulo quando ele nem começou ou foi interrompido
 * @param {string} stdout a saída do agente, com o que o dotnet run tiver escrito nela
 * @param {{ mes: number, ano: number }} mesReferencia
 * @returns {{ codigoSaida: number, saida: object }}
 */
export function montarResultado(codigo, stdout, mesReferencia) {
  const linhas = lerLinhas(stdout);
  const vinculos = linhas.filter(({ tipo }) => tipo === "vinculo").map(montarVinculo);
  const relato = linhas.find(({ tipo }) => tipo === "relato");

  if (codigo !== 0 || !relato) {
    const comando = `dotnet ${argumentosAgente(mesReferencia).join(" ")}`;
    return { codigoSaida: 1, saida: { falha: { codigo, mensagem: MENSAGEM_FALHA, comando }, vinculos } };
  }

  const sugestoes = new Map(
    linhas.filter(({ tipo }) => tipo === "sugestao").map((sugestao) => [sugestao.idTransacao, sugestao]),
  );

  return {
    codigoSaida: 0,
    saida: {
      pendentes: relato.pendentes.map((pendente) => montarPendente(pendente, sugestoes.get(pendente.idTransacao))),
      vinculos,
      semSugestao: relato.semSugestao.map(({ idTransacao }) => idTransacao),
      naoAvaliadas: relato.naoAvaliadas,
      aceitas: relato.aceitas,
      vinculadas: relato.vinculadas,
      tokensEntrada: relato.tokensEntrada,
      tokensSaida: relato.tokensSaida,
    },
  };
}

/** Só as linhas que são um objeto JSON; o resto, como o que o build imprime, é descartado. */
function lerLinhas(stdout) {
  return stdout.split(/\r?\n/).flatMap((linha) => {
    try {
      const objeto = JSON.parse(linha);
      return objeto !== null && typeof objeto === "object" ? [objeto] : [];
    } catch {
      return [];
    }
  });
}

// Campo a campo, para que um campo novo do agente só chegue à conversa quando alguém o incluir aqui.
function montarVinculo({ origem, idTransacao, idDespesa, confianca }) {
  return { origem, idTransacao, idDespesa, confianca };
}

function montarPendente({ idTransacao, idDespesa, falha }, sugestao) {
  return {
    idTransacao,
    idDespesa,
    falha,
    confianca: sugestao?.confianca,
    criterios: sugestao?.criterios,
    alternativas: sugestao?.alternativas,
  };
}

// Sem stdin e stderr de terminal, o agente não pergunta nada, e as sugestões saem pendentes no relato.
function rodarAgente(mesReferencia, { comando, argumentosIniciais }) {
  const raiz = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
  return new Promise((concluir) => {
    const argumentos = [...argumentosIniciais, ...argumentosAgente(mesReferencia)];
    const processo = spawn(comando, argumentos, { cwd: raiz, stdio: ["ignore", "pipe", "ignore"] });
    const trechos = [];
    processo.stdout.on("data", (trecho) => trechos.push(trecho));
    processo.on("error", () => concluir({ codigo: null, stdout: "" }));
    processo.on("close", (codigo) => concluir({ codigo, stdout: Buffer.concat(trechos).toString() }));
  });
}

/**
 * @param {string[]} argumentos
 * @param {{ comando: string, argumentosIniciais: string[] }} agente o processo que recebe os argumentos do dotnet;
 * só os testes o trocam
 * @returns {Promise<number>} o código de saída do script
 */
export async function principal(argumentos, agente = AGENTE) {
  const mesReferencia = lerArgumentos(argumentos);
  if (!mesReferencia) {
    console.error(USO);
    return 2;
  }

  const { codigo, stdout } = await rodarAgente(mesReferencia, agente);
  const { codigoSaida, saida } = montarResultado(codigo, stdout, mesReferencia);
  console.log(JSON.stringify(saida, null, 2));
  return codigoSaida;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  process.exitCode = await principal(process.argv.slice(2));
}
