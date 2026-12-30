# Controle Financeiro

Organizador financeiro pessoal: importa pelo Open Finance (Pluggy) os extratos e as faturas de vários bancos, cadastra renda e despesas fixas, vincula cada transação à despesa que ela pagou e mostra o balanço do mês num lugar só. Por enquanto é de um usuário só (o dono do repositório).

**O centro do MVP é o servidor MCP e o agente de conciliação**, não o CRUD. A integração com Open Finance (Pluggy), a B3, metas e o frontend vêm depois. Na dúvida sobre prioridade, a pergunta é: isso aproxima o agente de conciliar transações reais com uma taxa de acerto medida?

## Solução

.NET 11, com o SDK fixado no `global.json`, `ControleFinanceiro.slnx` na raiz, pacotes centralizados em `Directory.Packages.props` com `TreatWarningsAsErrors`.

| Projeto | Papel | Depende de |
|---|---|---|
| `src/ControleFinanceiro.Domain` | Agregados, value objects, serviços de domínio | nada de infraestrutura |
| `src/ControleFinanceiro.Application` | Portas (`IUnitOfWork`), validação de entrada, tipos de saída para o modelo (`IA/Saida/`, e as leituras que vão ao modelo em `IA/Leituras/`) | Domain |
| `src/ControleFinanceiro.Infrastructure.Pluggy` | Adaptador do Open Finance pela Pluggy | Application |
| `src/ControleFinanceiro.Infrastructure.Persistence` | EF Core + Postgres, repositórios, migrations | Domain, Application |
| `src/ControleFinanceiro.WebApi` | Endpoints FastEndpoints | Application, Persistence, Pluggy |
| `src/ControleFinanceiro.Mcp` | Servidor MCP local por stdio, iniciado pelo cliente MCP | Application, Persistence, Pluggy, Observabilidade |
| `src/ControleFinanceiro.Agente` | Agente de conciliação, cliente do servidor MCP publicado | Application |
| `src/ControleFinanceiro.Agente.Cli` | Host de linha de comando do agente | Agente, Observabilidade |
| `src/ControleFinanceiro.Worker` | Processo que trata as mensagens do outbox pelos tratadores dos eventos | Application, Persistence, Pluggy |
| `src/ControleFinanceiro.AppHost` | Aspire: sobe o Postgres, o Seq, a API e o worker localmente | — |
| `src/ControleFinanceiro.ServiceDefaults` | Telemetria e health checks do Aspire | Observabilidade |
| `src/ControleFinanceiro.Observabilidade` | Serilog dos hosts e envio do log ao Seq | — |
| `src/ControleFinanceiro.Analyzers` | Analisadores Roslyn das convenções, ligados em todo projeto pelo `Directory.Build.props` | — |
| `tests/ControleFinanceiro.Domain.Tests` | Domínio | Domain |
| `tests/ControleFinanceiro.Infrastructure.Pluggy.Tests` | Tradução das respostas da Pluggy; sem Docker | Pluggy, Tests.Shared |
| `tests/ControleFinanceiro.WebApi.Tests` | Endpoints e outbox: API em memória + Postgres e Pluggy simulada (WireMock) do Testcontainers | WebApi, Worker, Tests.Shared |
| `tests/ControleFinanceiro.Mcp.Tests` | Servidor MCP e o agente contra ele: processo real + Postgres do Testcontainers | Mcp, Agente, Tests.Shared |
| `tests/ControleFinanceiro.Agente.Tests` | Regras puras do agente; sem Docker | Agente, Tests.Shared |
| `tests/ControleFinanceiro.Worker.Tests` | Validação das opções do worker; sem Docker | Worker, Tests.Shared |
| `tests/ControleFinanceiro.SaidaModelo.Tests` | Saída para o modelo, fronteira e dependências entre camadas (ArchUnitNET); sem Docker | Mcp, Agente, Agente.Cli, Pluggy, WebApi, Worker, Tests.Shared |
| `tests/ControleFinanceiro.Observabilidade.Tests` | Envio ao Seq e ao dashboard, contra um Seq falso; sem Docker | Observabilidade, ServiceDefaults, Tests.Shared |
| `tests/ControleFinanceiro.Analyzers.Tests` | Analisadores, com trechos de código compilados em memória; sem Docker | Analyzers, Tests.Shared |
| `tests/ControleFinanceiro.Tests.Shared` | Customizações do AutoFixture e o Seq falso | Domain |

## Regras invioláveis

Discordar de uma regra é motivo para conversar, não para contorná-la no código.

