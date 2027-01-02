// Testes do script que escolhe os testes de integração do pre-push e da revisar-mudanca.
// Cobrem os dois lados: deixar de rodar um teste afetado e rodar a suíte inteira sem necessidade.
//
// node scripts/harness/testes-afetados.test.mjs

import { test } from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { filtroDotnet, mcpAfetado, testesAfetados } from "./testes-afetados.mjs";

const casos = [
  // endpoint: só a pasta espelhada
  [["src/ControleFinanceiro.WebApi/Endpoints/Usuarios/Cadastrar/CadastrarUsuarioValidator.cs"],
    ["ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar"]],
  [["src\\ControleFinanceiro.WebApi\\Endpoints\\Usuarios\\Cadastrar\\CadastrarUsuarioMapper.cs"],
    ["ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar"]],
  [["tests/ControleFinanceiro.WebApi.Tests/Usuarios/Cadastrar/CadastrarUsuarioEndpointTests.cs"],
    ["ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar"]],
  // dois endpoints: os dois, sem repetir
  [[
    "src/ControleFinanceiro.WebApi/Endpoints/Usuarios/Cadastrar/CadastrarUsuarioEndpoint.cs",
    "src/ControleFinanceiro.WebApi/Endpoints/Usuarios/Cadastrar/CadastrarUsuarioRequest.cs",
    "src/ControleFinanceiro.WebApi/Endpoints/Despesas/Vincular/VincularDespesaEndpoint.cs",
  ], ["ControleFinanceiro.WebApi.Tests.Despesas.Vincular", "ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar"]],
  // persistência, pipeline e infraestrutura dos testes: tudo
  [["src/ControleFinanceiro.Infrastructure.Persistence/Migrations/20260323041817_Initial.cs"], "todos"],
  [["src/ControleFinanceiro.Infrastructure.Persistence/Usuarios/UsuarioConfiguration.cs"], "todos"],
  [["src/ControleFinanceiro.WebApi/Program.cs"], "todos"],
  [["src/ControleFinanceiro.Worker/Eventos/EventDispatcher.cs"], "todos"],
  [["src/ControleFinanceiro.Infrastructure.Pluggy/FontePluggy.cs"], "todos"],
  [["src/ControleFinanceiro.AppHost/Resources/postgres.Dockerfile"], "todos"],
  [["tests/ControleFinanceiro.WebApi.Tests/Infraestrutura/ApiCollection.cs"], "todos"],
  [["tests/ControleFinanceiro.Tests.Shared.Api/Infraestrutura/ApiComPostgresFixture.cs"], "todos"],
  // não é pasta espelhada: o ApiFixture aplica a customização em todos os testes
  [["tests/ControleFinanceiro.Tests.Shared.Api/Usuarios/Cadastrar/CadastrarUsuarioRequestCustomization.cs"], "todos"],
  [["tests/ControleFinanceiro.Tests.Shared/AutoFixture/DomainFixture.cs"], "todos"],
  [["Directory.Packages.props"], "todos"],
  [["src/ControleFinanceiro.WebApi/Endpoints/Usuarios/Cadastrar/X.cs", "src/ControleFinanceiro.Infrastructure.Persistence/X.cs"], "todos"],
  // regra de domínio e validators compartilhados mudam a resposta dos endpoints: tudo
  [["src/ControleFinanceiro.Domain/Shared/ValueObjects/SufixoCartao.cs"], "todos"],
  [["src/ControleFinanceiro.Application/Validation/CustomValidators.cs"], "todos"],
  // nada de integração: testes de domínio, docs, harness
  [["tests/ControleFinanceiro.Domain.Tests/Usuarios/UsuarioTests.cs"], "nenhum"],
  [["tests/ControleFinanceiro.Infrastructure.Pluggy.Tests/X.cs"], "nenhum"],
  [["docs/harness.md", "CLAUDE.md", ".githooks/pre-push"], "nenhum"],
  // CLAUDE.md de pasta é instrução, não código: nada, mesmo numa pasta que aciona tudo
  [["src/CLAUDE.md", "src/ControleFinanceiro.Domain/CLAUDE.md", "tests/CLAUDE.md"], "nenhum"],
  [["src\\ControleFinanceiro.Infrastructure.Persistence\\CLAUDE.md"], "nenhum"],
  [["src/ControleFinanceiro.WebApi/CLAUDE.md", "src/ControleFinanceiro.Domain/Shared/ValueObjects/SufixoCartao.cs"], "todos"],
  // o servidor MCP tem suíte própria: não aciona a da WebApi
  [["src/ControleFinanceiro.Mcp/Program.cs"], "nenhum"],
  [["tests/ControleFinanceiro.Mcp.Tests/Servidor/ServidorMcpTests.cs"], "nenhum"],
  [[], "nenhum"],
  [["", "  "], "nenhum"],
];

