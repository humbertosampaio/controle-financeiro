// Aviso de contexto do Claude Code: hook PostToolUse, UserPromptSubmit e SessionStart (compact).
//
// Em PostToolUse e UserPromptSubmit, lê o fim da transcrição da sessão (transcript_path), acha o último
// `usage` do assistente na conversa principal e soma input_tokens + cache_read_input_tokens +
// cache_creation_input_tokens: é o contexto que o modelo recebeu na última chamada. Ao passar do limiar,
// devolve additionalContext com o aviso, uma vez a cada compactação (o estado fica num arquivo por
// session_id no diretório temporário). Em SessionStart com source "compact", diz o que reler e deixa o
// aviso valer de novo. Num subagente (agent_id na entrada) não faz nada.
//
// O formato da transcrição é interno do Claude Code e pode mudar: por isso qualquer erro, ou nenhum
// `usage` achado, sai sem saída (falha aberta).

import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { pathToFileURL } from "node:url";

// Do fim da transcrição só se lê este tanto: o último `usage` está nas últimas linhas, e ler o
// arquivo inteiro (vários MB numa sessão longa) a cada ferramenta deixaria a sessão lenta.
const BYTES_DO_FIM = 1024 * 1024;

// Abaixo da compactação automática mais cedo já medida, que está na skill planejar-issue ("Etapas").
const LIMIAR = 180_000;

const avisoDoLimiar = (k) =>
  `[contexto] A sessão está em ~${k}K tokens de contexto, e a compactação automática pode vir a qualquer momento. Não pare: deixe em dia o relatório ou o registro da sessão (commits, decisões do dono, desvios e o que falta no passo atual) e continue.`;

const AVISO_DA_COMPACTACAO =
  "[contexto] A conversa foi compactada. Antes de continuar, releia o que houver destes: a skill da sessão, o plano e a sub-issue, o relatório em .claude/relatorios/, o git status e o git log da branch, os arquivos do passo atual e, para eles, os CLAUDE.md das pastas e os guias que o passo usa. Onde o resumo divergir deles, eles vencem. Se o relatório tiver a contagem de compactações, some esta, e siga do ponto em que estava.";

function totalDoUso(uso) {
  return (uso.input_tokens ?? 0) + (uso.cache_read_input_tokens ?? 0) + (uso.cache_creation_input_tokens ?? 0);
}

// Último contexto medido no texto de uma transcrição (JSON por linha), ou null. A primeira linha pode
// chegar cortada pela leitura do fim, e uma linha quebrada se ignora. Mensagem de subagente
// (isSidechain) não conta, nem uso zerado (as mensagens sintéticas, de erro, vêm com tudo em zero). O
// uso anterior à última compactação também não: ele mede uma conversa que já foi resumida.
function ultimoContexto(texto) {
  const linhas = texto.split("\n");
  for (let i = linhas.length - 1; i >= 0; i--) {
    const linha = linhas[i];
    if (!linha.includes('"usage"') && !linha.includes('"compact_boundary"')) continue;
    let registro;
    try {
      registro = JSON.parse(linha);
    } catch {
      continue;
    }
    if (registro?.subtype === "compact_boundary") return null;
    if (registro?.type !== "assistant" || registro.isSidechain) continue;
    const uso = registro.message?.usage;
    if (!uso) continue;
    const total = totalDoUso(uso);
    if (total > 0) return total;
  }
  return null;
}

function lerFim(caminho, bytes) {
  const fd = fs.openSync(caminho, "r");
  try {
    const tamanho = fs.fstatSync(fd).size;
    const inicio = Math.max(0, tamanho - bytes);
    const buffer = Buffer.alloc(tamanho - inicio);
    fs.readSync(fd, buffer, 0, buffer.length, inicio);
    return buffer.toString("utf8");
  } finally {
    fs.closeSync(fd);
  }
}

function arquivoDeEstado(dirEstado, sessionId) {
  const id = String(sessionId).replace(/[^A-Za-z0-9_-]/g, "_");
  return path.join(dirEstado, `claude-contexto-${id}.json`);
}

// Devolve o texto a acrescentar ao contexto agora, ou null.
function avaliar(entrada, { dirEstado = os.tmpdir(), bytes = BYTES_DO_FIM } = {}) {
  if (!entrada || entrada.agent_id || !entrada.session_id) return null;

  const jaAvisado = arquivoDeEstado(dirEstado, entrada.session_id);
  if (entrada.hook_event_name === "SessionStart") {
    if (entrada.source !== "compact") return null;
    fs.rmSync(jaAvisado, { force: true });
    return AVISO_DA_COMPACTACAO;
  }

  if (!entrada.transcript_path || fs.existsSync(jaAvisado)) return null;

  const contexto = ultimoContexto(lerFim(entrada.transcript_path, bytes));
  if (contexto === null || contexto < LIMIAR) return null;

  fs.writeFileSync(jaAvisado, "");
  return avisoDoLimiar(Math.round(contexto / 1000));
}

function main() {
  let raw = "";
  process.stdin.setEncoding("utf8");
  process.stdin.on("data", (chunk) => (raw += chunk));
  process.stdin.on("end", () => {
    try {
      const entrada = JSON.parse(raw);
      const aviso = avaliar(entrada);
      if (!aviso) return;
      process.stdout.write(
        JSON.stringify({
          hookSpecificOutput: {
            hookEventName: entrada.hook_event_name ?? "PostToolUse",
            additionalContext: aviso,
          },
        }),
      );
    } catch {
      // Falha aberta: sem saída, a sessão segue sem aviso.
    }
  });
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? "").href) main();