1. **Dados financeiros reais nunca entram no git.** Respostas da Pluggy, dumps e backups do banco e qualquer arquivo de banco ficam em `dados/` (ignorada), assim como `*.ofx`, `*.csv`, `*.xlsx`, `*.dump`, `*.backup`, `*.sql` (fora os scripts de `desenvolvimento-local/`) e bancos locais. Teste usa dado fictício montado em memória, nunca copiado de `dados/` nem de uma resposta real. Não copie trechos de `dados/` para código, teste, issue, PR ou commit.
2. **Secrets ficam em User Secrets**, nunca em `appsettings*.json`, código ou docs. Isso vale para a senha do Postgres, a chave da Anthropic e as credenciais da Pluggy.
3. **O modelo recebe o mínimo.** Das transações vão ao Claude só descrição, valor e data (e o indispensável, justificado no plano da issue, ou no corpo dela sem plano, e repetido no PR), sempre por um tipo de `Application/IA/Saida` (`ISaidaModelo`), que mascara os documentos; número de conta e agência nunca saem. O detalhe, a exceção e o risco aceito estão em `src/ControleFinanceiro.Application/IA/CLAUDE.md`.
4. **O domínio não conhece infraestrutura.** `ControleFinanceiro.Domain` não referencia EF Core, ASP.NET nem Npgsql (o `DependenciasCamadasTests` confere). Mapeamento fica em `IEntityTypeConfiguration` na Persistence.
5. **Falha prevista do fluxo é `Result` ou `Result<T>`**, em qualquer camada, e não `bool`, `null` ou exceção (CSharpFunctionalExtensions). Exceção fica para erro de sistema ([padrões de domínio, §5](docs/padroes-de-dominio.md#5-falhas)).
6. **Ids fortemente tipados** com Vogen, gerados no domínio (`FromNewVersion7Guid`, ou calculado no `IdDespesa.DaRecorrente`), nunca um primitivo na API pública do domínio ([§7](docs/padroes-de-dominio.md#7-value-objects-e-ids)).
7. **Integração externa entra por porta + adaptador**: a porta mora no Domain ou na Application, o adaptador na infraestrutura: a `IFonteOpenFinance` é a porta e a Pluggy, o adaptador.
8. **Migration que apaga ou renomeia coluna ou tabela pede confirmação** antes de ser gerada (a `revisar-mudanca` procura no diff).

## Fluxo de trabalho

1. **Toda mudança de comportamento nasce de uma issue** (`.github/ISSUE_TEMPLATE/`), menos typo, comentário ou doc isolado.
2. **Branch a partir da `main` atualizada**, `<tipo>/<numero-da-issue>-<slug>`, com tipo `feat`, `fix`, `chore`, `docs`, `refactor` ou `test` (`feat/7-importar-extrato-pluggy`).
3. **Plano antes do código** em tarefa não trivial (mais de 2 arquivos, classe, endpoint, migration ou integração externa), pela `planejar-issue`, com a aprovação do dono; a `orquestrar-issue` inicia uma sessão por etapa (`implementar-issue`) e uma de fechamento por PR.
4. **Commits em Conventional Commits, em PT-BR**, um por assunto, com `Refs #N` no corpo: `feat(importacao): Importa o extrato da conta pela Pluggy`.
5. **Antes do PR, a `revisar-mudanca`**, no fechamento: gates verdes, uma rodada de revisores e nenhum achado sem decisão do dono, fora o trivial e de total certeza.
6. **PR pela `abrir-pr`**, com `Closes #N` e o ok do dono: com o CI verde, a sessão faz o merge sozinha, com merge commit, e a correção do que nasceu na branch é dobrada no commit original (`--fixup`).
7. **PRs do Dependabot** não nascem de issue nem seguem o nome de branch; o changelog é revisado antes do merge ([docs/harness.md](docs/harness.md#dependabot)).

O manual do ciclo está em [docs/trabalhando-com-ia.md](docs/trabalhando-com-ia.md).

## Onde estão as regras

Os agentes e a `implementar-issue` leem os que valem pelo `scripts/harness/claude-md-aplicaveis.mjs`.

| Assunto | Onde |
|---|---|
| Convenções de C#: nomes, forma do código, conversões, DI, cadeia de `Result` | `src/CLAUDE.md` |
| Testes: onde mora cada um, Docker, dados de teste | `tests/CLAUDE.md` e [docs/testes-com-autofixture.md](docs/testes-com-autofixture.md) |
| Modelagem do domínio | `src/ControleFinanceiro.Domain/CLAUDE.md` e [docs/padroes-de-dominio.md](docs/padroes-de-dominio.md) |
| Regras com gate no build (analisadores CF) | `src/ControleFinanceiro.Analyzers/README.md` |
| Saída para o modelo | `src/ControleFinanceiro.Application/IA/CLAUDE.md` |
| Servidor MCP | `src/ControleFinanceiro.Mcp/CLAUDE.md` e [docs/servidor-mcp.md](docs/servidor-mcp.md) |
| Agente de conciliação | `src/ControleFinanceiro.Agente/CLAUDE.md` e [docs/agente-conciliacao.md](docs/agente-conciliacao.md) |
| Endpoints | `src/ControleFinanceiro.WebApi/CLAUDE.md` |
| Adaptador da Pluggy | `src/ControleFinanceiro.Infrastructure.Pluggy/CLAUDE.md` e [docs/pluggy.md](docs/pluggy.md) |
| EF Core e migrations | `src/ControleFinanceiro.Infrastructure.Persistence/CLAUDE.md` |

Valem no repositório inteiro:

- **PT-BR em tudo**: domínio, identificadores (`Usuario`, `Despesa`, `MesReferencia`), mensagens, commits, issues, PRs e comentários. Termos técnicos consagrados ficam em inglês (`Result`, `Repository`, `Endpoint`, `AggregateRoot`, `DomainEvent`, `EventHandler`, `Dispatcher`).
- **Troca em massa só nos arquivos deste checkout** (`git grep -l`, `git ls-files`), nunca por busca recursiva na raiz: os worktrees de outras sessões ficam em `.claude/`. Depois dela, confira no diff os comentários e os textos, que a troca de um nome também alcança.
- **Linha de comando ou MCP antes do navegador** para ver estado, logs ou dados (`gh`; `aspire describe` e `aspire logs`, no Git Bash por `cmd //c`).
- **Comando para o dono rodar vai pronto e em PowerShell**, sem marcador a preencher, e testado antes quando dá para testar sem gravar nada (uma leitura, um arquivo temporário no container): o script descobre sozinho o que puder (a pasta mais recente, a data), e o que só o dono sabe vem antes do bloco, numa linha que diz de onde tirar o valor.
- **O que só serve ao ambiente local** (preparação da máquina, manutenção do banco local) fica versionado em `desenvolvimento-local/` e serve para qualquer vez, sem citar uma ocasião só.
- **O texto descreve o presente**: documentação, instruções e comentários dizem como as coisas são hoje; o que mudou e por quê fica no commit e no PR.
- **Siga o exemplo existente**: antes de criar algo, inclusive helper de teste, procure o análogo mais próximo e cite-o no plano. Não invente API nem pacote. Dependência nova que simplifique uma operação: sugira, justifique e peça confirmação.

## Comandos

```powershell
dotnet build ControleFinanceiro.slnx
dotnet test ControleFinanceiro.slnx                   # unidade + integração
dotnet test tests/ControleFinanceiro.WebApi.Tests --filter "FullyQualifiedName~ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar."   # um endpoint
dotnet run --project src/ControleFinanceiro.AppHost   # Postgres, Seq, API e worker; dashboard do Aspire no console
dotnet run --project src/ControleFinanceiro.Worker    # só o worker, contra o banco dos User Secrets
pwsh scripts/CoverageReport.ps1                       # relatório de cobertura em coveragereport/
node scripts/harness/guardrail.test.mjs               # testes do guardrail
dotnet tool restore                                   # dotnet-ef local, na versão do EF (dotnet-tools.json)
dotnet ef migrations has-pending-model-changes --project src/ControleFinanceiro.Infrastructure.Persistence   # modelo mudou sem migration?
```

Os testes de integração, o `pre-push` e a cobertura precisam do **Docker** rodando: sem ele, a suíte de integração falha (não é pulada).

Antes de rodar o AppHost pela primeira vez: [desenvolvimento-local/ambiente-local.md](desenvolvimento-local/ambiente-local.md).

## Harness

O guardrail (`scripts/harness/guardrail.mjs`) bloqueia o erro caro, os agentes de `.claude/agents/` revisam e só reportam, e os gates (`.githooks/` e o CI) conferem cada commit e PR; ative os hooks uma vez por clone com `git config core.hooksPath .githooks`. As skills `planejar-issue`, `orquestrar-issue`, `implementar-issue`, `revisar-mudanca` e `abrir-pr` encadeiam tudo. Detalhes em [docs/harness.md](docs/harness.md).

**Refino contínuo.** Quando o dono te corrigir, ou sugerir algo com que você concorde, pergunte-se o que nas instruções poderia ser diferente para você ter acertado de cara, e proponha no chat o texto e o lugar. Com o ok dele, a mudança vira um commit `docs(harness)` próprio na branch da issue em andamento ([docs/harness.md](docs/harness.md#refino-contínuo)).

## GitHub

Repositório público `humbertosampaio/controle-financeiro`, sob a licença MIT (`LICENSE`). Trabalho organizado em Issues (labels `tipo:*`, `fase:*`, `area:*`) e num GitHub Project. Toda issue é sub-issue de um épico de fase, e só os épicos ficam sem pai: a label `fase:*` sozinha não vincula (`gh api repos/{owner}/{repo}/issues/<epico>/sub_issues -X POST -F sub_issue_id=<id numérico>`).