test("arquivos alterados → testes de integração", () => {
  for (const [arquivos, esperado] of casos) {
    assert.deepEqual(testesAfetados(arquivos), esperado, arquivos.join(", "));
  }
});

test("filtro do dotnet test não pega ação de nome parecido", () => {
  assert.equal(
    filtroDotnet(["ControleFinanceiro.WebApi.Tests.Despesas.Vincular", "ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar"]),
    "FullyQualifiedName~ControleFinanceiro.WebApi.Tests.Despesas.Vincular.|FullyQualifiedName~ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar.",
  );
});

test("arquivos alterados → suíte do servidor MCP", () => {
  const acionam = [
    "src/ControleFinanceiro.Mcp/Program.cs",
    "src\\ControleFinanceiro.Mcp\\Ferramentas\\VerificarServidorFerramenta.cs",
    "tests/ControleFinanceiro.Mcp.Tests/Servidor/ServidorMcpTests.cs",
    "src/ControleFinanceiro.Agente/AgenteConciliacao.cs",
    "src/ControleFinanceiro.Observabilidade/LogSerilog.cs",
    "src/ControleFinanceiro.Domain/Shared/ValueObjects/SufixoCartao.cs",
    "src/ControleFinanceiro.Application/Abstractions/IUsuarioAtual.cs",
    "src/ControleFinanceiro.Infrastructure.Persistence/Migrations/20260323041817_Initial.cs",
    "src/ControleFinanceiro.AppHost/Resources/postgres.Dockerfile",
    "tests/ControleFinanceiro.Tests.Shared/AutoFixture/DomainFixture.cs",
    "tests/Directory.Build.props",
    "Directory.Packages.props",
  ];
  for (const arquivo of acionam) assert.equal(mcpAfetado([arquivo]), true, arquivo);

  const naoAcionam = [
    "src/ControleFinanceiro.WebApi/Program.cs",
    "tests/ControleFinanceiro.WebApi.Tests/Infraestrutura/ApiCollection.cs",
    "tests/ControleFinanceiro.Tests.Shared.Api/Infraestrutura/ApiComPostgresFixture.cs",
    "src/ControleFinanceiro.Agente.Cli/Program.cs",
    "docs/harness.md",
    "src/ControleFinanceiro.Mcp/CLAUDE.md",
    "src/ControleFinanceiro.Application/IA/CLAUDE.md",
    "",
  ];
  for (const arquivo of naoAcionam) assert.equal(mcpAfetado([arquivo]), false, arquivo);
});

test("linha de comando com --mcp imprime todos ou nada", () => {
  const script = "scripts/harness/testes-afetados.mjs";
  const porArgumento = execFileSync("node", [script, "--mcp", "src/ControleFinanceiro.Mcp/Program.cs"], { encoding: "utf8" });
  assert.equal(porArgumento.trim(), "todos");

  const porStdin = execFileSync("node", [script, "--mcp"], { input: "src/ControleFinanceiro.Domain/A.cs\n", encoding: "utf8" });
  assert.equal(porStdin.trim(), "todos");

  const nenhum = execFileSync("node", [script, "--mcp"], { input: "docs/harness.md\n", encoding: "utf8" });
  assert.equal(nenhum, "");
});

test("linha de comando lê argumentos ou stdin", () => {
  const script = "scripts/harness/testes-afetados.mjs";
  const porArgumento = execFileSync("node", [script, "src/ControleFinanceiro.WebApi/Endpoints/Usuarios/Cadastrar/A.cs"], { encoding: "utf8" });
  assert.equal(porArgumento.trim(), "FullyQualifiedName~ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar.");

  const porStdin = execFileSync("node", [script], { input: "src/ControleFinanceiro.WebApi/Program.cs\n", encoding: "utf8" });
  assert.equal(porStdin.trim(), "todos");

  const nenhum = execFileSync("node", [script], { input: "docs/harness.md\n", encoding: "utf8" });
  assert.equal(nenhum, "");
});
