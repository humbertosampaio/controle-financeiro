@../src/CLAUDE.md

# Testes

As convenções de `src/CLAUDE.md` valem também aqui, menos as marcadas "só em `src/`". **Leia o [docs/testes-com-autofixture.md](../docs/testes-com-autofixture.md) inteiro antes do primeiro teste**: ele é a fonte do nome do teste, do `[Frozen]`, das customizações, do que vai para a integração e do que cobrir.

## Onde mora cada teste

| Alvo | Projeto | Padrão |
|---|---|---|
| Agregado, value object, serviço de domínio | `tests/ControleFinanceiro.Domain.Tests/<Area>/` | `[Theory, DomainAutoData]` |
| Endpoint da API | `tests/ControleFinanceiro.WebApi.Tests/<Area>/<Acao>/`, espelhando `src/ControleFinanceiro.WebApi/Endpoints/<Area>/<Acao>/` | `[Collection(ApiCollection.Nome)]`, `ResetarBancoAsync()` no `InitializeAsync`, `[Theory, ApiAutoData]`, leitura de volta com `ConsultarAsync` |
| Validator do endpoint (regra que não é de value object) | mesma pasta do teste do endpoint, `<Acao>ValidatorTests` | sem `ApiCollection`, `[Theory, ApiAutoData]`, `TestValidate` |
| Processamento do outbox | `tests/ControleFinanceiro.WebApi.Tests/Eventos/` | `[Collection(ApiCollection.Nome)]`, importa pela sincronização da `ImportacaoExtensions` e chama o `ProcessadorOutbox` de um escopo do `ServicosWorker` da fixture, sem dublê |
| Agente | regra pura em `tests/ControleFinanceiro.Agente.Tests/`; conversa e ferramentas em `Mcp.Tests/Agente/`, na `[Collection(AgenteCollection.Nome)]` | unidade sem dublê; na integração, só o `IChatClient` roteirizado |
| Servidor MCP | `tests/ControleFinanceiro.Mcp.Tests/Servidor/`, e cada ferramenta em `Ferramentas/` | `[Collection(ServidorMcpCollection.Nome)]`, processo real pelo `ClienteMcp` da `ServidorMcpFixture`, `[Fact]` quando não há entrada gerada |
| Tipo de saída para o modelo e fronteira da saída | `tests/ControleFinanceiro.SaidaModelo.Tests/Tipos/` para o payload, `Arquitetura/` para as regras da fronteira e as dependências entre camadas | sem Docker, `[Theory, DomainAutoData]`, `.ParaModelo().Serializar()` comparado como JSON; regra de dependência entre tipos pelo ArchUnitNET (`NotDependOnAny`), como o `SaidaModeloArquiteturaTests`, na `Architecture` que a classe ou a vizinha já carrega; se faltar assembly, some pelo `LoadAssemblies` só os que a regra olha, inclusive o proibido, sem o qual ela passa vazia (cada arquitetura a mais custa segundos); regra nova vista falhando antes |
| Customização do AutoFixture | `tests/ControleFinanceiro.Tests.Shared/AutoFixture/`, por área | uma por value object com regra, e uma para o tipo que vários testes montariam à mão |
| Fixture, helper e customização de request da API | `tests/ControleFinanceiro.Tests.Shared.Api/`, a de request em `<Area>/<Acao>/` e registrada no `ApiFixture` | `fixture.Register((Entidade e) => new XRequest { ... })` |
| Tradução da Pluggy | `tests/ControleFinanceiro.Infrastructure.Pluggy.Tests/` | objetos do SDK montados em memória, sem Docker |

O atributo da tabela é o mais completo do alvo: use [o mais simples que dê conta](../docs/testes-com-autofixture.md#use-o-atributo-mais-simples-que-dê-conta). Leia dois testes vizinhos antes do primeiro. `Result` se verifica com `result.Should().Succeed()` / `.Fail()` (CSharpFunctionalExtensions.FluentAssertions). A cadeia de assert quebra a linha só antes de cada `.Which`, e não a cada chamada.

**Orquestração e chamada externa só na integração**, ponderada pelo custo-benefício ([guia](../docs/testes-com-autofixture.md#orquestração-e-chamada-externa)): a unidade fica com a regra de domínio e a tradução pura.

## Docker

A `WebApi.Tests` e a `Mcp.Tests` precisam dele (`CLAUDE.md` da raiz). Com ele parado, diga isso em vez de reportar os testes como falhos.

## Dados de teste

- Dado de teste é fictício e montado em memória, pelo AutoFixture e pelos generators, nunca copiado de `dados/` nem de uma resposta real (inviolável 1 do `CLAUDE.md` da raiz).
- CPF e CNPJ de teste são sempre aleatórios, com verificadores válidos, ou um dos de exemplo já usados nos testes. Nenhuma varredura os confere.
