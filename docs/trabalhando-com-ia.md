# Trabalhando com IA neste repositório

O [CLAUDE.md](../CLAUDE.md) é carregado sempre e traz só as regras. Este documento é o manual: lido quando uma tarefa começa, ou quando surge dúvida sobre como conduzir uma.

## Princípios

1. **A IA executa; o dono do repositório decide.** Em tarefa não trivial, o plano é aprovado antes de virar código. Ajustar um plano custa uma mensagem; desfazer código construído sobre uma premissa errada custa muitas.
2. **Partir do que já existe.** Antes de criar uma classe, ler a mais parecida que já existe e seguir o padrão dela. Convenção inventada é retrabalho.
3. **Pronto quer dizer verificado.** Build, testes e diff relido. Quem entrega diz também o que *não* conseguiu verificar.
4. **Toda correção vira instrução.** Quando o dono corrige a IA, a regra que faltou entra no lugar que a tarefa leva a ler, ou vira gate se der para checar automaticamente ([refino contínuo](harness.md#refino-contínuo)).
5. **Na dúvida, perguntar.** Escopo ambíguo se resolve perguntando. Ação destrutiva, dependência nova e mudança em dado real só com confirmação explícita.

## Ciclo de uma issue

Cada sessão do ciclo faz uma coisa só e começa com o contexto limpo. O que passa de uma para a outra está publicado no GitHub (o plano e as sub-issues) ou num relatório curto, nunca na conversa.

| Sessão | Quantas | O quê | Ferramenta |
|---|---|---|---|
| — | — | Descrever o problema numa issue, com critério de pronto | template da issue |
| orquestradora | uma por issue-pai, a que o dono abre | Inicia a sessão de planejamento, uma por etapa e uma de fechamento por PR, confere cada relatório por saída curta e mantém a seção Execução do plano em dia; não planeja nem escreve código | `orquestrar-issue` |
| planejamento | uma por issue | O debate com o dono e o plano aprovado e publicado na issue, com uma sub-issue por PR, dividida em etapas | `planejar-issue` |
| implementação | uma por etapa | Os commits semânticos da etapa, os gates dela, os testes que faltam (`autor-de-testes`), o refino das instruções e o relatório | `implementar-issue` |
| fechamento | uma por PR | Gates, revisão das instruções, rodada única de revisores, decisão dos achados, conferência das correções; com o ok do dono, push, PR com `Closes #n` e, com o CI verde, merge com merge commit | `revisar-mudanca` → `abrir-pr` |

São dois níveis: a orquestradora e as filhas diretas dela. Nenhuma filha inicia outra sessão.

**Quando a tarefa é não trivial:** toca mais de 2 arquivos, ou cria classe, endpoint ou migration, ou integra algo externo. Abaixo disso, não há plano nem orquestradora: basta criar a branch e seguir as convenções dos `CLAUDE.md`, na mesma sessão, e fechar com a `revisar-mudanca`.

### Do plano à implementação

A implementação de um plano nunca roda na sessão que planejou. A conversa de planejamento acumula opções descartadas, versões do plano e decisões que mudaram no caminho; uma sessão que herda tudo isso pode seguir uma versão velha. Cada sessão de implementação começa com o contexto limpo e lê só o que está publicado e o relatório local do planejamento:

- **Um plano por issue**, num único comentário que começa com `<!-- plano -->`. Revisar o plano edita esse comentário; não se cria um segundo. As decisões tomadas na conversa entram nele, em "Decisões fechadas". Depois de aprovado, o desenho não muda mais.
- **A sub-issue é o briefing**: objetivo, decisões fechadas, o que perguntar em vez de improvisar, de que outras sub-issues depende e, para cada etapa, arquivos, passos e critério de pronto.
- **O estado mora na seção Execução** do comentário do plano, que só a orquestradora escreve: a situação de cada etapa, com commits e sessão, as respostas do dono por etapa e a tabela de Desvios (o que o plano previa, o que ficou, por quê e quem decidiu). O PR aponta para ela. Uma orquestradora nova retoma a issue só por ela.
- **O plano se debate e se aprova na sessão de planejamento**, e não na orquestradora, que só segue para a primeira etapa depois do plano publicado. Como o dono escreveu no planejamento, o app pede um clique dele para essa primeira sessão. O que não pode ser publicado fica no relatório local do planejamento, que as etapas leem e com que o fechamento confere o diff antes do PR.
- **A orquestradora inicia, uma de cada vez**, as sessões de planejamento, de etapa e de fechamento, na pasta e na branch da issue, com o prompt `/<skill> <argumentos>` e nada mais. Segue de uma sessão para a outra sem perguntar, e só para quando algo pede a escolha do dono: leva a ele o que está em aberto e grava a resposta na Execução.
- **Dúvida se resolve na sessão de implementação**: quando o plano não fecha com o código, ela pergunta no chat e segue a decisão do dono, e o desvio vai para o relatório.
- **Relatório curto**: a sessão filha grava o relatório em `.claude/relatorios/<issue>-etapa-<k>.md` (no planejamento, `<issue>-planejamento.md`; no fechamento, `<issue>-fechamento.md`) e avisa a orquestradora, com a conclusão na primeira linha. A orquestradora confere por saída curta (log, status, contagem de testes) e devolve à mesma sessão o que não bateu; nunca lê o diff.

**Dividir antes de começar** quando o enunciado tem "e também", mistura mudança de comportamento com refatoração, toca mais de uma área (domínio + importação + MCP) ou não cabe num critério de pronto de até dois itens. PR grande vira revisão rasa.

### Teto de contexto

A compactação automática resume a conversa e pode perder detalhes do passo em andamento. A sessão segue depois dela, porque o que importa está gravado fora da conversa. Quatro coisas a tornam rara e barata:

- **Etapa dimensionada no plano**: até 5 passos (commits) numa área principal; mais de ~10 arquivos ou ~600 linhas de diff esperadas pede justificativa ou divisão. O critério e a base da medição estão na [`planejar-issue`](../.claude/skills/planejar-issue/SKILL.md#etapas).
- **Fechamento separado da implementação**: a revisão começa numa sessão nova, sem o contexto das etapas.
- **Orquestradora enxuta**: recebe relatórios, nunca diffs nem saída longa, e guarda o estado no plano.
- **Relatório contínuo e [aviso de contexto](harness.md#aviso-de-contexto)**: a sessão atualiza o relatório a cada commit; um hook lembra disso antes da compactação e, depois de compactar, diz o que reler. O hook ajuda, mas depende de um formato interno do Claude Code.

Leitura ampla (procurar em muitos arquivos, entender uma área) vai para um subagente `Explore`: entra na conversa a conclusão, não os arquivos.

### Revisão de rodada única

O fechamento revisa o PR inteiro uma vez, com os revisores divididos por foco ([`revisar-mudanca`](../.claude/skills/revisar-mudanca/SKILL.md)):

1. **Rebase sobre a `main`, ou sobre a branch de outro PR que entra antes, e gates antes de qualquer revisor**, para a rodada revisar a versão que vai entrar: build, testes, integração afetada, modelo do EF, harness, varredura e checagens rápidas no diff.
2. **Revisão das instruções** que valem para o diff, para o que mudar nelas entrar na rodada.
3. **Uma rodada, em paralelo**: comportamento, testes, domínio, convenções e privacidade, conforme o diff; o comportamento cobre também o fluxo das instruções e dos scripts do harness. Cada revisor recebe só o repositório, a branch, o foco e o **Entendimento** (o que a mudança deve fazer, tirado do Objetivo e dos critérios de pronto), sabe que é a única revisão do foco e presta contas do que leu na **Cobertura**.
4. **Consolidação**: repetidos viram um achado; arquivo não lido sem motivo ganha um revisor extra na mesma rodada; a suspeita não confirmada fica, com confiança baixa.
5. **Decisão**: a sessão corrige direto só o trivial e de total certeza; o resto vai ao dono, numerado e com a opinião da sessão, e ele decide em bloco ou item a item. Achado sem decisão não se corrige nem se ignora.
6. **Correção e conferência**: as correções entram como fixup no commit de origem, e o `revisor-correcoes` lê só o diff entre a ponta revisada e a nova. Não há segunda rodada, fora os casos do [Estado do fechamento](../.claude/skills/revisar-mudanca/SKILL.md#estado-do-fechamento), que traz o caminho de cada mudança depois da rodada.
7. **Refino**: o que só a conferência, o dono ou o CI pegou vira proposta de critério para o revisor do foco.
8. **Ok do dono antes do PR**; depois dele, push, CI e merge seguem sozinhos.

## Como pedir uma tarefa

```
Contexto: área e arquivo-âncora
Objetivo: o que deve existir no fim, numa frase
Restrições: regra a respeitar e o que não deve mudar
Pronto quando: como verificar
Referência: arquivo parecido que já funciona
```

Bom:

> Contexto: importação, `src/ControleFinanceiro.Domain/`.
> Objetivo: criar o agregado `Transacao`, com data, valor (`Reais`), descrição, conta de origem e uma chave de deduplicação.
> Restrições: sem EF no domínio; id Vogen gerado no domínio.
> Pronto quando: testes de domínio cobrem criação válida e cada invariante; build sem aviso.
> Referência: `Despesa` em `Despesas/Despesa.cs` e os testes em `Domain.Tests/Despesas/`.

Ruim: "cria uma entidade de transação". Sem âncora, a IA escolhe namespace, tipo de id e regras por conta própria.

## O que exige confirmação antes

| Ação | Por quê |
|---|---|
| `git push --force`, `reset --hard`, `clean -f`, apagar branch | Reescreve ou apaga trabalho |
| Push na `main` | Tudo entra por PR |
| `dotnet add package` / pacote novo | Manutenção e cadeia de suprimentos |
| Migration que apaga ou renomeia coluna ou tabela | O banco local tem dados reais |
| Ler ou mover arquivos de `dados/` para qualquer lugar versionado | Privacidade |
| Editar `.claude/settings.json`, `.githooks/`, `scripts/harness/` ou o CI | Muda o próprio harness |

O guardrail (`scripts/harness/guardrail.mjs`) transforma a maior parte dessa tabela em mecanismo. O que ele não pega continua valendo como regra.

## Privacidade dos dados financeiros

As regras são as invioláveis 1 e 3 do [CLAUDE.md](../CLAUDE.md), com o detalhe da saída para o modelo no `src/ControleFinanceiro.Application/IA/CLAUDE.md`. Na prática: a IA pode ler `dados/` para entender uma resposta, mas, ao reportar, descreve **estrutura** (campos, formatos, contagens), nunca valores, nomes ou números de conta; e campo novo na saída para o modelo pede a justificativa que o `IA/CLAUDE.md` define, revisada pelo `revisor-privacidade`.

## Checklist depois da IA

Mesmo com tudo verde, ler o diff.

**Sempre**
- [ ] Cada trecho do diff tem motivo
- [ ] Nenhum `TODO` sem issue, nenhum `Console.WriteLine` esquecido
- [ ] Nada de `dados/`, secret ou dado pessoal no diff
- [ ] Commits semânticos em Conventional Commits PT-BR, com `Refs #n`

**Backend**
- [ ] `dotnet build ControleFinanceiro.slnx` sem avisos
- [ ] `dotnet test ControleFinanceiro.slnx` verde
- [ ] Regra nova com teste, como no [guia de testes](testes-com-autofixture.md#o-que-cobrir)
- [ ] Migration nova revisada à mão (`Up` e `Down`), sem operação destrutiva não combinada
- [ ] Adaptador externo trata timeout e erro com `Result`, sem exceção para falha previsível

**Frontend** (quando existir)
- [ ] Build e lint limpos
- [ ] Telas afetadas verificadas no navegador, em desktop e celular
- [ ] Nenhum dado real em mock ou screenshot

## Camadas de contexto

| Camada | Onde | O que guarda | Quando muda |
|---|---|---|---|
| Regras do repositório | `CLAUDE.md` da raiz | Regras invioláveis, fluxo, o mapa de onde estão as outras regras. Curto, porque é carregado sempre (teto de 12,5 KB) | Quando uma regra muda |
| Regras de pasta | `src/CLAUDE.md`, `tests/CLAUDE.md` e um por projeto que tenha regra própria | Convenções de C#, testes, domínio, saída para o modelo, MCP, endpoints, Pluggy, persistência. Carregados quando a sessão lê um arquivo da pasta, e lidos pelos agentes pelo `claude-md-aplicaveis.mjs` | Quando uma regra da pasta muda |
| Guias | `docs/padroes-de-dominio.md`, `docs/testes-com-autofixture.md` | Como modelar e como testar, com os exemplos do repositório | Quando um padrão muda |
| Manual | `docs/trabalhando-com-ia.md`, `docs/harness.md` | Como conduzir o trabalho e como o harness funciona | Quando uma prática evolui |
| Decisões | ADRs, em [`docs/adr/`](adr/README.md) | Por que algo é como é | Quando a decisão atende aos critérios do README da pasta |

A memória pessoal do Claude Code guarda preferências de quem usa, não regras do projeto. Regra do projeto mora no repositório.
