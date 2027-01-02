# Harness de IA

Como este repositório faz agentes de IA trabalharem dentro das regras: o que bloqueia, o que revisa e o que confere a cada commit e PR. O [CLAUDE.md](../CLAUDE.md) diz a **regra**; este documento descreve o **mecanismo**.

## Por que existe

As duas falhas mais caras aqui não aparecem no build:

1. **Dado financeiro real no git.** Um extrato commitado, mesmo apagado depois, continua no histórico.
2. **Secret no git.** Chave da Anthropic ou credencial da Pluggy commitada precisa ser trocada.

Regra que vive só em documento não resiste ao volume de código que um agente produz. Por isso cada regra que dá para verificar mecanicamente tem um mecanismo, e a revisão humana fica para o que não dá.

## As três camadas

| Camada | Quando roda | Bloqueia? | Onde |
|---|---|---|---|
| **Guardrail** | a cada comando ou escrita do agente | sim | `.claude/settings.json` → `scripts/harness/guardrail.mjs` |
| **Agentes** | no planejamento, nas etapas e no fechamento | não, reportam | `.claude/agents/` |
| **Gates** | pre-commit, commit-msg, pre-push, CI | sim | `.githooks/`, `.github/workflows/ci.yml` |

O guardrail evita o erro, os agentes acham o que passou, e os gates garantem que nada chegue à `main` sem passar pelos dois.

## Camada 1: guardrail

Hook `PreToolUse` do Claude Code em `Bash`, `PowerShell`, `Write`, `Edit` e `NotebookEdit`. Para cada chamada, responde uma de três coisas:

- **deny:** o agente não executa e recebe o motivo e a alternativa.
- **ask:** a operação é legítima mas guardada; quem confirma é o humano.
- **allow** (sem saída): segue o fluxo normal de permissão.

| deny | ask |
|---|---|
| `git add` de `dados/`, de extrato ou de dump do banco | push forçado (inclusive `--force-with-lease`) |
| `git add --force` (contorna o `.gitignore`) | `reset --hard`, `clean -f`, apagar ou renomear branch, `rebase` |
| `--no-verify` / `git commit -n` | remoção recursiva de arquivos |
| push na `main`, explícito ou a partir dela | `dotnet add/remove package` |
| `dotnet user-secrets list` (imprime secrets) | `dotnet ef database drop/update`, `migrations remove` |
| secret no comando ou no conteúdo escrito | apagar container ou volume do Docker |
| senha em `appsettings*.json` ou `.mcp.json` | escrever migration, `.gitignore`, `Directory.Packages.props` |
| escrever dentro de `dados/` | escrever no próprio harness (`.claude/settings*.json`, `.githooks/`, `scripts/harness/`, CI) |

**deny vence ask:** um secret indo para um arquivo guardado bloqueia, não vira pergunta.

### Ferramentas do servidor MCP que gravam

O guardrail não olha as ferramentas MCP. Quem pede a aprovação do usuário antes de uma ferramenta do `controle-financeiro` gravar são duas travas, e uma ferramenta que grava (`ReadOnly = false`) precisa das duas:

- **a meta `anthropic/requiresUserInteraction`** na própria ferramenta (`[McpMeta(...)]`), que o Claude Code no terminal honra em todos os modos, inclusive no auto e no de ignorar permissões;
- **uma regra `ask`** em `permissions` do `.claude/settings.json`, uma por ferramenta, como `mcp__controle-financeiro__confirmar_vinculo` ou `mcp__controle-financeiro__sincronizar_open_finance`. O Claude Code do app desktop ignora a meta no modo auto e só pergunta por causa dela.

