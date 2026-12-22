// Testes do script que roda as suítes de integração afetadas em paralelo, no pre-push e na
// revisar-mudanca. Cobrem os comandos montados e a linha de comando que não aciona nenhuma suíte; a
// execução real das suítes é conferida pelo uso no pre-push e na revisão.
//
// node scripts/harness/testes-integracao.test.mjs

import { test } from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { comandosIntegracao } from "./testes-integracao.mjs";

const opcoes = ["--no-build", "--nologo", "-v", "q", "--logger", "console;verbosity=minimal"];
const webApi = ["test", "tests/ControleFinanceiro.WebApi.Tests", ...opcoes];
const mcp = ["test", "tests/ControleFinanceiro.Mcp.Tests", ...opcoes];

test("nada de integração: nenhum comando", () => {
  assert.deepEqual(comandosIntegracao(["docs/harness.md", "tests/ControleFinanceiro.Domain.Tests/X.cs"]), []);
  assert.deepEqual(comandosIntegracao([]), []);
});

test("endpoint: só a WebApi, com o filtro do endpoint", () => {
  const filtro = "FullyQualifiedName~ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar.";

  assert.deepEqual(comandosIntegracao(["src/ControleFinanceiro.WebApi/Endpoints/Usuarios/Cadastrar/A.cs"]), [
    { suite: "ControleFinanceiro.WebApi.Tests", filtro, argumentos: [...webApi, "--filter", filtro] },
  ]);
});

test("servidor MCP: só a do servidor, inteira", () => {
  assert.deepEqual(comandosIntegracao(["src/ControleFinanceiro.Mcp/Program.cs"]), [
    { suite: "ControleFinanceiro.Mcp.Tests", filtro: null, argumentos: mcp },
  ]);
});

test("domínio: as duas suítes, inteiras", () => {
  assert.deepEqual(comandosIntegracao(["src/ControleFinanceiro.Domain/Marcador.cs"]), [
    { suite: "ControleFinanceiro.WebApi.Tests", filtro: null, argumentos: webApi },
    { suite: "ControleFinanceiro.Mcp.Tests", filtro: null, argumentos: mcp },
  ]);
});

test("--todos: as duas suítes, inteiras, sem olhar os arquivos", () => {
  assert.deepEqual(comandosIntegracao(["docs/harness.md"], { todos: true }), [
    { suite: "ControleFinanceiro.WebApi.Tests", filtro: null, argumentos: webApi },
    { suite: "ControleFinanceiro.Mcp.Tests", filtro: null, argumentos: mcp },
  ]);
});

test("linha de comando sem suíte afetada não roda nada e sai com 0", () => {
  const script = "scripts/harness/testes-integracao.mjs";
  const porArgumento = execFileSync("node", [script, "docs/harness.md"], { encoding: "utf8" });
  assert.equal(porArgumento.trim(), "Nenhuma suíte de integração afetada.");

  const porStdin = execFileSync("node", [script], { input: "src/CLAUDE.md\n", encoding: "utf8" });
  assert.equal(porStdin.trim(), "Nenhuma suíte de integração afetada.");
});
