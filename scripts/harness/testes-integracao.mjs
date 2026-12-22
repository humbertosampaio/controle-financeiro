// Roda as suítes de integração afetadas pelos arquivos alterados, em paralelo. Usado pelo pre-push e
// pelo passo 2 da revisar-mudanca, depois do build e dos testes de unidade: os comandos usam --no-build.
// Quais suítes e com que filtro vem do testes-afetados.mjs.
//
// Uso: node scripts/harness/testes-integracao.mjs <arquivo>...   (ou a lista no stdin, um por linha)
//      node scripts/harness/testes-integracao.mjs --todos         (as duas suítes inteiras)
// Saída: a saída de cada suíte em bloco, sem misturar, e um resumo com o tempo de cada uma. Sai com 1
// se alguma suíte falhar ou se o Docker estiver parado quando há suíte a rodar.

import { spawn, spawnSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { filtroDotnet, mcpAfetado, testesAfetados } from "./testes-afetados.mjs";

// O logger em minimal imprime cada teste que falhou com a mensagem; o -v q sozinho só daria o nome.
const opcoes = ["--no-build", "--nologo", "-v", "q", "--logger", "console;verbosity=minimal"];

/**
 * @param {string[]} arquivos caminhos relativos à raiz do repositório
 * @param {{ todos?: boolean }} [opcao] todos: as duas suítes inteiras, sem olhar os arquivos
 * @returns {{ suite: string, filtro: string | null, argumentos: string[] }[]} um dotnet test por suíte
 */
export function comandosIntegracao(arquivos, { todos = false } = {}) {
  const comandos = [];

  const afetados = todos ? "todos" : testesAfetados(arquivos);
  if (afetados !== "nenhum") {
    const filtro = afetados === "todos" ? null : filtroDotnet(afetados);
    comandos.push(comando("ControleFinanceiro.WebApi.Tests", filtro));
  }

  if (todos || mcpAfetado(arquivos)) comandos.push(comando("ControleFinanceiro.Mcp.Tests", null));

  return comandos;
}

function comando(suite, filtro) {
  const argumentos = ["test", `tests/${suite}`, ...opcoes];
  if (filtro) argumentos.push("--filter", filtro);
  return { suite, filtro, argumentos };
}

/** O comando para rodar a suíte de novo à mão, sem as opções de saída. */
function reproducao({ suite, filtro }) {
  return `dotnet test tests/${suite}${filtro ? ` --filter "${filtro}"` : ""}`;
}

function rodar(raiz, { argumentos }) {
  const inicio = performance.now();
  return new Promise((concluir) => {
    const processo = spawn("dotnet", argumentos, { cwd: raiz });
    const saida = [];
    processo.stdout.on("data", (trecho) => saida.push(trecho));
    processo.stderr.on("data", (trecho) => saida.push(trecho));
    processo.on("error", (erro) => saida.push(Buffer.from(`${erro.message}\n`)));
    processo.on("close", (codigo) =>
      concluir({ ok: codigo === 0, segundos: (performance.now() - inicio) / 1000, saida: Buffer.concat(saida).toString() }));
  });
}

async function principal(argumentos) {
  const todos = argumentos.includes("--todos");
  const arquivos = todos ? [] : argumentos.length ? argumentos : readFileSync(0, "utf8").split("\n");
  const comandos = comandosIntegracao(arquivos, { todos });

  if (!comandos.length) {
    console.log("Nenhuma suíte de integração afetada.");
    return 0;
  }

  if (spawnSync("docker", ["info"], { stdio: "ignore" }).status !== 0) {
    console.error("Há testes de integração a rodar, e eles precisam do Docker: inicie o Docker e tente de novo.");
    return 1;
  }

  const raiz = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
  console.log(`Rodando em paralelo: ${comandos.map(({ suite }) => suite).join(", ")}`);
  const resultados = await Promise.all(comandos.map((c) => rodar(raiz, c)));

  for (const [i, c] of comandos.entries()) {
    console.log(`\n===== ${c.suite}${c.filtro ? ` (filtro: ${c.filtro})` : ""} =====`);
    process.stdout.write(resultados[i].saida);
  }

  console.log("\n===== Resumo =====");
  for (const [i, c] of comandos.entries()) {
    const { ok, segundos } = resultados[i];
    console.log(`${ok ? "ok    " : "FALHOU"} ${c.suite} em ${Math.round(segundos)} s${ok ? "" : `: rode ${reproducao(c)}`}`);
  }

  return resultados.every(({ ok }) => ok) ? 0 : 1;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  process.exitCode = await principal(process.argv.slice(2));
}
