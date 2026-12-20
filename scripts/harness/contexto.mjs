// Aviso de contexto do Claude Code: hook PostToolUse e UserPromptSubmit.
//
// Lê o fim da transcrição da sessão (transcript_path), acha o último `usage` do assistente na conversa
// principal e soma input_tokens + cache_read_input_tokens + cache_creation_input_tokens: é o contexto
// que o modelo recebeu na última chamada. Ao passar de um limiar, devolve additionalContext com o
// aviso, uma vez por limiar por sessão (o estado fica num arquivo por session_id no diretório
// temporário). Num subagente (agent_id na entrada) não faz nada.
//
// O formato da transcrição é interno do Claude Code e pode mudar: por isso qualquer erro, ou nenhum
// `usage` achado, sai sem saída (falha aberta). A garantia de não estourar o teto é o dimensionamento
// das etapas no plano; este aviso só ajuda.

import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { pathToFileURL } from "node:url";

// Do fim da transcrição só se lê este tanto: o último `usage` está nas últimas linhas, e ler o
// arquivo inteiro (vários MB numa sessão longa) a cada ferramenta deixaria a sessão lenta.
const BYTES_DO_FIM = 1024 * 1024;

// Em ordem crescente. A compactação automática dispara perto de ~367K, com a janela de 400K.
const LIMIARES = [
  {
    tokens: 280_000,
    aviso: (k) =>
      `[contexto] A sessão está em ~${k}K tokens de contexto, perto do teto (~367K, onde a compactação automática dispara). Conclua o passo atual e passe adiante: numa sessão de implementação, faça o commit do passo e relate à orquestradora em que passo parou.`,
  },
  {
    tokens: 330_000,
    aviso: (k) =>
      `[contexto] A sessão está em ~${k}K tokens de contexto, muito perto da compactação automática (~367K). Pare depois deste commit e relate em que passo parou: a orquestradora inicia outra sessão para o resto.`,
  },
];

function totalDoUso(uso) {
  return (uso.input_tokens ?? 0) + (uso.cache_read_input_tokens ?? 0) + (uso.cache_creation_input_tokens ?? 0);
}

// Último contexto medido no texto de uma transcrição (JSON por linha), ou null. A primeira linha pode
// chegar cortada pela leitura do fim, e uma linha quebrada se ignora. Mensagem de subagente
// (isSidechain) não conta, nem uso zerado (as mensagens sintéticas, de erro, vêm com tudo em zero).
function ultimoContexto(texto) {
  const linhas = texto.split("\n");
  for (let i = linhas.length - 1; i >= 0; i--) {
    const linha = linhas[i];
    if (!linha.includes('"usage"')) continue;
    let registro;
    try {
      registro = JSON.parse(linha);
    } catch {
      continue;
    }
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

function lerAvisados(arquivo) {
  try {
    const avisados = JSON.parse(fs.readFileSync(arquivo, "utf8"));
    return Array.isArray(avisados) ? avisados : [];
  } catch {
    return [];
  }
}

// Devolve o aviso a dar agora, ou null. Com mais de um limiar passado de uma vez, só o aviso do maior
// sai, e todos ficam marcados: o aviso do menor já não diria nada de novo.
function avaliar(entrada, { dirEstado = os.tmpdir(), bytes = BYTES_DO_FIM } = {}) {
  if (!entrada || entrada.agent_id) return null;
  if (!entrada.transcript_path || !entrada.session_id) return null;

  const contexto = ultimoContexto(lerFim(entrada.transcript_path, bytes));
  if (contexto === null) return null;

  const arquivo = arquivoDeEstado(dirEstado, entrada.session_id);
  const avisados = lerAvisados(arquivo);
  const novos = LIMIARES.filter((l) => contexto >= l.tokens && !avisados.includes(l.tokens));
  if (novos.length === 0) return null;

  fs.writeFileSync(arquivo, JSON.stringify([...avisados, ...novos.map((l) => l.tokens)]));
  return novos.at(-1).aviso(Math.round(contexto / 1000));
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
