// Testes do script que roda o agente de conciliação para a skill fechar-mes: os argumentos, o que sai da
// saída do agente e o texto da falha. Nenhum roda o agente de verdade: um processo falso fica no lugar dele, e a
// execução real é conferida no fechamento.
//
// node scripts/fechamento-mes/conciliar-mes.test.mjs

import { test } from "node:test";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { tmpdir } from "node:os";
import { resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { argumentosAgente, lerArgumentos, montarResultado } from "./conciliar-mes.mjs";

const SENTINELA = "TEXTO-QUE-NAO-PODE-SAIR";
const mesReferencia = { mes: 11, ano: 2026 };

const sugestao = {
  tipo: "sugestao",
  idTransacao: "transacao-1",
  idDespesa: "despesa-1",
  confianca: "Média",
  criterios: ["Beneficiario", "Data"],
  motivo: SENTINELA,
  alternativas: ["despesa-2"],
};
const vinculo = {
  tipo: "vinculo",
  origem: "automatico",
  idTransacao: "transacao-2",
  idDespesa: "despesa-3",
  confianca: "Alta",
};
const relato = {
  tipo: "relato",
  aceitas: 2,
  vinculadas: 1,
  pendentes: [{ idTransacao: "transacao-1", idDespesa: "despesa-1", falha: null }],
  semSugestao: [{ idTransacao: "transacao-3", motivo: SENTINELA }],
  naoAvaliadas: ["transacao-4"],
  tokensEntrada: 100,
  tokensSaida: 20,
};

const vinculoEsperado = {
  origem: "automatico",
  idTransacao: "transacao-2",
  idDespesa: "despesa-3",
  confianca: "Alta",
};

const saidaAgente = (...linhas) =>
  linhas.map((linha) => (typeof linha === "string" ? linha : JSON.stringify(linha))).join("\r\n");

/** Roda o script sem o dotnet no PATH: se ele tentar rodar o agente, sai com 1. */
function rodarSemDotnet(...argumentos) {
  const script = fileURLToPath(new URL("./conciliar-mes.mjs", import.meta.url));
  return spawnSync(process.execPath, [script, ...argumentos], { encoding: "utf8", env: { PATH: "pasta-inexistente" } });
}

/**
 * Roda o script inteiro com um processo falso no lugar do agente. Ele escreve a sentinela no stderr e fora das linhas
 * esperadas do stdout, as linhas recebidas, e um vínculo que traz o que ele recebeu: os argumentos, a pasta e o stdin.
 */
function rodarComAgenteFalso({ codigo, linhas }) {
  const agenteFalso = `
    const recebido = {
      tipo: "vinculo",
      origem: process.argv.slice(1).join(" "),
      idTransacao: process.cwd(),
      idDespesa: require("node:fs").readFileSync(0, "utf8"),
      confianca: null,
    };
    console.error("${SENTINELA}");
    console.log("${SENTINELA}");
    console.log(JSON.stringify(recebido));
    console.log(${JSON.stringify(saidaAgente(...linhas))});
    process.exitCode = ${codigo};
  `;
  const agente = { comando: process.execPath, argumentosIniciais: ["-e", agenteFalso, "--"] };
  const script = `
    import { principal } from ${JSON.stringify(new URL("./conciliar-mes.mjs", import.meta.url).href)};
    process.exitCode = await principal(["11", "2026"], ${JSON.stringify(agente)});
  `;
  return spawnSync(process.execPath, ["--input-type=module", "-e", script], {
    cwd: tmpdir(), // fora da raiz, para o teste ver que é o script que a escolhe
    encoding: "utf8",
    input: SENTINELA,
  });
}

const vinculoRecebido = {
  origem: "run --project src/ControleFinanceiro.Agente.Cli -- 11 2026",
  idTransacao: resolve(fileURLToPath(new URL("../..", import.meta.url))),
  idDespesa: "",
  confianca: null,
};

test("a conciliação sai campo a campo, com a sugestão de cada pendente", () => {
  assert.deepEqual(montarResultado(0, saidaAgente(sugestao, vinculo, relato), mesReferencia), {
    codigoSaida: 0,
    saida: {
      pendentes: [
        {
          idTransacao: "transacao-1",
          idDespesa: "despesa-1",
          falha: null,
          confianca: "Média",
          criterios: ["Beneficiario", "Data"],
          alternativas: ["despesa-2"],
        },
      ],
      vinculos: [vinculoEsperado],
      semSugestao: ["transacao-3"],
      naoAvaliadas: ["transacao-4"],
      aceitas: 2,
      vinculadas: 1,
      tokensEntrada: 100,
      tokensSaida: 20,
    },
  });
});

test("cada pendente leva a sugestão da própria transação, e a falha do servidor", () => {
  const outra = { ...sugestao, idTransacao: "transacao-5", confianca: "Baixa", criterios: ["Valor"], alternativas: [] };
  const pendentes = [{ idTransacao: "transacao-5", idDespesa: "despesa-5", falha: "Recusado." }, ...relato.pendentes];

  const { saida } = montarResultado(0, saidaAgente(sugestao, outra, { ...relato, pendentes }), mesReferencia);

  assert.deepEqual(
    saida.pendentes.map(({ idTransacao, falha, confianca, criterios }) => ({ idTransacao, falha, confianca, criterios })),
    [
      { idTransacao: "transacao-5", falha: "Recusado.", confianca: "Baixa", criterios: ["Valor"] },
      { idTransacao: "transacao-1", falha: null, confianca: "Média", criterios: ["Beneficiario", "Data"] },
    ],
  );
});

test("motivo, campo desconhecido, outro tipo e linha que não é JSON não saem, com ou sem falha", () => {
  const comCampoNovo = (linha) => ({ ...linha, campoNovo: SENTINELA });
  const stdout = saidaAgente(
    SENTINELA,
    `"${SENTINELA}"`,
    "null",
    { tipo: "outro", texto: SENTINELA },
    comCampoNovo(sugestao),
    comCampoNovo(vinculo),
    { ...comCampoNovo(relato), pendentes: relato.pendentes.map(comCampoNovo) },
  );

  for (const codigo of [0, 1]) {
    const { saida } = montarResultado(codigo, stdout, mesReferencia);
    assert.ok(!JSON.stringify(saida).includes(SENTINELA));
  }
});

test("agente que falha, ou que termina sem o relato, sai com a mensagem fixa e os vínculos já gravados", () => {
  const casos = [
    { codigo: 1, stdout: saidaAgente(sugestao, vinculo) },
    { codigo: 3762504530, stdout: saidaAgente(sugestao, vinculo, relato) },
    { codigo: 0, stdout: saidaAgente(sugestao, vinculo, '{"tipo":"relato","aceitas":') },
  ];

  for (const { codigo, stdout } of casos) {
    assert.deepEqual(montarResultado(codigo, stdout, mesReferencia), {
      codigoSaida: 1,
      saida: {
        falha: {
          codigo,
          mensagem:
            "O agente não terminou a conciliação. Para ver o erro, rode o comando no terminal, na raiz do repositório.",
          comando: "dotnet run --project src/ControleFinanceiro.Agente.Cli -- 11 2026",
        },
        vinculos: [vinculoEsperado],
      },
    });
  }
});

test("os argumentos são exatamente um mês e um ano de quatro dígitos", () => {
  assert.deepEqual(lerArgumentos(["1", "2026"]), { mes: 1, ano: 2026 });
  assert.deepEqual(lerArgumentos(["09", "2026"]), { mes: 9, ano: 2026 });
  assert.deepEqual(lerArgumentos(["12", "2026"]), { mes: 12, ano: 2026 });

  const invalidos = [
    [],
    ["11"],
    ["11", "2026", "extra"],
    ["avaliar", "11", "2026"],
    ["avaliar", "2026"],
    ["0", "2026"],
    ["13", "2026"],
    ["-1", "2026"],
    ["11", "26"],
    ["11", "0026"],
    ["11", "20260"],
    ["11", "12026"],
    ["2026", "11"],
    ["11", "2026; dir"],
  ];
  for (const argumentos of invalidos) assert.equal(lerArgumentos(argumentos), null, argumentos.join(" "));
});

test("o agente recebe só o mês e o ano", () => {
  assert.deepEqual(argumentosAgente(mesReferencia), [
    "run",
    "--project",
    "src/ControleFinanceiro.Agente.Cli",
    "--",
    "11",
    "2026",
  ]);
});

test("argumento inválido e avaliar saem com 2 e o uso, sem rodar o agente", () => {
  for (const argumentos of [["avaliar", "11", "2026"], ["13", "2026"], []]) {
    const { status, stdout, stderr } = rodarSemDotnet(...argumentos);
    assert.equal(status, 2);
    assert.equal(stdout, "");
    assert.match(stderr, /^Uso: /);
  }
});

test("agente que nem começa sai com 1 e a mesma falha, sem código", () => {
  const { status, stdout, stderr } = rodarSemDotnet("11", "2026");

  assert.equal(status, 1);
  assert.equal(stderr, "");
  assert.equal(JSON.parse(stdout).falha.codigo, null);
});

test("agente que termina sai com 0 e a conciliação, sem o stderr dele, rodado na raiz e sem stdin", () => {
  const { status, stdout, stderr } = rodarComAgenteFalso({ codigo: 0, linhas: [sugestao, vinculo, relato] });

  assert.equal(status, 0);
  assert.equal(stderr, "");
  assert.ok(!stdout.includes(SENTINELA));
  const saida = JSON.parse(stdout);
  assert.deepEqual(saida.vinculos, [vinculoRecebido, vinculoEsperado]);
  assert.equal(saida.pendentes[0].confianca, "Média");
  assert.equal(saida.aceitas, 2);
});

test("agente que falha sai com 1, o código dele e os vínculos, sem o stderr dele", () => {
  const { status, stdout, stderr } = rodarComAgenteFalso({ codigo: 3, linhas: [sugestao, vinculo] });

  assert.equal(status, 1);
  assert.equal(stderr, "");
  assert.ok(!stdout.includes(SENTINELA));
  const saida = JSON.parse(stdout);
  assert.equal(saida.falha.codigo, 3);
  assert.deepEqual(saida.vinculos, [vinculoRecebido, vinculoEsperado]);
});