A `vincular_automaticamente` também tem as duas, embora o agente a chame sem perguntar: ela só é anunciada com a flag `VinculoAutomatico`, e as travas valem para o Claude Code que a ligue por engano ([servidor-mcp.md](servidor-mcp.md#vínculo-automático)).

Nenhum `allow` do projeto pode cobrir essas ferramentas, nem pelo servidor inteiro (`mcp__controle-financeiro`) nem com curinga. O `FerramentasQueGravamTests` (`tests/ControleFinanceiro.SaidaModelo.Tests/Arquitetura/`) confere as três coisas a partir do `.mcp.json` e do `.claude/settings.json`.

**Falha aberta, de propósito:** erro inesperado no guardrail não bloqueia nada. Um bug nele não pode travar a sessão. Em troca, ele tem testes que cobrem os dois lados: o que tem que ser barrado e o fluxo normal que **não** pode ser barrado. O segundo é o que faz alguém desligar o harness.

```powershell
node scripts/harness/guardrail.test.mjs
```

### Aviso de contexto

Hook `PostToolUse`, `UserPromptSubmit` e `SessionStart` (`scripts/harness/contexto.mjs`) que prepara a sessão para a compactação automática e a orienta depois dela. A sessão não para: uma nova partiria de um contexto parecido e releria as mesmas fontes.

- **O que mede:** o último `usage` do assistente na conversa principal, lido do fim da transcrição (`transcript_path`): `input_tokens + cache_read_input_tokens + cache_creation_input_tokens`, o contexto que o modelo recebeu na última chamada. Mensagem de subagente, uso zerado e uso anterior à última compactação não contam; num subagente (`agent_id` na entrada) o hook não faz nada.
- **Aviso:** em **180K**, "deixe em dia o relatório e continue", uma vez a cada compactação, por `additionalContext`; o estado fica num arquivo por `session_id` no diretório temporário. O limiar fica abaixo da compactação mais cedo já medida, que está na [`planejar-issue`](../.claude/skills/planejar-issue/SKILL.md#etapas).
- **Depois da compactação** (`SessionStart` com `compact`): o hook diz o que reler (skill, plano, sub-issue, relatório, estado do git, arquivos do passo atual e os `CLAUDE.md` e guias que valem para eles), e essas fontes vencem o resumo.
- **O que cada sessão faz** está na [`planejar-issue`](../.claude/skills/planejar-issue/SKILL.md#o-relatório-local), na [`implementar-issue`](../.claude/skills/implementar-issue/SKILL.md#7-relatar), na [`revisar-mudanca`](../.claude/skills/revisar-mudanca/SKILL.md#estado-do-fechamento) e na [`orquestrar-issue`](../.claude/skills/orquestrar-issue/SKILL.md#9-passar-a-vez).
- **Ressalva:** o formato da transcrição é interno do Claude Code e pode mudar numa versão nova, calando o aviso. Por isso o hook falha aberto (qualquer erro, ou nenhum `usage` achado, sai sem saída), e o relatório é atualizado a cada commit, sem depender deste aviso. Também por isso ele não tem teste nem gate: quebrado, só deixa de avisar.

## Camada 2: agentes

Todos respondem em PT-BR e citam `arquivo:linha`. Os revisores só leem e reportam.

| Agente | Foco | Quando roda |
|---|---|---|
| `planejador` | o plano de uma tarefa não trivial | no planejamento, antes do código |
| `autor-de-testes` | os testes que faltam para o código novo | na etapa de implementação, antes do último gate |
| `revisor-comportamento` | faz o que o Entendimento diz, e só isso, no código e no fluxo do harness | na rodada única do fechamento |
| `revisor-testes` | os testes provam o comportamento | na rodada única do fechamento |
| `revisor-dominio` | arquitetura e modelo de domínio | na rodada única do fechamento |
| `revisor-convencoes` | convenções de código e de teste | na rodada única do fechamento |
| `revisor-privacidade` | privacidade, secrets, isolamento por usuário, entrada na borda | na rodada única do fechamento, sempre |
| `revisor-correcoes` | as correções feitas depois da rodada | no fechamento, no lugar de uma rodada nova |

Na rodada, qual revisor roda para qual diff está na tabela da [`revisar-mudanca`](../.claude/skills/revisar-mudanca/SKILL.md#1-o-que-mudou-e-o-entendimento). Os focos se dividem para que cada um leia o diff inteiro do seu ponto de vista, e a rodada é uma só para o PR inteiro, fora os casos do [Estado do fechamento](../.claude/skills/revisar-mudanca/SKILL.md#estado-do-fechamento), porque uma rodada por etapa repetiria a leitura sem ver as junções: o dono já aprova cada commit.

As regras que os agentes cobram moram nos `CLAUDE.md` de pasta e nos guias, não no texto deles. Como não se sabe se o carregamento automático dos `CLAUDE.md` de pasta vale para um subagente, os revisores de comportamento, testes, domínio, convenções e privacidade, o `autor-de-testes`, o `planejador` e a `revisar-mudanca` passam os arquivos do diff (ou os que o plano vai tocar) ao `scripts/harness/claude-md-aplicaveis.mjs` e leem os que ele lista. A `implementar-issue`, sessão principal, passa os da tabela de Arquivos da etapa e lê só os que o carregamento automático ainda não trouxe.

Cada revisor diz até quanto do diff lê inteiro e em que ordem vai acima disso, e presta contas do que leu na **Cobertura** do [relatório](#relatório-do-revisor): revisão que para no meio sem avisar passa a impressão de que tudo foi revisado.

Cada revisor carrega uma lista de **dívidas conhecidas** que não deve reportar. Revisor que repete os mesmos achados a cada PR passa a ser ignorado.

As skills `orquestrar-issue`, `planejar-issue`, `implementar-issue`, `revisar-mudanca` e `abrir-pr` encadeiam agentes e gates ao longo do ciclo de uma issue, cada uma na sua sessão, e a passagem entre elas é só o que está publicado no GitHub e o relatório curto de cada sessão (ver [trabalhando-com-ia.md](trabalhando-com-ia.md#ciclo-de-uma-issue)).

A skill `fechar-mes` não faz parte desse ciclo: ela usa o produto, e não o desenvolve. Conduz o fechamento de um mês pelo servidor MCP e pelo script que roda o agente ([agente-conciliacao.md](agente-conciliacao.md#como-rodar)).

### Relatório do revisor

Os revisores (`revisor-*`) rodam juntos, numa rodada só por PR, cada um num foco. O que vale para todos fica aqui, e cada agente aponta para esta seção e a lê antes de começar:

- **Única revisão do foco.** Nenhum outro revisor olha o que é seu, e a rodada não se repete, fora os casos do [Estado do fechamento](../.claude/skills/revisar-mudanca/SKILL.md#estado-do-fechamento): o que você não ler nem reportar chega ao PR sem revisão.
- **Brief mínimo.** O brief traz o repositório, a branch, a base, o foco e o **Entendimento**: o que a mudança deve fazer, em linguagem de negócio. Julgue o código contra ele e contra as regras escritas. A `Base:` é a `<base>` dos comandos do agente: a `origin/main` ou, quando o PR espera o merge de outro, a branch desse PR. Se o foco listar arquivos, revise só eles, e abra os demais só para entendê-los. O brief não traz decisões, desvios nem justificativas, e um resumo do que foi feito não substitui a leitura do diff. O que uma regra do seu foco condiciona a uma decisão do plano, reporte: a sessão confere no plano ao decidir os achados.
- **Só lê e reporta.** Não edita, não corrige e não lança subagentes: a leitura é sua, para a Cobertura dizer a verdade.
- **Cada ocorrência é um achado**, com o seu `arquivo:linha`, mesmo que repita a regra de outro.
- **Confiança.** Achado confirmado no código tem confiança alta. A suspeita que você não confirmou entra também, com confiança baixa e o que faltou para confirmar: descartá-la em silêncio esconde o risco de quem decide.

```
## Resumo
<uma linha: pode seguir / seguir após ajustes / bloquear>

## Cobertura
| Arquivo | Leitura | Detalhe |
|---|---|---|
| <cada arquivo do diff> | inteiro / parcial / não lido | parcial: as linhas lidas e por quê; não lido: por quê |

## Achados
### <n>. [CRÍTICO|ALTO|MÉDIO|BAIXO] <título> (confiança alta|baixa)
- Onde: arquivo:linha
- Problema: o que quebra e qual regra
- Sugestão: o que fazer
- Falta para confirmar: <só na confiança baixa>

## Não verificado
<o que o foco pede e você não conseguiu conferir (um teste que precisaria rodar, um caminho fora do diff) e por quê; ou "nada">
```

A Cobertura lista todos os arquivos do diff, inclusive os que o foco não pede: esses entram como não lidos, com o motivo ("fora do foco", "gerado pelo EF"). Sem achado, a seção Achados diz "nenhum". A severidade de cada foco está no agente. Não liste elogios nem resuma o diff.

O `revisor-correcoes` usa o mesmo formato, com a seção **Conferência** entre a Cobertura e os Achados, e nos Achados só o que é novo: problema que uma correção introduziu e alteração que não corresponde a nenhum achado.

```
## Conferência
| Achado | Decisão | Feita? | Problema nas linhas tocadas |
|---|---|---|---|
| <n> | <a decisão sobre o achado> | sim / parcial / não | <nenhum, ou o número do achado novo> |
```

## Camada 3: gates

Ative uma vez por clone:

```powershell
git config core.hooksPath .githooks
```

| Gate | O que confere |
|---|---|
| `pre-commit` | `scan-staged.sh`: arquivo de `dados/`, log do servidor (`*.log` ou pasta `logs/`), extrato ou dump do banco, chave da Anthropic, token do GitHub, chave privada, senha ou API key em appsettings ou `.mcp.json` |
| `commit-msg` | Conventional Commits em PT-BR, descrição com maiúscula e sem ponto final |
| `pre-push` | nada vai para a `main`; branch `<tipo>/<issue>-<slug>` ou `dependabot/...` (para ajustar um PR do Dependabot, como acompanhar no código a versão que ele subiu); testes do guardrail, de `testes-afetados.mjs`, de `testes-integracao.mjs` e de `claude-md-aplicaveis.mjs`; espelho dos testes de integração dos endpoints (`espelho-endpoints.test.mjs`); tetos e referências das instruções (`instrucoes.test.mjs`); testes do script do fechamento do mês (`conciliar-mes.test.mjs`); build; testes de unidade; testes de integração dos endpoints afetados e do servidor MCP, se afetado, em paralelo (precisam do Docker) |
| Teste de arquitetura (`SaidaModeloArquiteturaTests`) | quem fala com o modelo só devolve `ISaidaModelo` (a exceção é a `VerificacaoServidor`, só com o estado do banco), não usa agregados, responses da WebApi, SQL direto, prompts, resources nem os outros canais do SDK, e projeto novo em `src/` precisa ser classificado; roda na suíte de unidade, no `pre-push` e no CI |
| Testes de reflexão das regras | `AgregadoCarregadoInteiroTests` (toda navegação de coleção do modelo do EF é carregada com o agregado), `ConversaoExplicitaTests` (todo `SimpleValueObject<T>` concreto do Domain declara o `explicit operator` do primitivo), `DependenciasCamadasTests` (Domain e Application sem EF Core, ASP.NET e Npgsql; Domain sem outro projeto da solução; Application só com o Domain; as despesas gravadas do mês sem as projetadas, só para a lista de permitidos; o pagamento guardado na despesa e o registro do pagamento da fatura, só pelo domínio) e `LogGlobalTests` (nenhum host, nem as bibliotecas da solução que ele carrega, usa o `Log` global do Serilog); rodam na suíte de unidade |
| Build (`.editorconfig`, `src/Directory.Build.props`, `Directory.Build.props`) | `TreatWarningsAsErrors`; IDE0021 (block body em construtor); IDE0130 (namespace que não segue a pasta), menos nos `*Extensions.cs`; os analisadores próprios (regras CF), catalogados em `src/ControleFinanceiro.Analyzers/README.md`; só em `src/`, IDE0005 (using sem uso, que pede o `GenerateDocumentationFile`), CA1851 (enumeração múltipla no mesmo método) e CF0006 (duas conversões explícitas seguidas); só no Domain, CF0015 (id tipado como primitivo) |
| CI (`ci.yml`) | job `unidade`: build, modelo do EF sem migration pendente, testes de unidade, cobertura mínima do domínio; job `integracao`, uma perna por suíte (`WebApi` e `Mcp`), cada uma com o build do próprio projeto de teste e a suíte completa; job `harness`: testes do guardrail e dos scripts do harness, espelho dos endpoints, tetos e referências das instruções, testes do script do fechamento do mês, varredura dos arquivos do PR |

O `pre-push` não imprime nada quando passa. A saída de cada etapa vai para um log temporário (`%TEMP%\pre-push.XXXXXX`), apagado no sucesso. Na falha, o hook diz qual etapa falhou e mostra no stderr cada teste que falhou com a mensagem do erro (ou as últimas 30 linhas do log, num erro de build, por exemplo), além do caminho do log completo, que fica guardado até ser apagado à mão. Assim uma falha intermitente deixa rastro mesmo que a próxima rodada passe.

### Modelo do EF sem migration

Mudar um value object, uma configuração do EF ou uma convenção pode alterar o modelo sem que ninguém gere a migration. Os testes de integração só pegam isso de forma indireta: o EF 10 falha no `MigrateAsync` com uma mensagem que não aponta a causa. Por isso a conferência é um gate próprio:

```powershell
dotnet tool restore
dotnet ef migrations has-pending-model-changes --project src/ControleFinanceiro.Infrastructure.Persistence
```

O comando sai com código 1 quando há mudança pendente. Ele usa a `ControleFinanceiroDesignTimeDbContextFactory` e não abre conexão, então não precisa de Docker.

- **`revisar-mudanca`:** roda quando o diff toca `src/ControleFinanceiro.Domain/**` ou `src/ControleFinanceiro.Infrastructure.Persistence/**`.
- **CI:** roda em todo PR, logo depois do build (leva segundos e pega também a mudança que chega por outro caminho, como a atualização de um pacote).
- **Versão:** o `dotnet-ef` é ferramenta local, fixada em `dotnet-tools.json` na versão do `Microsoft.EntityFrameworkCore` do `Directory.Packages.props`. O grupo `microsoft-e-npgsql` do Dependabot inclui os dois, mas o PR pode vir só com o EF, e o gate não reprova a diferença (só avisa). Ao subir o EF, à mão ou pelo Dependabot, confira e suba também o `dotnet-ef` (`dotnet tool update dotnet-ef --version <versão>`).

### Cobertura mínima do domínio

O CI falha quando a cobertura do `ControleFinanceiro.Domain`, medida só por `tests/ControleFinanceiro.Domain.Tests`, fica abaixo de 95% de linhas ou de 95% de branches. As outras suítes não contam, porque os testes de integração passam pelo código sem necessariamente verificar as regras. Não há mínimo global: as migrations são a maior parte das linhas medidas.

Quem confere é o `coverlet.msbuild`, configurado em `ControleFinanceiro.Domain.Tests.csproj` e ligado pelo CI com `-p:CollectCoverage=true`. A saída mostra os valores medidos e o mínimo descumprido. Se o Domain ficar fora da medição, a cobertura sai 0% e o gate reprova. Ele roda no CI e na `revisar-mudanca`, fora do `pre-push`, onde `Domain.Tests` segue sem cobertura. O `coverlet.collector` continua no projeto para o relatório local do `CoverageReport.ps1`.

```powershell
dotnet test tests/ControleFinanceiro.Domain.Tests -p:CollectCoverage=true -p:CoverletOutput=<diretório temporário>/
```

**Como subir o mínimo:** edite `Threshold` no `ControleFinanceiro.Domain.Tests.csproj`, deixando 1 a 2 pontos de folga em relação ao valor que o log do CI mostra, porque o AutoFixture gera dados aleatórios e os branches cobertos podem variar entre execuções. O mínimo sobe aos poucos e não baixa: se um PR reprovar por um branch coberto só por sorte, o conserto é um teste determinístico para esse branch.

### Testes de integração afetados

A suíte de integração sobe um Postgres no Docker, então o `pre-push` não a roda inteira a cada push. O `scripts/harness/testes-afetados.mjs` recebe os arquivos alterados e diz o que rodar:

| Arquivo alterado | Testes de integração |
|---|---|
| `src/ControleFinanceiro.WebApi/Endpoints/<Area>/<Acao>/` ou `tests/ControleFinanceiro.WebApi.Tests/<Area>/<Acao>/` | só os de `ControleFinanceiro.WebApi.Tests.<Area>.<Acao>` |
| Domain e Application (regras de value object e validators compartilhados mudam a resposta dos endpoints), Persistence (migrations incluídas), o adaptador da Pluggy (testado pela sincronização contra a Pluggy simulada), o Worker (o processamento do outbox é testado na `WebApi.Tests`), o resto da WebApi, a imagem do Postgres, a infraestrutura dos testes (inclusive o `ControleFinanceiro.Tests.Shared.Api` inteiro), `Directory.Packages.props` | todos |
| qualquer outro (testes de unidade, servidor MCP, docs, harness, o `CLAUDE.md` de qualquer pasta) | nenhum |

A suíte do servidor MCP não tem espelho e roda inteira ou não roda. Com `--mcp`, o script imprime `todos` quando o diff toca o próprio servidor ou os testes dele, o agente e a observabilidade (a `Mcp.Tests` testa o agente contra o servidor e o envio do log), Domain, Application, Persistence, a imagem do Postgres, `tests/ControleFinanceiro.Tests.Shared`, `tests/Directory.Build.props` ou `Directory.Packages.props`, e nada nos demais casos. A lista não se restringe às pastas da Application que o servidor usa: ele registra a Application inteira por varredura, e restringir pouparia só a `OpenFinance/`, com o risco de esquecer uma pasta nova. O `CLAUDE.md` de uma pasta não aciona nenhuma das duas, mesmo numa pasta que aciona tudo: é instrução, não código.

O `pre-push` compara com o que o remoto já tem ou, numa branch nova, com a `origin/main`. A lista vem com `--no-renames`, para um arquivo renomeado aparecer também pelo caminho antigo: um `.cs` do Domain renomeado para fora das pastas que acionam testes continua acionando a suíte. Sem base para comparar, roda todos, nas duas suítes.

Quem roda as suítes é o `scripts/harness/testes-integracao.mjs`, usado pelo `pre-push` e pelo passo 2 da `revisar-mudanca`, depois do build e dos testes de unidade (o barato antes do caro). Ele recebe os arquivos alterados como o `testes-afetados.mjs`, ou `--todos`, decide as suítes por ele e roda as afetadas em paralelo, com `--no-build`. A saída de cada suíte sai em bloco, sem misturar, seguida de um resumo com o tempo de cada uma e, na falha, o comando para rodá-la de novo; o script sai com 1 se alguma falhar. Se houver suíte a rodar e o Docker estiver parado, ele falha avisando.

O CI roda as duas suítes inteiras em todo PR, cada uma numa perna do job `integracao`, em paralelo com o job `unidade`: o caminho crítico passa a ser a perna da `Mcp.Tests`, e não a soma de tudo. O `fail-fast: false` deixa uma perna terminar quando a outra falha. O NuGet não tem cache: o restore a frio leva ~9 s; vale revisitar se passar de 15 s.

```powershell
git diff --name-only --no-renames origin/main...HEAD | node scripts/harness/testes-integracao.mjs
node scripts/harness/testes-integracao.test.mjs
node scripts/harness/testes-afetados.test.mjs
```

## Dependabot

O `.github/dependabot.yml` abre PRs de atualização de pacotes. Eles não nascem de issue nem seguem o nome de branch `<tipo>/<issue>-<slug>`; o `pre-push` aceita `dependabot/...` para quem precisar ajustar um deles. O CI roda neles como em qualquer PR, e o changelog dos pacotes é revisado antes do merge. As atualizações bloqueadas de propósito (FluentAssertions 8+, que é pago; a major do Postgres) estão justificadas no próprio arquivo.

A major do Postgres fica bloqueada porque a nova não lê o diretório de dados da anterior: o container sai com erro sobre o volume `postgres-volume`. Enquanto o banco local não tiver dados a preservar, subir de major é trocar a tag no `postgres.Dockerfile` e no `PostgresImagem.cs`, parar todo AppHost em execução, inclusive o de outra sessão num worktree, que recriaria o container e o volume na tag dela, e recriar os dois (`docker rm -f database` e `docker volume rm postgres-volume`, rodados pelo dono); a WebApi aplica as migrations na partida. Quando houver dados a preservar, a próxima major ganha issue própria com o procedimento de migração (`pg_dump` e restore, ou `pg_upgrade`).

O SDK do .NET tem uma fonte só, o `global.json` (`rollForward: latestPatch`), que a máquina e o CI (`global-json-file` do `setup-dotnet`) leem. Cada SDK novo chega por um PR do ecossistema `dotnet-sdk`, com o CI rodando, e uma regressão do SDK aparece nesse PR e não na `main`. O `Microsoft.CodeAnalysis.CSharp` fica preso ao Roslyn desse SDK (CS9057) e sobe junto com ele.

## Manutenção

- **Regra nova do projeto?** Ponha-a num lugar só, pela ordem de destino do [refino contínuo](#refino-contínuo), e deixe o agente que a revisa com o ponteiro e o critério de achado. Se ela é verificável mecanicamente, prefira um gate a um parágrafo.
- **Gate novo ou ampliado?** Atualize a [tabela de gates](#camada-3-gates) no mesmo commit.
- **Achado repetido nas revisões?** Vira dívida conhecida no agente (para ele parar de repetir) e uma issue `tipo:tech` (para alguém corrigir).
- **O guardrail bloqueou algo legítimo?** Primeiro acrescente o caso em `guardrail.test.mjs` e veja o teste falhar; depois ajuste o padrão. Nunca contorne com `--no-verify`.
- **O dono corrigiu a IA, ou sugeriu algo com que ela concordou?** Ver [refino contínuo](#refino-contínuo).

## Refino contínuo

Cada correção do dono é uma chance de o harness ensinar o que faltou, para a próxima sessão acertar sem a correção. A regra está no `CLAUDE.md` e vale para toda sessão e todo agente que conversa com o dono:

1. **Quando**: o dono corrige a IA, ou sugere algo e a IA concorda (se ela discorda, conversa, como em qualquer regra).
2. **A pergunta**: *algo nas instruções que eu segui poderia ser diferente para eu ter acertado logo de cara?* Procure a regra que faltou, a que existia mas não dava o critério, ou a que estava num lugar que a tarefa não leva a ler.
   - **Generalize a situação, e não só o caso.** Parta do cenário em que o erro aconteceu e diga o que a sessão deixou de fazer, e não só o que saiu errado. Procure as outras situações em que a mesma falha aconteceria, e escreva a regra para todas elas. Quando a sessão repetiu um atributo de teste que já existia, a falha foi não procurar o que já existia, e a regra vale para todo atributo, customização e helper de cenário dos testes, e não só para aquele atributo.
   - **Pese a chance de repetir.** Cada linha de instrução entra no contexto de toda sessão que a carrega. Correção de um caso que dificilmente volta, como um nome confuso ou um campo isolado, não vira regra: diga em uma linha por que não propõe nada.
   - **Teste a regra contra o passado.** Procure no histórico (`git log`, a tabela Desvios da Execução dos planos, correções anteriores do dono) os erros que ela teria evitado. Se ela só cobre o caso de hoje, ainda está específica demais.
   - **A regra já existia?** Se existia e a sessão não a aplicou, texto novo não resolve: deixe a regra mais clara onde foi ignorada, ou leve-a ao passo em que a decisão é tomada. A regra de procurar o análogo existia no `CLAUDE.md` da raiz, e a sessão não a aplicou aos atributos de teste. O conserto foi deixar explícito que ela vale para os testes.
   - **Um gate pegaria?** Diga se um analisador, um teste de arquitetura ou um script detectaria a falha, e quanto custaria, para o dono decidir.
3. **Se sim**: antes de propor texto novo, procure a regra existente que cobre o caso: prefira deixá-la mais geral, ou trocá-la, a acrescentar outra. Uma regra que virou gate sai do texto. Depois, avise no chat, diga a causa e proponha o texto e o lugar. Prefira, nesta ordem: um gate (verificável mecanicamente); o `CLAUDE.md` da pasta a que a regra se aplica; o guia que a tarefa já manda ler (`padroes-de-dominio.md`, `testes-com-autofixture.md`); o passo da skill em que a decisão é tomada; o item do revisor que cobra. O `CLAUDE.md` da raiz só recebe regra que vale no repositório inteiro. A regra fica num lugar só, e os outros ficam com o ponteiro. O passo de uma skill é a fonte do que a sessão faz naquele passo: o `docs/harness.md` diz o porquê e aponta para ele, sem repetir o escopo nem a lista. **O texto diz o princípio**, em termos que valem fora do caso que o originou, porque a sessão que o lê terá outro contexto. O exemplo real do repositório vem depois, para ilustrar, e nunca define o alcance da regra. Antes de propor, releia o texto sem o exemplo: se ele não se sustenta sozinho, ainda está preso ao caso.
4. **Com o ok do dono**: faça a mudança num commit próprio, `docs(harness)` ou `docs(<escopo>)`, separado dos commits da issue, na branch da issue em andamento: ela vai no mesmo PR, sem issue nem PR próprios. Só pede branch (`docs/<n>-<slug>`) e PR próprios a mudança que não é simples, como uma regra nova no guardrail ou num gate, ou a que surge sem issue em andamento.
5. **Se não**: diga em uma linha que as instruções já davam o critério, para o dono saber que a análise foi feita.

Exemplo: no desfazer do pagamento da fatura (#149), a entidade devolvia `bool` e o serviço escrevia o motivo da falha. O dono apontou; a causa foi copiar o análogo pela vizinhança do fluxo. Daí vieram o item "filtro ou falha" da seção 5 do guia de domínio, o passo na `implementar-issue` e o achado no `revisor-dominio`.

### Revisão das instruções

As regras crescem uma de cada vez, e cada uma cabe sozinha; juntas, repetem-se, envelhecem e deixam de caber. O `instrucoes.test.mjs` põe teto no tamanho dos `CLAUDE.md` (12,5 KB na raiz, 9 KB no `src/CLAUDE.md`, 4 KB nos outros, 25,5 KB na cadeia que uma pasta carrega) e confere que links, âncoras, `@imports` e caminhos citados existem.

Por isso, no fechamento de cada PR, antes da rodada de revisores, a `revisar-mudanca` revisa as instruções que valem para o diff, e não todas: limitada ao diff, a revisão fica barata e acompanha cada regra nova. O escopo, o caso do teto estourado e o que conferir estão no [passo dela](../.claude/skills/revisar-mudanca/SKILL.md#4-revisão-das-instruções). O que mudar vira um commit `docs(harness)` na branch da issue, sem issue própria.
